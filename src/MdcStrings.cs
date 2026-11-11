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

            public static LocString MODE_AUTO = "Auto: all Remote Worker Docks";
            public static LocString MODE_AUTO_TOOLTIP = "This controller may use every Remote Worker Dock on this planetoid.\nIt picks the dock whose task has the highest priority.";
            public static LocString MODE_RESTRICT = "Only the checked docks";
            public static LocString MODE_RESTRICT_TOOLTIP = "This controller only uses the docks checked below.\nUnchecked docks are left to other controllers.";

            public static LocString STATUS_WORKING = "Now: {Dock} · Priority {Priority} · Doing: {Task}";
            public static LocString STATUS_STARTING = "Now: {Dock} · getting ready";
            public static LocString STATUS_STANDBY = "Standby: {Dock} · Priority {Priority} · Next: {Task}";
            public static LocString STATUS_IDLE = "Idle: no tasks available";
            public static LocString STATUS_ALL_BUSY = "All docks are being used by other controllers";
            public static LocString STATUS_NONE_CHECKED = "Restricted mode: no dock checked yet";
            public static LocString STATUS_NO_DOCKS = "There are no Remote Worker Docks on this planetoid";
            public static LocString STATUS_TOOLTIP = "What this controller is doing right now. Updates every second.";
            public static LocString PRIORITY_EMERGENCY = "!";

            public static LocString BADGE_IDLE = "Idle";
            public static LocString BADGE_WORKING = "Working";
            public static LocString BADGE_MAINTENANCE = "Charging";
            public static LocString BADGE_BUSY = "Used by another controller";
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
            public static LocString TIP_CLICK_FOCUS = "Click to focus the camera on this dock.";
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
            ["UI.MODE_AUTO"] = "自动：所有作业坞",
            ["UI.MODE_AUTO_TOOLTIP"] = "这个控制器可以使用本星球上所有的远程作业坞，\n按任务优先级自动选择要操作的作业坞。",
            ["UI.MODE_RESTRICT"] = "仅限选中的作业坞",
            ["UI.MODE_RESTRICT_TOOLTIP"] = "这个控制器只使用下面勾选的作业坞，\n没勾选的留给其它控制器。",
            ["UI.STATUS_WORKING"] = "当前：{Dock} · 优先级 {Priority} · 正在执行：{Task}",
            ["UI.STATUS_STARTING"] = "当前：{Dock} · 准备出发",
            ["UI.STATUS_STANDBY"] = "待命：{Dock} · 优先级 {Priority} · 下一项：{Task}",
            ["UI.STATUS_IDLE"] = "空闲：没有可执行的任务",
            ["UI.STATUS_ALL_BUSY"] = "所有作业坞都在被其他控制器使用",
            ["UI.STATUS_NONE_CHECKED"] = "限定模式：还没有勾选作业坞",
            ["UI.STATUS_NO_DOCKS"] = "这个星球上还没有远程作业坞",
            ["UI.STATUS_TOOLTIP"] = "这个控制器现在在做什么，每秒刷新。",
            ["UI.PRIORITY_EMERGENCY"] = "!",
            ["UI.BADGE_IDLE"] = "空闲",
            ["UI.BADGE_WORKING"] = "工作中",
            ["UI.BADGE_MAINTENANCE"] = "充电中",
            ["UI.BADGE_BUSY"] = "被其他控制器占用",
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
            ["UI.TIP_CLICK_FOCUS"] = "单击把镜头移到这个作业坞。",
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
