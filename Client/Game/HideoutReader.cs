using System;
using System.Collections.Generic;
using System.Globalization;
using Comfort.Common;
using EFT.Hideout;
using MoreCheckmarks.Rules;

namespace MoreCheckmarks.Game
{
    /// <summary>Turns the hideout of the game into plain values. Decides nothing.</summary>
    internal static class HideoutReader
    {
        /// <summary>
        /// Fills both with what the hideout is now. Leaves them as they are when there is no hideout.
        /// </summary>
        /// <param name="areaLevels">The level of every area, by type.</param>
        public static void Read(List<HideoutLevelInput> levels, Dictionary<int, int> areaLevels)
        {
            var areas = Singleton<HideoutRepresentation>.Instance?.AreaDatas;
            if (areas == null || areas.Count == 0) return;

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
        }

        internal static void Read(AreaData area, List<HideoutLevelInput> levels, Dictionary<int, int> areaLevels)
        {
            var template = area.Template;
            var current = area.CurrentLevel;
            areaLevels[(int)template.Type] = current;
            if (template.Stages == null) return;

            // Template.Name is in the player's language already, and only the key gives it as it is written.
            var label = GameItems.Localized($"hideout_area_{(int)template.Type}_name") ?? template.Name;
            var beingBuilt = RecipeInputs.IsBeingBuilt(area.Status.ToString());
            foreach (var stage in template.Stages)
            {
                if (stage.Key <= current || stage.Value?.Requirements?.Data == null) continue;

                var level = new HideoutLevelInput
                {
                    AreaId = template.Id,
                    Area = (int)template.Type,
                    Label = label,
                    Level = stage.Key,
                    CurrentLevel = current,
                    Upgrading = beingBuilt,
                    Items = new List<ItemAmount>(),
                    Gates = new List<Gate>()
                };
                // Some areas as a whole wait for another one, on top of what a level asks for.
                Read(template.Requirements?.Data, null, level.Gates);
                Read(stage.Value.Requirements.Data, level.Items, level.Gates);
                level.OtherRequirementsMet = level.Gates.Count == 0;
                levels.Add(level);
            }
        }

        /// <summary>Collects the items, and everything else that is not fulfilled.</summary>
        private static void Read(Il2CppSystem.Collections.Generic.List<Requirement> requirements,
            List<ItemAmount> items, List<Gate> gates)
        {
            for (var i = 0; requirements != null && i < requirements.Count; i++)
            {
                var requirement = requirements[i];
                var item = requirement.TryCast<ItemRequirement>();
                if (item == null)
                {
                    if (!requirement.Fulfilled) gates.Add(GateOf(requirement));
                }
                else if (items != null && item.TemplateId is string id && GameItems.IsUsable(id))
                {
                    items.Add(new ItemAmount { ItemId = id, Amount = item.IntCount, Fir = item.IsSpawnedInSession });
                }
            }
        }

        private static Gate GateOf(Requirement requirement)
        {
            if (requirement.TryCast<AreaRequirement>() is AreaRequirement area)
            {
                return new Gate
                {
                    Kind = Gate.Area, Target = ((int)area.AreaType).ToString(CultureInfo.InvariantCulture),
                    Value = area.RequiredLevel
                };
            }

            if (requirement.TryCast<TraderLoyaltyRequirement>() is TraderLoyaltyRequirement loyalty)
                return new Gate { Kind = Gate.Loyalty, Target = loyalty.TraderId, Value = loyalty.LoyaltyLevel };
            if (requirement.TryCast<TraderUnlockRequirement>() is TraderUnlockRequirement unlock)
                return new Gate { Kind = Gate.Unlock, Target = unlock.TraderId };
            if (requirement.TryCast<SkillRequirement>() is SkillRequirement skill)
                return new Gate { Kind = Gate.Skill, Target = skill.SkillName, Value = skill.SkillLevel };
            return new Gate { Kind = Gate.Other };
        }
    }
}
