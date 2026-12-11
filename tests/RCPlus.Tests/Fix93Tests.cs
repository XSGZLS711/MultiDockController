using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using MultiDockController;
using MultiDockController.Components;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 上一轮体检（2026-12-08）发现、在 3.4.1（#93 / PR #94）里修掉的问题，每条一组测试。
    /// 测试名前面的编号对应体检报告里的编号。
    /// 同一份测试分别对修复前（3.4.0，ba8bbd5）和修复后（main）的代码跑：修复前应失败，修复后应通过。
    /// 修复前根本不存在的新函数一律用反射找，找不到就以「修复前没有这道保护」失败，而不是编译不过。
    /// </summary>
    [TestFixture]
    public class Fix93Tests
    {
        [SetUp]
        public void ClearLog() => LogCapture.Clear();

        // ---------- 严重 A：两台大肥鱼抢同一个收获活 ----------

        private sealed class RobotRig
        {
            public RemoteWorkerDock Dock;
            public ChoreDriver Self;
            public ChoreConsumer Consumer;
        }

        /// <summary>一台作业坞 + 坞里的作业机（它自己的 ChoreDriver），作业机已登记为大肥鱼在操作。</summary>
        private static RobotRig MakeRig()
        {
            var rig = new RobotRig
            {
                Dock = Fakes.Alive<RemoteWorkerDock>(),
                Self = Fakes.Alive<ChoreDriver>(),
                Consumer = Fakes.Alive<ChoreConsumer>(),
            };
            RemoteWorkerSM robot = Fakes.Alive<RemoteWorkerSM>();
            ChoreConsumerState state = Fakes.Plain<ChoreConsumerState>();
            state.consumer = rig.Consumer;
            state.choreDriver = rig.Self;
            rig.Consumer.consumerState = state;
            Refl.SetField(typeof(RemoteWorkerSM), robot, "consumer", rig.Consumer);
            Refl.SetField(typeof(RemoteWorkerDock), rig.Dock, "remoteWorker", robot);
            Type registry = Refl.ModType("MultiDockController.HologramRegistry", "大肥鱼登记表不存在");
            Refl.Invoke(registry.GetMethod("Add", Refl.All), null, rig.Consumer);
            return rig;
        }

        private static void Unregister(RobotRig rig)
        {
            Type registry = Refl.Mod.GetType("MultiDockController.HologramRegistry");
            Refl.Invoke(registry.GetMethod("Remove", Refl.All), null, rig.Consumer);
        }

        private static bool FindBestWith(RobotRig rig, Chore candidate, out Chore picked)
        {
            using (var stubs = new Stubs())
            {
                // 原版 CollectChores 要真实的游戏世界；换成「坞里只有这一件候选活」。
                stubs.Prefix(AccessTools.Method(typeof(RemoteWorkerDock), "CollectChores"), nameof(StubBodies.Collect));
                StubBodies.CollectResult.Add(Fakes.SucceededContext(candidate));
                bool found = DockPool.TryFindBest(rig.Dock, out Chore.Precondition.Context best);
                picked = found ? best.chore : null;
                return found;
            }
        }

        [Test]
        public void A1_挑活时跳过已被别的作业机预约的活()
        {
            RobotRig rig = MakeRig();
            try
            {
                Chore takenByOther = Fakes.Chore(Fakes.Alive<ChoreDriver>());
                bool found = FindBestWith(rig, takenByOther, out Chore picked);
                Assert.That(found, Is.False,
                    "挑中了另一台作业机已经预约的活；开工时原版 Chore.Reserve 会报「driver already set」，游戏跳到错误界面");
            }
            finally
            {
                Unregister(rig);
            }
        }

        [Test]
        public void A2_没人接的活照样能挑中()
        {
            RobotRig rig = MakeRig();
            try
            {
                Chore free = Fakes.Chore(null);
                Assert.That(FindBestWith(rig, free, out Chore picked), Is.True, "没人接的活被错误地跳过了");
                Assert.That(picked, Is.SameAs(free));
            }
            finally
            {
                Unregister(rig);
            }
        }

        [Test]
        public void A3_自己已经预约的活不算被抢()
        {
            RobotRig rig = MakeRig();
            try
            {
                Chore mine = Fakes.Chore(rig.Self);
                Assert.That(FindBestWith(rig, mine, out Chore picked), Is.True, "作业机自己预约的活被当成别人的跳过了");
                Assert.That(picked, Is.SameAs(mine));
            }
            finally
            {
                Unregister(rig);
            }
        }

        [Test]
        public void A4_开工前的再次确认_IsReservedByOther()
        {
            MethodInfo check = Refl.ModMethod(typeof(DockPool), "IsReservedByOther",
                "修复前大肥鱼开工（HologramOperator.TryStartSession）前不再确认这件活有没有人接");
            ChoreDriver self = Fakes.Alive<ChoreDriver>();
            Assert.That(Refl.Invoke(check, null, Fakes.Chore(Fakes.Alive<ChoreDriver>()), self), Is.True, "别人预约的");
            Assert.That(Refl.Invoke(check, null, Fakes.Chore(self), self), Is.False, "自己预约的");
            Assert.That(Refl.Invoke(check, null, Fakes.Chore(null), self), Is.False, "没人接的");
            Assert.That(Refl.Invoke(check, null, Fakes.Chore(Fakes.Destroyed<ChoreDriver>()), self), Is.False, "接活的作业机已被拆掉");
        }

        // ---------- 严重 B：暂停时删坞再点控制器 ----------

        [Test]
        public void B1_打开面板时去掉已被拆掉的坞()
        {
            MultiDockControllerComponent controller = Fakes.Alive<MultiDockControllerComponent>();
            var stale = new DockPool.Snapshot { PanelBuilt = true };
            stale.Entries.Add(new DockPool.Entry { Dock = Fakes.Destroyed<RemoteWorkerDock>() });
            var fresh = new DockPool.Snapshot { PanelBuilt = true };
            fresh.Entries.Add(new DockPool.Entry { Dock = Fakes.Alive<RemoteWorkerDock>() });
            // 游戏暂停时不每秒重算，面板拿到的是暂停前那一秒的列表（里面的坞后来被删了）。
            Refl.SetProperty(typeof(MultiDockControllerComponent), controller, "LastSnapshot", stale);
            using (var stubs = new Stubs())
            {
                stubs.Prefix(AccessTools.Method(typeof(DockPool), "Evaluate"), nameof(StubBodies.Evaluate));
                StubBodies.EvaluateResult = fresh;
                DockPool.Snapshot shown = controller.SnapshotForUi();
                Assert.That(shown.Entries.Any(e => e.Dock == null), Is.False,
                    "面板拿到的列表里还有已被拆掉的坞；画面板时取它的名字会 NullReferenceException（游戏跳到错误界面）");
            }
        }

        [Test]
        public void B2_点到刚被拆掉的那一行不报错()
        {
            MultiDockControllerComponent controller = Fakes.Alive<MultiDockControllerComponent>();
            using (var stubs = new Stubs())
            {
                stubs.Prefix(AccessTools.Method(typeof(MultiDockControllerComponent), "ReevaluateNow"), nameof(StubBodies.Record));
                Assert.DoesNotThrow(() => controller.ToggleChecked(null), "勾选一个已经没了的坞时报错");
                Assert.That(StubBodies.Calls, Does.Contain("ReevaluateNow"), "应该立刻重算一次列表");
            }
        }

        // ---------- 严重 1：一个补丁对不上，整个模组加载失败 ----------

        [Test]
        public void S1a_补丁逐个装_坏一个只跳过它()
        {
            Type safe = Refl.ModType("MultiDockController.SafeAccess",
                "修复前加载补丁用 base.OnLoad = Harmony.PatchAll，一个补丁对不上整个模组加载失败");
            MethodInfo patchEach = Refl.ModMethod(safe, "PatchEach", "同上");
            var harmony = new Harmony("rcplus.tests.patcheach");
            try
            {
                Assert.DoesNotThrow(() => Refl.Invoke(patchEach, null, harmony, typeof(PatchFixtureTarget).Assembly));
                Assert.That(PatchFixtureTarget.Value(), Is.EqualTo(42), "好的补丁没装上");
                Assert.That(LogCapture.Snapshot().Any(l => l.Contains(nameof(BrokenFixturePatch))), Is.True, "坏的补丁没在日志里写明");
            }
            finally
            {
                harmony.UnpatchAll(harmony.Id);
            }
        }

        [Test]
        public void S1b_模组加载不再走一次性的PatchAll()
        {
            MethodInfo onLoad = typeof(Mod).GetMethod("OnLoad", Refl.All);
            var calls = PatchProcessor.ReadMethodBody(onLoad)
                .Select(i => i.Value as MethodBase)
                .Where(m => m != null)
                .Select(m => m.DeclaringType?.Name + "." + m.Name)
                .ToList();
            Assert.That(calls, Has.None.Matches<string>(c => c == "UserMod2.OnLoad" || c == "Harmony.PatchAll"),
                "Mod.OnLoad 仍然一次性装全部补丁：" + string.Join(", ", calls));
        }

        [Test]
        public void S1_基线_原版PatchAll遇到坏补丁会整个失败()
        {
            // 说明修复前为什么危险；修复前后都应通过。
            var harmony = new Harmony("rcplus.tests.patchall");
            try
            {
                Assert.That(() => harmony.PatchAll(typeof(PatchFixtureTarget).Assembly), Throws.Exception);
            }
            finally
            {
                harmony.UnpatchAll(harmony.Id);
            }
        }

        // ---------- 严重 2：私有字段取不到时反复报错 ----------

        [Test]
        public void S2a_私有字段取不到时只关功能不抛异常()
        {
            Type safe = Refl.ModType("MultiDockController.SafeAccess",
                "修复前在类的静态初始化里直接 AccessTools.FieldRefAccess，字段改名后这个类每次被用到都抛 TypeInitializationException");
            MethodInfo field = Refl.ModMethod(safe, "Field", "同上").MakeGenericMethod(typeof(PatchFixtureTarget), typeof(int));
            object missing = null;
            Assert.DoesNotThrow(() => missing = Refl.Invoke(field, null, "renamedByGameUpdate", "test feature"));
            Assert.That(missing, Is.Null);
            Refl.Invoke(field, null, "renamedByGameUpdate", "test feature");
            Assert.That(LogCapture.Snapshot().Count(l => l.Contains("renamedByGameUpdate")), Is.EqualTo(1), "应只记一行日志");

            var existing = (AccessTools.FieldRef<PatchFixtureTarget, int>)Refl.Invoke(field, null, "counter", "test feature");
            var target = new PatchFixtureTarget();
            existing(target) = 7;
            Assert.That(target.Counter, Is.EqualTo(7));
        }

        [Test]
        public void S2b_私有方法取不到时返回空()
        {
            Type safe = Refl.ModType("MultiDockController.SafeAccess", "修复前没有");
            MethodInfo method = Refl.ModMethod(safe, "Method", "修复前没有");
            Assert.That(Refl.Invoke(method, null, typeof(PatchFixtureTarget), "Gone", Type.EmptyTypes, "x"), Is.Null);
            Assert.That(Refl.Invoke(method, null, typeof(PatchFixtureTarget), "Value", Type.EmptyTypes, "x"), Is.Not.Null);
        }

        // ---------- 中等 5：复制人跨星球操作时中转站断了不收工 ----------

        private static List<object> RunTick(bool relayConnected, bool duplicantSitting)
        {
            MultiDockControllerComponent controller = Fakes.Alive<MultiDockControllerComponent>();
            RemoteWorkTerminal terminal = Fakes.Alive<RemoteWorkTerminal>();
            Refl.SetField(typeof(MultiDockControllerComponent), controller, "terminal", terminal);
            if (duplicantSitting)
            {
                Refl.SetProperty(typeof(Workable), terminal, "worker", Fakes.Alive<StandardWorker>());
            }
            using (var stubs = new Stubs())
            {
                Type c = typeof(MultiDockControllerComponent);
                stubs.Skip(AccessTools.Method(typeof(DockPool), "BeginRound"));
                stubs.Skip(AccessTools.Method(c, "RestoreSpeedOnceDocked"));
                // 「有没有人在操作」只用来记运行时间（BuildingUptime），没人坐着时它会去问大肥鱼的组件（要引擎）。
                stubs.Skip(AccessTools.PropertyGetter(c, "Operating"));
                stubs.Skip(AccessTools.Method(c, "UpdateDockStatus"));
                stubs.Skip(AccessTools.Method(c, "UpdateControllerStatus"));
                stubs.Skip(AccessTools.Method(c, "RefreshUiIfSelected"));
                stubs.Prefix(AccessTools.Method(c, "ApplyTarget"), nameof(StubBodies.RecordArg));
                stubs.Skip(AccessTools.Method(Refl.Mod.GetType("MultiDockController.BuildingUptime"), "Set"));
                stubs.Skip(AccessTools.Method(typeof(DockPool), "RefreshStatus"));
                stubs.Prefix(AccessTools.Method(typeof(DockPool), "PickTarget"), nameof(StubBodies.ReturnNullDock));
                stubs.Prefix(AccessTools.Method(typeof(DockPool), "Evaluate"), nameof(StubBodies.Evaluate));
                stubs.Prefix(AccessTools.PropertyGetter(typeof(RemoteWorkTerminal), "CurrentDock"), nameof(StubBodies.GetCurrentDock));
                stubs.Prefix(AccessTools.Method(typeof(CrossWorld), "Connected"), nameof(StubBodies.GetConnected));
                // 有人在操作（SessionActive），用的是一个外星的坞。
                StubBodies.EvaluateResult = new DockPool.Snapshot { SessionActive = true };
                StubBodies.CurrentDock = Fakes.Alive<RemoteWorkerDock>();
                StubBodies.Connected = relayConnected;
                Refl.Invoke(AccessTools.Method(c, "Sim1000ms"), controller, 1f);
                return StubBodies.Calls.ToList();
            }
        }

        [Test]
        public void M5a_复制人操作外星坞时中转站断了就收工()
        {
            List<object> calls = RunTick(relayConnected: false, duplicantSitting: true);
            Assert.That(calls, Does.Contain("ApplyTarget(null)"),
                "中转站断了，复制人那一路没放开外星的坞，作业机照样干（大肥鱼那一路会收工）");
        }

        [Test]
        public void M5b_中转站连着时不打断()
        {
            List<object> calls = RunTick(relayConnected: true, duplicantSitting: true);
            Assert.That(calls.Any(x => x.ToString().StartsWith("ApplyTarget")), Is.False);
        }

        [Test]
        public void M5c_没有复制人坐着时这一段不管()
        {
            // 大肥鱼那一路自己检查（HologramOperator），这里不重复放开。
            List<object> calls = RunTick(relayConnected: false, duplicantSitting: false);
            Assert.That(calls.Any(x => x.ToString().StartsWith("ApplyTarget")), Is.False);
        }

        // ---------- 中等 6 + 小毛病 2：mod_info.yaml ----------

        private static Dictionary<string, List<string>> ParseModInfo()
        {
            var keys = new Dictionary<string, List<string>>();
            string current = null;
            foreach (string raw in Repo.Read("mod_info.yaml").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.TrimStart().StartsWith("#") || line.Trim().Length == 0)
                {
                    continue;
                }
                Match top = Regex.Match(line, @"^([A-Za-z_][A-Za-z0-9_]*)\s*:\s*(.*)$");
                if (top.Success)
                {
                    current = top.Groups[1].Value;
                    keys[current] = new List<string>();
                    string v = top.Groups[2].Value.Trim().Trim('"');
                    if (v.Length > 0)
                    {
                        keys[current].Add(v);
                    }
                    continue;
                }
                Match item = Regex.Match(line, @"^\s+-\s*(.+)$");
                if (item.Success && current != null)
                {
                    keys[current].Add(item.Groups[1].Value.Trim().Trim('"'));
                }
            }
            return keys;
        }

        [Test]
        public void M6_mod_info写明需要仿生增强包()
        {
            Dictionary<string, List<string>> info = ParseModInfo();
            string dlc3 = (string)typeof(DlcManager).GetField("DLC3_ID").GetValue(null);
            Assert.That(info.ContainsKey("requiredDlcIds"), Is.True, "没写 requiredDlcIds：没有仿生增强包的玩家也能启用");
            Assert.That(info["requiredDlcIds"], Does.Contain(dlc3));
        }

        [Test]
        public void N2_mod_info只用游戏认识的字段()
        {
            // 游戏用 KMod.PackagedModInfo 读这个文件；不认识的字段每次扫描模组都报一条解析警告。
            var known = new HashSet<string>(typeof(KMod.Mod.PackagedModInfo)
                .GetProperties(BindingFlags.Instance | BindingFlags.Public).Select(p => p.Name));
            known.UnionWith(typeof(KMod.Mod.PackagedModInfo).GetFields(BindingFlags.Instance | BindingFlags.Public).Select(f => f.Name));
            string[] unknown = ParseModInfo().Keys.Where(k => !known.Contains(k)).ToArray();
            Assert.That(unknown, Is.Empty, "游戏不认识的字段：" + string.Join(", ", unknown) + "；游戏认识：" + string.Join(", ", known));
        }

        // ---------- 小毛病 1：版本号三处一致 ----------

        [Test]
        public void N1_程序版本_模组版本_更新日志一致()
        {
            string csproj = Regex.Match(Repo.Read("MultiDockController.csproj"), @"<Version>([^<]+)</Version>").Groups[1].Value;
            string modInfo = ParseModInfo()["version"].Single();
            string changelog = Regex.Match(Repo.Read("CHANGELOG.md"), @"^## \[(\d+\.\d+\.\d+)\]", RegexOptions.Multiline).Groups[1].Value;
            Assert.That(new[] { csproj, changelog }, Is.All.EqualTo(modInfo),
                $"csproj={csproj} mod_info={modInfo} CHANGELOG={changelog}");
        }

        // ---------- 中等 7：和旧版同时启用 ----------

        private static KMod.Mod FakeMod(string staticId, string workshopId)
        {
            KMod.Mod mod = Fakes.Plain<KMod.Mod>();
            object label = new KMod.Label();
            Refl.SetField(typeof(KMod.Label), label, "id", workshopId);
            Refl.SetField(typeof(KMod.Mod), mod, "label", label);
            Refl.SetProperty(typeof(KMod.Mod), mod, "staticID", staticId);
            return mod;
        }

        private static bool RunLegacyCheck(params KMod.Mod[] mods)
        {
            Type check = Refl.ModType("MultiDockController.LegacyModCheck", "修复前不检测旧版「多端远程控制器」是否同时启用");
            Refl.SetProperty(check, null, "Conflict", false);
            using (var stubs = new Stubs())
            {
                stubs.Prefix(AccessTools.Method(typeof(KMod.Mod), "IsEnabledForActiveDlc"), nameof(StubBodies.ReturnTrue));
                Refl.Invoke(check.GetMethod("Check", Refl.All), null, (IReadOnlyList<KMod.Mod>)mods.ToList());
            }
            return (bool)check.GetProperty("Conflict", Refl.All).GetValue(null);
        }

        [Test]
        public void M7a_旧版也启用着时提醒()
        {
            bool conflict = RunLegacyCheck(FakeMod("RemoteControllerPlus", "3838793363"), FakeMod("Lucian.MultiDockController", "3625975736"));
            Assert.That(conflict, Is.True);
            Assert.That(LogCapture.Snapshot().Any(l => l.Contains("old MultiDock Controller")), Is.True, "日志里应写明");
        }

        [Test]
        public void M7b_只有Plus时不提醒()
        {
            Assert.That(RunLegacyCheck(FakeMod("RemoteControllerPlus", "3838793363")), Is.False);
        }

        // ---------- 轻微 12：收获掉种子 / 纤维的私有方法 ----------

        [Test]
        public void L12_收获用到的私有方法在当前游戏里找得到_找不到会记日志()
        {
            Type harvest = Refl.ModType("MultiDockController.HarvestOption", "收获功能不存在");
            FieldInfo fiber = harvest.GetField("SpawnPlantFiber", Refl.All);
            FieldInfo seed = harvest.GetField("ProduceSeed", Refl.All);
            if (fiber == null || seed == null)
            {
                Assert.Fail("修复前用 Traverse 按名字现调 SpawnPlantFiber / ProduceSeed：游戏改名后作业机收获永远不掉种子、纤维，也不报错");
            }
            Assert.That(fiber.GetValue(null), Is.Not.Null, "当前游戏里找不到 PlantFiberProducer.SpawnPlantFiber");
            Assert.That(seed.GetValue(null), Is.Not.Null, "当前游戏里找不到 SeedProducer.ProduceSeed(string,int,bool)");
        }
    }

    // ---------- 补丁测试用的靶子（只给 S1 / S2 用） ----------

    public class PatchFixtureTarget
    {
        private int counter = 0;
        public int Counter => counter;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Value() => 1;
    }

    [HarmonyPatch(typeof(PatchFixtureTarget), nameof(PatchFixtureTarget.Value))]
    public static class GoodFixturePatch
    {
        public static void Postfix(ref int __result) => __result = 42;
    }

    /// <summary>模拟「游戏更新把方法改名了」：目标方法不存在。</summary>
    [HarmonyPatch(typeof(PatchFixtureTarget), "RenamedByGameUpdate")]
    public static class BrokenFixturePatch
    {
        public static bool Prefix() => true;
    }
}
