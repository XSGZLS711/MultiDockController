using System.Collections.Generic;
using System.Reflection;

namespace MultiDockController
{
    /// <summary>
    /// 界面文字。默认英文（LocString，翻译包可按 key 覆盖）；游戏语言是中文时用内置中文覆盖。
    /// key 形如 STRINGS.RCPLUS.MdcStrings.UI.TITLE。
    /// </summary>
    public static class MdcStrings
    {
        public static class UI
        {
            public static LocString TITLE = "Multi-Dock Controller";
            public static LocString TIP_STATUS_CLICK = "Click to move the camera to this dock.";

            // 状态区
            public static LocString STATUS_WORKING = "Using: {Dock}";
            public static LocString STATUS_WORKING_DETAIL = "{Task} · Priority {Priority}";
            /// <summary>优先级用原版图标画在右边时的写法（不带「优先级 N」）。</summary>
            public static LocString STATUS_WORKING_DETAIL_SHORT = "{Task}";
            public static LocString STATUS_STARTING_DETAIL = "Worker is heading out";
            public static LocString STATUS_STANDBY = "Standby: {Dock}";
            public static LocString STATUS_STANDBY_DETAIL = "Next: {Task} · Priority {Priority}";
            public static LocString STATUS_STANDBY_DETAIL_SHORT = "Next: {Task}";
            public static LocString STATUS_WAITING = "Standby";
            public static LocString STATUS_ALL_BUSY_DETAIL = "All docks are being used by other controllers";
            public static LocString STATUS_IDLE = "Idle";
            public static LocString STATUS_IDLE_DETAIL = "No tasks available";
            public static LocString STATUS_NO_DOCKS = "No Remote Worker Dock available";
            public static LocString STATUS_NO_DOCKS_DETAIL = "Build a Remote Worker Dock on this planetoid";
            public static LocString STATUS_NONE_CHECKED = "No dock checked";
            public static LocString STATUS_NONE_CHECKED_DETAIL = "Check the docks this controller may use below";
            public static LocString MODE_LINE_AUTO = "Auto";
            public static LocString MODE_LINE_RESTRICT = "{Checked} / {Count} checked";
            public static LocString PRIORITY_EMERGENCY = "!";

            // 指定模式列表
            public static LocString LIST_HEADER = "Docks on this planetoid ({Checked} / {Count})";
            public static LocString LIST_HEADER_AUTO = "Docks on this planetoid ({Count})";
            public static LocString LIST_HEADER_ALL = "Docks ({Checked} / {Count})";
            public static LocString LIST_HEADER_AUTO_ALL = "Docks ({Count})";
            public static LocString NO_TASK = "No task";
            public static LocString ROW_TASK = "{Task} {Priority}";
            public static LocString BADGE_IDLE = "Idle";
            public static LocString BADGE_WORKING = "Working";
            public static LocString BADGE_MAINTENANCE = "Charging";
            public static LocString BADGE_BUSY = "Other controller";
            public static LocString BADGE_NO_WORKER = "No worker";
            public static LocString BADGE_DISABLED = "Disabled";
            public static LocString TIP_IDLE = "The worker is docked and ready.";
            public static LocString TIP_IDLE_WORK = "The worker is docked and ready. Best task: {Task} (priority {Priority}).";
            public static LocString TIP_WORKING = "This controller is operating this dock right now.";
            public static LocString TIP_MAINTENANCE = "The worker is returning, recharging or being serviced.";
            public static LocString TIP_BUSY = "Another controller is using or has picked this dock.";
            public static LocString TIP_NO_WORKER = "This dock has no worker yet.";
            public static LocString TIP_DISABLED = "This dock is not operational.";
            public static LocString TIP_CLICK_TOGGLE = "Click to check / uncheck. Double-click to focus the camera.";
            public static LocString TIP_CLICK_FOCUS = "Click or double-click to focus the camera on this dock.";

