using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using MoreCheckmarks.Game;
using SPTushonka.Reflection.Patching;

namespace MoreCheckmarks.Patches
{
    /// <summary>The game draws a checkmark, or decides that there is none.</summary>
    internal sealed class MarkShowPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(QuestItemViewPanel),
            nameof(QuestItemViewPanel.Show),
            new[] { typeof(QuestController), typeof(Item), typeof(SimpleTooltip), typeof(Il2CppSystem.Action) });

        [PatchPostfix]
        public static void Postfix(QuestItemViewPanel __instance, QuestController questController, Item item)
        {
            Runs++;
            try
            {
                VisibleMarks.Shown(__instance, questController, item);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(MarkShowPatch), e);
            }
        }
    }

    /// <summary>The game puts the view of an item away, to use it again for another one.</summary>
    internal sealed class ItemViewKillPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemView), nameof(ItemView.Kill));

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            Runs++;
            try
            {
                VisibleMarks.Removed(__instance.QuestsItemViewPanel);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(ItemViewKillPatch), e);
            }
        }
    }
}
