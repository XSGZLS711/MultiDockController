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
            public static LocString TITLE = "Remote Controller · Docks";

            // 状态区
            public static LocString STATUS_WORKING = "Using: {Dock}";
            public static LocString STATUS_WORKING_DETAIL = "{Task} · Priority {Priority}";
            public static LocString STATUS_STARTING_DETAIL = "Worker is heading out";
            public static LocString STATUS_STANDBY = "Standby: {Dock}";
            public static LocString STATUS_STANDBY_DETAIL = "Next: {Task} · Priority {Priority}";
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
            public static LocString LIST_HEADER = "Docks on this planetoid (check the ones to use)";
            public static LocString LIST_HEADER_AUTO = "Docks on this planetoid ({Count})";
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

            public static LocString DOCK_USES_LUBRICANT = "Dock needs lubricant (gear oil)";
            public static LocString DOCK_USES_LUBRICANT_TOOLTIP = "On (vanilla): the dock has a liquid input and workers consume gear oil.\nOff: no lubricant needed, the input port and the oil-filling step are removed.\nRequires a game restart.";
            public static LocString DOCK_EMITS_GUNK = "Dock outputs gunk";
            public static LocString DOCK_EMITS_GUNK_TOOLTIP = "On (vanilla): workers produce gunk, which the dock outputs through a liquid pipe.\nOff: no gunk, the output port and the draining step are removed.\nRequires a game restart.";
            public static LocString TERMINAL_USES_DATABANKS = "Controller consumes Data Banks";
            public static LocString TERMINAL_USES_DATABANKS_TOOLTIP = "On (vanilla): the controller needs Data Banks delivered to run.\nOff: it runs without Data Banks.\nRequires a game restart.";
            public static LocString HOLOGRAM_OPERATOR = "Hologram operates the controller";
            public static LocString HOLOGRAM_OPERATOR_TOOLTIP = "On: while a Remote Controller has Data Banks, a hologram operates it instead of Duplicants (fixed mid-level attributes and basic skills) and uses up 8 Data Banks per cycle of work. Without Data Banks, Duplicants operate it as usual.\nOff: vanilla.\nRequires a game restart.";
            public static LocString INHERIT_ATTRIBUTES = "Worker inherits the operator's attributes";
            public static LocString INHERIT_ATTRIBUTES_TOOLTIP = "On: the remote worker moves at the operating Duplicant's movement speed (work speed and skills already come from the operator in vanilla).\nOff: vanilla.\nRequires a game restart.";
            public static LocString WORKER_CLIMBS = "Worker moves like a Duplicant";
            public static LocString WORKER_CLIMBS_TOOLTIP = "On: the remote worker can step and climb up to 2 tiles, jump 1-tile gaps, use ladders and slide down fire poles (it cannot climb poles, use transit tubes or open doors). Its range becomes a 25x25 square centered on its dock. Climbing and jumping drain extra battery.\nOff: vanilla (flat ground only, 12 tiles left and right of the dock).\nRequires a game restart.";
            public static LocString MORE_DEVICES = "Worker operates more devices";
            public static LocString SKILL_HAT = "Worker wears the skill hat";
            public static LocString SKILL_HAT_TOOLTIP = "On: when the remote worker does a job that needs a skill, it wears the hat of that skill, and takes it off when the job ends. Looks only.\nOff: vanilla (no hat).\nRequires a game restart.";
            public static LocString MORE_DEVICES_TOOLTIP = "On: besides the vanilla list, the remote worker can also operate Research Stations, Super Computers, Virtual Planetariums, the Materials Study Terminal, Mission Control, the Geotuner, the Power Control Station and Farm Station (making kits only), the Spice Grinder, Egg Incubators (lullabies), the Sick Bay, Disease Clinic and Triage Cot (treating patients only), and critter traps (arming). Telescopes are not included.\nThe device must be in the dock's range, and the operator still needs the required skill.\nOff: vanilla.\nRequires a game restart.";
        }

        /// <summary>新科技「远程控制」（挂在 STRINGS.RESEARCH.TECHS 下的名字由 RemoteControlTech 登记）。</summary>
        public static class TECH
        {
            public static LocString NAME = "Remote Control";
            public static LocString DESC = "Operate Remote Worker Docks from a single controller.";
        }

        public static class HOLOGRAM
        {
            public static LocString RUNNING = "Big Fat Fish: operating";
            public static LocString RUNNING_TOOLTIP = "A hologram is operating this controller in place of a Duplicant.\nIt has every skill any Duplicant has (including bionic boosters), and each attribute equals the best Duplicant's.\nIt uses up Data Banks while it works.\n{Disks} Data Banks left.";
            public static LocString BEST_ATTRIBUTE = "Big Fat Fish (best Duplicant)";
            public static LocString READY = "Big Fat Fish: standing by";
            public static LocString READY_TOOLTIP = "While this controller has Data Banks, the hologram operates it and Duplicants don't need to come.\n{Disks} Data Banks left.";
            public static LocString NO_DISKS = "Big Fat Fish: out of rice";
            public static LocString NO_DISKS_TOOLTIP = "Without Data Banks the hologram can't work; Duplicants operate this controller as usual.";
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
            ["UI.TITLE"] = "远程控制器 · 作业坞",
            ["UI.STATUS_WORKING"] = "正在使用：{Dock}",
            ["UI.STATUS_WORKING_DETAIL"] = "{Task} · 优先级 {Priority}",
            ["UI.STATUS_STARTING_DETAIL"] = "机器人正在出发",
            ["UI.STATUS_STANDBY"] = "待命：{Dock}",
            ["UI.STATUS_STANDBY_DETAIL"] = "下一项：{Task} · 优先级 {Priority}",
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
            ["UI.LIST_HEADER"] = "本星球的作业坞（勾选要使用的）",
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
            ["OPTIONS.DOCK_USES_LUBRICANT"] = "作业坞需要润滑油（齿轮油）",
            ["OPTIONS.DOCK_USES_LUBRICANT_TOOLTIP"] = "开（原版）：作业坞有液体进口，机器人消耗齿轮油。\n关：不需要润滑油，去掉进口和加油这一步。\n需要重启游戏。",
            ["OPTIONS.DOCK_EMITS_GUNK"] = "作业坞排放粘渣油",
            ["OPTIONS.DOCK_EMITS_GUNK_TOOLTIP"] = "开（原版）：机器人产生粘渣油，由作业坞的液体出口排出。\n关：不产生粘渣油，去掉出口和排渣这一步。\n需要重启游戏。",
            ["OPTIONS.TERMINAL_USES_DATABANKS"] = "控制器消耗数据磁盘",
            ["OPTIONS.TERMINAL_USES_DATABANKS_TOOLTIP"] = "开（原版）：控制器要有人送数据磁盘才能运行。\n关：不需要数据磁盘也能运行。\n需要重启游戏。",
            ["OPTIONS.INHERIT_ATTRIBUTES"] = "作业机继承操作者属性",
            ["OPTIONS.INHERIT_ATTRIBUTES_TOOLTIP"] = "开：机器人按正在操作的复制人的运动属性移动（工作速度和技能原版就取自操作者）。\n关：原版。\n需要重启游戏。",
            ["OPTIONS.WORKER_CLIMBS"] = "作业机像复制人一样走",
            ["OPTIONS.WORKER_CLIMBS_TOOLTIP"] = "开：机器人能上下一格、爬两格高的障碍、跨一格宽的空隙、爬梯子、顺消防滑竿往下滑（不能顺滑竿往上爬，不进运输管道，不会开门）。活动范围改成以作业坞为中心 25×25 的方框。爬和跳会额外耗电。\n关：原版（只能在平地上走，范围是作业坞左右各 12 格）。\n需要重启游戏。",
            ["OPTIONS.MORE_DEVICES"] = "作业机能操作更多设备",
            ["OPTIONS.SKILL_HAT"] = "作业机戴技能帽",
            ["OPTIONS.SKILL_HAT_TOOLTIP"] = "开：作业机做需要技能的活时，戴上那个技能的帽子，干完摘掉。只影响外观。\n关：原版（不戴帽子）。\n需要重启游戏。",
            ["OPTIONS.MORE_DEVICES_TOOLTIP"] = "开：除了原版那些，作业机还能操作研究站、超级计算机、虚拟天象仪、材料研究终端、任务控制站、地热调谐器、电力控制站和农业站（只做零件）、香料研磨器、孵化器（唱摇篮曲）、医务站和病诊站和分诊床（只算给病人治疗）、三种小动物陷阱（布置）。望远镜不在内。\n设备要在作业坞的范围内，操作的复制人也要有对应的技能。\n关：原版。\n需要重启游戏。",
            ["TECH.NAME"] = "远程控制",
            ["TECH.DESC"] = "在一台控制器前操作远处的远程作业坞。",
            ["OPTIONS.HOLOGRAM_OPERATOR"] = "全息投影代替复制人操作",
            ["OPTIONS.HOLOGRAM_OPERATOR_TOOLTIP"] = "开：远程控制器里有数据磁盘时，由全息投影代替复制人操作（固定中等属性和基础技能），操作时每周期消耗 8 张磁盘；没有磁盘时复制人照常操作。\n关：原版。\n需要重启游戏。",
            ["HOLOGRAM.RUNNING"] = "大肥鱼：操作中",
            ["HOLOGRAM.RUNNING_TOOLTIP"] = "全息投影正在代替复制人操作这台控制器，操作时消耗数据磁盘。\n只要有复制人会的技能（含仿生人技能包）大肥鱼都会，每项属性都等于复制人里这一项最高的。\n控制器里还有 {Disks} 张。",
            ["HOLOGRAM.BEST_ATTRIBUTE"] = "大肥鱼（取复制人最高值）",
            ["HOLOGRAM.READY"] = "大肥鱼：待命",
            ["HOLOGRAM.READY_TOOLTIP"] = "控制器里有数据磁盘时，由全息投影操作，复制人不用过来。\n控制器里还有 {Disks} 张。",
            ["HOLOGRAM.NO_DISKS"] = "大肥鱼：缺少大白饭",
            ["HOLOGRAM.NO_DISKS_TOOLTIP"] = "没有数据磁盘时全息投影不工作，复制人照常来操作这台控制器。",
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
            Apply(typeof(TECH), "TECH.");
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
