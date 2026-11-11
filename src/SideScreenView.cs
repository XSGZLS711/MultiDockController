using System;
using System.Linq;
using HarmonyLib;
using MultiDockController.Components;
using STRINGS;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器侧边栏的新内容。沿用原版的行 prefab（图标 + 文字 + MultiToggle + 提示），
    /// 不克隆、不自己画图，外观和原版一致。
    ///
    /// 布局：
    ///   [自动：所有作业坞]          ← 单选
    ///   [仅限选中的作业坞]          ← 单选
    ///   状态：当前 / 待命 / 空闲……   ← 只读
    ///   [√] 作业坞 #123  空闲       ← 每个坞一行
    /// </summary>
    internal static class SideScreenView
    {
        private static readonly AccessTools.FieldRef<RemoteWorkTerminalSidescreen, RemoteWorkTerminal> TargetTerminal =
            AccessTools.FieldRefAccess<RemoteWorkTerminalSidescreen, RemoteWorkTerminal>("targetTerminal");

        private const string ColorIdle = "#8fd18f";
        private const string ColorWorking = "#8fc1ff";
        private const string ColorMaintenance = "#f0d070";
        private const string ColorBusy = "#f0a060";
        private const string ColorOff = "#9a9a9a";

        /// <summary>画好了返回 true（原版 RefreshOptions 就不跑了）；拿不到目标时返回 false，交回原版。</summary>
        public static bool Render(RemoteWorkTerminalSidescreen screen)
        {
            RemoteWorkTerminal terminal = TargetTerminal(screen);
            if (terminal == null)
            {
                return false;
            }
            MultiDockControllerComponent owner = terminal.GetComponent<MultiDockControllerComponent>();
            if (owner == null)
            {
                return false;
            }
            MdcStrings.EnsureLanguage();
            DockPool.Snapshot snap = owner.SnapshotForUi();

            Sprite dockIcon = PrefabSprite(RemoteWorkerDockConfig.ID);
            Sprite terminalIcon = Def.GetUISprite(terminal.gameObject)?.first;

            int idx = 0;
            SetRow(screen, idx++, MdcStrings.UI.MODE_AUTO, dockIcon, !owner.restrictToSelected,
                MdcStrings.UI.MODE_AUTO_TOOLTIP,
                () => owner.SetRestrict(false), null);
            SetRow(screen, idx++, MdcStrings.UI.MODE_RESTRICT, dockIcon, owner.restrictToSelected,
                MdcStrings.UI.MODE_RESTRICT_TOOLTIP,
                () => owner.SetRestrict(true), null);
            SetRow(screen, idx++, "<b>" + snap.StatusText + "</b>", terminalIcon, false,
                MdcStrings.UI.STATUS_TOOLTIP, null, null);

            foreach (DockPool.Entry entry in snap.Entries)
            {
                RemoteWorkerDock dock = entry.Dock;
                string label = UI.StripLinkFormatting(dock.GetProperName()) + "  " + Badge(entry);
                if (owner.restrictToSelected)
                {
                    label = (entry.Checked ? "[√] " : "[    ] ") + label;
                }
                bool highlighted = owner.restrictToSelected ? entry.Checked : entry.IsCurrent;
                string tooltip = StateTooltip(entry) + "\n" +
                    (owner.restrictToSelected ? (string)MdcStrings.UI.TIP_CLICK_TOGGLE : (string)MdcStrings.UI.TIP_CLICK_FOCUS);
                System.Action onClick = owner.restrictToSelected
                    ? (System.Action)(() => owner.ToggleChecked(dock))
                    : () => Focus(dock);
                SetRow(screen, idx++, label, Def.GetUISprite(dock.gameObject)?.first, highlighted, tooltip, onClick,
                    () => { Focus(dock); return true; });
            }

            for (int i = idx; i < screen.rowContainer.childCount; i++)
            {
                screen.rowContainer.GetChild(i).gameObject.SetActive(false);
            }
            return true;
        }

        private static void Focus(RemoteWorkerDock dock)
        {
            if (dock != null)
            {
                GameUtil.FocusCamera(dock.transform.GetPosition());
            }
        }

        private static Sprite PrefabSprite(string id)
        {
            GameObject prefab = Assets.GetPrefab(new Tag(id));
            return prefab != null ? Def.GetUISprite(prefab)?.first : null;
        }

        private static string Badge(DockPool.Entry e)
        {
            switch (e.State)
            {
                case DockState.Idle: return Color(ColorIdle, MdcStrings.UI.BADGE_IDLE);
                case DockState.Working: return Color(ColorWorking, MdcStrings.UI.BADGE_WORKING);
                case DockState.Maintenance: return Color(ColorMaintenance, MdcStrings.UI.BADGE_MAINTENANCE);
                case DockState.Busy: return Color(ColorBusy, MdcStrings.UI.BADGE_BUSY);
                case DockState.NoWorker: return Color(ColorOff, MdcStrings.UI.BADGE_NO_WORKER);
                default: return Color(ColorOff, MdcStrings.UI.BADGE_DISABLED);
            }
        }

        private static string Color(string hex, string text) => "<color=" + hex + ">" + text + "</color>";

        private static string StateTooltip(DockPool.Entry e)
        {
            switch (e.State)
            {
                case DockState.Idle:
                    return e.HasWork
                        ? ((string)MdcStrings.UI.TIP_IDLE_WORK)
                            .Replace("{Task}", DockPool.TaskName(e.Best.chore))
                            .Replace("{Priority}", DockPool.PriorityText(e.Best))
                        : (string)MdcStrings.UI.TIP_IDLE;
                case DockState.Working: return MdcStrings.UI.TIP_WORKING;
                case DockState.Maintenance: return MdcStrings.UI.TIP_MAINTENANCE;
                case DockState.Busy: return MdcStrings.UI.TIP_BUSY;
                case DockState.NoWorker: return MdcStrings.UI.TIP_NO_WORKER;
                default: return MdcStrings.UI.TIP_DISABLED;
            }
        }

        /// <summary>照原版 RemoteWorkTerminalSidescreen.SetRow 的写法填一行。</summary>
        private static void SetRow(RemoteWorkTerminalSidescreen screen, int idx, string text, Sprite icon, bool selected,
            string tooltip, System.Action onClick, Func<bool> onDoubleClick)
        {
            RectTransform container = screen.rowContainer;
            GameObject row = idx >= container.childCount
                ? Util.KInstantiateUI(screen.rowPrefab, container.gameObject, force_active: true)
                : container.GetChild(idx).gameObject;

            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            LocText label = refs.GetReference<LocText>("label");
            label.text = text;
            label.ApplySettings();
            Image image = refs.GetReference<Image>("icon");
            image.sprite = icon;
            image.color = UnityEngine.Color.white;

            ToolTip tip = row.GetComponentsInChildren<ToolTip>().FirstOrDefault();
            if (tip != null)
            {
                tip.SetSimpleTooltip(tooltip);
                tip.enabled = !string.IsNullOrEmpty(tooltip);
            }

            MultiToggle toggle = row.GetComponent<MultiToggle>();
            toggle.ChangeState(selected ? 1 : 0);
            toggle.onClick = onClick ?? (() => { });
            toggle.onDoubleClick = onDoubleClick;
            toggle.play_sound_on_click = onClick != null;

            if (!row.activeSelf)
            {
                row.SetActive(true);
            }
        }
    }
}
