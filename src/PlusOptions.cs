using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器 Plus 的模组设置（主菜单 → 模组 → 选项），用 PLib 的 Options 做界面，存成 config.json。
    /// 默认值都等于原版行为。
    /// #29 起：控制器不吃磁盘（只有啾啾干活时吃）、全息投影、作业机操作更多设备、技能帽、继承操作者属性、像复制人一样走这几样固定开着，不再是选项，
    /// 老 config.json 里这几个键读进来会被忽略。
    /// #90 起又放出几组：大肥鱼开关和每顿磁盘数、作业范围（左右 / 上下）、作业机额外能做的活（每类一个开关）。默认值等于 #90 之前的固定行为，
    /// 老 config.json 里没有这几个键，读进来就是默认值。
    /// #102 起大肥鱼开关和作业范围挪进游戏里的建筑面板（每台控制器 / 作业坞各管各的），设置界面里不再显示；
    /// 老键照旧读写，只用来给老存档里已有的建筑定初值。
    ///
    /// #92 设置存在哪：PLib 默认存在模组自己的文件夹里（mods\Steam\(编号)\config.json）。创意工坊每次更新，
    /// 原版 KMod.Mod.Install 都会先删掉整个安装文件夹再重新拷一份，设置就跟着没了（Lucian 每次更新都要重新勾「不需要润滑油」）。
    /// 现在用 PLib 自带的共享位置：mods\config\MultiDockController\config.json（按 dll 名），不在安装文件夹里，更新不会删，
    /// 本地 / Dev / 创意工坊几份也共用同一份。第一次启动时把旧位置还在的 config.json 搬过去（<see cref="MigrateLegacyFile"/>）。
    /// 新键别复用老键名：#29 之前的「HologramOperator」、#6 的「EarlyTech」默认都是关，老 config.json 里可能还留着。
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    [ConfigFile(SharedConfigLocation: true, IndentOutput: true)]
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

        /// <summary>
        /// #90 的「大肥鱼代替复制人操作控制器」。#102 起改成每台控制器自己的开关（控制器配置页的头像），设置界面里不再显示；
        /// 这里只留着读老 config.json：老存档里已有的控制器沿用玩家原来的选择（见 HologramOperator.AgentOn）。
        /// </summary>
        [JsonProperty("AgentEnabled")]
        public bool LegacyAgentEnabled { get; set; } = true;

        /// <summary>#90：大肥鱼每顿吃几张数据磁盘（一顿照旧管 200 秒操作）。</summary>
        [Option(Key + "AGENT_DISKS_PER_MEAL", Key + "AGENT_DISKS_PER_MEAL_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [Limit(MinDisksPerMeal, MaxDisksPerMeal)]
        [JsonProperty]
        public int AgentDisksPerMeal { get; set; } = 4;

        /// <summary>
        /// #90 的作业范围（左右 / 上下）。#102 起改成每台作业坞自己调（作业坞配置页的两条滑条），设置界面里不再显示；
        /// 这里只留着读老 config.json：老存档里已有的作业坞沿用玩家原来的值（见 DockRange）。新造的坞是原版范围。
        /// </summary>
        [JsonProperty("WorkRangeX")]
        public int LegacyRangeX { get; set; } = DefaultRange;

        [JsonProperty("WorkRangeY")]
        public int LegacyRangeY { get; set; } = DefaultRange;

        /// <summary>
        /// #90：科技提前。勾上 = 远程控制器、远程作业坞（和信号中转站）在本模组的新科技「远程控制」里解锁（#26，信息处理正下方）；
        /// 不勾 = 留在原版的科技里。
        /// </summary>
        /// 存档键不能叫「EarlyTech」：#6 那个旧选项（研究提前一级，默认关）用过这个名字，老 config.json 里可能还留着 false。
        [Option(Key + "EARLY_TECH", Key + "EARLY_TECH_TOOLTIP", Key + "CATEGORY_TERMINAL")]
        [JsonProperty("UseRemoteControlTech")]
        public bool EarlyTech { get; set; } = true;

        // #90：作业机额外能做的活（原版作业机不做的），每类一个开关，默认都开。关掉的那类照原版不交给作业机（#22、#57）。

        /// <summary>研究站、超级计算机、虚拟天象仪、材料研究终端。</summary>
        [Option(Key + "JOB_RESEARCH", Key + "JOB_RESEARCH_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobResearch { get; set; } = true;

        /// <summary>任务控制站。</summary>
        [Option(Key + "JOB_MISSION_CONTROL", Key + "JOB_MISSION_CONTROL_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobMissionControl { get; set; } = true;

        /// <summary>地热调谐器。</summary>
        [Option(Key + "JOB_GEOTUNER", Key + "JOB_GEOTUNER_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobGeoTuner { get; set; } = true;

        /// <summary>电力控制站做微芯片。</summary>
        [Option(Key + "JOB_POWER_STATION", Key + "JOB_POWER_STATION_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobPowerStation { get; set; } = true;

        /// <summary>农业站做农用工具包。</summary>
        [Option(Key + "JOB_FARM_STATION", Key + "JOB_FARM_STATION_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobFarmStation { get; set; } = true;

        /// <summary>香料研磨机。</summary>
        [Option(Key + "JOB_SPICE_GRINDER", Key + "JOB_SPICE_GRINDER_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobSpiceGrinder { get; set; } = true;

        /// <summary>孵化器唱摇篮曲。</summary>
        [Option(Key + "JOB_INCUBATOR", Key + "JOB_INCUBATOR_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobIncubator { get; set; } = true;

        /// <summary>医务站、病诊站、分诊床照顾病人。</summary>
        [Option(Key + "JOB_DOCTOR", Key + "JOB_DOCTOR_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobDoctor { get; set; } = true;

        /// <summary>布置三种小动物陷阱。</summary>
        [Option(Key + "JOB_TRAPS", Key + "JOB_TRAPS_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobTraps { get; set; } = true;

        /// <summary>收获作物（#57）。</summary>
        [Option(Key + "JOB_HARVEST", Key + "JOB_HARVEST_TOOLTIP", Key + "CATEGORY_JOBS")]
        [JsonProperty]
        public bool JobHarvest { get; set; } = true;

        public const int MinDisksPerMeal = 1;

        /// <summary>控制器最多存 20 张、少于 10 张叫人送（DataDiskOption），一顿最多 10 张时存货总够吃一顿。</summary>
        public const int MaxDisksPerMeal = 10;

        /// <summary>老设置里左右范围的下限（老设置界面最小是 1）；#102 起作业坞面板里左右也能调到 0。</summary>
        public const int MinRangeX = 1;

        /// <summary>老设置里范围的默认值：#90 之前固定的 25×25（没改过设置的老存档里的坞按这个）。</summary>
        public const int DefaultRange = 12;

        /// <summary>范围上限（Lucian 定的 20，41×41）。寻路探测窗口是范围的两倍，范围越大作业机寻路越费。</summary>
        public const int MaxRange = 20;

        /// <summary>手改 config.json 写出界的值时夹回范围内。</summary>
        public int DisksPerMeal => Clamp(AgentDisksPerMeal, MinDisksPerMeal, MaxDisksPerMeal);

        public int LegacyX => Clamp(LegacyRangeX, MinRangeX, MaxRange);

        public int LegacyY => Clamp(LegacyRangeY, 0, MaxRange);

        internal static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        private static PlusOptions instance;

        /// <summary>
        /// #92：共享位置还没有设置文件、而模组文件夹里还留着旧的 config.json（Dev、本地版，或这次更新前没被删掉的）时，拷过去。
        /// 创意工坊这次更新时旧文件已经被原版删掉了，那就只能用默认值（玩家需要再改一次，以后不会再丢）。
        /// </summary>
        public static void MigrateLegacyFile()
        {
            try
            {
                string shared = POptions.GetConfigFilePath(typeof(PlusOptions));
                string legacy = System.IO.Path.Combine(PeterHan.PLib.Core.PUtil.GetModPath(typeof(PlusOptions).Assembly), POptions.CONFIG_FILE_NAME);
                if (System.IO.File.Exists(shared) || !System.IO.File.Exists(legacy)
                    || string.Equals(System.IO.Path.GetFullPath(shared), System.IO.Path.GetFullPath(legacy), System.StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(shared));
                System.IO.File.Copy(legacy, shared);
                Debug.Log("[RemoteControllerPlus] options: moved " + legacy + " to " + shared);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[RemoteControllerPlus] options: could not move the old config.json: " + e.Message);
            }
        }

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
