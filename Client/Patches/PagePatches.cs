using System;
using System.Collections.Generic;
using System.Reflection;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using MoreCheckmarks.Game;
using MoreCheckmarks.Rules;
using SPTushonka.Reflection.Patching;

namespace MoreCheckmarks.Patches
{
    /// <summary>
    /// The game hands out the keys that were pressed, starting at the root. This is how
    /// the page keeps them for itself.
    /// </summary>
    internal sealed class PageInputPatch : ModulePatch
    {
        public static int Runs;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(InputNodeAbstract), nameof(InputNodeAbstract.TranslateInput));

        [PatchPrefix]
        public static bool Prefix(Il2CppSystem.Collections.Generic.List<ECommand> commands)
        {
            Runs++;
            try
            {
                ItemPage.Take(commands);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(PageInputPatch), e);
            }

            return true;
        }
    }

    /// <summary>Adds "Details" to the right-click menu of an item.</summary>
    internal sealed class ItemMenuPatch : ModulePatch
    {
        private const string Id = "MoreCheckmarks.Details";

        public static int Runs;

        /// <summary>The game holds the last one only on its side.</summary>
        private static Il2CppSystem.Action _open;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.GetItemContextInteractions));

        [PatchPostfix]
        public static void Postfix(ContextInteractions<EItemInfoButton> __result)
        {
            Runs++;
            try
            {
                var menu = __result?.TryCast<BaseItemContextInteractions>();
                var item = menu?.Item;
                if (!ItemPage.HasPage(item)) return;

                var entries = menu._dynamicInteractions;
                if (entries == null)
                    menu._dynamicInteractions = entries =
                        new Il2CppSystem.Collections.Generic.Dictionary<string, DynamicContextInteraction>();
                _open = (Action)(() =>
                {
                    try
                    {
                        ItemPage.Open(item);
                    }
                    catch (Exception e)
                    {
                        Tracker.LogOnce("Could not open the item page", e);
                    }
                });
                entries[Id] = new DynamicContextInteraction(Id, Texts.Details, _open, null, null, null);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(ItemMenuPatch), e);
            }
        }
    }
}
