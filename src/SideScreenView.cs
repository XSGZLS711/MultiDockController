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
    /// 远程控制器侧边栏（第三版，issue #1）。沿用原版的行 prefab，不自己画图。
    ///
    ///   ┌ 状态区（两种模式都有，不可点）────────┐
    ///   │ 正在使用：炼钢1                       │
    ///   │ 挖掘 · 优先级 7                       │
    ///   │ 模式：自动 · 本星球 5 个作业坞        │
    ///   └──────────────────────────────────────┘
    ///   本星球的作业坞（勾选要使用的）          ← 仅指定模式
    ///   [√] 炼钢1   空闲                        ← 彩色状态标签，实时更新
    ///
    /// 模式切换不在这里，在详情面板右下角的建筑按钮（MultiDockControllerComponent.OnRefreshUserMenu）。
    /// </summary>
    internal static class SideScreenView
    {
        private static readonly AccessTools.FieldRef<RemoteWorkTerminalSidescreen, RemoteWorkTerminal> TargetTerminal =
            AccessTools.FieldRefAccess<RemoteWorkTerminalSidescreen, RemoteWorkTerminal>("targetTerminal");

        private const string StatusCardName = "MDC_StatusCard";
        private const float StatusCardMinHeight = 56f;
        /// <summary>状态区左右留白 + 图标宽度，算文字可用宽度时扣掉。</summary>
        private const float StatusCardChrome = 72f;
        private const float FallbackPanelWidth = 300f;
        /// <summary>坞名 / 任务名超过这么多字就截断加「…」，完整文字在悬停提示里。</summary>
        private const int MaxNameChars = 16;

        private const string ColorIdle = "#5fae5f";
        private const string ColorWorking = "#4a90d9";
        private const string ColorMaintenance = "#c9a227";
        private const string ColorBusy = "#e0803a";
        private const string ColorOff = "#9a9a9a";
        private const string ColorDim = "#7a7a7a";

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

            string statusText = "<b>" + snap.StatusTitle + "</b>"
                + (string.IsNullOrEmpty(snap.StatusDetail) ? "" : "\n" + snap.StatusDetail)
                + "\n<color=" + ColorDim + "><size=85%>" + snap.ModeLine + "</size></color>";
            // 悬停提示里放完整文字（名字被截断时也能看全）。
            string statusTooltip = snap.StatusTitleFull
                + (string.IsNullOrEmpty(snap.StatusDetailFull) ? "" : "\n" + snap.StatusDetailFull)
                + "\n" + snap.ModeLine + "\n\n" + MdcStrings.CONTROLLER_STATUS.TOOLTIP;
            Sprite terminalIcon = Def.GetUISprite(terminal.gameObject)?.first;

            GameObject card = EnsureStatusCard(screen);
            LocText caption = FindCaption(screen, card);
            int idx = 0;
            if (card != null)
            {
                FillRow(card, statusText, terminalIcon, false, statusTooltip, null, null);
                FitStatusCard(screen, card);
            }
            else
            {
                // 找不到放状态区的位置时退回：状态作为列表第一行。
                GameObject statusRow = GetRow(screen, idx++);
                FillRow(statusRow, statusText, terminalIcon, false, statusTooltip, null, null);
                FitStatusCard(screen, statusRow);
            }

            if (caption != null)
            {
                caption.gameObject.SetActive(owner.restrictToSelected);
                Transform captionBlock = caption.transform.parent;
                if (captionBlock != null && captionBlock != screen.transform)
                {
                    captionBlock.gameObject.SetActive(owner.restrictToSelected);
                }
                caption.text = "<b>" + MdcStrings.UI.LIST_HEADER + "</b>";
            }

            if (owner.restrictToSelected)
            {
                foreach (DockPool.Entry entry in snap.Entries)
                {
                    RemoteWorkerDock dock = entry.Dock;
                    string label = (entry.Checked ? "[√]  " : "[    ]  ")
                        + Shorten(UI.StripLinkFormatting(dock.GetProperName())) + "  " + Badge(entry);
                    string tooltip = StateTooltip(entry) + "\n" + MdcStrings.UI.TIP_CLICK_TOGGLE;
                    FillRow(GetRow(screen, idx++), label, Def.GetUISprite(dock.gameObject)?.first, entry.Checked, tooltip,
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

        // ---- 状态区 ----

        /// <summary>
        /// 在侧边栏最外层的纵向布局里、原版说明文字（HeaderContainer）前面插一块状态区。只建一次。
        /// 原版层级（Player.log 里记的）：
        ///   RemoteWorkTerminalSideScreen [VerticalLayoutGroup]
        ///     HeaderContainer / Header [LocText]   ← 说明文字
        ///     ValidContent / Contents / ContentScrollRect / RowContainer / Rows ← 列表
        /// </summary>
        private static GameObject EnsureStatusCard(RemoteWorkTerminalSidescreen screen)
        {
            Transform root = screen.transform;
            if (root.GetComponent<VerticalLayoutGroup>() == null)
            {
                return null;
            }
            Transform existing = root.Find(StatusCardName);
            if (existing != null)
            {
                return existing.gameObject;
            }

            // 插在「说明文字所在的那一块」或「列表所在的那一块」前面，取更靠前的。
            int insertAt = TopLevelIndex(root, ListRoot(screen));
            LocText caption = FindCaption(screen, null);
            if (caption != null)
            {
                int captionAt = TopLevelIndex(root, caption.transform);
                if (captionAt >= 0 && (insertAt < 0 || captionAt < insertAt))
                {
                    insertAt = captionAt;
                }
            }
            if (insertAt < 0)
            {
                insertAt = 0;
            }

            GameObject card = Util.KInstantiateUI(screen.rowPrefab, root.gameObject, force_active: true);
            card.name = StatusCardName;
            card.transform.SetSiblingIndex(insertAt);
            LayoutElement le = card.GetComponent<LayoutElement>() ?? card.AddComponent<LayoutElement>();
            le.minHeight = StatusCardMinHeight;
            le.preferredHeight = StatusCardMinHeight;
            le.flexibleHeight = 0f;
            // 状态区只显示，不响应点击和悬停高亮。
            MultiToggle toggle = card.GetComponent<MultiToggle>();
            if (toggle != null)
            {
                toggle.enabled = false;
            }
            return card;
        }

        /// <summary>
        /// 状态区文字自动换行、不出框：文字列吃满剩余宽度，按换行后的实际高度撑高整块。
        /// （原版行 prefab 的文字列固定 150 宽、整行固定 50 高，长文字会溢出边框。）
        /// </summary>
        private static void FitStatusCard(RemoteWorkTerminalSidescreen screen, GameObject card)
        {
            LocText label = card.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            LayoutElement labelLayout = label.GetComponent<LayoutElement>();

            float panelWidth = ((RectTransform)screen.transform).rect.width;
            if (panelWidth <= 1f)
            {
                panelWidth = FallbackPanelWidth;
            }
            float textWidth = Mathf.Max(80f, panelWidth - StatusCardChrome);
            float textHeight = label.GetPreferredValues(label.text, textWidth, 0f).y;

            if (labelLayout != null)
            {
                labelLayout.minWidth = 0f;
                labelLayout.preferredWidth = textWidth;
                labelLayout.flexibleWidth = 1f;
                labelLayout.minHeight = textHeight;
                labelLayout.preferredHeight = textHeight;
            }
            LayoutElement cardLayout = card.GetComponent<LayoutElement>();
            if (cardLayout != null)
            {
                float height = Mathf.Max(StatusCardMinHeight, textHeight + 16f);
                cardLayout.minHeight = height;
                cardLayout.preferredHeight = height;
            }
        }

        /// <summary>太长的名字截断加「…」。</summary>
        public static string Shorten(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= MaxNameChars)
            {
                return text;
            }
            return text.Substring(0, MaxNameChars - 1) + "…";
        }

        /// <summary>t 所在的、root 的直接子节点的序号；不在 root 下返回 -1。</summary>
        private static int TopLevelIndex(Transform root, Transform t)
        {
            while (t != null && t.parent != root)
            {
                t = t.parent;
            }
            return t == null ? -1 : t.GetSiblingIndex();
        }

        private static Transform ListRoot(RemoteWorkTerminalSidescreen screen)
        {
            ScrollRect scroll = screen.rowContainer.GetComponentInParent<ScrollRect>();
            return scroll != null ? scroll.transform : screen.rowContainer.transform;
        }

        /// <summary>原版的说明文字（「为这台控制器选择一个远程作业坞目标。」），指定模式下当列表标题用。</summary>
        private static LocText FindCaption(RemoteWorkTerminalSidescreen screen, GameObject card)
        {
            Transform rows = screen.rowContainer.transform;
            return screen.GetComponentsInChildren<LocText>(true).FirstOrDefault(t =>
                !t.transform.IsChildOf(rows) && (card == null || !t.transform.IsChildOf(card.transform)));
        }

        // ---- 行 ----

        private static GameObject GetRow(RemoteWorkTerminalSidescreen screen, int idx)
        {
            RectTransform container = screen.rowContainer;
            return idx >= container.childCount
                ? Util.KInstantiateUI(screen.rowPrefab, container.gameObject, force_active: true)
                : container.GetChild(idx).gameObject;
        }

        /// <summary>照原版 RemoteWorkTerminalSidescreen.SetRow 的写法填一行。</summary>
        private static void FillRow(GameObject row, string text, Sprite icon, bool selected, string tooltip,
            System.Action onClick, Func<bool> onDoubleClick)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            LocText label = refs.GetReference<LocText>("label");
            label.text = text;
            label.ApplySettings();
            Image image = refs.GetReference<Image>("icon");
            if (image != null)
            {
                image.gameObject.SetActive(true);
                image.sprite = icon;
                image.color = UnityEngine.Color.white;
            }

            ToolTip tip = row.GetComponentsInChildren<ToolTip>(true).FirstOrDefault();
            if (tip != null)
            {
                tip.SetSimpleTooltip(tooltip);
                tip.enabled = !string.IsNullOrEmpty(tooltip);
            }

            MultiToggle toggle = row.GetComponent<MultiToggle>();
            if (toggle != null)
            {
                toggle.ChangeState(selected ? 1 : 0);
                toggle.onClick = onClick ?? (() => { });
                toggle.onDoubleClick = onDoubleClick;
                toggle.play_sound_on_click = onClick != null;
            }

            if (!row.activeSelf)
            {
                row.SetActive(true);
            }
        }

        private static void Focus(RemoteWorkerDock dock)
        {
            if (dock != null)
            {
                GameUtil.FocusCamera(dock.transform.GetPosition());
            }
        }

        // ---- 状态标签（第一版的彩色标签） ----

        private static string Badge(DockPool.Entry e)
        {
            switch (e.State)
            {
                case DockState.Idle: return Paint(ColorIdle, MdcStrings.UI.BADGE_IDLE);
                case DockState.Working: return Paint(ColorWorking, MdcStrings.UI.BADGE_WORKING);
                case DockState.Maintenance: return Paint(ColorMaintenance, MdcStrings.UI.BADGE_MAINTENANCE);
                case DockState.Busy: return Paint(ColorBusy, MdcStrings.UI.BADGE_BUSY);
                case DockState.NoWorker: return Paint(ColorOff, MdcStrings.UI.BADGE_NO_WORKER);
                default: return Paint(ColorOff, MdcStrings.UI.BADGE_DISABLED);
            }
        }

        private static string Paint(string hex, string text) => "<color=" + hex + ">" + text + "</color>";

        private static string StateTooltip(DockPool.Entry e)
        {
            switch (e.State)
            {
                case DockState.Idle:
                    return e.HasWork
                        ? ((string)MdcStrings.UI.TIP_IDLE_WORK)
                            .Replace("{Task}", DockPool.TaskName(e.Best.chore))
                            .Replace("{Priority}", DockPool.PriorityText(e.Best.masterPriority))
                        : (string)MdcStrings.UI.TIP_IDLE;
                case DockState.Working: return MdcStrings.UI.TIP_WORKING;
                case DockState.Maintenance: return MdcStrings.UI.TIP_MAINTENANCE;
                case DockState.Busy: return MdcStrings.UI.TIP_BUSY;
                case DockState.NoWorker: return MdcStrings.UI.TIP_NO_WORKER;
                default: return MdcStrings.UI.TIP_DISABLED;
            }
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
