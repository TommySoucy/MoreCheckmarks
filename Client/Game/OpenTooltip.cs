using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using MoreCheckmarks.Rules;
using TMPro;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// The tooltip that is open, of an item or of its checkmark. Changes its text with the details key, and puts
    /// the game's own text back.
    /// </summary>
    internal static class OpenTooltip
    {
        private static Tooltip _tip;
        private static TMP_Text _label;
        private static Item _item;

        /// <summary>The checkmark the tooltip belongs to. Null for the tooltip of an item.</summary>
        private static QuestItemViewPanel _mark;

        private static bool _gameSaysNeeded;
        private static string _gameText;
        private static string _shownText;
        private static bool _keyHeld;

        /// <summary>The game has opened the tooltip of an item.</summary>
        public static void OfItem(Tooltip tip, TMP_Text label, Item item)
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text)) return;

            // One kind of item view opens its tooltip through another kind, and both end up here.
            if (IsOpen() && _shownText != _gameText && _shownText == text && _label.Pointer == label.Pointer) return;

            Remember(tip, label, item, null, text);
            Refresh();
        }

        /// <summary>The mouse is on a checkmark. The game has opened a tooltip only if it has a text of its own.</summary>
        public static void OfMark(QuestItemViewPanel mark, SimpleTooltip tip, Item item, bool gameSaysNeeded)
        {
            Remember(tip, tip._label, item, mark, mark._tooltipShown ? mark._tooltipText : null);
            _gameSaysNeeded = gameSaysNeeded;
            if (mark._tooltipShown)
            {
                Refresh();
                return;
            }

            _keyHeld = Settings.DetailsKeyHeld();
            _shownText = Text();
            if (_shownText == null)
            {
                Forget();
                return;
            }

            tip.Show(_shownText);
            mark._tooltipShown = true; // the game closes it then
        }

        /// <summary>Call once per frame.</summary>
        public static void FollowKey()
        {
            if (_tip is null) return;

            if (!IsOpen())
                Forget();
            else if (Settings.DetailsKeyHeld() != _keyHeld)
                Refresh();
        }

        /// <summary>Writes the text again if it is another one now.</summary>
        public static void Refresh()
        {
            if (_tip is null) return;

            if (!IsOpen())
            {
                Forget();
                return;
            }

            _keyHeld = Settings.DetailsKeyHeld();
            var text = Text();
            if (text == _shownText) return;

            // The game has one tooltip for nearly everything. This one may be about something else by now.
            if (_label.text != _shownText)
            {
                Forget();
                return;
            }

            if (text == null)
            {
                _tip.Close();
                if (_mark) _mark._tooltipShown = false;
                Forget();
                return;
            }

            _label.text = text;
            _shownText = text;
            _tip.RefreshPosition();
        }

        private static string Text()
        {
            Tracker.EnsureFresh();
            var id = GameItems.IdOf(_item);
            if (id == null) return _gameText;

            Texts.Stash = GameItems.Localized("STASH") ?? Texts.Stash;
            var uses = Tracker.Index.For(id);
            var owned = Tracker.OwnedOf(id);
            var wishlisted = Wishlist.Has(id, _item);
            return _mark is null
                ? TooltipText.ForItem(_gameText, uses, owned, wishlisted, _keyHeld, Settings.Rules)
                : TooltipText.ForMark(_gameText, _gameSaysNeeded, uses, owned, wishlisted, _keyHeld, Settings.Rules);
        }

        private static bool IsOpen() => _tip && _tip.Displayed;

        private static void Remember(Tooltip tip, TMP_Text label, Item item, QuestItemViewPanel mark, string gameText)
        {
            _tip = tip;
            _label = label;
            _item = item;
            _mark = mark;
            _gameSaysNeeded = false;
            _gameText = gameText;
            _shownText = gameText;
        }

        private static void Forget() => Remember(null, null, null, null, null);
    }
}