            // 右下角模式按钮
            public static LocString BUTTON_AUTO = "Docks: Auto";
            public static LocString BUTTON_AUTO_TOOLTIP = "Currently uses every Remote Worker Dock on this planetoid.\nClick to switch to Selected: only use the docks you check.";
            public static LocString BUTTON_RESTRICT = "Docks: Selected";
            // #65 跨星球：分组标题
            public static LocString GROUP_HOME = "{World}";
            public static LocString GROUP_REMOTE = "{World}";
            public static LocString GROUP_COUNT = "{Count}";
            public static LocString GROUP_WAITING = "{Tasks} / {Count} with work";
            public static LocString GROUP_EMPTY = "No docks";
            public static LocString LINK_ONLINE = "Relay online";
            public static LocString LINK_OFFLINE = "Relay offline";
            public static LocString LINK_NO_SKY = "Relay can't see space";
            public static LocString LINK_OUT_OF_RANGE = "Out of range";
            public static LocString TIP_GROUP_HOME = "Remote Worker Docks on the controller's own planetoid. On equal priority they go first.";
            public static LocString TIP_GROUP_REMOTE = "The Agent gets hungry twice as fast working on this planetoid.";
            public static LocString BUTTON_RESTRICT_TOOLTIP = "Currently only uses the checked docks.\nClick to switch to Auto: use every dock on this planetoid.";
        }

        public static class CONTROLLER_STATUS
        {
            public static LocString WORKING = "Using: {Dock}";
            public static LocString STANDBY = "Standby: {Dock}";
            public static LocString ALL_BUSY = "Standby: all docks are used by other controllers";
            public static LocString NO_DOCKS = "No Remote Worker Dock available";
            public static LocString NONE_CHECKED = "No dock checked";
            public static LocString TOOLTIP = "Picks the Remote Worker Dock whose task has the highest priority.";
        }

        /// <summary>模组设置界面（PLib Options）的文字。改了要重启的写在提示里。</summary>
        public static class OPTIONS
        {
            public static LocString BUTTON_SAVE = "Save";
            public static LocString CATEGORY_DOCK = "Remote Worker Dock";
            public static LocString CATEGORY_TERMINAL = "Remote Controller";
            public static LocString CATEGORY_WORKER = "Remote Worker";

            public static LocString DOCK_NO_LUBRICANT = "Dock no longer needs lubricant or outputs gunk";
            public static LocString DOCK_NO_LUBRICANT_TOOLTIP = "On: workers don't use gear oil and produce no gunk; the dock's liquid input and output ports, the oil-filling step and the gunk-draining step are removed.\nOff: vanilla.\nRequires a game restart.";

