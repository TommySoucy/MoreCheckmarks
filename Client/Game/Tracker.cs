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

        public Tracker(IntPtr pointer) : base(pointer)
        {
        }

        // ---- What the player needs and has. The needs are always those of the PMC.

        private static readonly NeedsIndex NoNeeds = NeedsBuilder.Build(new QuestInput[0], new HideoutLevelInput[0],
            new CraftInput[0], new BarterInput[0], new HashSet<string>());

        private static readonly OwnedCounts Counts = new OwnedCounts();

        public static NeedsIndex Index { get; private set; } = NoNeeds;

        public static Owned OwnedOf(string itemId) => Counts.For(itemId);

        /// <summary>The needs, the counts or a setting changed.</summary>
        public static event Action Updated;

        // ---- The last that was read. Kept in a raid, where hideout and stash are gone.

        private static readonly Dictionary<string, KnownQuest> Known =
            new Dictionary<string, KnownQuest>(StringComparer.Ordinal);

        private static readonly List<HideoutLevelInput> Levels = new List<HideoutLevelInput>();
        private static readonly Dictionary<int, int> AreaLevels = new Dictionary<int, int>();

        private static readonly Dictionary<string, int> LoyaltyLevels =
            new Dictionary<string, int>(StringComparer.Ordinal);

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
        private static bool _needsDue;
        private static bool _countsDue;
        private static string _needsWhy;
        private static string _countsWhy;
        private static int _events;
        private static long _nextLook;
        private static int _workedIn = -1;
        private static bool _working;

        private static readonly HashSet<string> Said = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Quests, the hideout or what the server said changed.</summary>
        public static void NeedsDue(string why)
        {
            if (!_needsDue) _needsWhy = why;
            _needsDue = true;
            _events++;
        }

        /// <summary>Items were added, removed or changed.</summary>
        public static void CountsDue(string why)
        {
            if (!_countsDue) _countsWhy = why;
            _countsDue = true;
            _events++;
        }

        /// <summary>The player may be somewhere else now. Looks in the next frame instead of within half a second.</summary>
        public static void LookSoon() => _nextLook = 0;

        /// <summary>Does what is due. Call it before reading <see cref="Index"/> or <see cref="OwnedOf"/>.</summary>
        public static void EnsureFresh()
        {
            if ((!_needsDue && !_countsDue) || _working) return;

            var needs = _needsDue && !Plan.Holds(Environment.TickCount64);
            if (!needs && !_countsDue) return;

            var frame = Time.frameCount;
            if (frame == _workedIn) return;

            _workedIn = frame;
            _working = true;
            try
            {
                if (needs) Rebuild();
                Recount();
                RaiseUpdated();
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
                var now = Environment.TickCount64;
                if (now >= _nextLook)
                {
                    _nextLook = now + LookEvery;
                    Look();
                    if (Plan.RetryDue(now)) Ask(Plan.Next());
                }

                while (ServerClient.TryTake(out var answer)) Take(answer);
                EnsureFresh();
            }
            catch (Exception e)
            {
                LogOnce("Update failed", e);
            }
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

            // The areas are made again each time the menu prepares a profile.
            var hideout = Singleton<HideoutRepresentation>.Instance;
            var areas = hideout?.AreaDatas;
            var area = areas != null && areas.Count > 0 ? areas[0] : null;

            var sameProfile = _place == Place.Menu && Address(_profile) == Address(profile);
            if (!Arrive(Place.Menu, profile, quests, inventory, hideout, area)) return;

            GameHooks.Listen(quests);
            GameHooks.Listen(inventory);
            GameHooks.Listen(profile);
            if (area != null) GameHooks.Listen(hideout);

            if (!sameProfile) LoadProfile(profile.Id);
            NeedsDue("menu");
            CountsDue("menu");
        }

        private static void LookAtRaid(Player player)
        {
            var profile = player.Profile;
            var quests = player.QuestController;
            var inventory = player.InventoryController;
            if (profile == null || inventory?.Inventory == null) return;

            var asScav = profile.Side == EPlayerSide.Savage;
            if (!Arrive(asScav ? Place.ScavRaid : Place.Raid, profile, quests, inventory, player)) return;

            GameHooks.Listen(inventory);
            CountsDue("raid");
            if (asScav || quests?.Quests == null) return;

            GameHooks.Listen(quests);
            if (profile.Id != _profileId) LoadProfile(profile.Id);
            NeedsDue("raid");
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

            GameHooks.StopListening();
            _place = place;
            _profile = profile;
            _quests = quests;
            _inventory = inventory;
            _anchors = anchors.ToArray();
            Debug($"Reading from: {place}");
            return true;
        }

        private static void Leave()
        {
            if (_place == Place.Nowhere) return;

            GameHooks.StopListening();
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
                Known.Clear();
                Levels.Clear();
                AreaLevels.Clear();
                LoyaltyLevels.Clear();
                _payload = new NeedsPayload();
                _server = ServerQuests.None;
                Counts.Clear();
                Index = NoNeeds;
            }

            GameItems.Forget();
            Ask(Plan.Start(Environment.TickCount64));
        }

        private static void Ask(int number)
        {
            Debug($"Request {number} to the server");
            ServerClient.Ask(number);
        }

        private static void Take(ServerClient.Answer answer)
        {
            if (answer.Payload == null)
            {
                Debug($"Request {answer.Number} failed: {answer.Error}");
                if (Plan.Failed(answer.Number, Environment.TickCount64))
                {
                    Plugin.LogSource.LogError(
                        "The server half of MoreCheckmarks gives no answer, so later quests, crafts and barters " +
                        $"are missing. Is it installed? ({answer.Error})");
                }

                return;
            }

            if (!Plan.Succeeded(answer.Number))
            {
                Debug($"Request {answer.Number}: answer dropped, a newer one is on its way");
                return;
            }

            var start = Stopwatch.GetTimestamp();
            var payload = answer.Payload;
            _server = new ServerQuests(payload.Quests, payload.ExcludedQuestIds, GameItems.QuestName,
                GameItems.IsUsable);
            _payload = payload;
            Debug($"Request {answer.Number}: {_payload.Quests.Count} quests, {_payload.Crafts.Count} crafts, " +
                  $"{_payload.Barters.Count} barters, {_payload.ExcludedQuestIds.Count} excluded, " +
                  $"{Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms");
            NeedsDue("server answer");
        }

        // ---- The work

        private static void Rebuild()
        {
            _needsDue = false;
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (_place == Place.Menu)
                {
                    Known.Clear();
                    HideoutReader.Read(Levels, AreaLevels);
                    ReadLoyaltyLevels(_profile);
                }

                // A raid may know fewer quests than the menu, so there they are only added.
                if (_place == Place.Menu || _place == Place.Raid) QuestReader.Read(_quests, Known);
                var read = Stopwatch.GetElapsedTime(start);

                var quests = QuestInputs.Merge(Known.Values, _server);
                Index = NeedsBuilder.Build(quests, Levels,
                    RecipeInputs.Crafts(_payload.Crafts, AreaLevels, GameItems.ItemName, GameItems.IsUsable),
                    RecipeInputs.Barters(_payload.Barters, LoyaltyLevels, GameItems.TraderName, GameItems.IsUsable),
                    QuestInputs.Excluded(Known.Values, _server));

                if (Settings.DebugLog)
                {
                    Debug($"Rebuild ({_needsWhy}): {quests.Count} quests, {Known.Count} known to the game, " +
                          $"{Levels.Count} hideout levels, {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms, " +
                          $"{read.TotalMilliseconds:0.00} of it reading");
                }
            }
            catch (Exception e)
            {
                LogOnce("Could not rebuild the needs", e);
            }
        }

        private static void ReadLoyaltyLevels(Profile profile)
        {
            LoyaltyLevels.Clear();
            foreach (var trader in profile.TradersInfo)
            {
                var info = trader.Value;
                if (info != null && info.Unlocked && !info.Disabled) LoyaltyLevels[info.Id] = info.LoyaltyLevel;
            }
        }

        private static void Recount()
        {
            _countsDue = false;
            var events = _events;
            _events = 0;
            if (_place == Place.Nowhere) return;

            var start = Stopwatch.GetTimestamp();
            try
            {
                var items = _place == Place.Menu
                    ? InventoryReader.CountMenu(_inventory.Inventory, Counts)
                    : InventoryReader.CountRaid(_inventory.Inventory, _place == Place.ScavRaid, Counts);

                if (Settings.DebugLog)
                {
                    Debug($"Recount ({_countsWhy ?? "needs"}, {events} events, frame {_workedIn}): {items} items, " +
                          $"{Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms");
                }
            }
            catch (Exception e)
            {
                LogOnce("Could not count the items", e);
            }

            _countsWhy = null;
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

        private static void Debug(string text)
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
