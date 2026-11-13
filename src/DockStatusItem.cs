using MultiDockController.Components;

namespace MultiDockController
{
    /// <summary>
    /// 作业坞状态栏里的「正被操控：xxx」（控制器正在操作它）/「已被选用：xxx」（控制器选中了它、还没开始操作）。
    /// 原来写的是「远程控制器：xxx」，控制器没改名时就成了「远程控制器：远程控制器」。第一次用到时创建（那时 Db 已经初始化）。
    /// </summary>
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
            item.resolveStringCallback = (str, data) =>
                Fill(IsActive(data) ? (string)MdcStrings.DOCK_STATUS.NAME : (string)MdcStrings.DOCK_STATUS.NAME_STANDBY, data);
            item.resolveTooltipCallback = (str, data) =>
                Fill(IsActive(data) ? (string)MdcStrings.DOCK_STATUS.TOOLTIP_ACTIVE : (string)MdcStrings.DOCK_STATUS.TOOLTIP_STANDBY, data);
            return item;
        }

        /// <summary>控制器是不是正在操作这个坞：有复制人坐着，或者全息（大肥鱼）在操作。</summary>
        private static bool IsActive(object data)
        {
            MultiDockControllerComponent owner = data as MultiDockControllerComponent;
            if (owner == null || owner.Terminal == null)
            {
                return false;
            }
            if (owner.Terminal.worker != null)
            {
                return true;
            }
            HologramOperator hologram = owner.Terminal.GetComponent<HologramOperator>();
            return hologram != null && hologram.Active;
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
