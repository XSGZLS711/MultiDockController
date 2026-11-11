using System;
using System.Linq;
using System.Text;
using HarmonyLib;
using MultiDockController.Components;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// 远程控制器侧边栏（简化版）。沿用原版的行 prefab，不自己画图。
    ///
    ///   [ 自动 | 指定 ]                ← 模式切换，单独一行，跟列表分开
    ///   ──────────────
    ///   自动：将自动使用本星球 N 个作业坞（灰字，不显示列表）
    ///   指定：作业坞
    ///         [√] 炼钢1                ← 只有勾选框 + 名字，状态在悬停提示里
    ///
    /// 控制器在做什么，放在控制器自己的状态栏里（ControllerStatus），不在这里。
    /// </summary>
    internal static class SideScreenView
    {
        private static readonly AccessTools.FieldRef<RemoteWorkTerminalSidescreen, RemoteWorkTerminal> TargetTerminal =
            AccessTools.FieldRefAccess<RemoteWorkTerminalSidescreen, RemoteWorkTerminal>("targetTerminal");

        private const string BarName = "MDC_ModeBar";
        private const string DividerName = "MDC_Divider";
        private const float ModeButtonHeight = 34f;
        private const float DockRowHeight = 30f;
        private static bool hierarchyLogged;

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
            LogHierarchyOnce(screen);
            DockPool.Snapshot snap = owner.SnapshotForUi();

            Transform bar = EnsureModeBar(screen);
            LocText caption = FindCaption(screen, bar);

            if (bar != null)
            {
                SetModeButton(bar.GetChild(0).gameObject, MdcStrings.UI.MODE_AUTO, !owner.restrictToSelected,
                    MdcStrings.UI.MODE_AUTO_TOOLTIP, () => owner.SetRestrict(false));
                SetModeButton(bar.GetChild(1).gameObject, MdcStrings.UI.MODE_RESTRICT, owner.restrictToSelected,
                    MdcStrings.UI.MODE_RESTRICT_TOOLTIP, () => owner.SetRestrict(true));
            }

            int idx = 0;
            if (bar == null)
            {
                // 找不到放模式栏的位置时退回：模式按钮放在列表最上面。
                SetRow(screen, idx++, MdcStrings.UI.MODE_AUTO, !owner.restrictToSelected, MdcStrings.UI.MODE_AUTO_TOOLTIP,
                    () => owner.SetRestrict(false), null);
                SetRow(screen, idx++, MdcStrings.UI.MODE_RESTRICT, owner.restrictToSelected, MdcStrings.UI.MODE_RESTRICT_TOOLTIP,
                    () => owner.SetRestrict(true), null);
            }

            if (!owner.restrictToSelected)
            {
                if (caption != null)
                {
                    caption.text = "<color=#888888>" + ((string)MdcStrings.UI.AUTO_SUMMARY).Replace("{Count}", snap.Entries.Count.ToString()) + "</color>";
                }
            }
            else
            {
                if (caption != null)
                {
                    caption.text = "<b>" + MdcStrings.UI.LIST_HEADER + "</b>";
                }
                foreach (DockPool.Entry entry in snap.Entries)
                {
                    RemoteWorkerDock dock = entry.Dock;
                    string label = (entry.Checked ? "[√]  " : "[    ]  ") + UI.StripLinkFormatting(dock.GetProperName());
                    string tooltip = StateTooltip(entry) + "\n" + MdcStrings.UI.TIP_CLICK_TOGGLE;
                    SetRow(screen, idx++, label, entry.Checked, tooltip,
                        () => owner.ToggleChecked(dock),
                        () => { Focus(dock); return true; });
                }
            }

            for (int i = idx; i < screen.rowContainer.childCount; i++)
            {
                screen.rowContainer.GetChild(i).gameObject.SetActive(false);
            }
            return true;
        }

        // ---- 模式栏 ----

        /// <summary>在列表（ScrollRect）上方插一行「自动 | 指定」，再加一条细分隔线。只建一次。</summary>
        private static Transform EnsureModeBar(RemoteWorkTerminalSidescreen screen)
        {
            Transform list = ListRoot(screen);
            Transform parent = list.parent;
            if (parent == null || parent.GetComponent<VerticalLayoutGroup>() == null)
            {
                return null;
            }
            Transform existing = parent.Find(BarName);
            if (existing != null)
            {
                return existing;
            }

            // 模式栏放在说明文字（如果和列表同级）或列表的前面。
            int insertAt = list.GetSiblingIndex();
            LocText caption = parent.GetComponentsInChildren<LocText>(true)
                .FirstOrDefault(t => t.transform.parent == parent);
            if (caption != null)
            {
                insertAt = Math.Min(insertAt, caption.transform.GetSiblingIndex());
            }

            GameObject bar = new GameObject(BarName, typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            bar.transform.SetSiblingIndex(insertAt);
            HorizontalLayoutGroup h = bar.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            LayoutElement barLayout = bar.AddComponent<LayoutElement>();
            barLayout.minHeight = ModeButtonHeight;
            barLayout.preferredHeight = ModeButtonHeight;

            for (int i = 0; i < 2; i++)
            {
                GameObject btn = Util.KInstantiateUI(screen.rowPrefab, bar, force_active: true);
                HideIcon(btn);
                LayoutElement le = btn.GetComponent<LayoutElement>() ?? btn.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 0f;
                le.preferredWidth = 0f;
                le.minHeight = ModeButtonHeight;
                le.preferredHeight = ModeButtonHeight;
                LocText label = btn.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
                label.alignment = TextAlignmentOptions.Center;
            }

            GameObject divider = new GameObject(DividerName, typeof(RectTransform));
            divider.transform.SetParent(parent, false);
            divider.transform.SetSiblingIndex(bar.transform.GetSiblingIndex() + 1);
            Image line = divider.AddComponent<Image>();
            line.color = new UnityEngine.Color(0.6f, 0.6f, 0.6f, 0.5f);
            LayoutElement lineLayout = divider.AddComponent<LayoutElement>();
            lineLayout.minHeight = 1f;
            lineLayout.preferredHeight = 1f;

            return bar.transform;
        }

        private static Transform ListRoot(RemoteWorkTerminalSidescreen screen)
        {
            ScrollRect scroll = screen.rowContainer.GetComponentInParent<ScrollRect>();
            return scroll != null ? scroll.transform : screen.rowContainer.transform;
        }

        /// <summary>原版的说明文字（「为这台控制器选择一个远程作业坞目标。」），拿来当分区标题 / 灰字说明。</summary>
        private static LocText FindCaption(RemoteWorkTerminalSidescreen screen, Transform bar)
        {
            Transform rows = screen.rowContainer.transform;
            return screen.GetComponentsInChildren<LocText>(true).FirstOrDefault(t =>
                !t.transform.IsChildOf(rows) && (bar == null || !t.transform.IsChildOf(bar)));
        }

        private static void SetModeButton(GameObject btn, string text, bool selected, string tooltip, System.Action onClick)
        {
            LocText label = btn.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
            label.text = text;
            label.ApplySettings();
            SetTooltip(btn, tooltip);
            MultiToggle toggle = btn.GetComponent<MultiToggle>();
            toggle.ChangeState(selected ? 1 : 0);
            toggle.onClick = onClick;
            toggle.onDoubleClick = null;
        }

        // ---- 作业坞行 ----

        private static void SetRow(RemoteWorkTerminalSidescreen screen, int idx, string text, bool selected,
            string tooltip, System.Action onClick, Func<bool> onDoubleClick)
        {
            RectTransform container = screen.rowContainer;
            GameObject row = idx >= container.childCount
                ? Util.KInstantiateUI(screen.rowPrefab, container.gameObject, force_active: true)
                : container.GetChild(idx).gameObject;

            HideIcon(row);
            LayoutElement le = row.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.minHeight = DockRowHeight;
                le.preferredHeight = DockRowHeight;
            }

            LocText label = row.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
            label.text = text;
            label.ApplySettings();
            SetTooltip(row, tooltip);

            MultiToggle toggle = row.GetComponent<MultiToggle>();
            toggle.ChangeState(selected ? 1 : 0);
            toggle.onClick = onClick ?? (() => { });
            toggle.onDoubleClick = onDoubleClick;

            if (!row.activeSelf)
            {
                row.SetActive(true);
            }
        }

        private static void HideIcon(GameObject row)
        {
            Image icon = row.GetComponent<HierarchyReferences>().GetReference<Image>("icon");
            if (icon != null && icon.gameObject != row)
            {
                icon.gameObject.SetActive(false);
            }
        }

        private static void SetTooltip(GameObject row, string tooltip)
        {
            ToolTip tip = row.GetComponentsInChildren<ToolTip>(true).FirstOrDefault();
            if (tip != null)
            {
                tip.SetSimpleTooltip(tooltip);
                tip.enabled = !string.IsNullOrEmpty(tooltip);
            }
        }

        private static void Focus(RemoteWorkerDock dock)
        {
            if (dock != null)
            {
                GameUtil.FocusCamera(dock.transform.GetPosition());
            }
        }

        private static string StateTooltip(DockPool.Entry e)
        {
            string state;
            switch (e.State)
            {
                case DockState.Idle: state = MdcStrings.UI.BADGE_IDLE; break;
                case DockState.Working: state = MdcStrings.UI.BADGE_WORKING; break;
                case DockState.Maintenance: state = MdcStrings.UI.BADGE_MAINTENANCE; break;
                case DockState.Busy: state = MdcStrings.UI.BADGE_BUSY; break;
                case DockState.NoWorker: state = MdcStrings.UI.BADGE_NO_WORKER; break;
                default: state = MdcStrings.UI.BADGE_DISABLED; break;
            }
            return ((string)MdcStrings.UI.TIP_STATE).Replace("{State}", state);
        }

        /// <summary>第一次打开侧边栏时把界面层级写进日志，方便以后调布局。</summary>
        private static void LogHierarchyOnce(RemoteWorkTerminalSidescreen screen)
        {
            if (hierarchyLogged)
            {
                return;
            }
            hierarchyLogged = true;
            StringBuilder sb = new StringBuilder("[MultiDockController] side screen hierarchy:\n");
            Dump(screen.transform, 0, sb);
            Debug.Log(sb.ToString());
        }

        private static void Dump(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 6)
            {
                return;
            }
            sb.Append(' ', depth * 2).Append(t.name).Append(" [");
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c != null && !(c is Transform))
                {
                    sb.Append(c.GetType().Name).Append(' ');
                }
            }
            RectTransform rt = t as RectTransform;
            if (rt != null)
            {
                sb.Append("size=").Append(rt.rect.size);
            }
            sb.Append("]\n");
            for (int i = 0; i < t.childCount && i < 12; i++)
            {
                Dump(t.GetChild(i), depth + 1, sb);
            }
        }
    }
}
