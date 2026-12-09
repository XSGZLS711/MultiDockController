using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 第三轮体检（2026-12-09）的复现测试：标着「复现」的测试在 3.4.2 上失败，#101（3.4.3）修好后通过；
    /// 标着「对照」的测试修复前后都该通过，用来证明测试搭的场景本身没问题，也守住修复没把原来的规矩改坏。
    /// </summary>
    [TestFixture]
    public class Audit3Tests
    {
        private const int W = 100;
        private const int H = 100;
        private const int DockX = 50;
        private const int DockY = 50;

        private int savedWidth, savedHeight, savedCount;
        private Grid.BuildFlags[] savedMasks;
        private Type abilities;
        private MethodInfo canStep;
        private int rangeX, rangeY;

        [SetUp]
        public void SetUpGrid()
        {
            // 设置在测试里读不到游戏的 config.json：先放一份默认设置，免得作业范围的静态字段初始化时去找游戏目录。
            Type options = Refl.ModType("MultiDockController.PlusOptions", "设置类不在了");
            if (Refl.GetField(options, null, "instance") == null)
            {
                Refl.SetField(options, null, "instance", Activator.CreateInstance(options));
            }
            // #102 起范围是每台坞自己的，由调用方传进 CanStep；这里用老设置的默认值 12 × 12（老存档里没改过设置的坞就是这个）。
            rangeX = 12;
            rangeY = 12;
            abilities = Refl.ModType("MultiDockController.WorkerClimbAbilities", "作业机寻路能力类不在了");
            canStep = Refl.ModMethod(abilities, "CanStep", "作业机走一步的判断不在了");

            // 一张 100×100、全是空气的地图（不碰引擎，只设 Grid 的几个静态数组）。
            savedWidth = Grid.WidthInCells;
            savedHeight = Grid.HeightInCells;
            savedCount = Grid.CellCount;
            savedMasks = Grid.BuildMasks;
            Grid.WidthInCells = W;
            Grid.HeightInCells = H;
            Grid.CellCount = W * H;
            Grid.BuildMasks = new Grid.BuildFlags[W * H];
        }

        [TearDown]
        public void RestoreGrid()
        {
            Grid.WidthInCells = savedWidth;
            Grid.HeightInCells = savedHeight;
            Grid.CellCount = savedCount;
            Grid.BuildMasks = savedMasks;
        }

        /// <summary>只有一种走法（平地走一格，没有要跳过的格子）的导航网格。</summary>
        private static NavGrid OneTransitionGrid()
        {
            NavGrid grid = Fakes.Plain<NavGrid>();
            NavGrid.Transition walk = default(NavGrid.Transition);
            walk.voidOffsets = new CellOffset[0];
            grid.transitions = new[] { walk };
            return grid;
        }

        private bool Step(int fromX, int fromY, int toX, int toY)
        {
            return (bool)Refl.Invoke(canStep, null, OneTransitionGrid(), Grid.XYToCell(fromX, fromY), Grid.XYToCell(toX, toY), 0, true, DockX, DockY, rangeX, rangeY);
        }

        /// <summary>对照：范围里平地走一格可以；从范围边上往外走一格不行（作业范围的本意）。</summary>
        [Test]
        public void A3_对照_范围内能走_不能走出范围()
        {
            Assert.That(Step(DockX, DockY, DockX + 1, DockY), Is.True, "坞旁边空地走一格应当可以（场景没搭对）");
            Assert.That(Step(DockX + rangeX, DockY, DockX + rangeX + 1, DockY), Is.False, "从范围边上往外走应当被挡住");
        }

        /// <summary>
        /// 复现 A3-1：游戏中途把「作业范围」改小（设置要重启生效），读档时正在外面干活的作业机站在新范围外面。
        /// 现在每一步都要求「落脚格在范围里」，范围外的作业机连往坞那边走一格都不行 → 原版判它「到不了坞」
        /// （RemoteWorkerSM：Not(CanReachDepot) → incapacitated.lost），一直原地求救，只能拆坞重建或把范围改回去。
        /// 期望：作业机在范围外时，至少能朝坞的方向走回来。
        /// 游戏内（2026-12-09，存档副本，范围 20×20 时存档 → 改成 6×2 重启读档）：15 台作业机里 4 台站在新范围外，
        /// 一读档就进 root.incapacitated.lost，之后十几分钟一直没恢复。
        /// </summary>
        [Test]
        public void A3_1_复现_范围改小后_范围外的作业机能朝坞走回来()
        {
            int fromX = DockX + rangeX + 3;
            Assert.That(Step(fromX, DockY, fromX - 1, DockY), Is.True,
                $"作业机在坞右边 {rangeX + 3} 格（范围只有左右 {rangeX} 格），朝坞走一格被拒绝：它会一直卡在原地求救");
        }

        /// <summary>A3-1 上下方向同理：在坞上方、超出上下范围的作业机能往下朝坞走。</summary>
        [Test]
        public void A3_1_复现_上下超出范围的作业机能朝坞走回来()
        {
            int fromY = DockY + rangeY + 3;
            Assert.That(Step(DockX, fromY, DockX, fromY - 1), Is.True,
                $"作业机在坞上方 {rangeY + 3} 格（范围只有上下 {rangeY} 格），往下朝坞走一格被拒绝");
        }

        /// <summary>
        /// A3-1 实际地形：回坞的路常常要先往外绕（游戏里 6 台范围外的作业机，只许「不离框更远」时一台也没回来）。
        /// 框外的格子之间可以随便走，包括暂时离框更远。
        /// </summary>
        [Test]
        public void A3_1_复现_范围外的作业机可以先往外绕再回来()
        {
            int fromX = DockX + rangeX + 3;
            Assert.That(Step(fromX, DockY, fromX + 1, DockY), Is.True, "范围外的作业机往外绕一格（去梯子那边）被拒绝");
            int fromY = DockY + rangeY + 3;
            Assert.That(Step(DockX, fromY, DockX, fromY + 1), Is.True, "范围上方的作业机往上绕一格被拒绝");
        }

        /// <summary>对照（#101 修法的边界）：框里的作业机照样出不去；框外的也不能走出「范围上限」（坞左右、上下各 20 格）。</summary>
        [Test]
        public void A3_1_对照_框里出不去_框外不出上限()
        {
            int max = (int)Refl.GetField(Refl.ModType("MultiDockController.PlusOptions", "设置类不在了"), null, "MaxRange");
            Assert.That(Step(DockX + rangeX, DockY, DockX + rangeX + 1, DockY), Is.False, "框里的作业机往框外走，应当被挡住");
            Assert.That(Step(DockX + max, DockY, DockX + max + 1, DockY), Is.False, "走出范围上限应当被挡住");
            Assert.That(Step(DockX, DockY + max, DockX, DockY + max + 1), Is.False, "往上走出范围上限应当被挡住");
        }

        // ---- A3-2：大肥鱼全停下后，技能覆盖不能还算着 ----

        /// <summary>
        /// 复现 A3-2：覆盖星球列表是上一次刷新留下的（这里直接放 {0, 1}），而现在没有任何控制器由大肥鱼接管
        /// （全被禁用 / 拆掉，或读了另一个存档）。这时「这颗星球有没有人会某技能」不能再按大肥鱼算。
        /// 游戏内（2026-12-09）：禁用全部大肥鱼控制器后两次查看都是 worlds=[0,1] controlledTerminals=0。
        /// </summary>
        [Test]
        public void A3_2_复现_没有控制器由大肥鱼接管时_不再算覆盖()
        {
            Type coverage = Refl.ModType("MultiDockController.HologramCoverage", "技能覆盖类不在了");
            Type registry = Refl.ModType("MultiDockController.HologramRegistry", "大肥鱼登记类不在了");
            MethodInfo covers = Refl.ModMethod(coverage, "Covers", "技能覆盖判断不在了");
            object savedWorlds = Refl.GetField(coverage, null, "worlds");
            object savedControlled = Refl.GetField(registry, null, "controlled");
            try
            {
                Refl.SetField(coverage, null, "worlds", new HashSet<int> { 0, 1 });
                Refl.SetField(registry, null, "controlled", new HashSet<RemoteWorkTerminal>());
                Assert.That((bool)Refl.Invoke(covers, null, 0), Is.False, "大肥鱼已经全停下了，星球 0 还被当成有人会这项技能");

                // 对照：有一台控制器由她接管时照常算覆盖。
                Refl.SetField(registry, null, "controlled", new HashSet<RemoteWorkTerminal> { Fakes.Alive<RemoteWorkTerminal>() });
                Assert.That((bool)Refl.Invoke(covers, null, 1), Is.True, "有控制器由大肥鱼接管时应当算覆盖");
                Assert.That((bool)Refl.Invoke(covers, null, 2), Is.False, "不在列表里的星球不算覆盖");
            }
            finally
            {
                Refl.SetField(coverage, null, "worlds", savedWorlds);
                Refl.SetField(registry, null, "controlled", savedControlled);
            }
        }

        // ---- A3-3：换坞后上一台作业机的速度要恢复 ----

        private static readonly List<object> Restored = new List<object>();

        private static bool RecordRestore(RemoteWorkerDock dock)
        {
            Restored.Add(dock);
            return false;
        }

        private static bool SkipSetSpeed() => false;

        private static bool CellZero(ref int __result)
        {
            __result = 0;
            return false;
        }

        private static bool NoRobot(ref RemoteWorkerSM __result)
        {
            __result = null;
            return false;
        }

        /// <summary>
        /// 复现 A3-3：控制器先在 A 坞开工（A 的作业机加速），再换到 B 坞开工。之后两台作业机都回到坞里（这里用「作业机不在了」代替，
        /// 原版代码里两者走同一个分支），A 的速度也应当恢复。3.4.2 换坞时直接把记着的 A 换成 B，A 永远保持加速。
        /// </summary>
        [Test]
        public void A3_3_复现_换坞后上一台作业机回坞也恢复速度()
        {
            Type comp = Refl.ModType("MultiDockController.Components.MultiDockControllerComponent", "控制器组件不在了");
            Type speed = Refl.ModType("MultiDockController.InheritSpeedOption", "速度继承类不在了");
            MethodInfo begin = Refl.ModMethod(comp, "BeginSpeedBoost", "开工加速不在了");
            MethodInfo restoreDocked = Refl.ModMethod(comp, "RestoreSpeedOnceDocked", "回坞恢复速度不在了");
            MethodInfo getRobot = AccessTools.PropertyGetter(typeof(RemoteWorkerDock), "RemoteWorker");
            Assert.That(getRobot, Is.Not.Null, "原版 RemoteWorkerDock.RemoteWorker 属性不在了");

            Harmony h = new Harmony("rcplus.tests.a33." + Guid.NewGuid().ToString("N"));
            try
            {
                Restored.Clear();
                BindingFlags sf = BindingFlags.Static | BindingFlags.NonPublic;
                h.Patch(AccessTools.Method(speed, "Restore"), prefix: new HarmonyMethod(typeof(Audit3Tests).GetMethod(nameof(RecordRestore), sf)));
                h.Patch(AccessTools.Method(speed, "SetSpeed"), prefix: new HarmonyMethod(typeof(Audit3Tests).GetMethod(nameof(SkipSetSpeed), sf)));
                h.Patch(AccessTools.Method(typeof(Grid), "PosToCell", new[] { typeof(KMonoBehaviour) }),
                    prefix: new HarmonyMethod(typeof(Audit3Tests).GetMethod(nameof(CellZero), sf)));
                h.Patch(getRobot, prefix: new HarmonyMethod(typeof(Audit3Tests).GetMethod(nameof(NoRobot), sf)));

                // 不经引擎造一个控制器组件；字段初始化不会跑，修复后才有的待恢复列表手动放上。
                object controller = Fakes.Plain<MultiDockController.Components.MultiDockControllerComponent>();
                FieldInfo pending = comp.GetField("earlierBoostedDocks", BindingFlags.Instance | BindingFlags.NonPublic);
                pending?.SetValue(controller, new List<RemoteWorkerDock>());
                RemoteWorkerDock a = Fakes.Alive<RemoteWorkerDock>();
                RemoteWorkerDock b = Fakes.Alive<RemoteWorkerDock>();
                Refl.Invoke(begin, controller, a, 2f);
                Refl.Invoke(begin, controller, b, 2f);
                Refl.Invoke(restoreDocked, controller);

                Assert.That(Restored.Any(d => ReferenceEquals(d, b)), Is.True, "对照：现在用的 B 坞作业机回坞后应恢复速度（场景没搭对）");
                Assert.That(Restored.Any(d => ReferenceEquals(d, a)), Is.True, "换坞前的 A 坞作业机回坞后没恢复速度，会一直保持加速");
            }
            finally
            {
                h.UnpatchAll(h.Id);
                Restored.Clear();
            }
        }

        // ---- A3-4：润滑油改造碰原版字段出错时不能拖垮原版作业机状态机 ----

        /// <summary>
        /// 复现 A3-4：开着「不需要润滑油」时，跳过保养的改造要按名字碰原版状态字段。这里传一个空的状态机，
        /// 让它在碰字段时出错（游戏更新改名时也是在这一步出错）：不能把错误抛回原版的状态机初始化，只记一条警告。
        /// </summary>
        [Test]
        public void A3_4_复现_跳过保养出错时不抛给原版状态机()
        {
            Type options = Refl.ModType("MultiDockController.PlusOptions", "设置类不在了");
            object opts = Refl.GetField(options, null, "instance");
            Type patch = Refl.ModType("MultiDockController.RemoteWorkerSM_States_InitializeStates_Patch", "保养改造补丁类不在了");
            MethodInfo postfix = Refl.ModMethod(patch, "Postfix", "保养改造补丁不在了");
            PropertyInfo noLube = options.GetProperty("DockNoLubricant");
            // 设置读一次就记在 LubricantOption 里（要重启才生效），改设置前后都清掉记住的值。
            Type lube = Refl.ModType("MultiDockController.LubricantOption", "润滑油类不在了");
            bool saved = (bool)noLube.GetValue(opts);
            try
            {
                noLube.SetValue(opts, true);
                Refl.SetField(lube, null, "needsLubricant", null);
                LogCapture.Clear();
                Assert.DoesNotThrow(() => Refl.Invoke(postfix, null, new object[] { null }),
                    "跳过保养那一步出错直接抛给了原版作业机状态机初始化：游戏更新改名时所有作业机都会坏掉");
                Assert.That(LogCapture.Snapshot().Any(l => l.Contains("drain / refill")), Is.True, "出错时日志里应写明");
            }
            finally
            {
                noLube.SetValue(opts, saved);
                Refl.SetField(lube, null, "needsLubricant", null);
            }
        }
    }
}
