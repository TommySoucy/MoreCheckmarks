using System;
using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using MoreCheckmarks.Game;
using SPTushonka.Reflection.Patching;

namespace MoreCheckmarks.Patches
{
    /// <summary>The mouse moves onto a checkmark.</summary>
    internal sealed class MarkTooltipPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(QuestItemViewPanel), nameof(QuestItemViewPanel._Awake_b__16_0));

        [PatchPostfix]
        public static void Postfix(QuestItemViewPanel __instance)
        {
            Runs++;
            try
            {
                var tip = __instance._tooltip;
                if (!tip || !VisibleMarks.TryGet(__instance, out var item, out var gameSaysNeeded) ||
                    item.QuestItem) return;

                OpenTooltip.OfMark(__instance, tip, item, gameSaysNeeded);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(MarkTooltipPatch), e);
            }
        }
    }

    /// <summary>The tooltip with the name of an item, in the inventory and in containers.</summary>
    internal sealed class ItemTooltipPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GridItemView), nameof(GridItemView.ShowTooltip));

        [PatchPostfix]
        public static void Postfix(GridItemView __instance)
        {
            Runs++;
            try
            {
                Opened(__instance);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(ItemTooltipPatch), e);
            }
        }

        public static void Opened(GridItemView view)
        {
            // What is not searched or not known yet must stay a surprise.
            if (!view.IsSearched || !view.Examined) return;

            var item = view.Item;
            var context = view.ItemUiContext;
            if (item == null || !context) return;

            // Trader screens have two more: with a price, and with the reasons why a trader does not buy.
            var reasons = context.MultiLineTooltip;
            var price = context.PriceTooltip;
            if (reasons && reasons.Displayed)
                OpenTooltip.OfItem(reasons, reasons._rowsSpawned[0]._label, item); // its first row is the name
            else if (price && price.Displayed)
                OpenTooltip.OfItem(price, price._label, item);
            else if (context.Tooltip && context.Tooltip.Displayed)
                OpenTooltip.OfItem(context.Tooltip, context.Tooltip._label, item);
        }
    }

    /// <summary>The items of a trader.</summary>
    internal sealed class TraderItemTooltipPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.ShowTooltip));

        [PatchPostfix]
        public static void Postfix(TradingItemView __instance)
        {
            Runs++;
            try
            {
                ItemTooltipPatch.Opened(__instance);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(TraderItemTooltipPatch), e);
            }
        }
    }

    /// <summary>The player's own items on a trader's screen.</summary>
    internal sealed class OwnItemTooltipPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(TradingPlayerItemView), nameof(TradingPlayerItemView.ShowTooltip));

        [PatchPostfix]
        public static void Postfix(TradingPlayerItemView __instance)
        {
            Runs++;
            try
            {
                ItemTooltipPatch.Opened(__instance);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(OwnItemTooltipPatch), e);
            }
        }
    }
}