            public static LocString CATEGORY_JOBS = "Extra jobs for the Remote Worker";
            public static LocString JOB_RESEARCH = "Research";
            public static LocString JOB_RESEARCH_TOOLTIP = "Research Station, Super Computer, Virtual Planetarium and Materials Study Terminal.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_MISSION_CONTROL = "Mission Control Station";
            public static LocString JOB_MISSION_CONTROL_TOOLTIP = "Working at the Mission Control Station.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_GEOTUNER = "Geotuner";
            public static LocString JOB_GEOTUNER_TOOLTIP = "Tuning geysers at the Geotuner.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_POWER_STATION = "Microchips";
            public static LocString JOB_POWER_STATION_TOOLTIP = "Making Microchips at the Power Control Station.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_FARM_STATION = "Farming kits";
            public static LocString JOB_FARM_STATION_TOOLTIP = "Making Micronutrient Fertilizer at the Farm Station.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_SPICE_GRINDER = "Spice Grinder";
            public static LocString JOB_SPICE_GRINDER_TOOLTIP = "Grinding spices at the Spice Grinder.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_INCUBATOR = "Lullabies";
            public static LocString JOB_INCUBATOR_TOOLTIP = "Singing lullabies at the Incubator.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_DOCTOR = "Medical care";
            public static LocString JOB_DOCTOR_TOOLTIP = "Treating patients at the Sick Bay, Disease Clinic and Triage Cot.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_TRAPS = "Critter traps";
            public static LocString JOB_TRAPS_TOOLTIP = "Arming the three kinds of critter traps.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString JOB_HARVEST = "Harvesting";
            public static LocString JOB_HARVEST_TOOLTIP = "Harvesting crops.\nOn: the Remote Worker does this too. Off: vanilla (Duplicants only).\nRequires a game restart.";
            public static LocString EARLY_TECH = "Unlock earlier (Remote Control tech)";
            public static LocString EARLY_TECH_TOOLTIP = "On: the Remote Controller, Remote Worker Dock and Signal Relay Station are unlocked by this mod's Remote Control tech, right below Information Processing.\nOff: vanilla: they are unlocked by the original tech.\nRequires a game restart.";
            public static LocString AGENT_ENABLED = "Agent operates controllers";
            public static LocString AGENT_ENABLED_TOOLTIP = "On: while a controller has Data Banks, the Agent operates it in place of a Duplicant.\nOff: vanilla: no Agent; Duplicants sit at the controller and operate it, using Data Banks as in vanilla.\nRequires a game restart.";
            public static LocString AGENT_DISKS_PER_MEAL = "Agent: Data Banks per refill";
            public static LocString AGENT_DISKS_PER_MEAL_TOOLTIP = "How many Data Banks the Agent uses per refill. One refill still covers 200 s of work (half that for work on another planetoid).\nDefault: 4.\nRequires a game restart.";
            public static LocString RANGE_X = "Worker range: left / right (tiles)";
            public static LocString RANGE_X_TOOLTIP = "How far the Remote Worker may go to the left and to the right of its dock to work.\nExample: 12 = 12 tiles left + the dock + 12 tiles right, 25 tiles wide.\nThe dock only takes jobs from buildings inside this range, and the same box is shown when you place a dock.\nVanilla: 12. Default: 12. Max: 20.\nRequires a game restart.";
            public static LocString RANGE_Y = "Worker range: up / down (tiles)";
            public static LocString RANGE_Y_TOOLTIP = "How far the Remote Worker may go above and below its dock to work (climbing ladders and steps).\nExample: 12 = 12 tiles up and 12 down, 25 tiles tall. With left / right 12 this is the 25 x 25 box.\n0 = vanilla: the worker stays on the dock's own row.\nDefault: 12. Max: 20.\nRequires a game restart.";

        }

        /// <summary>新科技「远程控制」（挂在 STRINGS.RESEARCH.TECHS 下的名字由 RemoteControlTech 登记）。</summary>
        public static class TECH
        {
            public static LocString NAME = "Remote Control";
            public static LocString DESC = "Operate Remote Worker Docks from a single controller.";
        }

        public static class HOLOGRAM
        {
            public static LocString RUNNING = "Agent: operating";
            public static LocString RUNNING_TOOLTIP = "Fed: {Fed} s of work left";
            public static LocString BEST_ATTRIBUTE = "Agent (best Duplicant)";
            public static LocString READY = "Agent: standing by";
            public static LocString READY_TOOLTIP = "Fed: {Fed} s of work left";
            public static LocString NO_DISKS = "Agent: out of tokens";
            public static LocString NO_DISKS_TOOLTIP = "Out of Data Banks, so Duplicants operate this controller as usual.";
        }

        /// <summary>#65 信号中转站（原「远程信号中继器」；建筑名字由 RemoteSignalRelayConfig.Register 登记到 STRINGS.BUILDINGS）。</summary>
        public static class RELAY
        {
            public static LocString NAME = "Signal Relay Station";
            public static LocString DESC = "With one of these, Duplicants can work on another planetoid without leaving home.";
            public static LocString EFFECT = "Enables <link=\"REMOTEWORKTERMINAL\">Remote Controllers</link> on other planetoids within 5 tiles to operate the <link=\"REMOTEWORKERDOCK\">Remote Worker Docks</link> on this planetoid.\n\nMultiple Signal Relay Stations can pass the signal along to extend the range.\n\nBuilding must be exposed to space to function.";
        }

        /// <summary>#84：复制人「任务」页里远程作业做不了的原因。</summary>
        public static class REMOTE_CHORE
        {
            public static LocString NO_WORK = "No Dock Has Work";
            public static LocString AGENT = "Agent operating";
        }

