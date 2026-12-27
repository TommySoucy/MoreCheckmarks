using System;
using System.Reflection;
using EFT;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using MoreCheckmarks.Game;
using SPTushonka.Reflection.Patching;
using UnityEngine.EventSystems;

namespace MoreCheckmarks.Patches
{
    /// <summary>The raid is ready: count what is carried now, while the game still loads.</summary>
    internal sealed class RaidStartPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted));

        [PatchPostfix]
        public static void Postfix()
        {
            Runs++;
            try
            {
                Tracker.LookSoon();
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(RaidStartPatch), e);
            }
        }
    }

    /// <summary>A safety net, in case the game changed an item without telling.</summary>
    internal sealed class InventoryOpenPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(InventoryScreen),
            nameof(InventoryScreen.Show), new[] { typeof(InventoryScreen.InventoryScreenController) });

        [PatchPrefix]
        public static bool Prefix()
        {
            Runs++;
            try
            {
                Tracker.CountsDue("inventory opened");
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(InventoryOpenPatch), e);
            }

            return true;
        }
    }

    /// <summary>The same safety net for the item under the mouse, before its tooltip is made.</summary>
    internal sealed class ItemHoverPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(GridItemView),
            nameof(GridItemView.OnPointerEnter), new[] { typeof(PointerEventData) });

        [PatchPrefix]
        public static bool Prefix()
        {
            Runs++;
            try
            {
                Tracker.CountsDue("item hovered");
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(ItemHoverPatch), e);
            }

            return true;
        }
    }
}
