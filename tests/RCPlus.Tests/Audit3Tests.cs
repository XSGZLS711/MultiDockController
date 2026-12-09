using System;
using System.Reflection;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 第三轮体检（2026-12-09）的复现测试。只写测试，不改模组代码：标着「复现」的测试在 3.4.2 上应当失败，修好后通过；
    /// 标着「对照」的测试现在就该通过，用来证明测试搭的场景本身没问题（失败不是测试写错了）。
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
            Type climb = Refl.ModType("MultiDockController.WorkerClimbOption", "作业机寻路类不在了");
            rangeX = (int)Refl.GetField(climb, null, "RangeX");
            rangeY = (int)Refl.GetField(climb, null, "RangeY");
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
            return (bool)Refl.Invoke(canStep, null, OneTransitionGrid(), Grid.XYToCell(fromX, fromY), Grid.XYToCell(toX, toY), 0, true, DockX, DockY);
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
    }
}
