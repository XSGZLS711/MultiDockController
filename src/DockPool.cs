using System.Collections.Generic;
using System.Text;
using MultiDockController.Components;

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
            public bool HasWork;
            public Chore.Precondition.Context Best;
            public int WorldIndex;
        }

        public sealed class Snapshot
        {
            public readonly List<Entry> Entries = new List<Entry>();
            public bool SessionActive;
            public bool Restricted;
            /// <summary>本次选中的有活的坞；没有可做的活时为 null。</summary>
            public Entry Pick;
            public string StatusText = "";

            public string Signature()
            {
                StringBuilder sb = new StringBuilder(StatusText);
                sb.Append('|').Append(Restricted ? 1 : 0);
                foreach (Entry e in Entries)
                {
                    sb.Append('|').Append(e.Dock.GetInstanceID()).Append(':').Append((int)e.State)
                      .Append(e.Checked ? 'c' : '-').Append(e.IsCurrent ? 'x' : '-').Append(e.HasWork ? 'w' : '-');
                }
                return sb.ToString();
            }
        }

        public static List<RemoteWorkerDock> WorldDocks(RemoteWorkTerminal terminal)
        {
            return global::Components.RemoteWorkerDocks.GetItems(terminal.GetMyWorldId());
        }

        public static Snapshot Evaluate(MultiDockControllerComponent owner)
        {
            RemoteWorkTerminal terminal = owner.Terminal;
            Snapshot snap = new Snapshot { Restricted = owner.restrictToSelected };
            snap.SessionActive = IsSessionActive(terminal);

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
                };
                e.State = StateOf(owner, terminal, dock, e.IsCurrent);
                if (e.Allowed && e.State == DockState.Idle && TryFindBest(dock, out Chore.Precondition.Context best))
                {
                    e.HasWork = true;
                    e.Best = best;
                }
                snap.Entries.Add(e);
            }
            snap.StatusText = BuildStatus(terminal, snap);
            return snap;
        }

        /// <summary>有复制人在操作，或者复制人已经领了这个控制器的活、正往这边走：这时绝不换坞。</summary>
        private static bool IsSessionActive(RemoteWorkTerminal terminal)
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

        /// <summary>
        /// 以坞里机器人的身份，用原版的收集方法找它能做的、优先级最高的那件活。
        /// 主线程调用，所有前置条件都会完整跑一遍；比较规则和复制人挑活相同（Context.CompareTo）。
        /// </summary>
        private static bool TryFindBest(RemoteWorkerDock dock, out Chore.Precondition.Context best)
        {
            best = default;
            RemoteWorkerSM robot = dock.RemoteWorker;
            if (robot == null)
            {
                return false;
            }
            ListPool<Chore.Precondition.Context, Entry>.PooledList succeeded = ListPool<Chore.Precondition.Context, Entry>.Allocate();
            ListPool<Chore.Precondition.Context, Entry>.PooledList failed = ListPool<Chore.Precondition.Context, Entry>.Allocate();
            dock.CollectChores(robot.ConsumerState, succeeded, null, failed, false);
            bool found = false;
            foreach (Chore.Precondition.Context ctx in succeeded)
            {
                if (!ctx.IsSuccess() || ctx.chore == null)
                {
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
            return found;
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
                if (cmp > 0 || (cmp == 0 && RotationOrder(e, roundRobinIndex, n) < RotationOrder(pick, roundRobinIndex, n)))
                {
                    pick = e;
                }
            }

            if (pick != null)
            {
                // 防抖：当前坞本身有活且不比最好的差，就不换（刚收工时除外，好让同优先级轮流）。
                if (!rotate && current != null && current.HasWork && current.Best.CompareTo(pick.Best) >= 0)
                {
                    pick = current;
                }
                snap.Pick = pick;
                return pick.Dock;
            }

            // 没有可做的活：保住一个合法的坞，让控制器保持在线；都不行就 null。
            if (current != null && current.Allowed && current.State != DockState.Busy)
            {
                return current.Dock;
            }
            foreach (Entry e in snap.Entries)
            {
                if (e.Allowed && e.State != DockState.Busy)
                {
                    return e.Dock;
                }
            }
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

        // ---- 状态行文字 ----

        public static string PriorityText(Chore.Precondition.Context ctx)
        {
            if (ctx.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority)
            {
                return MdcStrings.UI.PRIORITY_EMERGENCY;
            }
            return ctx.masterPriority.priority_value.ToString();
        }

        public static string TaskName(Chore chore)
        {
            return chore?.choreType?.Name ?? "?";
        }

        private static string BuildStatus(RemoteWorkTerminal terminal, Snapshot snap)
        {
            RemoteWorkerDock current = terminal.CurrentDock;
            if (snap.SessionActive && current != null)
            {
                ChoreDriver driver = current.RemoteWorker != null ? current.RemoteWorker.GetComponent<ChoreDriver>() : null;
                Chore chore = driver != null ? driver.GetCurrentChore() : null;
                if (chore == null)
                {
                    return ((string)MdcStrings.UI.STATUS_STARTING).Replace("{Dock}", current.GetProperName());
                }
                string priority = chore.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority
                    ? (string)MdcStrings.UI.PRIORITY_EMERGENCY
                    : chore.masterPriority.priority_value.ToString();
                return ((string)MdcStrings.UI.STATUS_WORKING)
                    .Replace("{Dock}", current.GetProperName())
                    .Replace("{Priority}", priority)
                    .Replace("{Task}", TaskName(chore));
            }

            // 预测一下：PickTarget 还没跑时（侧边栏刚打开）也能显示待命信息。
            Entry best = null;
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
                if (e.HasWork && (best == null || e.Best.CompareTo(best.Best) > 0 || (e.IsCurrent && e.Best.CompareTo(best.Best) == 0)))
                {
                    best = e;
                }
            }
            if (best != null)
            {
                return ((string)MdcStrings.UI.STATUS_STANDBY)
                    .Replace("{Dock}", best.Dock.GetProperName())
                    .Replace("{Priority}", PriorityText(best.Best))
                    .Replace("{Task}", TaskName(best.Best.chore));
            }
            if (snap.Entries.Count == 0)
            {
                return MdcStrings.UI.STATUS_NO_DOCKS;
            }
            if (!anyAllowed)
            {
                return snap.Restricted ? (string)MdcStrings.UI.STATUS_NONE_CHECKED : (string)MdcStrings.UI.STATUS_NO_DOCKS;
            }
            if (allBusy)
            {
                return MdcStrings.UI.STATUS_ALL_BUSY;
            }
            return MdcStrings.UI.STATUS_IDLE;
        }
    }
}
