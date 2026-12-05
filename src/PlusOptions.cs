using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器 Plus 的模组设置（主菜单 → 模组 → 选项），用 PLib 的 Options 做界面，存成 config.json。
    /// 默认值都等于原版行为。
    /// #29 起：控制器不吃磁盘（只有啾啾干活时吃）、全息投影、作业机操作更多设备、技能帽、继承操作者属性、像复制人一样走这几样固定开着，不再是选项，
    /// 老 config.json 里这几个键读进来会被忽略。
    /// #90 起又放出两组：大肥鱼开关和每顿磁盘数、作业范围（左右 / 上下）。默认值等于 #90 之前的固定行为，
    /// 老 config.json 里没有这几个键，读进来就是默认值。注意 #29 之前的老键「HologramOperator」默认是关，不能复用这个名字。
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    [ModInfo("https://github.com/XSGZLS711/MultiDockController")]
    [RestartRequired]
    public sealed class PlusOptions
    {
        private const string Key = MdcStrings.KeyRoot + nameof(MdcStrings) + "." + nameof(MdcStrings.OPTIONS) + ".";

        /// <summary>
        /// #5 + #29：作业坞不再需要润滑油，也不排放粘渣油（勾上 = 两样都去掉；不勾 = 原版）。
        /// 以前是「需要润滑油」「排放粘渣油」两条，老 config.json 里的值在下面迁移过来。
        /// </summary>
        [Option(Key + "DOCK_NO_LUBRICANT", Key + "DOCK_NO_LUBRICANT_TOOLTIP", Key + "CATEGORY_DOCK")]
        public bool DockNoLubricant
        {
            get => dockNoLubricant ?? (legacyUsesLubricant == false || legacyEmitsGunk == false);
            set => dockNoLubricant = value;
        }

        [JsonProperty(nameof(DockNoLubricant))]
        private bool? dockNoLubricant;

        // 老设置（两条开关时代）：只读进来做迁移，保存时不再写出。任一条关着就算「不需要润滑油」。
        [JsonProperty("DockUsesLubricant")]
        private bool? legacyUsesLubricant = null;

        [JsonProperty("DockEmitsGunk")]
        private bool? legacyEmitsGunk = null;

        public bool ShouldSerializelegacyUsesLubricant() => false;

        public bool ShouldSerializelegacyEmitsGunk() => false;

        /// <summary>#90：大肥鱼代替复制人操作控制器。关 = 没有大肥鱼，复制人照原版来操作，控制器也不再收数据磁盘。</summary>
        [Option(Key + "AGENT_ENABLED", Key + "AGENT_ENABLED_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [JsonProperty]
        public bool AgentEnabled { get; set; } = true;

        /// <summary>#90：大肥鱼每顿吃几张数据磁盘（一顿照旧管 200 秒操作）。</summary>
        [Option(Key + "AGENT_DISKS_PER_MEAL", Key + "AGENT_DISKS_PER_MEAL_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [Limit(MinDisksPerMeal, MaxDisksPerMeal)]
        [JsonProperty]
        public int AgentDisksPerMeal { get; set; } = 4;

        /// <summary>#90：作业坞管坞左右各几格（原版 12）。</summary>
        [Option(Key + "RANGE_X", Key + "RANGE_X_TOOLTIP", Key + "CATEGORY_DOCK")]
        [Limit(MinRangeX, MaxRange)]
        [JsonProperty]
        public int WorkRangeX { get; set; } = MaxRange;

        /// <summary>#90：作业坞管坞上下各几格（原版 0 = 只管坞那一行）。</summary>
        [Option(Key + "RANGE_Y", Key + "RANGE_Y_TOOLTIP", Key + "CATEGORY_DOCK")]
        [Limit(0, MaxRange)]
        [JsonProperty]
        public int WorkRangeY { get; set; } = MaxRange;

        public const int MinDisksPerMeal = 1;

        /// <summary>控制器最多存 20 张、少于 10 张叫人送（DataDiskOption），一顿最多 10 张时存货总够吃一顿。</summary>
        public const int MaxDisksPerMeal = 10;

        public const int MinRangeX = 1;

        /// <summary>范围上限：和 #90 之前固定的 25×25 一样大（寻路探测窗口是范围的两倍，再大就更费）。</summary>
        public const int MaxRange = 12;

        /// <summary>手改 config.json 写出界的值时夹回范围内。</summary>
        public int DisksPerMeal => Clamp(AgentDisksPerMeal, MinDisksPerMeal, MaxDisksPerMeal);

        public int RangeX => Clamp(WorkRangeX, MinRangeX, MaxRange);

        public int RangeY => Clamp(WorkRangeY, 0, MaxRange);

        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        private static PlusOptions instance;

        /// <summary>当前生效的设置（游戏启动时读一次；改了要重启才生效）。</summary>
        public static PlusOptions Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = POptions.ReadSettings<PlusOptions>() ?? new PlusOptions();
                }
                return instance;
            }
        }
    }
}
