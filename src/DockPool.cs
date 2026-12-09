using System.Collections.Generic;
using System.Text;
using MultiDockController.Components;
using STRINGS;

namespace MultiDockController
{
    /// <summary>作业坞在某个控制器眼里的状态。</summary>
    public enum DockState
    {
        Idle,
        Working,
        Maintenance,
        Busy,
        NoWorker,
        Disabled,
    }

    /// <summary>
    /// 「作业坞大池子」的计算：列出本星球的坞、判断状态、找每个坞最该做的活、挑目标坞。
    /// 全部在主线程（Sim1000ms / 侧边栏）里调用，只读原版状态，不改任何东西。
    /// #67：「每个坞最该做的活」不在 Evaluate 里算，谁用到谁才问（Entry.HasTopTask），一轮里每个坞最多扫一次。
    /// </summary>
    public static class DockPool
    {
        public sealed class Entry
        {
            public RemoteWorkerDock Dock;
            public DockState State;
            public bool Allowed;
            public bool Checked;
            public bool IsCurrent;
            public int WorldIndex;
            /// <summary>#65：坞在哪颗星球；Remote = 不在控制器这颗星球上（经中继器连着）。</summary>
            public int WorldId;
            public bool Remote;

            // #67：「最该做的活」用到时才去问（见 DockPool.TopTask），问过就记在这条里，这份快照里不再变。
            private bool asked;
            private bool found;
            private Chore.Precondition.Context top;

            /// <summary>可以作为本控制器的候选：允许 + 空闲。</summary>
            public bool Candidate => Allowed && State == DockState.Idle;

            /// <summary>这个坞现在能做、优先级最高的活（不管坞的状态，列表里显示用）。</summary>
            public bool HasTopTask
            {
                get
                {
                    Ask();
                    return found;
                }
            }

            public Chore.Precondition.Context TopTask
            {
                get
                {
                    Ask();
                    return top;
                }
            }

            /// <summary>候选坞并且有活。不是候选的坞不会去问。</summary>
            public bool HasWork => Candidate && HasTopTask;

            /// <summary>HasWork 为 true 时才有意义。</summary>
            public Chore.Precondition.Context Best => TopTask;

            private void Ask()
            {
                if (asked)
                {
                    return;
                }
                asked = true;
                found = DockPool.TopTask(Dock, out top);
            }
        }

        public sealed class Snapshot
        {
            public readonly List<Entry> Entries = new List<Entry>();
            /// <summary>#65：控制器所在的星球，和造了中继器的外星（含离线的，面板分组用）。</summary>
            public int HomeWorldId;
            public List<CrossWorld.Link> Links = new List<CrossWorld.Link>();
            public bool SessionActive;
            public bool Restricted;
            /// <summary>本次选中的有活的坞；没有可做的活时为 null。</summary>
            public Entry Pick;
            /// <summary>控制器信息面板状态栏的一行（空 = 不显示）。</summary>
            public string StatusText = "";
            /// <summary>侧边栏状态区：标题、说明、模式行。</summary>
            public string StatusTitle = "";
            public string StatusDetail = "";
            /// <summary>
            /// 状态区说的那件活的优先级（正在做的，或待命时下一项的）。面板把它画成原版的优先级图标，
            /// 这时说明文字用 StatusDetailShort（不带「优先级 N」）。
            /// </summary>
            public bool HasStatusPriority;
            public PrioritySetting StatusPriority;
            public string StatusDetailShort = "";
            /// <summary>当前远程任务进度 0~1；没有在干活时为 -1（进度条隐藏）。</summary>
            public float Progress = -1f;
            /// <summary>不截断名字的完整版本，放悬停提示。</summary>
            public string StatusTitleFull = "";
            public string StatusDetailFull = "";
            public string ModeLine = "";
            /// <summary>侧边栏的文字和进度算过没有。面板没开时不算（每秒拼几行没人看的字），打开时再补。</summary>
            public bool PanelBuilt;

            /// <summary>#93：列表里有没有已经被拆掉 / 删掉的坞（Unity 的 == null 对已销毁的对象也成立）。</summary>
            public bool HasDestroyedDock()
            {
                foreach (Entry e in Entries)
                {
                    if (e.Dock == null)
                    {
                        return true;
                    }
                }
                return false;
            }

