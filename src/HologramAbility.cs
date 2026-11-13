using System.Collections.Generic;
using Klei.AI;
using Attributes = Klei.AI.Attributes;
using Skill = Database.Skill;
using SkillPerk = Database.SkillPerk;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #9 全息投影的「能力」：全息代替复制人操作时，机器人用什么属性、有哪些技能。
    /// 这是唯一的接缝：要改成别的方案（零属性 / 照搬最强的复制人），只改这个类。
    ///
    /// 现在是方案 B（Lucian 选的）：固定中等水平。
    /// - 所有「工作属性」（有属性换算器的那些，比如挖掘、建造、机械、搬运……）都是 AttributeLevel 级；
    /// - 技能许可 = Skills 里列出的这几个一级技能的全部 perk。
    /// </summary>
    internal static class HologramAbility
    {
        /// <summary>全息的工作属性等级。</summary>
        public const float AttributeLevel = 5f;

        /// <summary>全息会的技能（一级技能，给它们的全部 perk）。</summary>
        public static readonly string[] Skills =
        {
            "Mining1",       // 初级矿工：能挖更硬的东西、挖得更快
            "Building1",     // 初级建造者
            "Hauling1",      // 搬运工
            "Technicals1",   // 机械技工
            "Basekeeping1",  // 杂务工
        };

        private static HashSet<HashedString> perks;

        /// <summary>全息拥有的 perk（第一次用到时从技能表里收集）。</summary>
        public static bool HasPerk(HashedString perkId)
        {
            if (perks == null)
            {
                HashSet<HashedString> set = new HashSet<HashedString>();
                foreach (string skillId in Skills)
                {
                    Skill skill = Db.Get().Skills.TryGet(skillId);
                    if (skill == null)
                    {
                        continue;
                    }
                    foreach (SkillPerk perk in skill.perks)
                    {
                        set.Add(new HashedString(perk.Id));
                    }
                }
                perks = set;
            }
            return perks.Contains(perkId);
        }

        private sealed class Profile
        {
            public Attributes Attributes;
            public Dictionary<string, AttributeConverterInstance> Converters = new Dictionary<string, AttributeConverterInstance>();
        }

        private static readonly Dictionary<GameObject, Profile> Profiles = new Dictionary<GameObject, Profile>();

        public static Attributes GetAttributes(GameObject robot) => ProfileFor(robot).Attributes;

        public static AttributeConverterInstance GetAttributeConverter(GameObject robot, string id)
        {
            ProfileFor(robot).Converters.TryGetValue(id, out AttributeConverterInstance c);
            return c;
        }

        /// <summary>给每台机器人建一套固定的属性表（只建一次）。</summary>
        private static Profile ProfileFor(GameObject robot)
        {
            if (Profiles.TryGetValue(robot, out Profile p) && p != null)
            {
                return p;
            }
            if (Profiles.Count > 64)
            {
                Profiles.Clear();
            }
            p = new Profile { Attributes = new Attributes(robot) };
            foreach (AttributeConverter converter in Db.Get().AttributeConverters.resources)
            {
                Attribute attribute = converter.attribute;
                if (attribute == null)
                {
                    continue;
                }
                AttributeInstance instance = p.Attributes.Get(attribute) ?? p.Attributes.Add(attribute);
                if (instance.GetTotalValue() < AttributeLevel)
                {
                    instance.Add(new AttributeModifier(attribute.Id, AttributeLevel - instance.GetTotalValue(), "Hologram"));
                }
                p.Converters[converter.Id] = new AttributeConverterInstance(robot, converter, instance);
            }
            Profiles[robot] = p;
            return p;
        }
    }
}
