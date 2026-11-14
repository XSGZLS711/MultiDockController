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
        /// <summary>作业坞行：图标 + 滚动条 + 留白，算文字宽度时扣掉。</summary>
        private const float DockRowChrome = 88f;
        private const float DockRowMinHeight = 50f;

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
            openScreen = screen;
            MdcStrings.EnsureLanguage();
            LogHierarchyOnce(screen);
            DockPool.Snapshot snap = owner.SnapshotForUi();
            // 列表每次状态变化都整张重画，滚动位置会被冲回最上面：同一台控制器重画时记住位置，画完放回去。
            ScrollRect scroll = screen.rowContainer.GetComponentInParent<ScrollRect>();
            bool keepScroll = scroll != null && scroll.content != null && lastRendered == terminal;
            float scrollY = keepScroll ? scroll.content.anchoredPosition.y : 0f;
            lastRendered = terminal;

            string statusText = "<b>" + snap.StatusTitle + "</b>"
                + (string.IsNullOrEmpty(snap.StatusDetail) ? "" : "\n" + snap.StatusDetail)
                + (string.IsNullOrEmpty(snap.ModeLine) ? "" : "\n<color=" + ColorDim + "><size=85%>" + snap.ModeLine + "</size></color>");
            // 悬停提示里放完整文字（名字被截断时也能看全）。
            string statusTooltip = snap.StatusTitleFull
                + (string.IsNullOrEmpty(snap.StatusDetailFull) ? "" : "\n" + snap.StatusDetailFull)
                + (string.IsNullOrEmpty(snap.ModeLine) ? "" : "\n" + snap.ModeLine) + "\n\n" + MdcStrings.CONTROLLER_STATUS.TOOLTIP;
            // 状态区图标：正在用的坞的图标；没在用坞时用控制器图标。
            Sprite terminalIcon = terminal.CurrentDock != null
                ? Def.GetUISprite(terminal.CurrentDock.gameObject)?.first
                : Def.GetUISprite(terminal.gameObject)?.first;

            GameObject card = EnsureStatusCard(screen);
            LocText caption = FindCaption(screen, card);
            int idx = 0;
            if (card != null)
            {
                // 正在用某个坞时，点状态区就把镜头移到那个坞。
                RemoteWorkerDock currentDock = terminal.CurrentDock;
                FillRow(card, statusText, terminalIcon, false,
                    currentDock != null ? statusTooltip + "\n" + MdcStrings.UI.TIP_STATUS_CLICK : statusTooltip,
                    currentDock != null ? (System.Action)(() => Focus(currentDock)) : null, null);
                FitStatusCard(screen, card);
                UpdateProgressBar(screen, card, snap.Progress);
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
                caption.gameObject.SetActive(true);
                Transform captionBlock = caption.transform.parent;
                if (captionBlock != null && captionBlock != screen.transform)
                {
                    captionBlock.gameObject.SetActive(true);
                }
                bool multi = snap.Links.Count > 0;
                caption.text = "<b>" + (owner.restrictToSelected
                    ? (string)(multi ? MdcStrings.UI.LIST_HEADER_ALL : MdcStrings.UI.LIST_HEADER)
                    : ((string)(multi ? MdcStrings.UI.LIST_HEADER_AUTO_ALL : MdcStrings.UI.LIST_HEADER_AUTO))
                        .Replace("{Count}", snap.Entries.Count.ToString())) + "</b>";
            }

            // 两种模式都列出所有作业坞。#65：造了中继器的外星存在时按星球分组，每组前面一行标题（本星球在最前）。
            bool restrict = owner.restrictToSelected;
            bool grouped = snap.Links.Count > 0;
            int groupWorld = int.MinValue;
            if (grouped)
            {
                GroupHeader(screen, idx++, snap, owner, snap.HomeWorldId);
                groupWorld = snap.HomeWorldId;
            }
            foreach (DockPool.Entry entry in snap.Entries)
            {
                RemoteWorkerDock dock = entry.Dock;
                if (grouped && entry.WorldId != groupWorld)
                {
                    // 中间没有坞的外星（比如中继器离线）也要有标题。
                    foreach (CrossWorld.Link link in snap.Links)
                    {
                        if (link.WorldId > (groupWorld == snap.HomeWorldId ? int.MinValue : groupWorld) && link.WorldId <= entry.WorldId)
                        {
                            GroupHeader(screen, idx++, snap, owner, link.WorldId);
                        }
                    }
                    groupWorld = entry.WorldId;
                }
                if (grouped && owner.IsCollapsed(entry.WorldId))
                {
                    // 这颗星球折叠着：只有标题那一行。
                    continue;
                }
                bool dim = restrict && !entry.Checked;
                string name = Shorten(UI.StripLinkFormatting(dock.GetProperName()));
                string task = entry.HasTopTask
                    ? ((string)MdcStrings.UI.ROW_TASK)
                        .Replace("{Task}", Shorten(DockPool.TaskName(entry.TopTask.chore)))
                        .Replace("{Priority}", DockPool.PriorityText(entry.TopTask.masterPriority))
                    : (string)MdcStrings.UI.NO_TASK;
                string label = (dim ? "<color=" + ColorOff + ">" + name + "</color>" : name)
                    + "  <color=" + ColorDim + "><size=85%>" + task + "</size></color>"
                    + "\n" + Badge(entry);
                string tooltip = UI.StripLinkFormatting(dock.GetProperName()) + "\n" + StateTooltip(entry) + "\n"
                    + (restrict ? (string)MdcStrings.UI.TIP_CLICK_TOGGLE : (string)MdcStrings.UI.TIP_CLICK_FOCUS);
                System.Action onClick = restrict
                    ? (System.Action)(() => owner.ToggleChecked(dock))
                    : () => Focus(dock);
                GameObject row = GetRow(screen, idx++);
                // 本控制器正在用的那一行高亮。
                FillRow(row, label, Def.GetUISprite(dock.gameObject)?.first, entry.IsCurrent, tooltip, onClick,
                    () => { Focus(dock); return true; });
                // 指定模式：最左边一个勾选框（整行都能点，框只是显示）。
                RowDecor.Apply(row, restrict ? (entry.Checked ? RowDecor.Check.Checked : RowDecor.Check.Empty) : RowDecor.Check.None,
                    null, RowDecor.Arrow.None, false);
                FitHeight(screen, row, DockRowChrome + (restrict ? RowDecor.CheckChrome : 0f), DockRowMinHeight);
            }

            if (grouped)
            {
                // 排在最后一组坞后面的、没有坞可列的外星。
                foreach (CrossWorld.Link link in snap.Links)
                {
                    if (link.WorldId > (groupWorld == snap.HomeWorldId ? int.MinValue : groupWorld))
                    {
                        GroupHeader(screen, idx++, snap, owner, link.WorldId);
                    }
                }
            }

            for (int i = idx; i < screen.rowContainer.childCount; i++)
            {
                screen.rowContainer.GetChild(i).gameObject.SetActive(false);
            }
            if (keepScroll && scrollY > 1f)
            {
                PinScroll(scroll, scrollY);
            }
            else
            {
                pinnedScroll = null;
            }
            return true;
        }

        private static RemoteWorkTerminal lastRendered;
        private static RemoteWorkTerminalSidescreen openScreen;

        /// <summary>侧边栏正开着、显示的就是这台控制器时，原地重画一遍，返回 true。</summary>
        public static bool RenderOpen(RemoteWorkTerminal terminal)
        {
            if (openScreen == null || !openScreen.isActiveAndEnabled || TargetTerminal(openScreen) != terminal)
            {
                return false;
            }
            return Render(openScreen);
        }

        // ---- 重画时保持滚动位置 ----
        // 重画后布局要到这一帧画面出来之前才重排，重排的那一下列表会被拉回最上面，过一两帧才稳定。
        // 所以不是「画完放回去一次」，而是在每帧画面出来之前（布局排完之后）检查：被拉回顶上了就放回去，
        // 这样回到顶上的那一帧根本不会显示出来。玩家自己滚动（位置连续变化）就马上放手。

        private static ScrollRect pinnedScroll;
        private static float pinnedY;
        private static float pinnedUntil;
        private static bool pinHooked;
        private const float PinSeconds = 0.5f;

        private static void PinScroll(ScrollRect scroll, float y)
        {
            pinnedScroll = scroll;
            pinnedY = y;
            pinnedUntil = Time.unscaledTime + PinSeconds;
            if (!pinHooked)
            {
                pinHooked = true;
                // 布局重排也挂在这个事件上，而且挂得比我们早，所以轮到这里时已经排完了。
                Canvas.willRenderCanvases += HoldPinnedScroll;
            }
            HoldPinnedScroll();
        }

        private static void HoldPinnedScroll()
        {
            ScrollRect scroll = pinnedScroll;
            if (scroll == null)
            {
                return;
            }
            if (scroll.content == null || !scroll.isActiveAndEnabled || Time.unscaledTime > pinnedUntil)
            {
                pinnedScroll = null;
                return;
            }
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float max = scroll.content.rect.height - viewport.rect.height;
            float y = scroll.content.anchoredPosition.y;
            if (y >= 1f)
            {
                if (Mathf.Abs(y - Mathf.Min(pinnedY, Mathf.Max(max, 0f))) > 0.5f)
                {
                    // 不在顶上、也不在记下的位置：玩家自己在滚，放手。
                    pinnedScroll = null;
                }
                return;
            }
            if (max <= 1f)
            {
                // 内容还没排好（或者真的变短到不用滚了）：这一帧先不动，下一帧再看。
                return;
            }
            Vector2 p = scroll.content.anchoredPosition;
            p.y = Mathf.Min(pinnedY, max);
            scroll.content.anchoredPosition = p;
            scroll.velocity = Vector2.zero;
        }

        // ---- #65 星球分组标题 ----

        private const float GroupRowChrome = 64f;
        /// <summary>分组标题里的星球图标比坞的图标（原版 40）小一圈。</summary>
        private const float GroupIconSize = 28f;
        private const float RowIconSize = 40f;
        private const float GroupRowMinHeight = 30f;

        private static void GroupHeader(RemoteWorkTerminalSidescreen screen, int idx, DockPool.Snapshot snap,
            MultiDockControllerComponent owner, int worldId)
        {
            bool collapsed = owner.IsCollapsed(worldId);
            string world = Shorten(CrossWorld.WorldName(worldId));
            string text;
            string tooltip;
            if (worldId == snap.HomeWorldId)
            {
                text = "<b>" + ((string)MdcStrings.UI.GROUP_HOME).Replace("{World}", world) + "</b>";
                tooltip = MdcStrings.UI.TIP_GROUP_HOME;
            }
            else
            {
                CrossWorld.LinkState state = CrossWorld.LinkState.Offline;
                foreach (CrossWorld.Link link in snap.Links)
                {
                    if (link.WorldId == worldId)
                    {
                        state = link.State;
                    }
                }
                text = "<b>" + ((string)MdcStrings.UI.GROUP_REMOTE).Replace("{World}", world) + "</b>  " + LinkBadge(state);
                tooltip = ((string)MdcStrings.UI.TIP_GROUP_REMOTE).Replace("{Range}", LogicBroadcaster.RANGE.ToString());
            }
            if (collapsed)
            {
                // 折叠时的一行小字：这颗星球有几个坞、其中几个有活等着做。
                // （不数「在工作」的：一台控制器同时只能干一个活，那个数最多是 1，没意义。）
                int count = 0;
                int waiting = 0;
                foreach (DockPool.Entry e in snap.Entries)
                {
                    if (e.WorldId == worldId)
                    {
                        count++;
                        if (e.HasTopTask)
                        {
                            waiting++;
                        }
                    }
                }
                string summary = waiting > 0
                    ? ((string)MdcStrings.UI.GROUP_SUMMARY).Replace("{Tasks}", waiting.ToString())
                    : (string)MdcStrings.UI.GROUP_SUMMARY_NONE;
                text += "\n<color=" + ColorDim + "><size=85%>" + summary.Replace("{Count}", count.ToString()) + "</size></color>";
            }
            tooltip += "\n" + MdcStrings.UI.TIP_GROUP_CLICK;

            // 指定模式：标题上的勾选框管整颗星球（全勾 / 部分 / 没勾），点它不折叠。
            RowDecor.Check check = RowDecor.Check.None;
            System.Action onCheck = null;
            if (owner.restrictToSelected)
            {
                System.Collections.Generic.List<RemoteWorkerDock> docks = new System.Collections.Generic.List<RemoteWorkerDock>();
                int checkedCount = 0;
                foreach (DockPool.Entry e in snap.Entries)
                {
                    if (e.WorldId == worldId)
                    {
                        docks.Add(e.Dock);
                        if (e.Checked)
                        {
                            checkedCount++;
                        }
                    }
                }
                if (docks.Count > 0)
                {
                    bool all = checkedCount == docks.Count;
                    check = all ? RowDecor.Check.Checked : checkedCount > 0 ? RowDecor.Check.Partial : RowDecor.Check.Empty;
                    onCheck = () => owner.SetChecked(docks, !all);
                    tooltip += "\n" + MdcStrings.UI.TIP_GROUP_CHECK;
                }
            }

            GameObject row = GetRow(screen, idx);
            FillRow(row, text, CrossWorld.WorldIcon(worldId), false, tooltip, () => owner.ToggleCollapsed(worldId), null, GroupIconSize);
            RowDecor.Apply(row, check, onCheck, collapsed ? RowDecor.Arrow.Right : RowDecor.Arrow.Down, true);
            FitHeight(screen, row, GroupRowChrome + RowDecor.ArrowChrome + (check != RowDecor.Check.None ? RowDecor.CheckChrome : 0f),
                GroupRowMinHeight);
        }

        private static string LinkBadge(CrossWorld.LinkState state)
        {
            switch (state)
            {
                case CrossWorld.LinkState.Online: return Tag("#5fae5f55", "#1f5a1f", MdcStrings.UI.LINK_ONLINE);
                case CrossWorld.LinkState.NoSky: return Tag("#e0803a55", "#7a3a0a", MdcStrings.UI.LINK_NO_SKY);
                case CrossWorld.LinkState.OutOfRange: return Tag("#e0803a55", "#7a3a0a", MdcStrings.UI.LINK_OUT_OF_RANGE);
                default: return Tag("#9a9a9a44", "#555555", MdcStrings.UI.LINK_OFFLINE);
            }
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
            FitHeight(screen, card, StatusCardChrome, StatusCardMinHeight);
        }

        /// <summary>文字栏吃满剩余宽度并换行，整行按文字高度撑开（不低于 minHeight）。</summary>
        private static void FitHeight(RemoteWorkTerminalSidescreen screen, GameObject card, float chrome, float minHeight)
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
            float textWidth = Mathf.Max(80f, panelWidth - chrome);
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
                float height = Mathf.Max(minHeight, textHeight + 12f);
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
            System.Action onClick, Func<bool> onDoubleClick, float iconSize = RowIconSize)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            LocText label = refs.GetReference<LocText>("label");
            label.text = text;
            label.ApplySettings();
            Image image = refs.GetReference<Image>("icon");
            if (image != null)
            {
                // 分组标题没有图标（#65）。
                image.gameObject.SetActive(icon != null);
                image.sprite = icon;
                image.preserveAspect = true;
                LayoutElement iconLayout = image.GetComponent<LayoutElement>();
                if (iconLayout != null)
                {
                    iconLayout.minWidth = iconSize;
                    iconLayout.preferredWidth = iconSize;
                    iconLayout.minHeight = iconSize;
                    iconLayout.preferredHeight = iconSize;
                }
                image.color = UnityEngine.Color.white;
            }

            ToolTip tip = row.GetComponentsInChildren<ToolTip>(true).FirstOrDefault();
            if (tip != null)
            {
                tip.SetSimpleTooltip(tooltip);
                tip.enabled = !string.IsNullOrEmpty(tooltip);
            }

            // 行是复用的：先把勾选框、箭头、底色清掉，要的行自己再设。
            RowDecor.Apply(row, RowDecor.Check.None, null, RowDecor.Arrow.None, false);

            MultiToggle toggle = row.GetComponent<MultiToggle>();
            if (toggle != null)
            {
                // 不能点的行（状态区、分组标题）不响应悬停和点击；行是复用的，所以每次都设。
                toggle.enabled = onClick != null;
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

        /// <summary>浅色底 + 深色字的小标签（TextMeshPro 的 mark 标签画底色）。</summary>
        private static string Badge(DockPool.Entry e)
        {
            switch (e.State)
            {
                case DockState.Idle: return Tag("#5fae5f55", "#1f5a1f", MdcStrings.UI.BADGE_IDLE);
                case DockState.Working: return Tag("#4a90d955", "#1d4f8a", MdcStrings.UI.BADGE_WORKING);
                case DockState.Maintenance: return Tag("#e0b83a66", "#6b5200", MdcStrings.UI.BADGE_MAINTENANCE);
                case DockState.Busy: return Tag("#e0803a55", "#7a3a0a", MdcStrings.UI.BADGE_BUSY);
                case DockState.NoWorker: return Tag("#9a9a9a44", "#555555", MdcStrings.UI.BADGE_NO_WORKER);
                default: return Tag("#9a9a9a44", "#555555", MdcStrings.UI.BADGE_DISABLED);
            }
        }

        private static string Tag(string background, string foreground, string text)
        {
            return "<size=85%><mark=" + background + "><color=" + foreground + "> " + text + " </color></mark></size>";
        }

        // ---- 状态区下面的细进度条 ----

        private const string ProgressName = "MDC_Progress";

        private static void UpdateProgressBar(RemoteWorkTerminalSidescreen screen, GameObject card, float progress)
        {
            Transform root = card.transform.parent;
            Transform bar = root.Find(ProgressName);
            if (bar == null)
            {
                GameObject go = new GameObject(ProgressName, typeof(RectTransform));
                go.transform.SetParent(root, false);
                Image background = go.AddComponent<Image>();
                background.color = new UnityEngine.Color(0.75f, 0.75f, 0.75f, 0.6f);
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.minHeight = 4f;
                le.preferredHeight = 4f;
                GameObject fill = new GameObject("Fill", typeof(RectTransform));
                fill.transform.SetParent(go.transform, false);
                Image fillImage = fill.AddComponent<Image>();
                fillImage.color = new UnityEngine.Color(0.29f, 0.56f, 0.85f, 1f);
                RectTransform rt = (RectTransform)fill.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(0f, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                bar = go.transform;
            }
            bar.SetSiblingIndex(card.transform.GetSiblingIndex() + 1);
            bool show = progress >= 0f;
            bar.gameObject.SetActive(show);
            if (show)
            {
                RectTransform fillRect = (RectTransform)bar.Find("Fill");
                fillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }
        }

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
