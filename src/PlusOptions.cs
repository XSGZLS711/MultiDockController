using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器 Plus 的模组设置（主菜单 → 模组 → 选项），用 PLib 的 Options 做界面，存成 config.json。
    /// 默认值都等于原版行为。#5–#8 的开关这里只有设置项，效果在各自的 issue 里实现。
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    [ModInfo("https://github.com/XSGZLS711/MultiDockController")]
    [RestartRequired]
    public sealed class PlusOptions
    {
        private const string Key = MdcStrings.KeyRoot + nameof(MdcStrings) + "." + nameof(MdcStrings.OPTIONS) + ".";

        /// <summary>#5：作业坞需要润滑油（齿轮油）。</summary>
        [Option(Key + "DOCK_USES_LUBRICANT", Key + "DOCK_USES_LUBRICANT_TOOLTIP", Key + "CATEGORY_DOCK")]
        [JsonProperty]
        public bool DockUsesLubricant { get; set; } = true;

        /// <summary>#5：作业坞排放粘渣油。</summary>
        [Option(Key + "DOCK_EMITS_GUNK", Key + "DOCK_EMITS_GUNK_TOOLTIP", Key + "CATEGORY_DOCK")]
        [JsonProperty]
        public bool DockEmitsGunk { get; set; } = true;

        /// <summary>#7：控制器消耗数据磁盘。</summary>
        [Option(Key + "TERMINAL_USES_DATABANKS", Key + "TERMINAL_USES_DATABANKS_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [JsonProperty]
        public bool TerminalUsesDatabanks { get; set; } = true;

        /// <summary>#8：作业机继承操作者属性。</summary>
        [Option(Key + "INHERIT_ATTRIBUTES", Key + "INHERIT_ATTRIBUTES_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool InheritOperatorAttributes { get; set; } = false;

        /// <summary>#20：作业机像复制人一样走（爬梯子、滑竿、翻两格、跨空隙），范围 25×25。</summary>
        [Option(Key + "WORKER_CLIMBS", Key + "WORKER_CLIMBS_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool WorkerClimbs { get; set; } = false;

        /// <summary>#22：作业机能操作研究站等更多设备。</summary>
        [Option(Key + "MORE_DEVICES", Key + "MORE_DEVICES_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool WorkerOperatesMoreDevices { get; set; } = false;

        /// <summary>#24：作业机做需要技能的活时戴上那个技能的帽子。</summary>
        [Option(Key + "SKILL_HAT", Key + "SKILL_HAT_TOOLTIP", Key + "CATEGORY_WORKER")]
        [JsonProperty]
        public bool WorkerWearsSkillHat { get; set; } = false;

        /// <summary>#9：全息投影代替复制人操作。</summary>
        [Option(Key + "HOLOGRAM_OPERATOR", Key + "HOLOGRAM_OPERATOR_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [JsonProperty]
        public bool HologramOperator { get; set; } = false;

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
