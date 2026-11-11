using MultiDockController.Components;

namespace MultiDockController
{
    /// <summary>作业坞状态栏里的「远程控制器：xxx」。第一次用到时创建（那时 Db 已经初始化）。</summary>
    public static class DockStatusItem
    {
        private static StatusItem item;

        public static StatusItem Get()
        {
            if (item != null)
            {
                return item;
            }
            MdcStrings.EnsureLanguage();
            item = new StatusItem(
                "MultiDockController_DockController",
                MdcStrings.DOCK_STATUS.NAME,
                MdcStrings.DOCK_STATUS.TOOLTIP_STANDBY,
                "",
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID);
            item.resolveStringCallback = (str, data) => Fill(str, data);
            item.resolveTooltipCallback = (str, data) =>
            {
                MultiDockControllerComponent owner = data as MultiDockControllerComponent;
                bool active = owner != null && owner.Terminal != null && owner.Terminal.worker != null;
                string template = active ? (string)MdcStrings.DOCK_STATUS.TOOLTIP_ACTIVE : (string)MdcStrings.DOCK_STATUS.TOOLTIP_STANDBY;
                return Fill(template, data);
            };
            return item;
        }

        private static string Fill(string text, object data)
        {
            MultiDockControllerComponent owner = data as MultiDockControllerComponent;
            string name = owner != null && owner.Terminal != null ? owner.Terminal.GetProperName() : "?";
            return text.Replace("{Controller}", name);
        }
    }

    /// <summary>控制器自己状态栏里的一行，文字由组件每秒更新（StatusLine）。中性信息，不是警告。</summary>
    public static class ControllerStatusItem
    {
        private static StatusItem item;

        public static StatusItem Get()
        {
            if (item != null)
            {
                return item;
            }
            MdcStrings.EnsureLanguage();
            item = new StatusItem(
                "MultiDockController_ControllerStatus",
                "{Line}",
                MdcStrings.CONTROLLER_STATUS.TOOLTIP,
                "",
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID);
            item.resolveStringCallback = (str, data) =>
                str.Replace("{Line}", (data as MultiDockControllerComponent)?.StatusLine ?? "");
            return item;
        }
    }
}
