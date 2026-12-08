using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// #98（2026-12-09 验收第二轮 R2-1、R2-2）。
    /// 跑的是原版的「可以抢」前置条件（ChorePreconditions.IsPreemptable），装上模组里所有挂在 ChorePreconditions 构造函数上的补丁，
    /// 所以修复前（只有 P14）和修复后用的是同一段测试：修复前作业机照样过，修复后被挡住。
    /// 复制人操作控制器时，原版 RemoteChore 收作业坞的活、开工前在主线程重跑子活前置条件，靠的就是这一条。
    /// </summary>
    [TestFixture]
    public class Fix98Tests
    {
        private Harmony harmony;
        private ChorePreconditions preconditions;

        [OneTimeSetUp]
        public void BuildPreconditions()
        {
            harmony = new Harmony("rcplus.tests.fix98." + Guid.NewGuid().ToString("N"));
            foreach (Type type in AccessTools.GetTypesFromAssembly(Refl.Mod))
            {
                List<HarmonyMethod> infos = HarmonyMethodExtensions.GetFromType(type);
                if (infos == null || infos.Count == 0)
                {
                    continue;
                }
                HarmonyMethod merged = HarmonyMethod.Merge(infos);
                if (merged.declaringType == typeof(ChorePreconditions) && merged.methodType == MethodType.Constructor)
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
            }
            preconditions = (ChorePreconditions)Activator.CreateInstance(typeof(ChorePreconditions), nonPublic: true);
        }

        [OneTimeTearDown]
        public void Unpatch()
        {
            harmony?.UnpatchAll(harmony.Id);
        }

        /// <summary>一件收获活（原版 Harvestable 建的 WorkChore 是 is_preemptable: true）。</summary>
        private static Chore Harvest(ChoreDriver driver, bool preemptable = true)
        {
            Chore chore = Fakes.Chore(driver);
            Refl.SetProperty(typeof(StandardChoreBase), chore, "IsPreemptable", preemptable);
            return chore;
        }

        /// <summary>来挑活的一方：worker 是原版 RemoteWorker（作业机）或 StandardWorker（复制人）。</summary>
        private static ChoreConsumerState Consumer(ChoreDriver self, WorkerBase worker)
        {
            ChoreConsumerState state = Fakes.Plain<ChoreConsumerState>();
            state.choreDriver = self;
            state.worker = worker;
            return state;
        }

        private bool Preemptable(Chore chore, ChoreConsumerState state)
        {
            object boxed = new Chore.Precondition.Context();
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "chore", chore);
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "consumerState", state);
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "isAttemptingOverride", false);
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "failedPreconditionId", -1);
            Chore.Precondition.Context context = (Chore.Precondition.Context)boxed;
            return preconditions.IsPreemptable.fn(ref context, null);
        }

        [Test]
        public void W1_作业机不接别人已经接下的可抢活()
        {
            Chore taken = Harvest(Fakes.Alive<ChoreDriver>());
            ChoreConsumerState worker = Consumer(Fakes.Alive<ChoreDriver>(), Fakes.Alive<RemoteWorker>());
            Assert.That(Preemptable(taken, worker), Is.False,
                "作业机还能接另一台作业机（或复制人）已经接下的收获活；接活时原版 Chore.Reserve 报「driver already set」，游戏跳到错误界面。"
                + "3.4.1 只在大肥鱼挑活时跳过，复制人操作那一路没管");
        }

        [Test]
        public void W2_复制人照原版可以抢()
        {
            Chore taken = Harvest(Fakes.Alive<ChoreDriver>());
            ChoreConsumerState dupe = Consumer(Fakes.Alive<ChoreDriver>(), Fakes.Alive<StandardWorker>());
            Assert.That(Preemptable(taken, dupe), Is.True, "复制人被误拦了：原版复制人可以抢收获活（ChoreDriver.BeginChore 先让对方 Fail）");
        }

        [Test]
        public void W3_作业机自己接下的活照样能做()
        {
            ChoreDriver self = Fakes.Alive<ChoreDriver>();
            Assert.That(Preemptable(Harvest(self), Consumer(self, Fakes.Alive<RemoteWorker>())), Is.True,
                "作业机自己预约的活被当成别人的");
        }

        [Test]
        public void W4_没人接的活照样能接()
        {
            Assert.That(Preemptable(Harvest(null), Consumer(Fakes.Alive<ChoreDriver>(), Fakes.Alive<RemoteWorker>())), Is.True,
                "没人接的活被误拦了");
        }

        [Test]
        public void W5_不能抢的活照原版谁都不能接()
        {
            Chore taken = Harvest(Fakes.Alive<ChoreDriver>(), preemptable: false);
            Assert.That(Preemptable(taken, Consumer(Fakes.Alive<ChoreDriver>(), Fakes.Alive<StandardWorker>())), Is.False,
                "原版行为变了：不能抢的活被复制人接走");
        }

        [Test]
        public void N4_补丁没装上时主菜单有提醒()
        {
            Type safe = Refl.ModType("MultiDockController.SafeAccess", "没有 SafeAccess");
            Type check = Refl.ModType("MultiDockController.LegacyModCheck", "没有 LegacyModCheck");
            MethodInfo noticeText = Refl.ModMethod(check, "NoticeText",
                "修复前游戏更新后有补丁没装上只写日志，玩家看不到，只觉得某个功能不灵了");
            var h = new Harmony("rcplus.tests.notice." + Guid.NewGuid().ToString("N"));
            try
            {
                Refl.Invoke(safe.GetMethod("PatchEach", Refl.All), null, h, typeof(PatchFixtureTarget).Assembly);
                var failed = (List<string>)safe.GetField("FailedPatches", Refl.All).GetValue(null);
                Assert.That(failed, Has.Some.EqualTo(typeof(BrokenFixturePatch).FullName), "没装上的补丁没被记下来");
                string text = (string)Refl.Invoke(noticeText, null);
                Assert.That(text, Is.Not.Null.And.Not.Empty, "有补丁没装上，主菜单却没有提醒");
            }
            finally
            {
                h.UnpatchAll(h.Id);
            }
        }
    }
}
