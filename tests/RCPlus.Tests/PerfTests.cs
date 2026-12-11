using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Database;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 提速（2026-12-10，讨论串「提速并精简模组代码」）：改了算法的地方，结果必须和原来一模一样。
    /// </summary>
    [TestFixture]
    public class PerfTests
    {
        private FieldInfo dbInstance;
        private object savedDb;

        [SetUp]
        public void SaveDb()
        {
            dbInstance = typeof(Db).GetField("_Instance", Refl.All);
            Assert.That(dbInstance, Is.Not.Null, "Db._Instance 不存在（游戏改了名？）");
            savedDb = dbInstance.GetValue(null);
        }

        [TearDown]
        public void RestoreDb()
        {
            dbInstance.SetValue(null, savedDb);
            ResetPerkCache();
        }

        private static T Res<T>(string id) where T : Resource
        {
            T r = Fakes.Plain<T>();
            r.Id = id;
            r.IdHash = new HashedString(id);
            r.Name = id;
            return r;
        }

        private static Skill Skill(string id, params SkillPerk[] perks)
        {
            Skill s = Res<Skill>(id);
            s.perks = perks.ToList();
            return s;
        }

        private static void ResetPerkCache()
        {
            Type ability = Refl.ModType("MultiDockController.HologramAbility", "大肥鱼能力");
            FieldInfo cache = ability.GetField("allPerkIds", Refl.All);
            cache?.SetValue(null, null);
        }

        private static MinionResume Resume(Dictionary<string, bool> mastery, params string[] granted)
        {
            MinionResume r = Fakes.Alive<MinionResume>();
            r.MasteryBySkillID = mastery;
            Refl.SetField(typeof(MinionResume), r, "AdditionalGrantedSkillPerkIDs", granted.Select(g => new HashedString(g)).ToList());
            return r;
        }

        /// <summary>
        /// P1：大肥鱼会的技能许可（#32「所有复制人会的技能合集」）。以前对每个许可逐个问原版 MinionResume.HasPerk，
        /// 现在直接收「额外授予的许可 + 已学技能带的许可」。拿原版 HasPerk 当标准答案逐个比。
        /// </summary>
        [Test]
        public void P1_大肥鱼技能合集和逐个问原版的结果一样()
        {
            SkillPerk dig1 = Res<SkillPerk>("CanDigVeryFirm");
            SkillPerk dig2 = Res<SkillPerk>("IncreaseDigSpeedSmall");
            SkillPerk art = Res<SkillPerk>("CanArt");
            SkillPerk cook = Res<SkillPerk>("CanElectricGrill");
            SkillPerk booster = Res<SkillPerk>("CanDoPlumbing");
            SkillPerk unused = Res<SkillPerk>("CanStudyArtifact");

            Db db = Fakes.Alive<Db>();
            SkillPerks perks = Fakes.Plain<SkillPerks>();
            perks.resources = new List<SkillPerk> { dig1, dig2, art, cook, booster, unused };
            Skills skills = Fakes.Plain<Skills>();
            skills.resources = new List<Skill>
            {
                Skill("Mining1", dig1, dig2),
                Skill("Arting1", art),
                Skill("Cooking1", cook),
                Skill("Empty", Array.Empty<SkillPerk>()),
            };
            db.SkillPerks = perks;
            db.Skills = skills;
            dbInstance.SetValue(null, db);
            ResetPerkCache();

            MinionResume[] resumes =
            {
                Resume(new Dictionary<string, bool> { ["Mining1"] = true, ["Arting1"] = false }),
                Resume(new Dictionary<string, bool> { ["Cooking1"] = true, ["Empty"] = true }, "CanDoPlumbing"),
                // 额外授予了数据库里没有的许可：原版逐个问数据库里的许可时问不到它，所以不算
                Resume(new Dictionary<string, bool>(), "NotARealPerk"),
                Resume(new Dictionary<string, bool> { ["Mining1"] = false }),
            };

            Type ability = Refl.ModType("MultiDockController.HologramAbility", "大肥鱼能力");
            MethodInfo collect = Refl.ModMethod(ability, "CollectPerks", "提速前没有这个方法");
            foreach (MinionResume resume in resumes)
            {
                HashSet<HashedString> expected = new HashSet<HashedString>(
                    perks.resources.Select(p => new HashedString(p.Id)).Where(id => resume.HasPerk(id)));
                HashSet<HashedString> got = new HashSet<HashedString>();
                Refl.Invoke(collect, null, resume, got);
                Assert.That(got, Is.EquivalentTo(expected));
            }

            HashSet<HashedString> union = new HashSet<HashedString>();
            foreach (MinionResume resume in resumes)
            {
                Refl.Invoke(collect, null, resume, union);
            }
            Assert.That(union, Is.EquivalentTo(new[] { dig1.IdHash, dig2.IdHash, cook.IdHash, booster.IdHash }));
        }
    }
}
