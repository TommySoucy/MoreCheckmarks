using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;
using BepInEx;
using Comfort.Common;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Screens;
using MoreCheckmarks.Patches;
using MoreCheckmarks.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// Opens and closes the page of an item, and keeps it up to date while it is open. While it is closed, all
    /// it does is look at one key.
    /// </summary>
    internal sealed class ItemPage : MonoBehaviour
    {
        /// <summary>After closing, the game does not get the key that closed it.</summary>
        private const int QuietFrames = 2;

        private static readonly JsonSerializerOptions WithFields = new JsonSerializerOptions { IncludeFields = true };
        private static readonly PageTrail Trail = new PageTrail();

        private static PageView _view;
        private static PageContent _content;
        private static string _drawn;

        /// <summary>The screen of the game behind the page.</summary>
        private static IntPtr _behind;

        private static bool _closeDue;
        private static int _quietUntil = -1;
        private static bool _inputPatched;

        /// <summary>A setting may change on another thread, so this is only a note.</summary>
        private static volatile bool _redrawDue;

        public ItemPage(IntPtr pointer) : base(pointer)
        {
        }

        public static void Install()
        {
            Tracker.Updated += RedrawSoon;
        }

        public static void RedrawSoon() => _redrawDue = true;

        private static bool IsOpen => _view != null;

        /// <summary>The game is about to use these commands. While the page is open they are not for the game.</summary>
        public static void Take(Il2CppSystem.Collections.Generic.List<ECommand> commands)
        {
            if (!IsOpen && Time.frameCount > _quietUntil) return;
            if (commands == null || commands.Count == 0) return;

            if (IsOpen && commands.Contains(ECommand.Escape)) _closeDue = true;
            for (var i = commands.Count - 1; i >= 0; i--)
            {
                // The game lets these through on every screen.
                if (commands[i] is not (ECommand.MakeScreenshot or ECommand.ShowConsole or ECommand.StopTalk)) commands.RemoveAt(i);
            }
        }

        public void Update()
        {
            try
            {
                if (IsOpen)
                    WhileOpen();
                else if (Settings.PageKeyPressed() && !IsTyping())
                    OpenUnderMouse();
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Something is wrong with the item page", e);
                Close(); // or the player could be stuck behind it
            }
        }

        private static void WhileOpen()
        {
            var typing = IsTyping(); // in the console
            if (_closeDue || (Settings.PageKeyPressed() && !typing) || ScreenBehind() != _behind)
            {
                Close();
                return;
            }

            var input = UnityInput.Current;
            if ((input.GetKeyDown(KeyCode.Backspace) && !typing) || input.GetKeyDown(KeyCode.Mouse3))
            {
                Leave();
                if (Trail.Back()) Draw(EUISoundType.ButtonClick);
            }
            else if (_redrawDue)
            {
                _redrawDue = false;
                Redraw();
            }

            _view.Update();
        }

        // ---- Opening and closing

        private static bool IsTyping()
        {
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (!selected) return false;

            var field = selected.GetComponent<TMP_InputField>();
            if (field && field.isFocused) return true;

            var oldField = selected.GetComponent<InputField>();
            return oldField && oldField.isFocused;
        }

        private static void OpenUnderMouse()
        {
            var events = EventSystem.current;
            // While a mouse button is down, the player may be dragging the item.
            if (!events || UnityInput.Current.GetMouseButton(0)) return;

            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = UnityInput.Current.mousePosition }, hits);
            if (hits.Count == 0 || !hits[0].gameObject) return;

            var view = hits[0].gameObject.GetComponentInParent<GridItemView>();
            if (view && view.IsSearched && view.Examined) Open(view.Item);
        }

        /// <summary>Whether there is a page for this item.</summary>
        public static bool HasPage(Item item)
        {
            if (item == null || !Tracker.IsExamined(item)) return false;

            var id = GameItems.IdOf(item);
            return id != null && GameItems.IsUsable(id);
        }

        public static void Open(Item item)
        {
            if (IsOpen || !HasPage(item)) return;

            PatchInput();
            var start = Stopwatch.GetTimestamp();
            Tracker.NeedDetails();
            Trail.Clear();
            Trail.Open(GameItems.IdOf(item), VisibleMarks.IsAskedFor(item));
            _behind = ScreenBehind();
            _closeDue = false;
            _view = new PageView
            {
                ItemClicked = OpenItem,
                TabClicked = tab => Change(step => step.Tab = tab),
                FilterClicked = filter => Change(step => step.Filter = filter),
                ChainClicked = ToggleChain,
                CloseClicked = () => _closeDue = true
            };
            ShowWindows(false);
            Draw(EUISoundType.MenuInspectorWindowOpen);
            _view.Update();
            Tracker.Debug($"Item page opened in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} ms");
        }

        /// <summary>Without it, keys would reach the game behind the page. So when this throws, there is no page.</summary>
        private static void PatchInput()
        {
            if (_inputPatched) return;

            new PageInputPatch().Enable();
            _inputPatched = true;
        }

        /// <summary>
        /// Does once what is slow only the first time, or the first page would open an eighth of a second late.
        /// </summary>
        public static IEnumerable FirstUse()
        {
            PatchInput();
            // This part does not touch the game, so it can run beside it.
            _ = Task.Run(() => JsonSerializer.Serialize(PageRules.Build("", "", false, new PageWorld
            {
                Index = Tracker.NoNeeds, Quests = new Dictionary<string, QuestInput>(),
                ExcludedQuests = new HashSet<string>(), Details = new PageDetails(new DetailsPayload()),
                AreaLevels = new Dictionary<int, int>(), Traders = new Dictionary<string, TraderState>(),
                Settings = new RuleSettings(), StatusOf = _ => null, OwnedOf = _ => default, IsUsable = _ => false, IsExamined = _ => false,
                ItemName = _ => null, TraderName = _ => null, SkillName = _ => null, AreaName = _ => null,
                ItemType = _ => null
            }), WithFields));
            yield return null;
            if (!IsOpen) new PageView().Destroy();
        }

        private static void Close()
        {
            _quietUntil = Time.frameCount + QuietFrames;
            var view = _view;
            _view = null;
            _content = null;
            _drawn = null;
            _closeDue = false;
            Trail.Clear();
            if (view == null) return;

            ShowWindows(true);
            view.Destroy();
            PagePictures.Forget();
            Play(EUISoundType.MenuInspectorWindowClose);
        }

        /// <summary>
        /// "Details" is also a button in the window to inspect an item. After a click there the game takes all
        /// buttons away, so that window closes, as it does for the game's own buttons.
        /// </summary>
        public static void OpenFromMenu(Item item)
        {
            var windows = ItemUiContext.Instance ? ItemUiContext.Instance._infoWindowsContainer : null;
            if (windows)
            {
                foreach (var window in windows.GetComponentsInChildren<InfoWindow>())
                {
                    if (window._item != null && window._item.Pointer == item.Pointer) window.Close();
                }
            }

            Open(item);
        }

        /// <summary>
        /// The windows of the game, such as the one to inspect an item, lie above the page together with the bar at
        /// the bottom. They stay open and come back afterwards.
        /// </summary>
        private static void ShowWindows(bool show)
        {
            var windows = ItemUiContext.Instance ? ItemUiContext.Instance._infoWindowsContainer : null;
            if (!windows) return;

            var group = windows.GetComponent<CanvasGroup>();
            if (!group) group = windows.gameObject.AddComponent<CanvasGroup>();
            group.alpha = show ? 1 : 0;
            group.interactable = group.blocksRaycasts = show;
        }

        /// <summary>Another object as soon as the player goes to another screen, dies or leaves the raid.</summary>
        private static IntPtr ScreenBehind() =>
            EftScreenManager.Instance?.CurrentScreenController?.Pointer ?? IntPtr.Zero;

        // ---- Going around

        private static void OpenItem(string itemId)
        {
            Leave();
            if (Trail.Open(itemId)) Draw(EUISoundType.ButtonClick);
        }

        /// <summary>Remembers where the player was on this page.</summary>
        private static void Leave() => Trail.Current.Scroll = _view.Scroll;

        private static void Change(Action<PageStep> change)
        {
            var step = Trail.Current;
            var tab = step.Tab;
            change(step);
            if (step.Tab != tab) step.Filter = "";
            step.Scroll = 0;
            Draw(EUISoundType.ButtonClick);
        }

        private static void ToggleChain(string questId)
        {
            Leave();
            var open = Trail.Current.OpenChains;
            if (!open.Remove(questId)) open.Add(questId);
            Draw(EUISoundType.ButtonClick);
        }

        // ---- Drawing

        private static void Draw(EUISoundType sound)
        {
            _drawn = null;
            Redraw();
            _view.Scroll = Trail.Current.Scroll;
            Play(sound);
        }

        /// <summary>Draws the page again when it says something else than before. Everything stays in its place.</summary>
        private static void Redraw()
        {
            Tracker.EnsureFresh();
            Tracker.NeedDetails(true);
            GameItems.TakeWords();
            var step = Trail.Current;
            var world = Tracker.PageWorld();
            _content = PageRules.Build(step.ItemId, step.Filter, step.WeaponAsked, world);

            var tab = step.Tab ?? _content.FirstTab;
            // From here on it stays, also when the last need on it goes away.
            if (world.Details != null) step.Tab = tab;

            var chains = new Dictionary<string, List<ChainStep>>(StringComparer.Ordinal);
            foreach (var quest in step.OpenChains) chains[quest] = QuestPath.Chain(quest, world);

            var colors = "";
            foreach (var color in new[] { MarkColor.Now, MarkColor.Later, MarkColor.Enough })
                colors += ColorUtility.ToHtmlStringRGBA(Settings.ColorOf(color));
            var now = step.ItemId + tab + colors + JsonSerializer.Serialize(_content, WithFields) +
                      JsonSerializer.Serialize(chains, WithFields);
            if (now == _drawn) return;

            _drawn = now;
            var scroll = _view.Scroll;
            _view.Draw(_content, Trail, tab, quest => chains[quest], GameItems.ItemName);
            _view.Scroll = scroll;
        }

        private static void Play(EUISoundType sound)
        {
            try
            {
                if (Singleton<GUISounds>.Instantiated) Singleton<GUISounds>.Instance.PlayUISound(sound);
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not play a sound", e);
            }
        }
    }
}
