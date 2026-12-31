using System;
using System.Collections.Generic;
using System.Diagnostics;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.Quests;
using Il2CppInterop.Runtime.InteropTypes;
using MoreCheckmarks.Rules;
using UnityEngine;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// Keeps the needs and the counts up to date. Whoever notices a change marks it as due, and the work is
    /// done once per frame at most, on the main thread.
    /// </summary>
    internal sealed class Tracker : MonoBehaviour
    {
        private enum Place { Nowhere, Menu, Raid, ScavRaid }

        private const long LookEvery = 500;

        /// <summary>How long the first use may take in one frame. A single step can take a few more.</summary>
        private static readonly long FirstUsePerFrame = Stopwatch.Frequency * 4 / 1000;

        public Tracker(IntPtr pointer) : base(pointer)
        {
        }

        // ---- What the player needs and has. The needs are always those of the PMC.

        internal static readonly NeedsIndex NoNeeds = NeedsBuilder.Build(new QuestInput[0], new HideoutLevelInput[0],
            new CraftInput[0], new BarterInput[0], new HashSet<string>());

        private static readonly OwnedCounts Counts = new OwnedCounts();

        public static NeedsIndex Index { get; private set; } = NoNeeds;

        public static Owned OwnedOf(string itemId) => Counts.For(itemId);

        /// <summary>The needs, the counts or a setting changed.</summary>
        public static event Action Updated;

        // ---- The last that was read. Kept in a raid, where hideout and stash are gone.

        private static Dictionary<string, KnownQuest> _known = NewKnown();

        private static readonly List<HideoutLevelInput> Levels = new List<HideoutLevelInput>();
        private static readonly Dictionary<int, int> AreaLevels = new Dictionary<int, int>();

        private static readonly Dictionary<string, TraderState> Traders =
            new Dictionary<string, TraderState>(StringComparer.Ordinal);

        // ---- For the item page

        private static readonly Dictionary<string, GlobalConfiguration.TraderSettings> TraderInfos =
            new Dictionary<string, GlobalConfiguration.TraderSettings>(StringComparer.Ordinal);

        private static List<QuestInput> _questInputs = new List<QuestInput>();
        private static HashSet<string> _excluded = new HashSet<string>(StringComparer.Ordinal);
        private static int _playerLevel;
        private static PageDetails _details;
        private static bool _detailsAsked;
        private static bool _detailsFailed;
        private static int _detailsNumber;

        private static NeedsPayload _payload = new NeedsPayload();
        private static ServerQuests _server = ServerQuests.None;
        private static string _profileId;

        // ---- Where the player is, and what is read there. Let go of as soon as the player leaves.

        private static Place _place;
        private static Profile _profile;
        private static QuestController _quests;
        private static InventoryController _inventory;

        /// <summary>When one of these is another object than before, everything is taken again.</summary>
        private static Il2CppObjectBase[] _anchors = Array.Empty<Il2CppObjectBase>();

        // ---- What is due

        private static readonly FetchPlan Plan = new FetchPlan();
        private static readonly DueWork NeedsWork = new DueWork();
        private static readonly DueWork CountWork = new DueWork();
        private static int _events;
        private static long _nextLook;
        private static int _workedIn = -1;
        private static bool _working;

        /// <summary>Under way at the first menu of a game start. Nothing is read for real before it is over.</summary>
        private static SpreadWork _firstUse;
        private static bool _firstUseDone;

        private static readonly HashSet<string> Said = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Quests, the hideout or what the server said changed.</summary>
        public static void NeedsDue(string why)
        {
            NeedsWork.Mark(why);
            _events++;
        }

        /// <summary>Items were added, removed or changed.</summary>
        public static void CountsDue(string why)
        {
            CountWork.Mark(why);
            _events++;
        }

        /// <summary>The player may be somewhere else now. Looks in the next frame instead of within half a second.</summary>
        public static void LookSoon() => _nextLook = 0;

        /// <summary>Does what is due. Call it before reading <see cref="Index"/> or <see cref="OwnedOf"/>.</summary>
        public static void EnsureFresh()
        {
            if ((!NeedsWork.IsMarked && !CountWork.IsMarked) || _working) return;

            var now = Environment.TickCount64;
            var needs = NeedsWork.IsDue(now) && !Plan.Holds(now);
            if (!needs && !CountWork.IsDue(now)) return;

            var frame = Time.frameCount;
            if (frame == _workedIn) return;

            _workedIn = frame;
            _working = true;
            try
            {
                var changed = needs && Rebuild(now);
                if (changed) CountWork.Mark("needs");
                if (CountWork.IsDue(now)) changed |= Recount(now);
                if (changed) RaiseUpdated();
            }
            finally
            {
                _working = false;
            }
        }

        public static void Install()
        {
            Settings.Changed += RaiseUpdated;
        }

        public void Update()
        {
            try
            {
                if (_firstUse != null) ContinueFirstUse();

                var now = Environment.TickCount64;
                if (now >= _nextLook)
                {
                    _nextLook = now + LookEvery;
                    Look();
                    if (Plan.RetryDue(now)) Ask(Plan.Next());
                }

                while (ServerClient.TryTake(out ServerClient.Answer answer)) Take(answer);
                while (ServerClient.TryTake(out ServerClient.DetailsAnswer details)) Take(details);
                EnsureFresh();
            }
            catch (Exception e)
            {
                LogOnce("Update failed", e);
            }
        }

        private static void ContinueFirstUse()
        {
            try
            {
                if (!_firstUse.Continue()) return;
            }
            catch (Exception e)
            {
                LogOnce("Could not read everything once before", e);
            }

            _firstUse = null;
            _firstUseDone = true;
            LookSoon();
        }

        // ---- Noticing where the player is

        private static void Look()
        {
            if (!TarkovApplication.Exist(out var app)) return;

            var menu = app._menuOperation;
            if (menu != null)
            {
                LookAtMenu(menu);
                return;
            }

            _firstUse = null; // what it reads belongs to that menu

            var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
            var player = world ? world.MainPlayer : null;
            if (player)
                LookAtRaid(player);
            else
                Leave();
        }

        private static void LookAtMenu(MainMenuShowOperation menu)
        {
            var profile = menu._profile;
            var quests = menu.QuestController;
            var inventory = menu.InventoryController;
            if (profile == null || quests?.Quests == null || inventory?.Inventory == null) return;

            if (!_firstUseDone)
            {
                if (_firstUse == null)
                {
                    Leave(); // a raid may have cut it short before, and nothing of that raid may be kept
                    _firstUse = new SpreadWork(FirstUse.Steps(profile, quests, inventory), FirstUsePerFrame,
                        Stopwatch.GetTimestamp);
                }

                return;
            }

            // The areas are made again each time the menu prepares a profile.
            var hideout = Singleton<HideoutRepresentation>.Instance;
            var areas = hideout?.AreaDatas;
            var area = areas != null && areas.Count > 0 ? areas[0] : null;

            var id = profile.Id;
            var sameProfile = _place == Place.Menu && Address(_profile) == Address(profile);
            if (!Arrive(Place.Menu, profile, quests, inventory, hideout, area)) return;

            // First what must not be missed. This comes only once for each arrival.
            if (!sameProfile) LoadProfile(id);
            NeedsDue("menu");
            CountsDue("menu");

            Hook(() =>
            {
                GameHooks.Listen(quests);
                GameHooks.Listen(inventory);
                GameHooks.Listen(profile);
                if (area != null) GameHooks.Listen(hideout);
                GameHooks.ListenToLanguage();
            });
        }

        private static void LookAtRaid(Player player)
        {
            var profile = player.Profile;
            var quests = player.QuestController;
            var inventory = player.InventoryController;
            if (profile == null || inventory?.Inventory == null) return;

            var id = profile.Id;
            var asScav = profile.Side == EPlayerSide.Savage;
            var pmcQuests = !asScav && quests?.Quests != null;
            if (!Arrive(asScav ? Place.ScavRaid : Place.Raid, profile, quests, inventory, player)) return;

            CountsDue("raid");
            if (pmcQuests)
            {
                if (id != _profileId) LoadProfile(id);
                NeedsDue("raid");
            }

            Hook(() =>
            {
                GameHooks.Listen(inventory);
                if (pmcQuests) GameHooks.Listen(quests);
                GameHooks.ListenToLanguage();
            });
        }

        /// <summary>Without its events the list is still right at the menu, in the raid and on every hover.</summary>
        private static void Hook(Action hook)
        {
            try
            {
                hook();
            }
            catch (Exception e)
            {
                LogOnce("Could not use the events of the game", e);
            }
        }

        /// <summary>Returns false when nothing is new.</summary>
        private static bool Arrive(Place place, Profile profile, QuestController quests,
            InventoryController inventory, params Il2CppObjectBase[] others)
        {
            var anchors = new List<Il2CppObjectBase>(others) { profile, quests, inventory, inventory.Inventory };
            var same = _place == place && _anchors.Length == anchors.Count;
            for (var i = 0; same && i < _anchors.Length; i++)
                same = Address(_anchors[i]) == Address(anchors[i]);
            if (same) return false;

            Hook(GameHooks.StopListening);
            _place = place;
            _profile = profile;
            _quests = quests;
            _inventory = inventory;
            _anchors = anchors.ToArray();
            NeedsWork.Hurry();
            CountWork.Hurry();
            Debug($"Reading from: {place}");
            return true;
        }

        private static void Leave()
        {
            if (_place == Place.Nowhere) return;

            Hook(GameHooks.StopListening);
            _place = Place.Nowhere;
            _profile = null;
            _quests = null;
            _inventory = null;
            _anchors = Array.Empty<Il2CppObjectBase>();
            Debug("Reading from: nowhere, keeping what is known");
        }

        private static IntPtr Address(Il2CppObjectBase o) => o?.Pointer ?? IntPtr.Zero;

        // ---- A profile was loaded, which is also the case after each raid

        private static void LoadProfile(string profileId)
        {
            if (profileId != _profileId)
            {
                // Another player. Nothing of the last one may be left.
                _profileId = profileId;
                _known.Clear();
                Levels.Clear();
                AreaLevels.Clear();
                Traders.Clear();
                _payload = new NeedsPayload();
                _server = ServerQuests.None;
                _questInputs = new List<QuestInput>();
                TraderInfos.Clear();
                Counts.Clear();
                Index = NoNeeds;
            }

            GameItems.Forget();
            ForgetDetails();
            Ask(Plan.Start(Environment.TickCount64));
        }

        /// <summary>An answer that is still on its way is for the old profile.</summary>
        private static void ForgetDetails()
        {
            _details = null;
            _detailsAsked = _detailsFailed = false;
            _detailsNumber++;
        }

        /// <summary>Asks the server for what only the item page shows, unless that is there or on its way.</summary>
        /// <param name="onlyFirst">Do not ask again when the server could not answer.</param>
        public static void NeedDetails(bool onlyFirst = false)
        {
            if (_details != null || (_detailsAsked && (onlyFirst || !_detailsFailed))) return;

            _detailsAsked = true;
            _detailsFailed = false;
            _detailsNumber++;
            Debug($"Request {_detailsNumber} for details");
            ServerClient.AskDetails(_detailsNumber);
        }

        private static void Take(ServerClient.DetailsAnswer answer)
        {
            if (answer.Number != _detailsNumber) return;

            _details = answer.Details;
            _detailsFailed = answer.Details == null;
            if (_detailsFailed)
                Plugin.LogSource.LogWarning($"The server half of MoreCheckmarks sends no details for the item page: {answer.Error}");
            else
                Debug($"Request {answer.Number} for details answered");
            ItemPage.RedrawSoon();
        }

        /// <summary>What the rules of the item page look at, as it is now.</summary>
        public static PageWorld PageWorld()
        {
            var unfinished = new Dictionary<string, QuestInput>(StringComparer.Ordinal);
            foreach (var quest in _questInputs)
            {
                if (quest?.Id != null && !_excluded.Contains(quest.Id)) unfinished.TryAdd(quest.Id, quest);
            }

            return new PageWorld
            {
                Index = Index,
                Quests = unfinished,
                ExcludedQuests = _excluded,
                Details = _details,
                DetailsFailed = _detailsFailed,
                AreaLevels = AreaLevels,
                Traders = Traders,
                PlayerLevel = _playerLevel,
                Settings = Settings.Rules,
                StatusOf = id => id != null && _known.TryGetValue(id, out var quest) ? quest.Status : null,
                OwnedOf = OwnedOf,
                IsUsable = GameItems.IsUsable,
                IsExamined = IsExamined,
                ItemName = GameItems.ItemName,
                TraderName = GameItems.TraderName,
                SkillName = GameItems.Localized,
                AreaName = area => GameItems.Localized($"hideout_area_{area}_name"),
                ItemType = GameItems.TypeName
            };
        }

        /// <summary>Null when the trader is not known.</summary>
        public static GlobalConfiguration.TraderSettings TraderInfo(string traderId) =>
            traderId == null ? null : TraderInfos.GetValueOrDefault(traderId);

        /// <summary>An item the player has not examined yet must stay a surprise.</summary>
        public static bool IsExamined(Item item) => _inventory?.Examined(item) ?? false;

        private static bool IsExamined(string itemId) => _inventory?.Examined(new MongoID(itemId)) ?? false;

        private static void Ask(int number)
        {
            Debug($"Request {number} to the server");
            ServerClient.Ask(number);
        }

        private static void Take(ServerClient.Answer answer)
        {
            if (!Plan.IsCurrent(answer.Number))
            {
                Debug($"Request {answer.Number}: answer dropped, a newer one is on its way");
                return;
            }

            var error = answer.Error;
            if (answer.Payload != null)
            {
                try
                {
                    UseAnswer(answer);
                    Plan.Succeeded(answer.Number);
                    return;
                }
                catch (Exception e)
                {
                    LogOnce("Could not use the answer of the server", e);
                    error = e.Message;
                }
            }

            Debug($"Request {answer.Number} failed: {error}");
            if (Plan.Failed(answer.Number, Environment.TickCount64))
            {
                Plugin.LogSource.LogError(
                    "The server half of MoreCheckmarks gives no usable answer, so later quests, crafts and barters " +
                    $"are missing. Is it installed? ({error})");
            }
        }

        private static void UseAnswer(ServerClient.Answer answer)
        {
            var start = Stopwatch.GetTimestamp();
            var payload = answer.Payload;

            // FromJson already turns null lists into empty ones. This is a second safeguard.
            if (payload.Crafts == null || payload.Barters == null)
                throw new InvalidOperationException("The crafts or barters are missing.");

            _server = QuestsOf(payload); // fails when one of its lists is missing, so it comes before the next line
            _payload = payload;
            NeedsDue("server answer");
            Debug($"Request {answer.Number}: {payload.Quests.Count} quests, {payload.Crafts.Count} crafts, " +
                  $"{payload.Barters.Count} barters, {payload.ExcludedQuestIds.Count} excluded, " +
                  $"{Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms");
        }

        private static ServerQuests QuestsOf(NeedsPayload payload) => new ServerQuests(payload.Quests,
            payload.ExcludedQuestIds, GameItems.QuestName, GameItems.IsUsable);

        /// <summary>Every name that was read is in the old language.</summary>
        public static void LanguageChanged()
        {
            try
            {
                GameItems.Forget();
                _server = QuestsOf(_payload);
                NeedsDue("language");
            }
            catch (Exception e)
            {
                LogOnce("Could not take over the new language", e);
            }
        }

        // ---- The work

        /// <summary>Returns false when it failed. The last list stays in use then.</summary>
        private static bool Rebuild(long now)
        {
            NeedsWork.Begin();
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (_place == Place.Menu)
                {
                    HideoutReader.Read(Levels, AreaLevels);
                    ReadTraders(_profile, Traders);
                    _playerLevel = _profile.Info.Level;
                    var known = NewKnown();
                    QuestReader.Read(_quests, known);
                    _known = known;
                }
                else if (_place == Place.Raid)
                {
                    // A raid may know fewer quests than the menu, so they are only added.
                    QuestReader.Read(_quests, _known);
                }

                var read = Stopwatch.GetElapsedTime(start);

                var quests = QuestInputs.Merge(_known.Values, _server, Traders);
                var excluded = QuestInputs.Excluded(_known.Values, _server);
                Index = NeedsBuilder.Build(quests, Levels,
                    RecipeInputs.Crafts(_payload.Crafts, AreaLevels, GameItems.ItemName, GameItems.IsUsable),
                    RecipeInputs.Barters(_payload.Barters, Traders, GameItems.TraderName, GameItems.IsUsable),
                    excluded);
                _questInputs = quests;
                _excluded = excluded;

                if (Settings.DebugLog)
                {
                    Debug($"Rebuild ({NeedsWork.Why}): {quests.Count} quests, {_known.Count} known to the game, " +
                          $"{Levels.Count} hideout levels, {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms, " +
                          $"{read.TotalMilliseconds:0.00} of it reading");
                }

                return true;
            }
            catch (Exception e)
            {
                LogOnce("Could not rebuild the needs", e);
                NeedsWork.Failed(now);
                return false;
            }
        }

        private static Dictionary<string, KnownQuest> NewKnown() =>
            new Dictionary<string, KnownQuest>(StringComparer.Ordinal);

        internal static void ReadTraders(Profile profile, Dictionary<string, TraderState> traders)
        {
            traders.Clear();
            foreach (var trader in profile.TradersInfo)
            {
                try
                {
                    var info = trader.Value;
                    if (info != null)
                    {
                        var id = info.Id;
                        traders[id] = new TraderState(info.LoyaltyLevel, info.Unlocked, info.Disabled, info.Standing);
                        TraderInfos[id] = info.Settings;
                    }
                }
                catch (Exception e)
                {
                    LogOnce("Could not read a trader", e);
                }
            }
        }

        /// <summary>Returns false when nothing was counted. The last numbers stay in use then.</summary>
        private static bool Recount(long now)
        {
            CountWork.Begin();
            var events = _events;
            _events = 0;
            if (_place == Place.Nowhere) return false;

            var start = Stopwatch.GetTimestamp();
            try
            {
                var inventory = _inventory.Inventory;
                if (_place == Place.Menu && inventory.Stash == null)
                {
                    // A raid is loading. The game takes the stash away long before the menu, and nothing would be
                    // left of it for the whole raid. The raid counts at once when it is there.
                    Debug($"Recount ({CountWork.Why}) put off, the stash is not there");
                    CountWork.Failed(now);
                    return false;
                }

                var items = _place == Place.Menu
                    ? InventoryReader.CountMenu(inventory, Counts)
                    : InventoryReader.CountRaid(inventory, _place == Place.ScavRaid, Counts);

                if (Settings.DebugLog)
                {
                    Debug($"Recount ({CountWork.Why}, {events} events, frame {_workedIn}): {items} items, " +
                          $"{Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms");
                }

                return true;
            }
            catch (Exception e)
            {
                LogOnce("Could not count the items", e);
                CountWork.Failed(now);
                return false;
            }
        }

        private static void RaiseUpdated()
        {
            try
            {
                Updated?.Invoke();
            }
            catch (Exception e)
            {
                LogOnce("Could not show an update", e);
            }
        }

        // ---- Log

        internal static void Debug(string text)
        {
            if (Settings.DebugLog) Plugin.LogSource.LogInfo(text);
        }

        /// <summary>The same error can come back every frame, so it is written once.</summary>
        internal static void LogOnce(string what, Exception e)
        {
            if (Said.Add(what)) Plugin.LogSource.LogError($"{what}: {e}");
        }
    }
}