            public string Signature()
            {
                StringBuilder sb = new StringBuilder(StatusTitle).Append('|').Append(StatusDetail).Append('|').Append(ModeLine)
                    .Append('|').Append(Progress < 0f ? -1 : (int)(Progress * 50f));
                sb.Append('|').Append(Restricted ? 1 : 0);
                foreach (CrossWorld.Link l in Links)
                {
                    sb.Append('|').Append('w').Append(l.WorldId).Append(':').Append((int)l.State);
                }
                foreach (Entry e in Entries)
                {
                    sb.Append('|').Append(e.Dock.GetInstanceID()).Append(':').Append((int)e.State)
                      .Append(e.Checked ? 'c' : '-').Append(e.IsCurrent ? 'x' : '-').Append(e.HasWork ? 'w' : '-')
                      .Append(e.HasTopTask ? TaskName(e.TopTask.chore) + PriorityText(e.TopTask.masterPriority) : "");
                }
                return sb.ToString();
            }
        }

        public static List<RemoteWorkerDock> WorldDocks(RemoteWorkTerminal terminal)
        {
            // #65：本星球的坞在前，后面是经中继器连上的外星的坞。
            return CrossWorld.Docks(terminal);
        }

        public static Snapshot Evaluate(MultiDockControllerComponent owner)
        {
            RemoteWorkTerminal terminal = owner.Terminal;
            Snapshot snap = new Snapshot { Restricted = owner.restrictToSelected };
            snap.SessionActive = IsSessionActive(terminal);
            snap.HomeWorldId = terminal.GetMyWorldId();
            snap.Links = CrossWorld.Links(terminal);

            List<RemoteWorkerDock> docks = WorldDocks(terminal);
            for (int i = 0; i < docks.Count; i++)
            {
                RemoteWorkerDock dock = docks[i];
                if (dock == null)
                {
                    continue;
                }
                Entry e = new Entry
                {
                    Dock = dock,
                    WorldIndex = i,
                    Allowed = owner.IsAllowed(dock),
                    Checked = owner.IsChecked(dock),
                    IsCurrent = dock == terminal.CurrentDock,
                    WorldId = dock.GetMyWorldId(),
                };
                e.Remote = e.WorldId != snap.HomeWorldId;
                e.State = StateOf(owner, terminal, dock, e.IsCurrent);
                // #67：这里不找活。谁用到（选坞、面板、大肥鱼排下一单）谁才问，见 Entry.HasTopTask。
                PollStats.OldLogicWouldScan(dock);
                snap.Entries.Add(e);
            }
            snap.StatusText = BuildStatus(terminal, snap);
            if (owner.UiOpen)
            {
                BuildPanel(terminal, snap);
            }
            return snap;
        }

        /// <summary>有复制人在操作，或者复制人已经领了这个控制器的活、正往这边走：这时绝不换坞。</summary>
        public static bool IsSessionActive(RemoteWorkTerminal terminal)
        {
            if (terminal.worker != null)
            {
                return true;
            }
            RemoteWorkerDock current = terminal.CurrentDock;
            if (current == null || !current.AvailableForWorkBy(terminal))
            {
                return false;
            }
            RemoteWorkerSM robot = current.RemoteWorker;
            return robot != null && (robot.ActivelyControlled || robot.HasChoreQueued());
        }

        private static DockState StateOf(MultiDockControllerComponent owner, RemoteWorkTerminal terminal, RemoteWorkerDock dock, bool isCurrent)
        {
            if (!dock.HasWorker())
            {
                return DockState.NoWorker;
            }
            if (!dock.IsOperational)
            {
                return DockState.Disabled;
            }
            if (!dock.AvailableForWorkBy(terminal) || owner.IsClaimedByOther(dock))
            {
                return DockState.Busy;
            }
            RemoteWorkerSM robot = dock.RemoteWorker;
            if (isCurrent && (robot.ActivelyControlled || robot.HasChoreQueued() || terminal.worker != null))
            {
                return DockState.Working;
            }
            if (!robot.Available || robot.RequiresMaintnence)
            {
                return DockState.Maintenance;
            }
            return DockState.Idle;
        }

