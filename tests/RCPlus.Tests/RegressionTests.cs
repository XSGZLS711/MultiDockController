using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>回归检查：和具体某个修复无关，确认模组整体还能装到当前游戏版本上。</summary>
    [TestFixture]
    public class RegressionTests
    {
        [SetUp]
        public void ClearLog() => LogCapture.Clear();

        [Test]
        public void Harness_Unity替身的活着和已销毁判断正确()
        {
            Assert.That(Fakes.Alive<RemoteWorkerDock>() == null, Is.False);
            Assert.That(Fakes.Destroyed<RemoteWorkerDock>() == null, Is.True);
            ChoreDriver a = Fakes.Alive<ChoreDriver>();
            Assert.That(a != Fakes.Alive<ChoreDriver>(), Is.True);
            ChoreDriver same = a;
            Assert.That(a == same, Is.True);
        }

        [Test]
        public void R1_全部补丁都能装到当前游戏版本上()
        {
            // 把模组里每个带 [HarmonyPatch] 的类都真的装一遍（装到游戏的 Assembly-CSharp 上），装完撤掉。
            // 游戏更新改了方法名、参数或加了重载，这里就会列出来。
            var harmony = new Harmony("rcplus.tests.allpatches");
            var failures = new List<string>();
            int ok = 0;
            try
            {
                foreach (Type t in AccessTools.GetTypesFromAssembly(Refl.Mod))
                {
                    if (t.Namespace != null && t.Namespace.StartsWith("PeterHan", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (!t.GetCustomAttributes(true).OfType<HarmonyAttribute>().Any())
                    {
                        continue;
                    }
                    try
                    {
                        harmony.CreateClassProcessor(t).Patch();
                        ok++;
                    }
                    catch (Exception e)
                    {
                        Exception inner = e.InnerException ?? e;
                        failures.Add($"{t.FullName}: {inner.GetType().Name}: {inner.Message}");
                    }
                }
            }
            finally
            {
                harmony.UnpatchAll(harmony.Id);
            }
            TestContext.Out.WriteLine($"装上 {ok} 个补丁类，失败 {failures.Count} 个");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            Assert.That(ok, Is.GreaterThanOrEqualTo(40), "补丁类数量不对，是不是没扫到");
        }

        /// <summary>模组按名字找的游戏私有成员（不经 [HarmonyPatch]）。名字改了 = 某个功能静默失效。</summary>
        private static readonly (Type type, string member)[] NamedMembers =
        {
            (typeof(RemoteWorkerSM), "nextChore"),                         // WorkerHatOption：作业机帽子
            (typeof(StandardWorker), "previousStatusItem"),                // WorkerStaleStatus：状态栏旧状态
            (typeof(RemoteWorkTerminalSidescreen), "targetTerminal"),      // SideScreenView：控制器面板
            (typeof(PlantFiberProducer), "SpawnPlantFiber"),               // HarvestOption：收获掉纤维
            (typeof(SeedProducer), "ProduceSeed"),                         // HarvestOption：收获掉种子
            (typeof(RemoteChore), "RemoteTerminalHasDock"),                // RemoteChoreReasons：任务页原因
            (typeof(RemoteChore), "RemoteDockOperational"),
            (typeof(RemoteChore), "RemoteDockHasWorker"),
            (typeof(RemoteChore), "RemoteDockAvailable"),
            (typeof(RemoteChore), "RemoteChoreSubchorePreconditions"),
            (typeof(GridRestrictionSerializer), "tagToId"),                // DoorPermission：门禁编号表
            (typeof(AccessControlSideScreen), "PopulateRows"),             // DoorPermission：门禁面板（手动补丁）
            (typeof(AccessControlSideScreen), "ConfigureRow"),
            (typeof(AccessControlSideScreen), "robotRows"),
            (typeof(AudioSheets), "CreateSound"),                          // CrossWorld：中转站音效
            (typeof(RemoteWorkerDock), "providers"),                       // DockRange：改范围后重扫设备
            (typeof(ManualDeliveryKG), "userPaused"),                      // HologramOperator：大肥鱼开关不改玩家的禁止送货
            (typeof(DetailsScreen), "sideScreen"),                         // SideScreenView：左右面板顶端对齐
            (typeof(MinionResume), "AdditionalGrantedSkillPerkIDs"),       // HologramAbility：大肥鱼技能合集（改名时退回慢办法）
        };

        [Test]
        public void R2_按名字找的游戏私有成员在当前游戏版本都存在()
        {
            string[] missing = NamedMembers
                .Where(m => m.type.GetMember(m.member, Refl.All).Length == 0)
                .Select(m => m.type.Name + "." + m.member)
                .ToArray();
            Assert.That(missing, Is.Empty, "当前游戏里找不到：" + string.Join(", ", missing));
        }

        [Test]
        public void R3_源码里按名字找的私有成员都登记在R2里()
        {
            // 防止以后新增按名字反射的地方却忘了加进 R2。泛型参数可以套一层（如 Field<A, List<B>>）。
            var registered = new HashSet<string>(NamedMembers.Select(m => m.member));
            var pattern = new Regex(
                @"(?:FieldRefAccess<(?:[^<>]|<[^<>]*>)+>|StaticFieldRefAccess<(?:[^<>]|<[^<>]*>)+>|AccessTools\.(?:Field|Method|Property)|SafeAccess\.(?:Field<(?:[^<>]|<[^<>]*>)+>|Method)|\.Field|\.Method)\(\s*(?:typeof\([^)]*\)\s*,\s*)?""([A-Za-z_][A-Za-z0-9_]*)""");
            var unregistered = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Repo.Root, "src"), "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                foreach (Match m in pattern.Matches(text))
                {
                    string name = m.Groups[1].Value;
                    if (!registered.Contains(name))
                    {
                        unregistered.Add(Path.GetFileName(file) + ": " + name);
                    }
                }
            }
            Assert.That(unregistered, Is.Empty, "这些按名字反射的成员没登记在 R2 里：" + string.Join(", ", unregistered.Distinct()));
        }
    }
}
