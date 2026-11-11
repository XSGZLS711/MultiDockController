using System.Collections.Generic;
using System.Reflection;

namespace MultiDockController
{
    /// <summary>
    /// 界面文字。默认英文（LocString，翻译包可按 key 覆盖）；游戏语言是中文时用内置中文覆盖。
    /// key 形如 MultiDockController.MdcStrings.UI.MODE_AUTO。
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

        public static class DOCK_STATUS
        {
            public static LocString NAME = "Remote Controller: {Controller}";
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
            ["DOCK_STATUS.NAME"] = "远程控制器：{Controller}",
            ["DOCK_STATUS.TOOLTIP_ACTIVE"] = "{Controller} 正在操作这个作业坞。",
            ["DOCK_STATUS.TOOLTIP_STANDBY"] = "{Controller} 已选中这个作业坞，准备做下一项任务。",
        };

        private const string KeyRoot = "MultiDockController.";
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
            Localization.Locale locale = Localization.GetLocale();
            if (locale == null)
            {
                return;
            }
            languageApplied = true;
            if (locale.Code == null || !locale.Code.StartsWith("zh"))
            {
                return;
            }
            Apply(typeof(UI), "UI.");
            Apply(typeof(CONTROLLER_STATUS), "CONTROLLER_STATUS.");
            Apply(typeof(DOCK_STATUS), "DOCK_STATUS.");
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
