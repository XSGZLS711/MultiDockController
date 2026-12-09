using System;
using System.Linq;
using System.Reflection;
using MultiDockController;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// #102：作业范围、大肥鱼开关挪进建筑面板（每台建筑各管各的）。只测不碰引擎的那部分规则：
    /// 初值（老存档沿用老设置）、范围上下限、滑条、寻路的方框、模组设置里不再显示这几项、开关本身。
    /// 界面长相、读档、立刻生效这些在游戏里验。
    /// </summary>
    [TestFixture]
    public class Feature102Tests
    {
        private object savedOptions;

        [SetUp]
        public void SetUp()
        {
            // 测试里读不到游戏的 config.json：放一份默认设置（老设置的默认值：大肥鱼开、范围 12 × 12）。
            savedOptions = Refl.GetField(typeof(PlusOptions), null, "instance");
            Refl.SetField(typeof(PlusOptions), null, "instance", new PlusOptions());
        }

        [TearDown]
        public void TearDown()
        {
            Refl.SetField(typeof(PlusOptions), null, "instance", savedOptions);
        }

        private static DockRange Dock(int x, int y)
        {
            DockRange range = Fakes.Plain<DockRange>();
            Refl.SetField(typeof(DockRange), range, "rangeX", x);
            Refl.SetField(typeof(DockRange), range, "rangeY", y);
            return range;
        }

        [Test]
        public void R1_老存档里的坞沿用老设置()
        {
            DockRange old = Dock(-1, -1);
            Assert.That(old.X, Is.EqualTo(12), "老存档的坞（存档里没有范围）应沿用老设置的左右范围");
            Assert.That(old.Y, Is.EqualTo(12), "老存档的坞应沿用老设置的上下范围");

            PlusOptions.Instance.LegacyRangeX = 7;
            PlusOptions.Instance.LegacyRangeY = 0;
            Assert.That(old.X, Is.EqualTo(7));
            Assert.That(old.Y, Is.EqualTo(0), "老设置里上下 0（原版）也要原样沿用");
        }

        [Test]
        public void R2_范围夹在0到20()
        {
            DockRange range = Dock(5, 5);
            range.Set(25, -3);
            Assert.That(range.X, Is.EqualTo(20));
            Assert.That(range.Y, Is.EqualTo(0));
            range.Set(0, 0);
            Assert.That(range.X, Is.EqualTo(0), "左右也能调到 0（Lucian 定的 0–20）");
            Assert.That(range.Y, Is.EqualTo(0));
            Assert.That(DockRange.VanillaX, Is.EqualTo(12), "新造的坞：原版左右 12");
            Assert.That(DockRange.VanillaY, Is.EqualTo(0), "新造的坞：原版只管同一行");
        }

        [Test]
        public void R3_两条滑条_0到20_整数()
        {
            DockRange range = Dock(12, 0);
            DockRangeSliders card = Fakes.Plain<DockRangeSliders>();
            Refl.SetField(typeof(DockRangeSliders), card, "range", range);
            ISliderControl[] sliders = card.sliderControls;
            Assert.That(sliders.Length, Is.EqualTo(2), "左右、上下两条");
            foreach (ISliderControl s in sliders)
            {
                Assert.That(s.GetSliderMin(0), Is.EqualTo(0f));
                Assert.That(s.GetSliderMax(0), Is.EqualTo(20f));
                Assert.That(s.SliderDecimalPlaces(0), Is.EqualTo(0));
            }
            Assert.That(sliders[0].GetSliderValue(0), Is.EqualTo(12f));
            Assert.That(sliders[1].GetSliderValue(1), Is.EqualTo(0f));
            sliders[0].SetSliderValue(7.6f, 0);
            sliders[1].SetSliderValue(3.2f, 1);
            Assert.That(range.X, Is.EqualTo(8), "左右滑条改的是左右");
            Assert.That(range.Y, Is.EqualTo(3), "上下滑条改的是上下");
            Assert.That(card.SidescreenEnabled(), Is.True);
        }

        /// <summary>
        /// 审查 #103：原版滑条接口以前改过签名。存范围的 DockRange（寻路、接活、存档都靠它）不能直接实现原版界面接口，
        /// 否则接口一改它就整个加载不了；滑条放在不存档的 DockRangeSliders 里。
        /// </summary>
        [Test]
        public void R8_存范围的组件不实现原版滑条接口_滑条组件不存档()
        {
            Assert.That(typeof(IMultiSliderControl).IsAssignableFrom(typeof(DockRange)), Is.False, "DockRange 不该直接实现原版滑条接口");
            Assert.That(typeof(IMultiSliderControl).IsAssignableFrom(typeof(DockRangeSliders)), Is.True);
            Assert.That(typeof(DockRangeSliders).GetCustomAttributes(typeof(KSerialization.SerializationConfig), false), Is.Empty,
                "滑条组件不存档：卸载模组时存档里不多一个找不到的组件");
        }

        [Test]
        public void R4_寻路方框按坞自己的范围()
        {
            MethodInfo canStep = Refl.ModMethod(Refl.ModType("MultiDockController.WorkerClimbAbilities", "作业机寻路能力类不在了"), "CanStep", "作业机走一步的判断不在了");
            int savedW = Grid.WidthInCells, savedH = Grid.HeightInCells, savedCount = Grid.CellCount;
            Grid.BuildFlags[] savedMasks = Grid.BuildMasks;
            try
            {
                Grid.WidthInCells = 100;
                Grid.HeightInCells = 100;
                Grid.CellCount = 100 * 100;
                Grid.BuildMasks = new Grid.BuildFlags[100 * 100];
                NavGrid grid = Fakes.Plain<NavGrid>();
                NavGrid.Transition walk = default(NavGrid.Transition);
                walk.voidOffsets = new CellOffset[0];
                grid.transitions = new[] { walk };
                bool Step(int toX, int toY, int rx, int ry) =>
                    (bool)Refl.Invoke(canStep, null, grid, Grid.XYToCell(50, 50), Grid.XYToCell(toX, toY), 0, true, 50, 50, rx, ry);

                Assert.That(Step(51, 50, 0, 0), Is.False, "范围 0 × 0：作业机只能待在坞那一格");
                Assert.That(Step(51, 50, 1, 0), Is.True, "左右 1：能往旁边走一格");
                Assert.That(Step(50, 51, 1, 0), Is.False, "上下 0：不能离开这一行");
                Assert.That(Step(50, 51, 1, 1), Is.True, "上下 1：能往上走一格");
            }
            finally
            {
                Grid.WidthInCells = savedW;
                Grid.HeightInCells = savedH;
                Grid.CellCount = savedCount;
                Grid.BuildMasks = savedMasks;
            }
        }

        [Test]
        public void R5_模组设置里不再显示范围和大肥鱼开关_老键照旧读()
        {
            foreach (string name in new[] { "LegacyAgentEnabled", "LegacyRangeX", "LegacyRangeY" })
            {
                PropertyInfo p = typeof(PlusOptions).GetProperty(name);
                Assert.That(p, Is.Not.Null, name);
                Assert.That(p.GetCustomAttributes(true).Any(a => a.GetType().Name == "OptionAttribute"), Is.False,
                    name + " 不应再出现在模组设置界面里");
            }
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(new PlusOptions());
            foreach (string key in new[] { "\"AgentEnabled\"", "\"WorkRangeX\"", "\"WorkRangeY\"" })
            {
                Assert.That(json, Does.Contain(key), "老 config.json 的键名不能变（老存档靠它定初值）：" + key);
            }
            PlusOptions read = Newtonsoft.Json.JsonConvert.DeserializeObject<PlusOptions>("{\"AgentEnabled\":false,\"WorkRangeX\":5,\"WorkRangeY\":3}");
            Assert.That(read.LegacyAgentEnabled, Is.False);
            Assert.That(read.LegacyX, Is.EqualTo(5));
            Assert.That(read.LegacyY, Is.EqualTo(3));
        }

        [Test]
        public void R6_大肥鱼开关_老存档沿用老设置_能开能关()
        {
            HologramOperator op = Fakes.Plain<HologramOperator>();
            Refl.SetField(typeof(HologramOperator), op, "agentMode", -1);
            Assert.That(op.AgentOn, Is.True, "老存档的控制器：老设置默认开");
            PlusOptions.Instance.LegacyAgentEnabled = false;
            Assert.That(op.AgentOn, Is.False, "老设置里关着的，老存档的控制器也关着");
            op.SetAgentOn(true);
            Assert.That(op.AgentOn, Is.True);
            op.SetAgentOn(false);
            Assert.That(op.AgentOn, Is.False);
        }

        [Test]
        public void R9_老存档的值读进来后写进存档_之后不再跟着模组设置变()
        {
            // 再审 #104：存档换了电脑（Steam 云存档不带模组设置）或设置文件没了，老坞 / 老控制器不能悄悄变。
            PlusOptions.Instance.LegacyRangeX = 7;
            PlusOptions.Instance.LegacyRangeY = 3;
            PlusOptions.Instance.LegacyAgentEnabled = false;
            DockRange dock = Dock(-1, -1);
            dock.FreezeLegacy();
            HologramOperator op = Fakes.Plain<HologramOperator>();
            Refl.SetField(typeof(HologramOperator), op, "agentMode", -1);
            op.FreezeLegacy();

            Refl.SetField(typeof(PlusOptions), null, "instance", new PlusOptions());
            Assert.That(dock.X, Is.EqualTo(7), "左右范围应已写进坞自己的字段");
            Assert.That(dock.Y, Is.EqualTo(3), "上下范围应已写进坞自己的字段");
            Assert.That(op.AgentOn, Is.False, "大肥鱼开关应已写进控制器自己的字段");

            // 已经有值的（新造的、玩家调过的）不动。
            DockRange set = Dock(5, 0);
            set.FreezeLegacy();
            Assert.That(set.X, Is.EqualTo(5));
            Assert.That(set.Y, Is.EqualTo(0));
        }

        [Test]
        public void R7_复制人操作不再耗磁盘_不再看大肥鱼开关()
        {
            // 3.4.0 时「大肥鱼关 = 控制器回原版、复制人照原版吃磁盘」（DataDiskOption.Disabled）；#102 起复制人一律不吃。
            Type t = Refl.ModType("MultiDockController.DataDiskOption", "磁盘处理类不在了");
            Assert.That(t.GetProperty("Disabled", Refl.All), Is.Null, "去掉原版磁盘消耗不能再跟着大肥鱼开关走");
            Assert.That(typeof(HologramOperator).GetField("Enabled", BindingFlags.Public | BindingFlags.Static), Is.Null,
                "全局的大肥鱼开关应改成每台控制器自己的 AgentOn");
        }
    }
}