        /// <summary>#93：旧版「多端远程控制器」也启用着时的提醒。</summary>
        public static class LEGACY
        {
            public static LocString CONFLICT = "Remote Controller Plus: the old \"MultiDock Controller\" mod is also enabled. They replace each other and must not run together. Please disable the old one in Mods and restart the game.";
            /// <summary>#98：游戏更新后有补丁没装上（{0} = 个数）。</summary>
            public static LocString PATCH_FAILED = "Remote Controller Plus: after the game update, {0} part(s) of the mod could not be loaded and are turned off for now. Everything else works normally. Please wait for a mod update.";
        }

        public static class DOCK_STATUS
        {
            public static LocString NAME = "Operated by: {Controller}";
            public static LocString NAME_STANDBY = "Picked by: {Controller}";
            public static LocString TOOLTIP_ACTIVE = "{Controller} is operating this dock right now.";
            public static LocString TOOLTIP_STANDBY = "{Controller} has picked this dock for its next task.";
        }

        private static readonly Dictionary<string, string> Chinese = new Dictionary<string, string>
        {
            ["LEGACY.PATCH_FAILED"] = "远程控制器 Plus：游戏更新后有 {0} 处没装上，相关功能暂时关闭，其余功能正常。请等模组更新。",
            ["LEGACY.CONFLICT"] = "远程控制器 Plus：旧版「多端远程控制器」也启用着。两个模组改的是同一套东西，不能一起用。请在「模组」里关掉旧版，然后重启游戏。",
            ["UI.TITLE"] = "多端控制器",
            ["UI.TIP_STATUS_CLICK"] = "点击跳转到这个作业坞。",
            ["UI.STATUS_WORKING"] = "正在使用：{Dock}",
            ["UI.STATUS_WORKING_DETAIL"] = "{Task} · 优先级 {Priority}",
            ["UI.STATUS_WORKING_DETAIL_SHORT"] = "{Task}",
            ["UI.STATUS_STARTING_DETAIL"] = "机器人正在出发",
            ["UI.STATUS_STANDBY"] = "待命：{Dock}",
            ["UI.STATUS_STANDBY_DETAIL"] = "下一项：{Task} · 优先级 {Priority}",
            ["UI.STATUS_STANDBY_DETAIL_SHORT"] = "下一项：{Task}",
            ["UI.STATUS_WAITING"] = "待命",
            ["UI.STATUS_ALL_BUSY_DETAIL"] = "作业坞都在被其他控制器使用",
            ["UI.STATUS_IDLE"] = "空闲",
            ["UI.STATUS_IDLE_DETAIL"] = "没有可执行的任务",
            ["UI.STATUS_NO_DOCKS"] = "没有可用的作业坞",
            ["UI.STATUS_NO_DOCKS_DETAIL"] = "在本星球建造远程作业坞后就能使用",
            ["UI.STATUS_NONE_CHECKED"] = "还没有勾选作业坞",
            ["UI.STATUS_NONE_CHECKED_DETAIL"] = "在下面勾选这个控制器可以使用的作业坞",
            ["UI.MODE_LINE_AUTO"] = "自动",
            ["UI.MODE_LINE_RESTRICT"] = "已勾选 {Checked} / {Count}",
            ["UI.PRIORITY_EMERGENCY"] = "!",
            ["UI.LIST_HEADER"] = "本星球的作业坞（{Checked} / {Count}）",
            ["UI.LIST_HEADER_AUTO"] = "本星球的作业坞（{Count}）",
            ["UI.NO_TASK"] = "无任务",
            ["UI.ROW_TASK"] = "{Task} {Priority}",
            ["UI.BADGE_IDLE"] = "空闲",
            ["UI.BADGE_WORKING"] = "工作中",
            ["UI.BADGE_MAINTENANCE"] = "充电中",
            ["UI.BADGE_BUSY"] = "其他控制器在用",
            ["UI.BADGE_NO_WORKER"] = "无机器人",
            ["UI.BADGE_DISABLED"] = "停用",
            ["UI.TIP_IDLE"] = "机器人在坞里待命。",
            ["UI.TIP_IDLE_WORK"] = "机器人在坞里待命。最该做的任务：{Task}（优先级 {Priority}）。",
            ["UI.TIP_WORKING"] = "这个控制器正在操作这个作业坞。",
            ["UI.TIP_MAINTENANCE"] = "机器人正在回坞、充电或保养。",
            ["UI.TIP_BUSY"] = "另一个控制器正在使用或已经选中了这个作业坞。",
            ["UI.TIP_NO_WORKER"] = "这个作业坞还没有机器人。",
            ["UI.TIP_DISABLED"] = "这个作业坞现在不能运行。",
            ["UI.TIP_CLICK_TOGGLE"] = "单击勾选 / 取消，双击把镜头移过去。",
            ["UI.TIP_CLICK_FOCUS"] = "单击或双击把镜头移到这个作业坞。",
            ["UI.BUTTON_AUTO"] = "作业坞：自动",
            ["UI.BUTTON_AUTO_TOOLTIP"] = "现在使用本星球所有的远程作业坞。\n点击切换到「指定」：只使用你勾选的作业坞。",
            ["UI.BUTTON_RESTRICT"] = "作业坞：指定",
            ["UI.BUTTON_RESTRICT_TOOLTIP"] = "现在只使用勾选的作业坞。\n点击切换到「自动」：使用本星球所有的作业坞。",
            ["CONTROLLER_STATUS.WORKING"] = "正在使用：{Dock}",
            ["CONTROLLER_STATUS.STANDBY"] = "待命：{Dock}",
            ["CONTROLLER_STATUS.ALL_BUSY"] = "待命：作业坞都在被其他控制器使用",
            ["CONTROLLER_STATUS.NO_DOCKS"] = "没有可用的作业坞",
            ["CONTROLLER_STATUS.NONE_CHECKED"] = "还没有勾选作业坞",
            ["CONTROLLER_STATUS.TOOLTIP"] = "按任务优先级自动选择要操作的作业坞。",
            ["OPTIONS.BUTTON_SAVE"] = "保存",
            ["OPTIONS.CATEGORY_DOCK"] = "远程作业坞",
            ["OPTIONS.CATEGORY_TERMINAL"] = "远程控制器",
            ["OPTIONS.CATEGORY_WORKER"] = "远程作业机",
            ["OPTIONS.DOCK_NO_LUBRICANT"] = "作业坞不再需要润滑油，也不排放粘渣油",
            ["OPTIONS.DOCK_NO_LUBRICANT_TOOLTIP"] = "开：机器人不耗齿轮油，也不产生粘渣油；作业坞去掉液体进口和出口，回坞时不再加油、排渣。\n关：原版。\n需要重启游戏。",
            ["OPTIONS.CATEGORY_JOBS"] = "作业机额外能做的活",
            ["OPTIONS.JOB_RESEARCH"] = "研究",
            ["OPTIONS.JOB_RESEARCH_TOOLTIP"] = "研究站、超级计算机、虚拟天象仪、材料研究终端上做研究。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_MISSION_CONTROL"] = "任务控制站",
            ["OPTIONS.JOB_MISSION_CONTROL_TOOLTIP"] = "在任务控制站上工作。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_GEOTUNER"] = "地热调谐器",
            ["OPTIONS.JOB_GEOTUNER_TOOLTIP"] = "在地热调谐器上调谐间歇泉。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_POWER_STATION"] = "做微芯片",
            ["OPTIONS.JOB_POWER_STATION_TOOLTIP"] = "在电力控制站做微芯片。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_FARM_STATION"] = "做农用工具",
            ["OPTIONS.JOB_FARM_STATION_TOOLTIP"] = "在农业站做微量营养肥料。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_SPICE_GRINDER"] = "香料研磨机",
            ["OPTIONS.JOB_SPICE_GRINDER_TOOLTIP"] = "在香料研磨机上磨香料。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_INCUBATOR"] = "唱摇篮曲",
            ["OPTIONS.JOB_INCUBATOR_TOOLTIP"] = "在孵化器旁唱摇篮曲。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_DOCTOR"] = "照顾病人",
            ["OPTIONS.JOB_DOCTOR_TOOLTIP"] = "在医务站、病诊站、分诊床照顾病人。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_TRAPS"] = "布置陷阱",
            ["OPTIONS.JOB_TRAPS_TOOLTIP"] = "布置三种小动物陷阱。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.JOB_HARVEST"] = "收获作物",
            ["OPTIONS.JOB_HARVEST_TOOLTIP"] = "收获成熟的作物。\n开：作业机也做这件活。关：原版，只有复制人做。\n需要重启游戏。",
            ["OPTIONS.EARLY_TECH"] = "科技提前（「远程控制」科技）",
            ["OPTIONS.EARLY_TECH_TOOLTIP"] = "勾上：远程控制器、远程作业坞和信号中转站由本模组的「远程控制」科技解锁（在「信息处理」正下方）。\n不勾：原版，在原来的科技里解锁。\n需要重启游戏。",
            ["OPTIONS.AGENT_ENABLED"] = "大肥鱼代替复制人操作控制器",
            ["OPTIONS.AGENT_ENABLED_TOOLTIP"] = "开：控制器里有数据磁盘时，由大肥鱼代替复制人操作。\n关：原版：没有大肥鱼，复制人坐在控制器前操作，照原版消耗数据磁盘。\n需要重启游戏。",
            ["OPTIONS.AGENT_DISKS_PER_MEAL"] = "大肥鱼每顿吃几张数据磁盘",
            ["OPTIONS.AGENT_DISKS_PER_MEAL_TOOLTIP"] = "大肥鱼每吃一顿扣几张数据磁盘。一顿照旧管 200 秒操作（干别的星球的活饿得快一倍）。\n默认 4。\n需要重启游戏。",
            ["OPTIONS.RANGE_X"] = "作业机活动范围：左右（格）",
            ["OPTIONS.RANGE_X_TOOLTIP"] = "以作业坞为中心，作业机最远能往左、往右各走几格去干活。\n例：12 = 左边 12 格 + 作业坞 + 右边 12 格，一共 25 格宽。\n范围外的设备，作业坞不接它的活；放置作业坞时显示的方框也是这个范围。\n原版 12，默认 12，最大 20。\n需要重启游戏。",
            ["OPTIONS.RANGE_Y"] = "作业机活动范围：上下（格）",
            ["OPTIONS.RANGE_Y_TOOLTIP"] = "以作业坞为中心，作业机最远能往上、往下各走几格去干活（爬梯子、上下台阶）。\n例：12 = 往上 12 格、往下 12 格，一共 25 格高；配合左右 12 就是 25×25 的方框。\n0 = 原版：作业机只在作业坞所在的那一行活动。\n默认 12，最大 20。\n需要重启游戏。",
            ["TECH.NAME"] = "远程控制",
            ["TECH.DESC"] = "在一台控制器前操作远处的远程作业坞。",
            ["HOLOGRAM.RUNNING"] = "大肥鱼：操作中",
            ["HOLOGRAM.RUNNING_TOOLTIP"] = "饱腹：还能工作 {Fed} 秒",
            ["HOLOGRAM.BEST_ATTRIBUTE"] = "大肥鱼（取复制人最高值）",
            ["HOLOGRAM.READY"] = "大肥鱼：待命",
            ["HOLOGRAM.READY_TOOLTIP"] = "饱腹：还能工作 {Fed} 秒",
            ["RELAY.NAME"] = "信号中转站",
            ["RELAY.DESC"] = "有了它，复制人坐在家里就能给别的星球干活。",
            ["RELAY.EFFECT"] = "使 5 格范围内其他星球的<link=\"REMOTEWORKTERMINAL\">远程控制器</link>能够操作本星球的<link=\"REMOTEWORKERDOCK\">远程作业坞</link>。\n\n多座信号中转站可以接力传递信号，延长范围。\n\n建筑必须暴露在太空中才能运作。",
            ["UI.LIST_HEADER_ALL"] = "作业坞（{Checked} / {Count}）",
            ["UI.LIST_HEADER_AUTO_ALL"] = "作业坞（{Count}）",
            ["UI.GROUP_HOME"] = "{World}",
            ["UI.GROUP_REMOTE"] = "{World}",
            ["UI.GROUP_COUNT"] = "{Count} 个",
            ["UI.GROUP_WAITING"] = "{Tasks} / {Count} 有活",
            ["UI.GROUP_EMPTY"] = "没有作业坞",
            ["UI.LINK_ONLINE"] = "中转站在线",
            ["UI.LINK_OFFLINE"] = "中转站离线",
            ["UI.LINK_NO_SKY"] = "中转站看不见太空",
            ["UI.LINK_OUT_OF_RANGE"] = "超出范围",
            ["UI.TIP_GROUP_HOME"] = "控制器所在星球的作业坞。优先级相同时先派这里的活。",
            ["UI.TIP_GROUP_REMOTE"] = "大肥鱼在这颗星球干活，饿得快一倍。",
            ["HOLOGRAM.NO_DISKS"] = "大肥鱼：缺少大白饭",
            ["HOLOGRAM.NO_DISKS_TOOLTIP"] = "没有数据磁盘了，复制人照常来操作。",
            ["REMOTE_CHORE.NO_WORK"] = "作业坞没有可完成的任务",
            ["REMOTE_CHORE.AGENT"] = "大肥鱼代理中",
            ["DOCK_STATUS.NAME"] = "正被操控：{Controller}",
            ["DOCK_STATUS.NAME_STANDBY"] = "已被选用：{Controller}",
            ["DOCK_STATUS.TOOLTIP_ACTIVE"] = "{Controller} 正在操作这个作业坞。",
            ["DOCK_STATUS.TOOLTIP_STANDBY"] = "{Controller} 已选中这个作业坞，准备做下一项任务。",
        };

        /// <summary>key 以 STRINGS. 开头，PLib 设置界面才会去 Strings 里查（翻译包也按这个 key 翻）。</summary>
        public const string KeyRoot = "STRINGS.RCPLUS.";
        private static bool registered;
        private static bool languageApplied;

        /// <summary>Mod 加载时调用：给所有 LocString 登记 key，翻译包可以用。</summary>
        public static void Register()
        {
            if (registered)
            {
                return;
            }
            registered = true;
            LocString.CreateLocStringKeys(typeof(MdcStrings), KeyRoot);
        }

        /// <summary>
        /// 游戏里第一次用到文字时调用。加载 mod 时语言可能还没定，所以放到这里判断。
        /// </summary>
        public static void EnsureLanguage()
        {
            if (languageApplied)
            {
                return;
            }
            // mod 加载时界面语言（Locale）往往还没定，所以先看玩家在设置里选的语言代码（存在 KPlayerPrefs 里，一开始就能读）。
            string code = Localization.GetLocale()?.Code;
            if (string.IsNullOrEmpty(code))
            {
                code = Localization.GetCurrentLanguageCode();
            }
            if (string.IsNullOrEmpty(code))
            {
                return;
            }
            languageApplied = true;
            if (!code.StartsWith("zh"))
            {
                return;
            }
            Apply(typeof(UI), "UI.");
            Apply(typeof(CONTROLLER_STATUS), "CONTROLLER_STATUS.");
            Apply(typeof(OPTIONS), "OPTIONS.");
            Apply(typeof(HOLOGRAM), "HOLOGRAM.");
            Apply(typeof(DOCK_STATUS), "DOCK_STATUS.");
            Apply(typeof(REMOTE_CHORE), "REMOTE_CHORE.");
            Apply(typeof(RELAY), "RELAY.");
            Apply(typeof(TECH), "TECH.");
            Apply(typeof(LEGACY), "LEGACY.");
        }

        private static void Apply(System.Type type, string prefix)
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(LocString))
                {
                    continue;
                }
                if (Chinese.TryGetValue(prefix + field.Name, out string text))
                {
                    string key = KeyRoot + nameof(MdcStrings) + "." + prefix + field.Name;
                    field.SetValue(null, new LocString(text, key));
                    Strings.Add(key, text);
                }
            }
        }
    }
}
