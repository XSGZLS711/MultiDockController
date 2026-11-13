using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器 Plus 的模组设置（主菜单 → 模组 → 选项），用 PLib 的 Options 做界面，存成 config.json。
    /// 默认值都等于原版行为。
    /// #29 起：控制器不吃磁盘（只有啾啾干活时吃）、全息投影、作业机操作更多设备、技能帽这几样固定开着，不再是选项，
    /// 老 config.json 里这几个键读进来会被忽略。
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

        /// <summary>#8：作业机继承操作者属性。</summary>
        [Option(Key + "INHERIT_ATTRIBUTES", Key + "INHERIT_ATTRIBUTES_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool InheritOperatorAttributes { get; set; } = false;

        /// <summary>#20：作业机像复制人一样走（爬梯子、滑竿、翻两格、跨空隙），范围 25×25。</summary>
        [Option(Key + "WORKER_CLIMBS", Key + "WORKER_CLIMBS_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool WorkerClimbs { get; set; } = false;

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
