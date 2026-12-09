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
    ///   └──────────────────────────────────────┘
    ///   本星球的作业坞（2 / 5）                 ← 指定模式：勾了几个 / 一共几个；自动模式只写总数
    ///   ☑ 炼钢1   空闲                          ← 彩色状态标签，实时更新
    ///
    /// 模式切换不在这里，在详情面板右下角的建筑按钮（MultiDockControllerComponent.OnRefreshUserMenu）。
    /// </summary>
    internal static class SideScreenView
    {
        /// <summary>#93：游戏改名后为 null，这时面板交回原版（原版列表照常能用）。</summary>
        private static readonly AccessTools.FieldRef<RemoteWorkTerminalSidescreen, RemoteWorkTerminal> TargetTerminalRef =
            SafeAccess.Field<RemoteWorkTerminalSidescreen, RemoteWorkTerminal>("targetTerminal", "controller panel");

        private static RemoteWorkTerminal TargetTerminal(RemoteWorkTerminalSidescreen screen)
        {
            return TargetTerminalRef != null && screen != null ? TargetTerminalRef(screen) : null;
        }

        private const string StatusCardName = "MDC_StatusCard";
        /// <summary>包着状态区（和它下面的进度条）的一层，只负责左右留白，让状态区和下面列表里的卡片左右对齐。</summary>
        private const string StatusWrapName = "MDC_StatusWrap";
        /// <summary>左右留白的初始值（列表还没排过版、量不出来时用）；排过版后按列表的实际位置量。</summary>
        private const int StatusInsetLeft = 8;
        private const int StatusInsetRight = 23;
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
            ScrollRect scroll = FixScrollContent(screen);
            if (lastRendered != terminal)
            {
                // 换了一台控制器：列表从最上面开始看。同一台控制器重画时不碰滚动位置。
                lastRendered = terminal;
                ScrollToTop(scroll);
            }

            // 优先级：有原版的优先级图标就画在状态区右边，文字里不再写「优先级 N」；拿不到图标时照旧写字。
            Sprite priorityArt = snap.HasStatusPriority ? PriorityArt.For(snap.StatusPriority) : null;
            string statusDetail = priorityArt != null ? snap.StatusDetailShort : snap.StatusDetail;
            string statusText = "<b>" + snap.StatusTitle + "</b>"
                + (string.IsNullOrEmpty(statusDetail) ? "" : "\n" + statusDetail);
            // 悬停提示里放完整文字（名字被截断时也能看全）。
            string statusTooltip = snap.StatusTitleFull
                + (string.IsNullOrEmpty(snap.StatusDetailFull) ? "" : "\n" + snap.StatusDetailFull)
                + "\n\n" + MdcStrings.CONTROLLER_STATUS.TOOLTIP;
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
                float inset = AlignStatusCard(screen, card);
                SetRow(screen, card, new RowSpec
                {
                    Text = statusText,
                    Icon = terminalIcon,
                    Tooltip = currentDock != null ? statusTooltip + "\n" + MdcStrings.UI.TIP_STATUS_CLICK : statusTooltip,
                    OnClick = currentDock != null ? (System.Action)(() => Focus(currentDock)) : null,
                    Badge = priorityArt,
                    Chrome = StatusCardChrome + inset + (priorityArt != null ? RowDecor.BadgeChrome : 0f),
                    MinHeight = StatusCardMinHeight,
                });
                UpdateProgressBar(screen, card, snap.Progress);
                RenderAgentCard(screen, card, terminal);
            }
            else
            {
                // 找不到放状态区的位置时退回：状态作为列表第一行。
                GameObject statusRow = GetRow(screen, idx++);
                SetRow(screen, statusRow, new RowSpec
                {
                    Text = statusText,
                    Icon = terminalIcon,
                    Tooltip = statusTooltip,
                    Badge = priorityArt,
                    Chrome = StatusCardChrome + (priorityArt != null ? RowDecor.BadgeChrome : 0f),
                    MinHeight = StatusCardMinHeight,
                });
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
                // 指定模式：标题后面是「勾了几个 / 一共几个」（以前这个数写在上面状态区的最后一行）。
                int checkedCount = 0;
                foreach (DockPool.Entry e in snap.Entries)
                {
                    if (e.Checked)
                    {
                        checkedCount++;
                    }
                }
                string captionText = "<b>" + ((string)(owner.restrictToSelected
                        ? (multi ? MdcStrings.UI.LIST_HEADER_ALL : MdcStrings.UI.LIST_HEADER)
                        : (multi ? MdcStrings.UI.LIST_HEADER_AUTO_ALL : MdcStrings.UI.LIST_HEADER_AUTO)))
                    .Replace("{Checked}", checkedCount.ToString())
                    .Replace("{Count}", snap.Entries.Count.ToString()) + "</b>";
                if (caption.text != captionText)
                {
                    caption.text = captionText;
                }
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
                if (dock == null)
                {
                    // #93：这一秒里刚被拆掉的坞，下一秒的列表里就没有了。
                    continue;
                }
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
                // 第一行名字；第二行状态标签 + 等着做的活。活的优先级用游戏里的数字图标画在行的右边
                // （拿不到图标时照旧把数字写在活的名字后面）。
                Sprite rowPriority = entry.HasTopTask ? PriorityArt.For(entry.TopTask.masterPriority) : null;
                string task = !entry.HasTopTask
                    ? "<color=" + ColorDim + ">" + MdcStrings.UI.NO_TASK + "</color>"
                    : "<color=" + ColorWork + ">" + (rowPriority != null
                        ? Shorten(DockPool.TaskName(entry.TopTask.chore))
                        : ((string)MdcStrings.UI.ROW_TASK)
                            .Replace("{Task}", Shorten(DockPool.TaskName(entry.TopTask.chore)))
                            .Replace("{Priority}", DockPool.PriorityText(entry.TopTask.masterPriority))) + "</color>";
                string label = (dim ? "<color=" + ColorOff + ">" + name + "</color>" : name)
                    + "\n" + Badge(entry) + " <size=85%>" + task + "</size>";
                string tooltip = UI.StripLinkFormatting(dock.GetProperName()) + "\n" + StateTooltip(entry) + "\n"
                    + (restrict ? (string)MdcStrings.UI.TIP_CLICK_TOGGLE : (string)MdcStrings.UI.TIP_CLICK_FOCUS);
                System.Action onClick = restrict
                    ? (System.Action)(() => owner.ToggleChecked(dock))
                    : () => Focus(dock);
                SetRow(screen, GetRow(screen, idx++), new RowSpec
                {
                    Text = label,
                    Icon = Def.GetUISprite(dock.gameObject)?.first,
                    // 本控制器正在用的那一行高亮。
                    Selected = entry.IsCurrent,
                    Tooltip = tooltip,
                    OnClick = onClick,
                    OnDoubleClick = () => { Focus(dock); return true; },
                    // 指定模式：最左边一个勾选框（整行都能点，框只是显示）。
                    Check = restrict ? (entry.Checked ? RowDecor.Check.Checked : RowDecor.Check.Empty) : RowDecor.Check.None,
                    Badge = rowPriority,
                    // 分了组时，坞往右缩一点，看得出是星球下面的。
                    Indent = grouped ? RowDecor.IndentWidth : 0f,
                    Chrome = DockRowChrome + (restrict ? RowDecor.CheckChrome : 0f) + (rowPriority != null ? RowDecor.BadgeChrome : 0f)
                        + (grouped ? RowDecor.IndentChrome : 0f),
                    MinHeight = DockRowMinHeight,
                });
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
                GameObject extra = screen.rowContainer.GetChild(i).gameObject;
                if (extra.activeSelf)
                {
                    extra.SetActive(false);
                }
            }
            AlignPanelTop(screen, scroll);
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

        // ---- 列表的滚动结构 ----
        // 原版这块界面是这样搭的（层级见 EnsureStatusCard 上面的注释）：
        //   ContentScrollRect [KScrollRect]            ← 滚动框
        //     RowContainer    [VerticalLayoutGroup]    ← 竖排布局
        //       Rows          [VerticalLayoutGroup]    ← 一行行作业坞；滚动框滚的就是它（content）
        // 滚动 = 改 Rows 的位置。可 Rows 同时归 RowContainer 的竖排布局管，而竖排布局每次排版都会把自己的
        // 子节点重新摆一遍（LayoutGroup.SetChildAlongAxisWithScale 里直接写 anchoredPosition），摆的位置永远是
        // 「最上面」。所以列表里任何一行变了（字、图标、高度、显隐）或列表区域的高度变了，Unity 一排版，
        // 滚动位置就被冲回顶上。两个组件在抢同一个位置，这是结构问题，补位置补不干净。
        //
        // 改成 Unity 滚动列表的标准搭法：滚动框改滚 RowContainer，RowContainer 用 ContentSizeFitter 让自己
        // 跟内容一样高。RowContainer 的上一级是滚动框，滚动框不摆子节点的位置；ContentSizeFitter 只改高度不改
        // 位置。Rows 还是由 RowContainer 排在它里面，但 Rows 的位置已经和滚动无关了。这样排版和滚动各管各的，
        // 再怎么重新排版也动不到滚动位置。每个侧边栏只改一次。

        /// <summary>把列表改成「滚动的那一层不归布局管」的结构（只做一次），返回滚动框。</summary>
        private static ScrollRect FixScrollContent(RemoteWorkTerminalSidescreen screen)
        {
            ScrollRect scroll = screen.rowContainer.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null)
            {
                return scroll;
            }
            RectTransform content = scroll.content;
            RectTransform holder = content.parent as RectTransform;
            LayoutGroup group = holder != null ? holder.GetComponent<LayoutGroup>() : null;
            if (group == null)
            {
                // 滚动的那一层上面没有布局在管它：结构本来就是对的（或者已经改过了）。
                return scroll;
            }
            RectTransform outer = holder.parent as RectTransform;
            if (outer == null || outer.GetComponent<LayoutGroup>() != null || !holder.IsChildOf(scroll.transform))
            {
                // 和上面注释里的层级对不上（游戏更新改了界面？）：不乱动，记一笔。
                Debug.LogWarning("[MultiDockController] list scroll: unexpected layout, left as is. " + Describe(scroll, content, holder, group));
                return scroll;
            }
            string before = Describe(scroll, content, holder, group);

            // RowContainer 顶边贴着滚动框的顶边，往下长（横向的设置原样不动）。
            Vector2 v = holder.anchorMin;
            v.y = 1f;
            holder.anchorMin = v;
            v = holder.anchorMax;
            v.y = 1f;
            holder.anchorMax = v;
            v = holder.pivot;
            v.y = 1f;
            holder.pivot = v;
            v = holder.anchoredPosition;
            v.y = 0f;
            holder.anchoredPosition = v;
            // 它身上原有的 LayoutElement 以前没人读（上一级不是布局组）；现在 ContentSizeFitter 会读，
            // 所以高度交回给竖排布局按内容算，不让写死的数盖过去。
            LayoutElement holderLayout = holder.GetComponent<LayoutElement>();
            if (holderLayout != null)
            {
                holderLayout.minHeight = -1f;
                holderLayout.preferredHeight = -1f;
            }
            ContentSizeFitter fitter = holder.GetComponent<ContentSizeFitter>() ?? holder.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = holder;
            scroll.velocity = Vector2.zero;
            LayoutRebuilder.MarkLayoutForRebuild(holder);
            Debug.Log("[MultiDockController] list scroll: " + before + " -> content=" + holder.name + " + ContentSizeFitter");
            return scroll;
        }

        private static string Describe(ScrollRect scroll, RectTransform content, RectTransform holder, LayoutGroup group)
        {
            HorizontalOrVerticalLayoutGroup hv = group as HorizontalOrVerticalLayoutGroup;
            LayoutElement le = holder.GetComponent<LayoutElement>();
            return "content=" + content.name + " under " + holder.name + " [" + group.GetType().Name
                + (hv != null ? " controlH=" + hv.childControlHeight + " expandH=" + hv.childForceExpandHeight : "")
                + " padding=" + group.padding.top + "/" + group.padding.bottom + "]"
                + " holder anchors=" + holder.anchorMin + ".." + holder.anchorMax + " pivot=" + holder.pivot
                + " pos=" + holder.anchoredPosition + " sizeDelta=" + holder.sizeDelta
                + (le != null ? " le=" + le.minHeight + "/" + le.preferredHeight + "/" + le.flexibleHeight : "")
                + " viewport=" + (scroll.viewport != null ? scroll.viewport.name : "(self)")
                + " movement=" + scroll.movementType;
        }

        private static void ScrollToTop(ScrollRect scroll)
        {
            if (scroll == null || scroll.content == null)
            {
                return;
            }
            Vector2 p = scroll.content.anchoredPosition;
            if (p.y != 0f)
            {
                p.y = 0f;
                scroll.content.anchoredPosition = p;
            }
            scroll.velocity = Vector2.zero;
        }

        // ---- #65 星球分组标题 ----

        private const float GroupRowChrome = 64f;
        /// <summary>分组标题里的星球图标比坞的图标（原版 40）小一圈。</summary>
        private const float GroupIconSize = 28f;
        private const float RowIconSize = 40f;
        private const float GroupRowMinHeight = 38f;
        /// <summary>等着做的活的名字用的蓝色。</summary>
        private const string ColorWork = "#2f6fb5";

        private static void GroupHeader(RemoteWorkTerminalSidescreen screen, int idx, DockPool.Snapshot snap,
            MultiDockControllerComponent owner, int worldId)
        {
            bool collapsed = owner.IsCollapsed(worldId);
            string world = Shorten(CrossWorld.WorldName(worldId));
            string tooltip;
            // 外星：中转站的状态不写在名字后面了，画成星球图标右下角的一个小圆点（绿 = 在线），文字放进悬停提示。
            bool remote = worldId != snap.HomeWorldId;
            CrossWorld.LinkState state = CrossWorld.LinkState.Online;
            UnityEngine.Color? dot = null;
            if (!remote)
            {
                tooltip = MdcStrings.UI.TIP_GROUP_HOME;
            }
            else
            {
                state = CrossWorld.LinkState.Offline;
                foreach (CrossWorld.Link link in snap.Links)
                {
                    if (link.WorldId == worldId)
                    {
                        state = link.State;
                    }
                }
                dot = LinkColor(state);
                // 悬停：先一句中转站状态（解释那个圆点），再一句饿得更快；中转站的要求写在它自己的介绍里。
                // #90：大肥鱼关掉时不提她（#102 起每台控制器自己开关）。
                HologramOperator agent = owner.GetComponent<HologramOperator>();
                tooltip = agent != null && agent.AgentOn ? LinkText(state) + "\n" + MdcStrings.UI.TIP_GROUP_REMOTE : LinkText(state);
            }

            // 标题只有一行：星球名在左，右边一个小标签写「有活的 / 一共」（原版储物箱筛选列表的样子）。
            // 折叠和展开显示的内容一样，所以行高不变。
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
            string side;
            if (remote && state != CrossWorld.LinkState.Online)
            {
                // 连不上的外星没有坞可列，标签直接写原因。
                side = state == CrossWorld.LinkState.Offline
                    ? Tag("#9a9a9a44", "#555555", LinkText(state))
                    : Tag("#e0803a55", "#7a3a0a", LinkText(state));
            }
            else if (count == 0)
            {
                side = Tag("#9a9a9a44", "#555555", MdcStrings.UI.GROUP_EMPTY);
            }
            else if (waiting > 0)
            {
                side = Tag("#4a90d955", "#1d4f8a", ((string)MdcStrings.UI.GROUP_WAITING)
                    .Replace("{Tasks}", waiting.ToString()).Replace("{Count}", count.ToString()));
            }
            else
            {
                side = Tag("#9a9a9a44", "#555555", ((string)MdcStrings.UI.GROUP_COUNT).Replace("{Count}", count.ToString()));
            }
            string text = "<b>" + world + "</b>";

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
                }
            }

            SetRow(screen, GetRow(screen, idx), new RowSpec
            {
                Text = text,
                Icon = CrossWorld.WorldIcon(worldId),
                IconSize = GroupIconSize,
                Tooltip = tooltip,
                OnClick = () => owner.ToggleCollapsed(worldId),
                Check = check,
                OnCheckClick = onCheck,
                Arrow = collapsed ? RowDecor.Arrow.Right : RowDecor.Arrow.Down,
                Shade = true,
                Dot = dot,
                SideText = side,
                Chrome = GroupRowChrome + RowDecor.ArrowChrome + (check != RowDecor.Check.None ? RowDecor.CheckChrome : 0f),
                MinHeight = GroupRowMinHeight,
            });
        }

        private static string LinkText(CrossWorld.LinkState state)
        {
            switch (state)
            {
                case CrossWorld.LinkState.Online: return MdcStrings.UI.LINK_ONLINE;
                case CrossWorld.LinkState.NoSky: return MdcStrings.UI.LINK_NO_SKY;
                case CrossWorld.LinkState.OutOfRange: return MdcStrings.UI.LINK_OUT_OF_RANGE;
                default: return MdcStrings.UI.LINK_OFFLINE;
            }
        }

        /// <summary>星球图标角上那个小圆点的颜色：绿 = 在线，橙 = 看不见太空 / 超出范围，灰 = 离线。</summary>
        private static UnityEngine.Color LinkColor(CrossWorld.LinkState state)
        {
            switch (state)
            {
                case CrossWorld.LinkState.Online: return new Color32(76, 176, 80, 255);
                case CrossWorld.LinkState.NoSky:
                case CrossWorld.LinkState.OutOfRange: return new Color32(224, 128, 58, 255);
                default: return new Color32(154, 154, 154, 255);
            }
        }

        // ---- #102 大肥鱼开关（状态区上面的一行） ----

        private const string AgentCardName = "MDC_AgentCard";
        private const string AgentGapName = "MDC_AgentGap";
        private const float AgentCardMinHeight = 52f;
        private const float AgentIconSize = 44f;

        /// <summary>
        /// 状态区上面一行：左边大肥鱼的头像（开 = 微笑，关 = 灰色闭眼），右边「大肥鱼代班 · 开 / 关」。点这一行就开关
        /// （<see cref="HologramOperator.SetAgentOn"/>）。和状态区用同一个原版行 prefab，放在同一层里，左右自然对齐。
        /// 原版一个配置页只有一条紫色标题（取最上面那张侧边栏的 GetTitle），所以不另开一张侧边栏，直接放在「多端控制器」里。
        /// </summary>
        private static void RenderAgentCard(RemoteWorkTerminalSidescreen screen, GameObject statusCard, RemoteWorkTerminal terminal)
        {
            HologramOperator agent = terminal.GetComponent<HologramOperator>();
            Transform wrap = statusCard.transform.parent;
            if (agent == null || wrap == null)
            {
                return;
            }
            Transform existing = wrap.Find(AgentCardName);
            GameObject card;
            if (existing != null)
            {
                card = existing.gameObject;
            }
            else
            {
                card = Util.KInstantiateUI(screen.rowPrefab, wrap.gameObject, force_active: true);
                card.name = AgentCardName;
                LayoutElement le = card.GetComponent<LayoutElement>() ?? card.AddComponent<LayoutElement>();
                le.minHeight = AgentCardMinHeight;
                le.preferredHeight = AgentCardMinHeight;
                le.flexibleHeight = 0f;
                // 和状态区之间空一点。
                GameObject gap = new GameObject(AgentGapName, typeof(RectTransform));
                gap.transform.SetParent(wrap, false);
                LayoutElement gapLayout = gap.AddComponent<LayoutElement>();
                gapLayout.minHeight = 6f;
                gapLayout.preferredHeight = 6f;
            }
            // 永远排在最上面：头像这一行、空隙、状态区、进度条。
            if (card.transform.GetSiblingIndex() != 0)
            {
                card.transform.SetSiblingIndex(0);
            }
            Transform gapTransform = wrap.Find(AgentGapName);
            if (gapTransform != null && gapTransform.GetSiblingIndex() != 1)
            {
                gapTransform.SetSiblingIndex(1);
            }

            bool on = agent.AgentOn;
            string text = "<b>" + MdcStrings.UI.AGENT_TITLE + "</b>  <color=" + (on ? "#2e7d32" : ColorOff) + ">· "
                + (on ? MdcStrings.UI.AGENT_ON : MdcStrings.UI.AGENT_OFF) + "</color>\n<size=85%><color=" + ColorDim + ">"
                + (on ? MdcStrings.UI.AGENT_HINT_ON : MdcStrings.UI.AGENT_HINT_OFF) + "</color></size>";
            float inset = AlignStatusCard(screen, statusCard);
            SetRow(screen, card, new RowSpec
            {
                Text = text,
                Icon = AgentArt.Portrait(on),
                IconSize = AgentIconSize,
                Tooltip = on ? MdcStrings.UI.AGENT_TOOLTIP_ON : MdcStrings.UI.AGENT_TOOLTIP_OFF,
                OnClick = () =>
                {
                    // 暂停时控制器被拆掉、面板还开着：点了什么都不做（REVIEW.md 第 2 条）。
                    if (agent == null)
                    {
                        return;
                    }
                    agent.SetAgentOn(!agent.AgentOn);
                    Render(screen);
                },
                Chrome = StatusCardChrome + inset,
                MinHeight = AgentCardMinHeight,
            });
        }

        // ---- #102 左边面板顶端和右边详情面板顶端对齐 ----

        private static readonly AccessTools.FieldRef<DetailsScreen, GameObject> SidePanelRef =
            SafeAccess.Field<DetailsScreen, GameObject>("sideScreen", "controller panel: align top");

        /// <summary>对不齐（加高列表顶端却不动）时关掉，不反复试。</summary>
        private static bool alignDisabled;
        private static bool alignLogged;
        /// <summary>上一次把列表加高了多少（本地单位，0 = 没有待核对的调整），和调之前左边面板顶端在哪（世界坐标）。</summary>
        private static float pendingChange;
        private static float pendingLeftTop;
        /// <summary>列表加高 1 个单位，左边面板顶端在屏幕上升高多少（世界坐标）。先按缩放猜，调过一次后按实际量的改。</summary>
        private static float alignGain;
        private static LayoutElement alignedLayout;
        private static float alignedOriginal = -1f;
        private const float MinListHeight = 160f;
        private const float MaxListHeight = 4000f;

        /// <summary>
        /// Lucian 要的：控制器的左边面板（选项 › 配置）顶端和右边详情面板顶端对齐，多出来的高度给作业坞列表。
        /// 原版左边面板贴着屏幕下边、跟内容一样高，列表区域的高度是 prefab 里写死的，所以比右边矮一截。
        /// 这里量两个面板顶边在屏幕上差多少，把列表区域（滚动框外面那层定高的布局元素）加高 / 减矮这么多。
        /// 每次重画都量一次（换分辨率、右边面板变高变矮都会跟上），差不到 2 像素不动。
        /// 审查 #103（游戏里量到的）：面板刚打开那一帧还没排版，量出来的高度是旧的；而且列表加高 1 个单位，顶端不一定只升 1 个单位。
        /// 所以先强制排版再量，并按上一次调整实际升了多少来换算（自校准）；只有顶端完全不动时才关掉。
        /// </summary>
        private static void AlignPanelTop(RemoteWorkTerminalSidescreen screen, ScrollRect scroll)
        {
            if (alignDisabled || scroll == null || SidePanelRef == null || DetailsScreen.Instance == null)
            {
                return;
            }
            GameObject panel = SidePanelRef(DetailsScreen.Instance);
            RectTransform left = panel != null ? panel.transform as RectTransform : null;
            RectTransform right = DetailsScreen.Instance.transform as RectTransform;
            LayoutElement layout = ListHeightLayout(screen, scroll);
            if (left == null || right == null || layout == null || right.rect.height < 10f)
            {
                return;
            }
            float scale = layout.transform.lossyScale.y;
            if (scale <= 0f)
            {
                return;
            }
            if (alignedLayout != layout)
            {
                RestoreListHeight();
                alignedLayout = layout;
                alignedOriginal = layout.preferredHeight;
                alignGain = scale;
                pendingChange = 0f;
            }
            // 先排好版再量（刚打开、刚换了内容时，面板的大小还是上一帧的）。
            LayoutRebuilder.ForceRebuildLayoutImmediate(left);
            if (left.rect.height < 10f)
            {
                return;
            }
            left.GetWorldCorners(Corners);
            float leftTop = Corners[1].y;
            right.GetWorldCorners(Corners);
            float rightTop = Corners[1].y;
            float delta = rightTop - leftTop;
            if (!alignLogged)
            {
                alignLogged = true;
                Debug.Log("[MultiDockController] panel align: left=" + left.name + " rect=" + left.rect + " anchors=" + left.anchorMin + ".." + left.anchorMax
                    + " pivot=" + left.pivot + " | right=" + right.name + " rect=" + right.rect + " | list=" + layout.name
                    + " le=" + layout.minHeight + "/" + layout.preferredHeight + "/" + layout.flexibleHeight + " | delta=" + (delta / scale) + " scale=" + scale);
            }
            if (pendingChange != 0f)
            {
                // 上一次调整让左边顶端实际升了多少（只看左边，右边面板这期间变高变矮不影响）：
                // 顶端不动就说明这样调没用（游戏更新改了界面？），恢复原样不再试；动了就按实际比例换算。
                float moved = leftTop - pendingLeftTop;
                float expected = pendingChange * alignGain;
                pendingChange = 0f;
                if (Mathf.Abs(moved) < Mathf.Abs(expected) * 0.25f)
                {
                    alignDisabled = true;
                    RestoreListHeight();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(left);
                    Debug.LogWarning("[MultiDockController] panel align: top did not move (expected " + expected + ", moved " + moved + "), turned off");
                    return;
                }
                alignGain = Mathf.Clamp(moved / (expected / alignGain), scale * 0.1f, scale * 10f);
            }
            if (Mathf.Abs(delta) < 2f * scale)
            {
                return;
            }
            float current = layout.preferredHeight > 0f ? layout.preferredHeight : ((RectTransform)layout.transform).rect.height;
            float target = Mathf.Clamp(current + delta / alignGain, MinListHeight, MaxListHeight);
            if (Mathf.Abs(target - current) < 1f)
            {
                // 已经到最矮 / 最高了，调不动，不算失败。
                return;
            }
            layout.minHeight = Mathf.Min(layout.minHeight, target);
            layout.preferredHeight = target;
            pendingChange = target - current;
            pendingLeftTop = leftTop;
            LayoutRebuilder.ForceRebuildLayoutImmediate(left);
        }

        private static void RestoreListHeight()
        {
            if (alignedLayout != null && alignedOriginal >= 0f)
            {
                alignedLayout.preferredHeight = alignedOriginal;
            }
            alignedLayout = null;
            alignedOriginal = -1f;
        }

        /// <summary>
        /// 列表区域的高度由谁定：从滚动框往上找，第一个「上一级是布局组、自己有写了高度的 LayoutElement」的节点
        /// （原版是 ValidContent 下面的 Contents）。找不到返回 null。
        /// </summary>
        private static LayoutElement ListHeightLayout(RemoteWorkTerminalSidescreen screen, ScrollRect scroll)
        {
            for (Transform t = scroll.transform; t != null && t != screen.transform; t = t.parent)
            {
                LayoutElement le = t.GetComponent<LayoutElement>();
                if (le != null && !le.ignoreLayout && le.preferredHeight > 0f
                    && t.parent != null && t.parent.GetComponent<LayoutGroup>() != null)
                {
                    return le;
                }
            }
            return null;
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
            Transform existingWrap = root.Find(StatusWrapName);
            Transform existing = existingWrap != null ? existingWrap.Find(StatusCardName) : null;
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

            // 状态区不直接挂在最外层：最外层的纵向布局会把子节点拉到满宽，而下面列表里的卡片左右各缩进了一截
            // （右边还让出了滚动条的位置），两块就对不齐。中间加一层只管左右留白的竖排布局，状态区和进度条都放在它里面。
            VerticalLayoutGroup rootGroup = root.GetComponent<VerticalLayoutGroup>();
            GameObject wrap = new GameObject(StatusWrapName, typeof(RectTransform));
            wrap.transform.SetParent(root, false);
            wrap.transform.SetSiblingIndex(insertAt);
            VerticalLayoutGroup wrapGroup = wrap.AddComponent<VerticalLayoutGroup>();
            wrapGroup.padding = new RectOffset(StatusInsetLeft, StatusInsetRight, 0, 0);
            wrapGroup.spacing = 0f;
            wrapGroup.childControlWidth = true;
            wrapGroup.childControlHeight = true;
            wrapGroup.childForceExpandWidth = true;
            wrapGroup.childForceExpandHeight = false;
            if (!rootGroup.childControlHeight)
            {
                // 最外层不管子节点的高度时，这一层自己跟着内容定高。
                wrap.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            GameObject card = Util.KInstantiateUI(screen.rowPrefab, wrap, force_active: true);
            card.name = StatusCardName;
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

        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>
        /// 让状态区的左右两边和列表里的卡片对齐：量出列表里的卡片在面板里的左右位置，
        /// 设成状态区外面那一层的左右留白。返回左右留白之和（算状态区文字宽度时要扣）。
        /// 列表还没排过版时量不出来，先用初始值。
        /// </summary>
        private static float AlignStatusCard(RemoteWorkTerminalSidescreen screen, GameObject card)
        {
            RectTransform wrap = card.transform.parent as RectTransform;
            VerticalLayoutGroup group = wrap != null && wrap.name == StatusWrapName ? wrap.GetComponent<VerticalLayoutGroup>() : null;
            if (group == null)
            {
                return 0f;
            }
            // 量列表里第一张卡片本身；列表是空的就量它所在的那一列。
            RectTransform column = screen.rowContainer.parent as RectTransform;
            for (int i = 0; i < screen.rowContainer.childCount; i++)
            {
                RectTransform row = screen.rowContainer.GetChild(i) as RectTransform;
                if (row != null && row.gameObject.activeSelf && row.rect.width > 1f)
                {
                    column = row;
                    break;
                }
            }
            if (column != null && column.rect.width > 1f && wrap.rect.width > 1f)
            {
                column.GetWorldCorners(Corners);
                int left = Mathf.RoundToInt(wrap.InverseTransformPoint(Corners[0]).x - wrap.rect.xMin);
                int right = Mathf.RoundToInt(wrap.rect.xMax - wrap.InverseTransformPoint(Corners[2]).x);
                // 量出来的数离谱（界面还在变、或者层级和预想的不一样）就不用。
                if (left >= 0 && right >= 0 && left <= 60 && right <= 60
                    && (group.padding.left != left || group.padding.right != right))
                {
                    group.padding = new RectOffset(left, right, 0, 0);
                    Debug.Log("[MultiDockController] status card inset: left " + left + ", right " + right);
                }
            }
            return group.padding.left + group.padding.right;
        }

        /// <summary>
        /// 文字栏吃满剩余宽度并换行，整行按文字高度撑开（不低于 minHeight）。
        /// （原版行 prefab 的文字列固定 150 宽、整行固定 50 高，长文字会溢出边框。）
        /// </summary>
        private const float DefaultPadY = 12f;
        private const string SideTextName = "MDC_Side";

        /// <summary>
        /// 行右边靠右的一小段字：照着这一行的文字栏再做一个，排在文字栏后面，宽度刚好够放下它。
        /// 返回它占掉的宽度（含间距），算主文字宽度时要扣。
        /// </summary>
        private static float SetSideText(GameObject row, LocText label, string text)
        {
            Transform line = label.transform.parent;
            Transform t = line.Find(SideTextName);
            bool wanted = !string.IsNullOrEmpty(text);
            if (t == null)
            {
                if (!wanted)
                {
                    return 0f;
                }
                GameObject go = UnityEngine.Object.Instantiate(label.gameObject, line);
                go.name = SideTextName;
                go.transform.SetSiblingIndex(label.transform.GetSiblingIndex() + 1);
                t = go.transform;
            }
            if (t.gameObject.activeSelf != wanted)
            {
                t.gameObject.SetActive(wanted);
            }
            if (!wanted)
            {
                return 0f;
            }
            LocText side = t.GetComponent<LocText>();
            side.textWrappingMode = TextWrappingModes.NoWrap;
            side.overflowMode = TextOverflowModes.Overflow;
            side.alignment = TextAlignmentOptions.MidlineRight;
            side.raycastTarget = false;
            side.text = text;
            float width = Mathf.Ceil(side.GetPreferredValues(text).x) + 2f;
            LayoutElement le = side.GetComponent<LayoutElement>();
            if (le == null)
            {
                le = side.gameObject.AddComponent<LayoutElement>();
            }
            le.minWidth = width;
            le.preferredWidth = width;
            le.flexibleWidth = 0f;
            le.minHeight = -1f;
            le.preferredHeight = -1f;
            return width + 6f;
        }

        private static void FitHeight(GameObject card, float panelWidth, float chrome, float minHeight, float padY)
        {
            LocText label = card.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            LayoutElement labelLayout = label.GetComponent<LayoutElement>();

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
                float height = Mathf.Max(minHeight, textHeight + padY);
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
            // 我们自己加的那一块（大肥鱼头像行、状态区、进度条）都不是原版说明文字（审查 #103：头像行排在最前面后，
            // 它的字被当成说明文字，改成了「作业坞（N）」）。
            Transform ours = screen.transform.Find(StatusWrapName);
            return screen.GetComponentsInChildren<LocText>(true).FirstOrDefault(t =>
                !t.transform.IsChildOf(rows) && (ours == null || !t.transform.IsChildOf(ours))
                && (card == null || !t.transform.IsChildOf(card.transform)));
        }

        // ---- 行 ----

        private static GameObject GetRow(RemoteWorkTerminalSidescreen screen, int idx)
        {
            RectTransform container = screen.rowContainer;
            return idx >= container.childCount
                ? Util.KInstantiateUI(screen.rowPrefab, container.gameObject, force_active: true)
                : container.GetChild(idx).gameObject;
        }

        /// <summary>一行要显示成什么样。</summary>
        private struct RowSpec
        {
            public string Text;
            public Sprite Icon;
            /// <summary>0 = 原版大小（40）。</summary>
            public float IconSize;
            public bool Selected;
            public string Tooltip;
            /// <summary>空 = 这一行不能点（状态区没在用坞时）。</summary>
            public System.Action OnClick;
            public Func<bool> OnDoubleClick;
            public RowDecor.Check Check;
            /// <summary>不为空时点在勾选框上走这个（整颗星球勾选），不走 OnClick。</summary>
            public System.Action OnCheckClick;
            public RowDecor.Arrow Arrow;
            public bool Shade;
            /// <summary>这一行里文字以外占掉的宽度。</summary>
            public float Chrome;
            public float MinHeight;
            /// <summary>行最右边的一张图（状态区的优先级图标）。</summary>
            public Sprite Badge;
            /// <summary>图标右下角的小圆点（外星分组标题上表示中转站状态）；null = 不画。</summary>
            public UnityEngine.Color? Dot;
            /// <summary>行最左边空出多少（分组里的作业坞往右缩）。</summary>
            public float Indent;
            /// <summary>行右边靠右对齐的一小段字（分组标题上的数量标签）；空 = 没有。</summary>
            public string SideText;
        }

        /// <summary>记在行上的「上次画成了什么样」。</summary>
        private sealed class RowState : MonoBehaviour
        {
            public string Key;
        }

        /// <summary>
        /// 照原版 RemoteWorkTerminalSidescreen.SetRow 的写法填一行。
        /// 样子和上次一样的行不碰（只换点击回调）：不碰就不用重新排版，列表不会抖。
        /// </summary>
        private static void SetRow(RemoteWorkTerminalSidescreen screen, GameObject row, RowSpec spec)
        {
            float iconSize = spec.IconSize > 0f ? spec.IconSize : RowIconSize;
            float panelWidth = ((RectTransform)screen.transform).rect.width;
            if (panelWidth <= 1f)
            {
                panelWidth = FallbackPanelWidth;
            }
            string key = new StringBuilder(spec.Text).Append('\u0001').Append(spec.Tooltip)
                .Append('\u0001').Append(spec.Icon != null ? spec.Icon.GetInstanceID() : 0)
                .Append('|').Append(iconSize).Append('|').Append(spec.Selected ? 1 : 0)
                .Append('|').Append(spec.OnClick != null ? 1 : 0)
                .Append('|').Append((int)spec.Check).Append(spec.OnCheckClick != null ? 'c' : '-')
                .Append('|').Append((int)spec.Arrow).Append(spec.Shade ? 's' : '-')
                .Append('|').Append(spec.Chrome).Append('|').Append(spec.MinHeight).Append('|').Append((int)panelWidth)
                .Append('|').Append(spec.Badge != null ? spec.Badge.GetInstanceID() : 0)
                .Append('|').Append(spec.SideText)
                .Append('|').Append(spec.Indent)
                .Append('|').Append(spec.Dot.HasValue ? ((Color32)spec.Dot.Value).ToString() : "-")
                .ToString();
            RowState state = row.GetComponent<RowState>() ?? row.AddComponent<RowState>();
            MultiToggle toggle = row.GetComponent<MultiToggle>();
            if (state.Key != key || !row.activeSelf)
            {
                state.Key = key;
                HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
                LocText label = refs.GetReference<LocText>("label");
                label.text = spec.Text;
                label.ApplySettings();
                Image image = refs.GetReference<Image>("icon");
                if (image != null)
                {
                    image.gameObject.SetActive(spec.Icon != null);
                    image.sprite = spec.Icon;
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
                    tip.SetSimpleTooltip(spec.Tooltip);
                    tip.enabled = !string.IsNullOrEmpty(spec.Tooltip);
                }

                // 行是复用的：勾选框、箭头、底色每次都按这一行要的重新设（不要的隐藏）。
                RowDecor.Apply(row, spec.Check, spec.Arrow, spec.Shade, spec.Badge, spec.Dot, spec.Indent);

                if (toggle != null)
                {
                    // 不能点的行不响应悬停和点击。
                    toggle.enabled = spec.OnClick != null;
                    toggle.ChangeState(spec.Selected ? 1 : 0);
                    toggle.play_sound_on_click = spec.OnClick != null;
                }
                if (!row.activeSelf)
                {
                    row.SetActive(true);
                }
                float sideWidth = SetSideText(row, label, spec.SideText);
                FitHeight(row, panelWidth, spec.Chrome + sideWidth, spec.MinHeight, DefaultPadY);
            }

            // 回调每次都换：同样的文字也可能对应另一个坞。
            if (toggle != null)
            {
                System.Action onClick = spec.OnClick;
                System.Action onCheck = spec.OnCheckClick;
                if (onCheck != null)
                {
                    // 星球标题：点在勾选框上 = 整颗星球勾选 / 取消，点别处 = 折叠 / 展开。
                    toggle.onClick = () =>
                    {
                        if (RowDecor.PointerOnCheck(row))
                        {
                            onCheck();
                        }
                        else
                        {
                            onClick?.Invoke();
                        }
                    };
                }
                else
                {
                    toggle.onClick = onClick ?? (() => { });
                }
                toggle.onDoubleClick = spec.OnDoubleClick;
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
            // 进度每秒都在变：只动进度条自己，位置和显隐没变就不碰（碰了会让整个面板重新排版）。
            int at = card.transform.GetSiblingIndex() + 1;
            if (bar.GetSiblingIndex() != at)
            {
                bar.SetSiblingIndex(at);
            }
            bool show = progress >= 0f;
            if (bar.gameObject.activeSelf != show)
            {
                bar.gameObject.SetActive(show);
            }
            if (show)
            {
                RectTransform fillRect = (RectTransform)bar.Find("Fill");
                Vector2 max = new Vector2(Mathf.Clamp01(progress), 1f);
                if (fillRect.anchorMax != max)
                {
                    fillRect.anchorMax = max;
                }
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