        private struct TopTaskEntry
        {
            public bool Found;
            public Chore.Precondition.Context Best;
        }

        /// <summary>
        /// #67：这一轮里每个坞「最该做的活」。结果和是哪个控制器问的无关，所以所有控制器、大肥鱼、面板共用。
        /// 一轮 = 控制器的一次每秒计算，到下一次为止（见 BeginRound）。
        /// </summary>
        private static readonly Dictionary<RemoteWorkerDock, TopTaskEntry> RoundCache = new Dictionary<RemoteWorkerDock, TopTaskEntry>();

        private static int roundFrame = -1;
        private static float roundRealTime = -1f;

        /// <summary>面板上的点击（勾选、切模式、折叠）在这么多秒（真实时间）内沿用这一轮的结果，不重新问。</summary>
        private const float ClickReuseSeconds = 1f;

        /// <summary>
        /// 控制器每次计算前调。tick = 游戏的每秒计算：原版把同一种组件的 Sim1000ms 放在同一帧里跑
        /// （SimAndRenderScheduler 按类型分桶，不开 load balance 时一个类型一个桶），所以所有控制器在同一帧，
        /// 第一台开新一轮，后面的接着用。
        /// tick = false 是面板上的点击（ReevaluateNow）：点击不改变坞有什么活，沿用这一轮；
        /// 只有离这一轮开始超过 1 秒（真实时间，比如游戏暂停着）才重新问。
        /// </summary>
        public static void BeginRound(bool tick)
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == roundFrame)
            {
                return;
            }
            float now = UnityEngine.Time.unscaledTime;
            if (!tick && now >= roundRealTime && now - roundRealTime < ClickReuseSeconds)
            {
                return;
            }
            roundFrame = frame;
            roundRealTime = now;
            RoundCache.Clear();
            PollStats.Flush(now);
        }

        /// <summary>这个坞这一轮「最该做的活」：这一轮里已经问过就直接用，没问过才扫一次。</summary>
        public static bool TopTask(RemoteWorkerDock dock, out Chore.Precondition.Context best)
        {
            if (dock == null)
            {
                best = default;
                return false;
            }
            if (RoundCache.TryGetValue(dock, out TopTaskEntry cached))
            {
                best = cached.Best;
                return cached.Found;
            }
            bool found = TryFindBest(dock, out best);
            RoundCache[dock] = new TopTaskEntry { Found = found, Best = best };
            return found;
        }

        /// <summary>
        /// 以坞里机器人的身份，用原版的收集方法找它能做的、优先级最高的那件活。
        /// 主线程调用，所有前置条件都会完整跑一遍；比较规则和复制人挑活相同（Context.CompareTo）。
        /// </summary>
        public static bool TryFindBest(RemoteWorkerDock dock, out Chore.Precondition.Context best)
        {
            best = default;
            RemoteWorkerSM robot = dock.RemoteWorker;
            if (robot == null)
            {
                return false;
            }
            PollStats.ScanBegin();
            ListPool<Chore.Precondition.Context, Entry>.PooledList succeeded = ListPool<Chore.Precondition.Context, Entry>.Allocate();
            ListPool<Chore.Precondition.Context, Entry>.PooledList failed = ListPool<Chore.Precondition.Context, Entry>.Allocate();
            ChoreConsumerState state = robot.ConsumerState;
            ChoreConsumer consumer = state.consumer;
            bool forDuplicant = !HologramRegistry.Contains(consumer) && !HologramRegistry.IsHologramCandidate(consumer);
            MinionResume previousResume = state.resume;
            if (forDuplicant)
            {
                // #87：复制人操作的控制器。原版是复制人自己收远程任务（RemoteChore.CollectChores 用他的状态），
                // 作业坞把他的履历借给作业机，所以「需要技能」「不能是机器人」按来操作的那个复制人算。
                // 调度器在复制人来之前就要替控制器选坞：有人坐着就按他算；没人坐着就按「有复制人会」算
                // （原版里会这个技能的复制人会来领，不会的不领），不能拿作业机身上上一次留下的履历（或空的）去判断。
                state.resume = OperatorResume(dock);
                if (state.resume == null)
                {
                    HologramAbility.Refresh();
                    scanningForDuplicant = consumer;
                }
            }
            try
            {
                dock.CollectChores(state, succeeded, null, failed, false);
            }
            finally
            {
                if (forDuplicant)
                {
                    scanningForDuplicant = null;
                    state.resume = previousResume;
                }
            }
            bool found = false;
            foreach (Chore.Precondition.Context ctx in succeeded)
            {
                if (!ctx.IsSuccess() || ctx.chore == null)
                {
                    continue;
                }
                if (IsReservedByOther(ctx.chore, state.choreDriver))
                {
                    // #93：这件活已经被别的作业机（或复制人）预约 / 正在做。原版远程作业机预约时不会抢，
                    // 再预约一次就是 Chore.Reserve「driver already set」报错（游戏跳到错误界面）。
                    // #98 起原版前置条件这一步就挡住了（WorkerNoPreempt，复制人那一路也管）；这里是派活前最后一道确认。
                    continue;
                }
                if (!found || ctx.CompareTo(best) > 0)
                {
                    best = ctx;
                    found = true;
                }
            }
            succeeded.Recycle();
            failed.Recycle();
            PollStats.ScanEnd();
            return found;
        }

        /// <summary>#93：活已经有别人（另一台作业机或复制人）预约 / 在做，而不是这台作业机自己。</summary>
        public static bool IsReservedByOther(Chore chore, ChoreDriver self)
        {
            if (chore == null)
            {
                return false;
            }
            ChoreDriver driver = chore.driver;
            return driver != null && driver != self;
        }

        /// <summary>
        /// #87：调度器正在替「复制人操作、现在没人坐着」的控制器给这台作业机挑活（只在主线程、只在扫描期间非空）。
        /// P14 据此让「需要技能」按「有复制人会」、「不能是机器人」按「会有复制人来操作」判断。
        /// </summary>
        [System.ThreadStatic]
        private static ChoreConsumer scanningForDuplicant;

        public static bool IsScanningForDuplicant(ChoreConsumer consumer) => consumer != null && scanningForDuplicant == consumer;

        /// <summary>#87：正坐在用这个坞的控制器上的复制人的履历；没有就是 null。</summary>
        private static MinionResume OperatorResume(RemoteWorkerDock dock)
        {
            foreach (MultiDockControllerComponent c in MultiDockControllerComponent.AllControllers)
            {
                RemoteWorkTerminal t = c != null ? c.Terminal : null;
                if (t != null && t.CurrentDock == dock && t.worker != null)
                {
                    MinionResume resume = t.worker.GetComponent<MinionResume>();
                    if (resume != null)
                    {
                        return resume;
                    }
                }
            }
            return null;
        }

        /// <summary>挑目标坞。见 docs/design.md 3.3 第 4、5 步。</summary>
        public static RemoteWorkerDock PickTarget(MultiDockControllerComponent owner, Snapshot snap, bool rotate, int roundRobinIndex)
        {
            int n = snap.Entries.Count;
            Entry pick = null;
            Entry current = null;
            foreach (Entry e in snap.Entries)
            {
                if (e.IsCurrent)
                {
                    current = e;
                }
                if (!e.HasWork)
                {
                    continue;
                }
                if (pick == null)
                {
                    pick = e;
                    continue;
                }
                int cmp = e.Best.CompareTo(pick.Best);
                if (cmp == 0 && e.Remote != pick.Remote)
                {
                    // #65：优先级一样时先派本星球的活。
                    if (pick.Remote)
                    {
                        pick = e;
                    }
                    continue;
                }
                if (cmp > 0 || (cmp == 0 && RotationOrder(e, roundRobinIndex, n) < RotationOrder(pick, roundRobinIndex, n)))
                {
                    pick = e;
                }
            }

            if (pick != null)
            {
                // 防抖：当前坞本身有活且不比最好的差，就不换（刚收工时除外，好让同优先级轮流）。
                // #65：当前坞在外星、而本星球有同样优先级的活时照样换回本星球。
                if (!rotate && current != null && current.HasWork && current.Best.CompareTo(pick.Best) >= 0
                    && !(current.Remote && !pick.Remote))
                {
                    pick = current;
                }
                snap.Pick = pick;
                return pick.Dock;
            }

            // 没有可做的活：不占任何坞（CurrentDock = null）。控制器靠 HasAssignedDock 补丁保持在线、不报警。
            return null;
        }

        private static int RotationOrder(Entry e, int start, int n)
        {
            if (n <= 0)
            {
                return 0;
            }
            int s = ((start % n) + n) % n;
            return (e.WorldIndex - s + n) % n;
        }

        // ---- 控制器状态栏文字（空字符串 = 不显示） ----

        /// <summary>本星球有没有这个控制器可以用的作业坞（自动模式：任何坞；指定模式：勾选的坞）。</summary>
        public static bool HasAnyAllowedDock(MultiDockControllerComponent owner)
        {
            foreach (RemoteWorkerDock dock in WorldDocks(owner.Terminal))
            {
                if (dock != null && owner.IsAllowed(dock))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>选坞之后重新算一遍状态文字（选坞会改 CurrentDock）。</summary>
        public static void RefreshStatus(RemoteWorkTerminal terminal, Snapshot snap, bool panel)
        {
            snap.SessionActive = IsSessionActive(terminal);
            foreach (Entry e in snap.Entries)
            {
                e.IsCurrent = e.Dock == terminal.CurrentDock;
            }
            snap.StatusText = BuildStatus(terminal, snap);
            if (panel)
            {
                BuildPanel(terminal, snap);
            }
        }

        public static string PriorityText(PrioritySetting p)
        {
            return p.priority_class == PriorityScreen.PriorityClass.topPriority
                ? (string)MdcStrings.UI.PRIORITY_EMERGENCY
                : p.priority_value.ToString();
        }

        public static string TaskName(Chore chore) => chore?.choreType?.Name ?? "?";

        /// <summary>侧边栏状态区的三行文字：一份名字完整（悬停提示用），一份名字截断（面板里显示）。</summary>
        public static void BuildPanel(RemoteWorkTerminal terminal, Snapshot snap)
        {
            snap.PanelBuilt = true;
            BuildPanelTexts(terminal, snap, s => s);
            snap.StatusTitleFull = snap.StatusTitle;
            snap.StatusDetailFull = snap.StatusDetail;
            BuildPanelTexts(terminal, snap, SideScreenView.Shorten);
            snap.Progress = CurrentProgress(terminal, snap);
        }

        /// <summary>机器人正在做的那件活的进度；没在干、或者是没有进度的活（比如无限时长）时返回 -1。</summary>
        private static float CurrentProgress(RemoteWorkTerminal terminal, Snapshot snap)
        {
            RemoteWorkerDock current = terminal.CurrentDock;
            if (!snap.SessionActive || current == null || current.RemoteWorker == null)
            {
                return -1f;
            }
            WorkerBase worker = current.RemoteWorker.GetComponent<WorkerBase>();
            Workable workable = worker != null ? worker.GetWorkable() : null;
            if (workable == null)
            {
                return -1f;
            }
            float p = workable.GetPercentComplete();
            return p >= 0f && p <= 1f ? p : -1f;
        }

        private static void BuildPanelTexts(RemoteWorkTerminal terminal, Snapshot snap, System.Func<string, string> name)
        {
            int checkedCount = 0;
            int allowedCount = 0;
            bool allBusy = true;
            foreach (Entry e in snap.Entries)
            {
                if (e.Checked)
                {
                    checkedCount++;
                }
                if (e.Allowed)
                {
                    allowedCount++;
                    if (e.State != DockState.Busy)
                    {
                        allBusy = false;
                    }
                }
            }
            snap.ModeLine = snap.Restricted
                ? ((string)MdcStrings.UI.MODE_LINE_RESTRICT).Replace("{Checked}", checkedCount.ToString()).Replace("{Count}", snap.Entries.Count.ToString())
                : "";

            snap.HasStatusPriority = false;
            snap.StatusDetailShort = "";
            RemoteWorkerDock current = terminal.CurrentDock;
            if (current != null)
            {
                string dockName = name(UI.StripLinkFormatting(current.GetProperName()));
                if (snap.SessionActive)
                {
                    snap.StatusTitle = ((string)MdcStrings.UI.STATUS_WORKING).Replace("{Dock}", dockName);
                    ChoreDriver driver = current.RemoteWorker != null ? current.RemoteWorker.GetComponent<ChoreDriver>() : null;
                    Chore chore = driver != null ? driver.GetCurrentChore() : null;
                    snap.StatusDetail = chore == null
                        ? (string)MdcStrings.UI.STATUS_STARTING_DETAIL
                        : ((string)MdcStrings.UI.STATUS_WORKING_DETAIL)
                            .Replace("{Task}", name(TaskName(chore)))
                            .Replace("{Priority}", PriorityText(chore.masterPriority));
                    if (chore != null)
                    {
                        snap.HasStatusPriority = true;
                        snap.StatusPriority = chore.masterPriority;
                        snap.StatusDetailShort = ((string)MdcStrings.UI.STATUS_WORKING_DETAIL_SHORT).Replace("{Task}", name(TaskName(chore)));
                    }
                    return;
                }
                snap.StatusTitle = ((string)MdcStrings.UI.STATUS_STANDBY).Replace("{Dock}", dockName);
                Entry cur = snap.Entries.Find(e => e.IsCurrent);
                snap.StatusDetail = cur != null && cur.HasWork
                    ? ((string)MdcStrings.UI.STATUS_STANDBY_DETAIL)
                        .Replace("{Task}", name(TaskName(cur.Best.chore)))
                        .Replace("{Priority}", PriorityText(cur.Best.masterPriority))
                    : "";
                if (cur != null && cur.HasWork)
                {
                    snap.HasStatusPriority = true;
                    snap.StatusPriority = cur.Best.masterPriority;
                    snap.StatusDetailShort = ((string)MdcStrings.UI.STATUS_STANDBY_DETAIL_SHORT).Replace("{Task}", name(TaskName(cur.Best.chore)));
                }
                return;
            }
            if (allowedCount == 0)
            {
                bool noneChecked = snap.Restricted && snap.Entries.Count > 0;
                snap.StatusTitle = noneChecked ? (string)MdcStrings.UI.STATUS_NONE_CHECKED : (string)MdcStrings.UI.STATUS_NO_DOCKS;
                snap.StatusDetail = noneChecked ? (string)MdcStrings.UI.STATUS_NONE_CHECKED_DETAIL : (string)MdcStrings.UI.STATUS_NO_DOCKS_DETAIL;
                return;
            }
            if (allBusy)
            {
                snap.StatusTitle = MdcStrings.UI.STATUS_WAITING;
                snap.StatusDetail = MdcStrings.UI.STATUS_ALL_BUSY_DETAIL;
                return;
            }
            snap.StatusTitle = MdcStrings.UI.STATUS_IDLE;
            snap.StatusDetail = MdcStrings.UI.STATUS_IDLE_DETAIL;
        }

        private static string BuildStatus(RemoteWorkTerminal terminal, Snapshot snap)
        {
            RemoteWorkerDock current = terminal.CurrentDock;
            if (current != null)
            {
                string template = snap.SessionActive
                    ? (string)MdcStrings.CONTROLLER_STATUS.WORKING
                    : (string)MdcStrings.CONTROLLER_STATUS.STANDBY;
                return template.Replace("{Dock}", UI.StripLinkFormatting(current.GetProperName()));
            }

            bool anyAllowed = false;
            bool allBusy = true;
            foreach (Entry e in snap.Entries)
            {
                if (!e.Allowed)
                {
                    continue;
                }
                anyAllowed = true;
                if (e.State != DockState.Busy)
                {
                    allBusy = false;
                }
            }
            if (!anyAllowed)
            {
                return snap.Restricted && snap.Entries.Count > 0
                    ? (string)MdcStrings.CONTROLLER_STATUS.NONE_CHECKED
                    : (string)MdcStrings.CONTROLLER_STATUS.NO_DOCKS;
            }
            if (allBusy)
            {
                return MdcStrings.CONTROLLER_STATUS.ALL_BUSY;
            }
            // 空闲：什么都不显示。
            return "";
        }
    }
}
