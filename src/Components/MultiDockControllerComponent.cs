using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

// 命名空间和类名必须保持 v1 的样子：v1 存档按类型全名
// MultiDockController.Components.MultiDockControllerComponent 读写这个组件。
namespace MultiDockController.Components
{
    /// <summary>
    /// 挂在远程控制器上。每秒在主线程里从「本星球所有作业坞」这个池子里，
    /// 按任务优先级挑一个坞，在安全的时候用原版 setter 切过去。派活本身全交给原版。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiDockControllerComponent : KMonoBehaviour, ISim1000ms
    {
        // ---- v1 留下的字段（名字、类型都不能改）----

        /// <summary>v1 的「一对多」开关。v2 不再使用，只为读旧存档保留。</summary>
        [Serialize]
        public bool oneToManyMode;

        /// <summary>限定列表（作业坞所在格子）。v1 里是配对列表，迁移后原样当限定列表用。</summary>
        [Serialize]
        public List<int> pairedDockCells = new List<int>();

        /// <summary>同优先级时从哪个坞开始轮。</summary>
        [Serialize]
        private int roundRobinIndex;

        // ---- v2 新增 ----

        /// <summary>true = 仅限勾选的作业坞；false = 自动使用所有作业坞。</summary>
        [Serialize]
        public bool restrictToSelected;

        /// <summary>
        /// #65：面板里展开着的星球（WorldId）。星球分组默认都折叠，点开过的才记在这里。
        /// （只有一颗星球时面板不分组，用不到。）
        /// </summary>
        [Serialize]
        private List<int> expandedWorlds = new List<int>();

        public bool IsCollapsed(int worldId) => expandedWorlds == null || !expandedWorlds.Contains(worldId);

        public void ToggleCollapsed(int worldId)
        {
            if (expandedWorlds == null)
            {
                expandedWorlds = new List<int>();
            }
            if (!expandedWorlds.Remove(worldId))
            {
                expandedWorlds.Add(worldId);
            }
            ReevaluateNow();
        }

        [Serialize]
        private int schemaVersion;

        private const int CurrentSchema = 2;

        /// <summary>原版侧边栏订阅的刷新事件（RemoteWorkTerminalSidescreen.SetTarget 里订阅的就是它）。</summary>
        private const int UiRefreshEvent = 1980521255;

        /// <summary>GameHashes.RefreshUserMenu：详情面板右下角那排建筑按钮刷新时发的事件。</summary>
        private const int RefreshUserMenuEvent = 493375141;

        /// <summary>排在原版「停用自动维修」按钮（0.5）旁边；原有按钮全部保留。</summary>
        private const float ModeButtonSortOrder = 0.6f;

        private static readonly List<MultiDockControllerComponent> All = new List<MultiDockControllerComponent>();

        /// <summary>#87：所有控制器（只读）。调度器替坞挑活时要知道有没有复制人正坐在用这个坞的控制器上。</summary>
        internal static IReadOnlyList<MultiDockControllerComponent> AllControllers => All;

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpReq]
        private RemoteWorkTerminal terminal;

        [MyCmpGet]
        private KSelectable selectable;

        [MyCmpGet]
        private Operational operational;
#pragma warning restore CS0649

        /// <summary>
        /// 认领保护期（秒）：选中一个坞后这么久之内，别的控制器不碰它。
        /// 过了保护期还没人来操作，就允许别的控制器也选它，由原版坞锁决定谁先用上，
        /// 免得一个没人去的控制器一直霸着坞。
        /// </summary>
        private const float ClaimGraceSeconds = 8f;

        private float claimStartTime;
        private bool rotateOnNextPick;
        private string lastUiSignature;
        private RemoteWorkerDock statusDock;
        private Guid statusHandle;
        private Guid controllerStatusHandle;

        /// <summary>控制器状态栏里那一行（空 = 不显示）。</summary>
        public string StatusLine { get; private set; } = "";

        public RemoteWorkTerminal Terminal => terminal;

