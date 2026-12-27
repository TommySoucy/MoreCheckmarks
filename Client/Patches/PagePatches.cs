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

        /// <summary>
        /// The game holds these only on its side, where the garbage collector of the mod does not see them. A window
        /// to inspect an item keeps its button for as long as it is open, so more than the last one is kept.
        /// </summary>
        private static readonly Queue<Il2CppSystem.Action> Kept = new Queue<Il2CppSystem.Action>();

        private const int MostKept = 64;
        private const int IconSize = 26;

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
                Il2CppSystem.Action open = (Action)(() =>
                {
                    try
                    {
                        ItemPage.OpenFromMenu(item);
                    }
                    catch (Exception e)
                    {
                        Tracker.LogOnce("Could not open the item page", e);
                    }
                });
                Kept.Enqueue(open);
                if (Kept.Count > MostKept) Kept.Dequeue();
                entries[Id] = new DynamicContextInteraction(Id, Texts.Details, open,
                    MarkPainter.SpriteOf(false, IconSize), null, null);
            }
            catch (Exception e)
            {
                Tracker.LogOnce(nameof(ItemMenuPatch), e);
            }
        }
    }
}
