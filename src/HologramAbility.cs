using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using Attributes = Klei.AI.Attributes;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #9 / #32 大肥鱼（全息操作者）的「能力」：大肥鱼代替复制人操作时，机器人用什么属性、有哪些技能。
    /// 这是唯一的接缝：要改成别的方案，只改这个类。
    ///
    /// 现在（#32，Lucian 定的）：
    /// - 技能：当前所有活着的复制人会的技能许可（perk）的合集。用原版的 <see cref="MinionResume.HasPerk(HashedString)"/> 逐个问，
    ///   所以学过的技能、仿生人装着的技能包都算进去（原版判断复制人能不能做这件活也是问这个函数）。一开始并不会全部技能。
    /// - 工作属性（有属性换算器的那些：挖掘、建造、机械、搬运、运动……）：每一项都取当前所有活着的复制人里这一项的最高值，
    ///   逐项取最高（挖掘取挖掘最好的那个人的，建造取建造最好的那个人的）。没有复制人时就是属性的初始值。
    ///   复制人的属性会变（学技能、换装备、受伤），所以每秒重算一次（<see cref="Refresh"/>，在主线程由 HologramOperator 调用）。
    /// </summary>
    internal static class HologramAbility
    {
        /// <summary>当前复制人会的 perk 合集。只在主线程整个换掉，读的地方拿引用（前置条件可能在后台线程检查）。</summary>
        private static volatile HashSet<HashedString> perks = new HashSet<HashedString>();

        /// <summary>大肥鱼会不会这个技能许可：只要有一个复制人会就算会。</summary>
        public static bool HasPerk(HashedString perkId) => perks.Contains(perkId);

        /// <summary>每项属性当前的最高值（属性 Id → 值）。只在主线程写，读的地方拿引用。</summary>
        private static volatile Dictionary<string, float> best = new Dictionary<string, float>();

        private static float lastRefresh = -1f;

        private sealed class Profile
        {
            public Attributes Attributes;
            public readonly Dictionary<string, AttributeConverterInstance> Converters = new Dictionary<string, AttributeConverterInstance>();
            public readonly Dictionary<string, AttributeModifier> Modifiers = new Dictionary<string, AttributeModifier>();
        }

        private static readonly Dictionary<GameObject, Profile> Profiles = new Dictionary<GameObject, Profile>();

        public static Attributes GetAttributes(GameObject robot) => ProfileFor(robot).Attributes;

        public static AttributeConverterInstance GetAttributeConverter(GameObject robot, string id)
        {
            ProfileFor(robot).Converters.TryGetValue(id, out AttributeConverterInstance c);
            return c;
        }

        /// <summary>大肥鱼的移动倍率（和复制人一样按运动属性算），给「继承操作者属性」用。</summary>
        public static float MovementMultiplier(GameObject robot)
        {
            AttributeConverterInstance movement = GetAttributeConverter(robot, Db.Get().AttributeConverters.MovementSpeed.Id);
            return BipedTransitionLayer.GetMovementSpeedMultiplier(movement);
        }

        /// <summary>重算每项属性的最高值，并更新所有机器人的属性表。主线程调用；一秒内多次调用只算一次。</summary>
        public static void Refresh()
        {
            float now = Time.time;
            if (lastRefresh >= 0f && now - lastRefresh < 1f && now >= lastRefresh)
            {
                return;
            }
            lastRefresh = now;

            Dictionary<string, float> next = new Dictionary<string, float>();
            HashSet<HashedString> nextPerks = new HashSet<HashedString>();
            foreach (MinionIdentity minion in global::Components.LiveMinionIdentities.Items)
            {
                if (minion == null)
                {
                    continue;
                }
                MinionResume resume = minion.GetComponent<MinionResume>();
                if (resume != null)
                {
                    CollectPerks(resume, nextPerks);
                }
                Attributes attrs = minion.GetAttributes();
                if (attrs == null)
                {
                    continue;
                }
                // 只看属性换算（工作速度等）用到的属性。原版 attrs.Get 按名字逐条找，这里反过来把复制人的属性表过一遍。
                HashSet<string> wanted = ConverterAttributeIds();
                foreach (AttributeInstance instance in attrs.AttributeTable)
                {
                    string id = instance?.Attribute?.Id;
                    if (id == null || !wanted.Contains(id))
                    {
                        continue;
                    }
                    float value = instance.GetTotalValue();
                    if (!next.TryGetValue(id, out float old) || value > old)
                    {
                        next[id] = value;
                    }
                }
            }
            bool sameValues = SameValues(best, next);
            best = next;
            perks = nextPerks;
            List<GameObject> dead = null;
            foreach (KeyValuePair<GameObject, Profile> pair in Profiles)
            {
                if (pair.Key == null)
                {
                    (dead ?? (dead = new List<GameObject>())).Add(pair.Key);
                    continue;
                }
                if (!sameValues)
                {
                    // 最高值变了才把修正拆了重装（新机器人在 ProfileFor 里自己装）。
                    Apply(pair.Value);
                }
            }
            if (dead != null)
            {
                foreach (GameObject go in dead)
                {
                    Profiles.Remove(go);
                }
            }
        }

        private static bool SameValues(Dictionary<string, float> a, Dictionary<string, float> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }
            foreach (KeyValuePair<string, float> pair in a)
            {
                if (!b.TryGetValue(pair.Key, out float other) || other != pair.Value)
                {
                    return false;
                }
            }
            return true;
        }

        private static HashSet<string> converterAttributeIds;

        /// <summary>所有属性换算（AttributeConverter）用到的属性 Id。数据库启动后不再变，第一次用到时收一次。</summary>
        private static HashSet<string> ConverterAttributeIds()
        {
            if (converterAttributeIds == null)
            {
                HashSet<string> ids = new HashSet<string>();
                foreach (AttributeConverter converter in Db.Get().AttributeConverters.resources)
                {
                    if (converter.attribute != null)
                    {
                        ids.Add(converter.attribute.Id);
                    }
                }
                converterAttributeIds = ids;
            }
            return converterAttributeIds;
        }

        /// <summary>原版 MinionResume 的私有字段：仿生人技能包等额外授予的技能许可。改名时退回逐个技能问 HasPerk 的慢办法。</summary>
        private static readonly AccessTools.FieldRef<MinionResume, List<HashedString>> GrantedPerksRef =
            SafeAccess.Field<MinionResume, List<HashedString>>("AdditionalGrantedSkillPerkIDs", "hologram perks (fast path)");

        private static HashSet<HashedString> allPerkIds;

        /// <summary>
        /// 把这个复制人会的技能许可加进 into。和原版 <see cref="MinionResume.HasPerk(HashedString)"/> 判断的是同样两样：
        /// 额外授予的许可 + 已学会的技能各自带的许可；只收数据库里有的许可（和以前逐个问 Db.SkillPerks 一样）。
        /// 以前是对每个许可各问一次 HasPerk，原版每问一次都要把学过的技能按名字逐条查一遍，24 人一次约 5 毫秒；这样只查一遍。
        /// </summary>
        private static void CollectPerks(MinionResume resume, HashSet<HashedString> into)
        {
            if (allPerkIds == null)
            {
                HashSet<HashedString> ids = new HashSet<HashedString>();
                foreach (Database.SkillPerk perk in Db.Get().SkillPerks.resources)
                {
                    ids.Add(new HashedString(perk.Id));
                }
                allPerkIds = ids;
            }
            List<HashedString> granted = GrantedPerksRef != null ? GrantedPerksRef(resume) : null;
            if (GrantedPerksRef == null)
            {
                foreach (HashedString id in allPerkIds)
                {
                    if (!into.Contains(id) && resume.HasPerk(id))
                    {
                        into.Add(id);
                    }
                }
                return;
            }
            if (granted != null)
            {
                foreach (HashedString id in granted)
                {
                    if (allPerkIds.Contains(id))
                    {
                        into.Add(id);
                    }
                }
            }
            foreach (KeyValuePair<string, bool> mastery in resume.MasteryBySkillID)
            {
                if (!mastery.Value)
                {
                    continue;
                }
                foreach (HashedString id in PerksOfSkill(mastery.Key))
                {
                    into.Add(id);
                }
            }
        }

        private static readonly Dictionary<string, HashedString[]> perksBySkill = new Dictionary<string, HashedString[]>();

        /// <summary>
        /// 一个技能带的许可（只留数据库里有的）。原版 Skills.Get 按名字逐条找，技能表启动后不变，所以每个技能只找一次。
        /// 只在主线程用（Refresh）。
        /// </summary>
        private static HashedString[] PerksOfSkill(string skillId)
        {
            if (!perksBySkill.TryGetValue(skillId, out HashedString[] ids))
            {
                List<HashedString> list = new List<HashedString>();
                foreach (Database.SkillPerk perk in Db.Get().Skills.Get(skillId).perks)
                {
                    if (allPerkIds.Contains(perk.IdHash))
                    {
                        list.Add(perk.IdHash);
                    }
                }
                perksBySkill[skillId] = ids = list.ToArray();
            }
            return ids;
        }

        /// <summary>给每台机器人建一套属性表（只建一次，之后由 Refresh 更新数值）。</summary>
        private static Profile ProfileFor(GameObject robot)
        {
            if (Profiles.TryGetValue(robot, out Profile p) && p != null)
            {
                return p;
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
                p.Converters[converter.Id] = new AttributeConverterInstance(robot, converter, instance);
            }
            Apply(p);
            Profiles[robot] = p;
            return p;
        }

        /// <summary>把一台机器人的每项属性调成当前的最高值（换掉上次加的修正）。</summary>
        private static void Apply(Profile p)
        {
            Dictionary<string, float> values = best;
            foreach (AttributeConverterInstance converter in p.Converters.Values)
            {
                AttributeInstance instance = p.Attributes.Get(converter.converter.attribute);
                if (instance == null)
                {
                    continue;
                }
                string id = instance.Attribute.Id;
                if (p.Modifiers.TryGetValue(id, out AttributeModifier old))
                {
                    instance.Remove(old);
                    p.Modifiers.Remove(id);
                }
                if (!values.TryGetValue(id, out float target))
                {
                    continue;
                }
                float delta = target - instance.GetTotalValue();
                if (Mathf.Abs(delta) > 0.0001f)
                {
                    AttributeModifier modifier = new AttributeModifier(id, delta, MdcStrings.HOLOGRAM.BEST_ATTRIBUTE);
                    instance.Add(modifier);
                    p.Modifiers[id] = modifier;
                }
            }
        }
    }
}
