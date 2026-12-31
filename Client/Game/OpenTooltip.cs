using System;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using MoreCheckmarks.Rules;
using TMPro;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// The tooltip that is open, of an item or of its checkmark. Adds to what the game says there, and changes it
    /// with the details key.
    /// </summary>
    internal static class OpenTooltip
    {
        private static readonly OpenText Said = new OpenText();
        private static readonly Func<string, Owned> OwnedOf = Tracker.OwnedOf;

        private static Tooltip _tip;
        private static TMP_Text _label;
        private static Item _item;

        /// <summary>The checkmark the tooltip belongs to. Null for the tooltip of an item.</summary>
        private static QuestItemViewPanel _mark;

        private static bool _gameSaysNeeded;
        private static bool _keyHeld;

        /// <summary>The game has opened the tooltip of an item.</summary>
        public static void OfItem(Tooltip tip, TMP_Text label, Item item)
        {
            if (IsOnMarkOf(item))
            {
                // A fast mouse reaches the item and its checkmark in the same frame. The game takes the checkmark
                // first then, so the name of the item would replace what it says.
                if (tip.Pointer != _tip.Pointer) tip.Close(); // trader screens have another one for the name
                ((SimpleTooltip)_tip).Show(Said.Shown);
                return;
            }

            var sameTooltip = IsOpen() && _label.Pointer == label.Pointer;
            if (!Said.ItemOpened(label.text, sameTooltip)) return;

            Remember(tip, label, item, null);
            Refresh();
        }

        /// <summary>The mouse is on a checkmark. The game has opened a tooltip only if it has a text of its own.</summary>
        public static void OfMark(QuestItemViewPanel mark, SimpleTooltip tip, Item item, bool gameSaysNeeded)
        {
            Said.MarkHovered(mark._tooltipShown ? mark._tooltipText : null);
            Remember(tip, tip._label, item, mark);
            _gameSaysNeeded = gameSaysNeeded;
            if (mark._tooltipShown)
            {
                Refresh();
                return;
            }

            _keyHeld = Settings.DetailsKeyHeld();
            var text = Text();
            if (text == null)
            {
                Forget();
                return;
            }

            tip.Show(text);
            Said.Opened(text);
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
            switch (Said.Next(Text(), _label.text))
            {
                case TooltipStep.Write:
                    _label.text = Said.Shown;
                    _tip.RefreshPosition();
                    break;
                case TooltipStep.Close:
                    _tip.Close();
                    if (_mark) _mark._tooltipShown = false;
                    Forget();
                    break;
                case TooltipStep.Forget:
                    Forget();
                    break;
            }
        }

        private static string Text()
        {
            Tracker.EnsureFresh();
            var id = GameItems.IdOf(_item);
            if (id == null || (_mark is not null && _item.QuestItem)) return Said.GameText;

            GameItems.TakeWords();
            var uses = Tracker.Index.For(id);
            var owned = Tracker.OwnedOf(id);
            var wishlisted = Wishlist.Has(id, _item);
            if (_mark is null)
                return TooltipText.ForItem(Said.GameText, id, uses, owned, wishlisted, _keyHeld, Settings.Rules);

            var wouldDo = MarkRules.WouldDoNow(id, uses, owned, OwnedOf, Settings.Rules);
            return TooltipText.ForMark(Said.GameText, _gameSaysNeeded, uses, owned, wishlisted, wouldDo, _keyHeld,
                Settings.Rules);
        }

        private static bool IsOpen() => _tip && _tip.Displayed;

        /// <summary>The game notes at the checkmark that its tooltip is shown, until the mouse leaves it.</summary>
        private static bool IsOnMarkOf(Item item) =>
            _mark is not null && _mark && _mark._tooltipShown && _item.Pointer == item.Pointer;

        private static void Remember(Tooltip tip, TMP_Text label, Item item, QuestItemViewPanel mark)
        {
            _tip = tip;
            _label = label;
            _item = item;
            _mark = mark;
            _gameSaysNeeded = false;
        }

        private static void Forget()
        {
            Said.Forget();
            Remember(null, null, null, null);
        }
    }
}
