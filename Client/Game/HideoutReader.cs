using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT.Hideout;
using MoreCheckmarks.Rules;

namespace MoreCheckmarks.Game
{
    /// <summary>Turns the hideout of the game into plain values. Decides nothing.</summary>
    internal static class HideoutReader
    {
        /// <summary>
        /// Fills both with what the hideout is now. Leaves them as they are and returns false when there is
        /// no hideout.
        /// </summary>
        /// <param name="areaLevels">The level of every area, by type.</param>
        public static bool Read(List<HideoutLevelInput> levels, Dictionary<int, int> areaLevels)
        {
            var areas = Singleton<HideoutRepresentation>.Instance?.AreaDatas;
            if (areas == null || areas.Count == 0) return false;

            levels.Clear();
            areaLevels.Clear();
            for (var i = 0; i < areas.Count; i++)
            {
                try
                {
                    var area = areas[i];
                    if (area?.Template != null && area.Template.Enabled) Read(area, levels, areaLevels);
                }
                catch (Exception e)
                {
                    Tracker.LogOnce($"Could not read hideout area {i}", e);
                }
            }

            return true;
        }

        internal static void Read(AreaData area, List<HideoutLevelInput> levels, Dictionary<int, int> areaLevels)
        {
            var template = area.Template;
            var current = area.CurrentLevel;
            areaLevels[(int)template.Type] = current;

            // Template.Name is in the player's language already, and only the key gives it as it is written.
            var label = GameItems.Localized($"hideout_area_{(int)template.Type}_name") ?? template.Name;
            var beingBuilt = RecipeInputs.IsBeingBuilt(area.Status.ToString());
            foreach (var stage in template.Stages)
            {
                if (stage.Key <= current || stage.Value?.Requirements?.Data == null) continue;

                var level = new HideoutLevelInput
                {
                    AreaId = template.Id,
                    Label = label,
                    Level = stage.Key,
                    CurrentLevel = current,
                    Upgrading = beingBuilt,
                    Items = new List<ItemAmount>(),
                    // Some areas as a whole wait for another one, on top of what a level asks for.
                    OtherRequirementsMet = Read(template.Requirements?.Data, null)
                };
                level.OtherRequirementsMet &= Read(stage.Value.Requirements.Data, level.Items);
                levels.Add(level);
            }
        }

        /// <summary>Collects the items. Returns whether everything else is fulfilled.</summary>
        private static bool Read(Il2CppSystem.Collections.Generic.List<Requirement> requirements,
            List<ItemAmount> items)
        {
            var othersMet = true;
            for (var i = 0; requirements != null && i < requirements.Count; i++)
            {
                var requirement = requirements[i];
                var item = requirement.TryCast<ItemRequirement>();
                if (item == null)
                {
                    othersMet &= requirement.Fulfilled;
                }
                else if (items != null && item.TemplateId is string id && GameItems.IsUsable(id))
                {
                    items.Add(new ItemAmount { ItemId = id, Amount = item.IntCount, Fir = item.IsSpawnedInSession });
                }
            }

            return othersMet;
        }
    }
}
