using System;
using System.Reflection;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using MoreCheckmarks.Game;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace MoreCheckmarks.Patches
{
    /// <summary>
    /// The player looks at something in a raid. The name of a loose item is drawn in the colour of its checkmark.
    /// The name and not the action: the button of the selected action is mid grey, and hardly any of the colours
    /// can be read on it.
    /// </summary>
    internal sealed class LootNamePatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(InteractionContextHelper),
            nameof(InteractionContextHelper.GetAvailableActions),
            new[] { typeof(GamePlayerOwner), typeof(IInteractive) });

        [PatchPostfix]
        public static void Postfix(GamePlayerOwner owner, IInteractive interactive,
            AvailableInteractionState __result)
        {
            Runs++;
            try
            {
                if (interactive == null || __result == null) return;

                var loot = ((Il2CppObjectBase)(object)interactive).TryCast<LootItem>();
                if (loot == null || loot.TryCast<Corpse>() != null) return;

                var item = loot.Item;
                var player = owner.Player;
                if (item == null || !(player.InventoryController?.Examined(item) ?? false)) return;

                Tracker.EnsureFresh();
                var mark = MarkPainter.For(item, GameSaysNeeded(player, item));
                if (!mark.Visible) return;

                var tag = "<color=#" + ColorUtility.ToHtmlStringRGB(Settings.ColorOf(mark.Color)) + ">";
                foreach (var action in __result.Actions)
                {
                    var name = action.TargetName;
                    if (string.IsNullOrEmpty(name) || name.StartsWith(tag, StringComparison.Ordinal)) continue;

                    // The game has the key of the name here and translates it when it draws it. With a tag around
                    // it, it is no key any more. A complete tag in the name itself stays: the game reads it too.
                    action.TargetName = tag + LocalizationExtensions.Localized(name, null) + "</color>";
                }
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(LootNamePatch), e);
            }
        }

        /// <summary>
        /// The same answer as QuestItemViewPanel.PanelType, from the same two methods of the game. A raid has no
        /// panel to ask for loose loot.
        /// </summary>
        private static bool GameSaysNeeded(Player player, Item item)
        {
            var weapon = item.TryCast<Weapon>();
            if (!item.QuestItem && weapon == null) return false;

            var quests = player.QuestController;
            if (quests == null || !quests.TryToFindQuestWithItem(item, out _, out var condition)) return false;
            if (item.QuestItem) return true;

            var assembly = condition?.TryCast<ConditionWeaponAssembly>();
            return assembly != null && Inventory.IsWeaponFitsCondition(weapon, assembly);
        }
    }
}