        /// <summary>最近一次调度的结果，侧边栏直接拿来显示。</summary>
        public DockPool.Snapshot LastSnapshot { get; private set; }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            MdcStrings.EnsureLanguage();
            Migrate();
            All.Add(this);
            terminal.OnWorkableEventCB += OnWorkableEvent;
            Subscribe(RefreshUserMenuEvent, OnRefreshUserMenu);
        }

        /// <summary>右下角的模式按钮：点一下在「自动」和「指定」之间切换。</summary>
        private void OnRefreshUserMenu(object _)
        {
            MdcStrings.EnsureLanguage();
            KIconButtonMenu.ButtonInfo button = restrictToSelected
                ? new KIconButtonMenu.ButtonInfo("action_switch_toggle", MdcStrings.UI.BUTTON_RESTRICT, ToggleMode,
                    Action.NumActions, null, null, null, MdcStrings.UI.BUTTON_RESTRICT_TOOLTIP)
                : new KIconButtonMenu.ButtonInfo("action_switch_toggle", MdcStrings.UI.BUTTON_AUTO, ToggleMode,
                    Action.NumActions, null, null, null, MdcStrings.UI.BUTTON_AUTO_TOOLTIP);
            Game.Instance.userMenu.AddButton(gameObject, button, ModeButtonSortOrder);
        }

        private void ToggleMode()
        {
            SetRestrict(!restrictToSelected);
        }

        protected override void OnCleanUp()
        {
            All.Remove(this);
            if (terminal != null)
            {
                terminal.OnWorkableEventCB -= OnWorkableEvent;
            }
            ClearDockStatus();
            UpdateControllerStatus("");
            base.OnCleanUp();
        }

        private void Migrate()
        {
            if (pairedDockCells == null)
            {
                pairedDockCells = new List<int>();
            }
            if (schemaVersion < CurrentSchema)
            {
                // v1 存档：有配对列表就当限定列表；新造的控制器列表为空 → 自动。
                restrictToSelected = pairedDockCells.Count > 0;
                schemaVersion = CurrentSchema;
            }
        }

        /// <summary>#8：本次会话把哪台机器人的速度改过了，它回坞后恢复。</summary>
        private RemoteWorkerDock speedBoostedDock;

        /// <summary>
        /// #101（A3-3）：控制器换坞时，上一台机器人可能还在回坞路上（按操作者的速度走），先记在这里，回坞后同样恢复。
        /// 不进存档：导航速度本身不进存档，读档后这些机器人本来就是原版速度。
        /// </summary>
        private readonly List<RemoteWorkerDock> earlierBoostedDocks = new List<RemoteWorkerDock>();

        /// <summary>
        /// #8：存档里记下「改过速度的机器人所在的坞（格子）」和速度，
        /// 这样机器人在回坞路上存读档，读档后照样按操作者的速度走回去（导航速度本身不进存档）。
        /// </summary>
        [Serialize]
        private int speedBoostedDockCell = Grid.InvalidCell;

        [Serialize]
        private float speedBoost = InheritSpeedOption.VanillaSpeed;

        private bool speedBoostRestored;

        private void OnWorkableEvent(Workable workable, Workable.WorkableEvent ev)
        {
            if (ev == Workable.WorkableEvent.WorkStarted)
            {
                BeginSpeedBoost(terminal.CurrentDock, InheritSpeedOption.OperatorMultiplier(terminal.worker));
                return;
            }
            if (ev != Workable.WorkableEvent.WorkStopped)
            {
                return;
            }
            // 收工时不恢复速度：机器人用操作者的速度走回坞，进坞后才恢复（见 Sim1000ms）。
            // 一单结束：同优先级时从刚用过的坞的下一个开始轮。
            List<RemoteWorkerDock> docks = DockPool.WorldDocks(terminal);
            int idx = docks.IndexOf(terminal.CurrentDock);
            if (idx >= 0 && docks.Count > 0)
            {
                roundRobinIndex = (idx + 1) % docks.Count;
            }
            rotateOnNextPick = true;
        }

        /// <summary>
        /// #8：机器人按操作者的移动倍率走，回坞后才恢复（RestoreSpeedOnceDocked）。
        /// 复制人开工时（WorkStarted）和大肥鱼开工时（#32，HologramOperator）都走这里。
        /// </summary>
        public void BeginSpeedBoost(RemoteWorkerDock dock, float multiplier)
        {
            if (!InheritSpeedOption.Enabled)
            {
                return;
            }
            if (speedBoostedDock != null && speedBoostedDock != dock && !earlierBoostedDocks.Contains(speedBoostedDock))
            {
                earlierBoostedDocks.Add(speedBoostedDock);
            }
            earlierBoostedDocks.Remove(dock);
            speedBoostedDock = dock;
            InheritSpeedOption.SetSpeed(dock, multiplier);
            speedBoost = multiplier;
            speedBoostedDockCell = dock != null ? Grid.PosToCell(dock) : Grid.InvalidCell;
            speedBoostRestored = true;
        }

        public void Sim1000ms(float dt)
        {
            // #67：dt > 0 是游戏的每秒计算（开新一轮找活）；dt = 0 是面板上的点击（ReevaluateNow），沿用这一轮。
            DockPool.BeginRound(dt > 0f);
            PollStats.TickBegin(All.Count);
            Tick();
            PollStats.TickEnd();
        }

        private void Tick()
        {
            RestoreSpeedOnceDocked();
            // #73：有人（复制人或大肥鱼）在操作时算在运行，详情里的「运行时间」才有数，耗电也按原版 120 W 算。
            BuildingUptime.Set(operational, Operating);
            DockPool.Snapshot snapshot = DockPool.Evaluate(this);
            LastSnapshot = snapshot;
            if (!snapshot.SessionActive && operational != null && !operational.IsOperational)
            {
                // 控制器被禁用（或断电）：放开手上的坞，让别的控制器用；状态栏不显示「正在使用 / 待命」。
                if (terminal.CurrentDock != null)
                {
                    ApplyTarget(null);
                    snapshot = DockPool.Evaluate(this);
                    LastSnapshot = snapshot;
                }
                DockPool.RefreshStatus(terminal, snapshot, UiOpen);
                UpdateDockStatus();
                UpdateControllerStatus(null);
                RefreshUiIfSelected(snapshot);
                return;
            }
            RemoteWorkerDock using_ = terminal.CurrentDock;
            if (snapshot.SessionActive && terminal.worker != null && using_ != null && !CrossWorld.Connected(terminal, using_))
            {
                // #93：复制人在操作外星的坞时中转站断了（断电、被挡住、飞出范围）：和大肥鱼一样，信号没了就收工。
                // 放开这个坞，作业机回坞；复制人这一单随之结束，下一秒调度器按在线的坞重新挑。
                ApplyTarget(null);
                snapshot = DockPool.Evaluate(this);
                LastSnapshot = snapshot;
            }
            if (!snapshot.SessionActive)
            {
                ApplyTarget(DockPool.PickTarget(this, snapshot, rotateOnNextPick, roundRobinIndex));
                if (snapshot.Pick != null)
                {
                    rotateOnNextPick = false;
                }
            }
            DockPool.RefreshStatus(terminal, snapshot, UiOpen);
            UpdateDockStatus();
            UpdateControllerStatus(snapshot.StatusText);
            RefreshUiIfSelected(snapshot);
        }

        /// <summary>#8：机器人回到坞里（且没人在操作）之后，把速度恢复成原版的 1。</summary>
        private void RestoreSpeedOnceDocked()
        {
            if (ReapplySpeedAfterLoad())
            {
                return;
            }
            for (int i = earlierBoostedDocks.Count - 1; i >= 0; i--)
            {
                RemoteWorkerDock earlier = earlierBoostedDocks[i];
                if (earlier == null)
                {
                    earlierBoostedDocks.RemoveAt(i);
                }
                else if (BackHome(earlier))
                {
                    InheritSpeedOption.Restore(earlier);
                    earlierBoostedDocks.RemoveAt(i);
                }
            }
            if (speedBoostedDock == null)
            {
                return;
            }
            if (BackHome(speedBoostedDock))
            {
                InheritSpeedOption.Restore(speedBoostedDock);
                speedBoostedDock = null;
                speedBoostedDockCell = Grid.InvalidCell;
                speedBoost = InheritSpeedOption.VanillaSpeed;
            }
        }

        /// <summary>坞里的机器人回到坞里、而且没人在操作它（或者机器人没了）：可以把速度恢复成原版了。</summary>
        private static bool BackHome(RemoteWorkerDock dock)
        {
            RemoteWorkerSM robot = dock.RemoteWorker;
            return robot == null || (robot.Docked && !robot.ActivelyControlled);
        }

        /// <summary>读档后最多等这么多秒让坞里的机器人加载出来，再把速度设回去。</summary>
        private const int ReapplyMaxTries = 30;
        private int reapplyTries;

        /// <summary>
        /// 读档后：存档里记着一台还在回坞路上的机器人，就把它的速度重新设回去。
        /// 机器人可能比控制器晚加载，所以等它出现（最多 30 秒）再设；等的期间不做恢复检查。
        /// 返回 true 表示还在等。
        /// </summary>
        private bool ReapplySpeedAfterLoad()
        {
            if (speedBoostRestored)
            {
                return false;
            }
            if (speedBoostedDockCell == Grid.InvalidCell || !InheritSpeedOption.Enabled)
            {
                speedBoostRestored = true;
                return false;
            }
            RemoteWorkerDock found = null;
            foreach (RemoteWorkerDock dock in DockPool.WorldDocks(terminal))
            {
                if (dock != null && Grid.PosToCell(dock) == speedBoostedDockCell)
                {
                    found = dock;
                    break;
                }
            }
            if (found == null || found.RemoteWorker == null)
            {
                if (++reapplyTries < ReapplyMaxTries)
                {
                    return true;
                }
                // 坞或机器人已经没了：放弃。
                speedBoostRestored = true;
                speedBoostedDockCell = Grid.InvalidCell;
                return false;
            }
            speedBoostRestored = true;
            speedBoostedDock = found;
            InheritSpeedOption.SetSpeed(found, speedBoost);
            return false;
        }

        private void ApplyTarget(RemoteWorkerDock target)
        {
            if (target == terminal.CurrentDock)
            {
                return;
            }
            Debug.Log($"[MultiDockController] {terminal.GetProperName()}: {Name(terminal.CurrentDock)} -> {Name(target)}");
            terminal.CurrentDock = target;
            claimStartTime = GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;
        }

        private static string Name(RemoteWorkerDock dock) => dock == null ? "none" : dock.GetProperName();

        /// <summary>认领是否还有效：正在会话中，或者刚选中还在保护期内。</summary>
        private bool HasStrongClaim()
        {
            if (DockPool.IsSessionActive(terminal))
            {
                return true;
            }
            float now = GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;
            return now - claimStartTime < ClaimGraceSeconds;
        }

        /// <summary>控制器是不是正在操作作业坞：有复制人坐着，或者全息（大肥鱼）在操作。</summary>
        public bool Operating
        {
            get
            {
                if (terminal == null)
                {
                    return false;
                }
                if (terminal.worker != null)
                {
                    return true;
                }
                HologramOperator hologram = terminal.GetComponent<HologramOperator>();
                return hologram != null && hologram.Active;
            }
        }

        /// <summary>#69：有没有别的星球上的控制器正在操作这颗星球上的作业坞（信号中转站据此播「中转中」）。</summary>
        public static bool AnyRemoteSession(int worldId)
        {
            for (int i = 0; i < All.Count; i++)
            {
                MultiDockControllerComponent c = All[i];
                if (c == null || c.terminal == null)
                {
                    continue;
                }
                RemoteWorkerDock dock = c.terminal.CurrentDock;
                if (dock != null && dock.GetMyWorldId() == worldId && c.terminal.GetMyWorldId() != worldId && c.Operating)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>别的控制器是否已经把这个坞选为当前坞、且认领还有效。现算，不存表。</summary>
        public bool IsClaimedByOther(RemoteWorkerDock dock)
        {
            if (dock == null)
            {
                return false;
            }
            for (int i = 0; i < All.Count; i++)
            {
                MultiDockControllerComponent other = All[i];
                if (other != this && other != null && other.terminal != null && other.terminal.CurrentDock == dock && other.HasStrongClaim())
                {
                    return true;
                }
            }
            return false;
        }

        public bool IsAllowed(RemoteWorkerDock dock)
        {
            return !restrictToSelected || pairedDockCells.Contains(Grid.PosToCell(dock));
        }

        public bool IsChecked(RemoteWorkerDock dock) => pairedDockCells.Contains(Grid.PosToCell(dock));

        // ---- 侧边栏调用 ----

        public void SetRestrict(bool restrict)
        {
            if (restrictToSelected == restrict)
            {
                return;
            }
            restrictToSelected = restrict;
            ReevaluateNow();
            if (Game.Instance != null && Game.Instance.userMenu != null)
            {
                Game.Instance.userMenu.Refresh(gameObject);
            }
        }

        public void ToggleChecked(RemoteWorkerDock dock)
        {
            if (dock == null)
            {
                // #93：面板上那一行的坞刚被拆掉。
                ReevaluateNow();
                return;
            }
            int cell = Grid.PosToCell(dock);
            if (!pairedDockCells.Remove(cell))
            {
                pairedDockCells.Add(cell);
            }
            ReevaluateNow();
        }

        /// <summary>#65：一次勾上 / 取消一批坞（整颗星球）。</summary>
        public void SetChecked(IEnumerable<RemoteWorkerDock> docks, bool on)
        {
            foreach (RemoteWorkerDock dock in docks)
            {
                if (dock == null)
                {
                    continue;
                }
                int cell = Grid.PosToCell(dock);
                bool has = pairedDockCells.Contains(cell);
                if (on && !has)
                {
                    pairedDockCells.Add(cell);
                }
                else if (!on && has)
                {
                    pairedDockCells.Remove(cell);
                }
            }
            ReevaluateNow();
        }

        /// <summary>侧边栏打开或设置变了时，立刻算一次，不等下一秒。</summary>
        public void ReevaluateNow()
        {
            lastUiSignature = null;
            Sim1000ms(0f);
        }

        /// <summary>这台控制器现在被选中着（侧边栏开着）：只有这时才算面板上的文字。</summary>
        public bool UiOpen => selectable != null && selectable.IsSelected;

        public DockPool.Snapshot SnapshotForUi()
        {
            if (LastSnapshot == null || LastSnapshot.HasDestroyedDock())
            {
                // #93：上一秒的列表里有已经被拆掉 / 删掉的坞（暂停时不会每秒重算）：现在重算一遍，
                // 否则面板拿已销毁的坞取名字、图标会报错（游戏跳到错误界面）。
                LastSnapshot = DockPool.Evaluate(this);
            }
            if (!LastSnapshot.PanelBuilt)
            {
                // 上一秒算的时候面板还没开：把文字补上。
                DockPool.BuildPanel(terminal, LastSnapshot);
            }
            return LastSnapshot;
        }

        private void RefreshUiIfSelected(DockPool.Snapshot snapshot)
        {
            if (!UiOpen)
            {
                lastUiSignature = null;
                return;
            }
            if (!snapshot.PanelBuilt)
            {
                DockPool.BuildPanel(terminal, snapshot);
            }
            string signature = snapshot.Signature();
            if (signature == lastUiSignature)
            {
                return;
            }
            lastUiSignature = signature;
            // 直接重画打开着的侧边栏。不发 UIRefresh 事件：原版 RootMenu 也订了它，会把整个详情面板重建一遍，
            // 列表先跳回顶上再被放回去，看着一闪一闪。
            if (!SideScreenView.RenderOpen(terminal))
            {
                terminal.Trigger(UiRefreshEvent);
            }
        }

        // ---- 控制器自己状态栏里的一行：正在使用 / 待命 / 没有可用的作业坞；空闲时不显示 ----

        private void UpdateControllerStatus(string line)
        {
            StatusLine = line ?? "";
            if (selectable == null)
            {
                return;
            }
            bool show = StatusLine.Length > 0;
            bool shown = controllerStatusHandle != Guid.Empty;
            if (show && !shown)
            {
                controllerStatusHandle = selectable.AddStatusItem(ControllerStatusItem.Get(), this);
            }
            else if (!show && shown)
            {
                selectable.RemoveStatusItem(controllerStatusHandle);
                controllerStatusHandle = Guid.Empty;
            }
        }

        // ---- 作业坞上的「正被操控 / 已被选用：xxx」状态条 ----

        private void UpdateDockStatus()
        {
            RemoteWorkerDock dock = terminal.CurrentDock;
            if (dock == statusDock)
            {
                return;
            }
            ClearDockStatus();
            if (dock == null)
            {
                return;
            }
            KSelectable dockSelectable = dock.GetComponent<KSelectable>();
            if (dockSelectable != null)
            {
                statusHandle = dockSelectable.AddStatusItem(DockStatusItem.Get(), this);
                statusDock = dock;
            }
        }

        private void ClearDockStatus()
        {
            if (statusDock != null)
            {
                KSelectable dockSelectable = statusDock.GetComponent<KSelectable>();
                if (dockSelectable != null)
                {
                    dockSelectable.RemoveStatusItem(statusHandle);
                }
            }
            statusDock = null;
            statusHandle = Guid.Empty;
        }
    }
}
