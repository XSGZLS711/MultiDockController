using System.Collections.Generic;

namespace MultiDockController
{
    /// <summary>
    /// 现在由全息驱动的机器人（它们的 ChoreConsumer）。
    /// 技能前置条件可能在后台线程里检查，所以用「写时复制」：主线程每次改都换一个新集合，读的地方只读引用。
    /// </summary>
    internal static class HologramRegistry
    {
        private static volatile HashSet<ChoreConsumer> robots = new HashSet<ChoreConsumer>();

        public static bool Contains(ChoreConsumer consumer) => consumer != null && robots.Contains(consumer);

        /// <summary>
        /// 同一批机器人的 GameObject，属性补丁每次查工作速度都问，省掉一次 GetComponent。
        /// 记着它是照哪一份 robots 建的：robots 换了（引用不同）就重建，所以不会留下过期的一份，哪个线程来问都一样。
        /// </summary>
        private sealed class RobotObjects
        {
            public HashSet<ChoreConsumer> Source;
            public readonly HashSet<UnityEngine.GameObject> Objects = new HashSet<UnityEngine.GameObject>();
        }

        private static volatile RobotObjects robotObjects;

        public static bool ContainsRobot(UnityEngine.GameObject robot)
        {
            if (robot == null)
            {
                return false;
            }
            HashSet<ChoreConsumer> source = robots;
            if (source.Count == 0)
            {
                return false;
            }
            RobotObjects cache = robotObjects;
            if (cache == null || cache.Source != source)
            {
                cache = new RobotObjects { Source = source };
                foreach (ChoreConsumer c in source)
                {
                    if (c != null)
                    {
                        cache.Objects.Add(c.gameObject);
                    }
                }
                robotObjects = cache;
            }
            return cache.Objects.Contains(robot);
        }

        public static void Add(ChoreConsumer consumer)
        {
            if (consumer == null || robots.Contains(consumer))
            {
                return;
            }
            robots = new HashSet<ChoreConsumer>(robots) { consumer };
        }

        public static void Remove(ChoreConsumer consumer)
        {
            if (consumer == null || !robots.Contains(consumer))
            {
                return;
            }
            HashSet<ChoreConsumer> next = new HashSet<ChoreConsumer>(robots);
            next.Remove(consumer);
            robots = next;
        }
    
        // ---- 由全息接管的控制器（有磁盘时复制人不来领它的远程任务）----

        private static volatile HashSet<RemoteWorkTerminal> controlled = new HashSet<RemoteWorkTerminal>();

        /// <summary>现在由大肥鱼接管的控制器（只读，别改）。</summary>
        public static IEnumerable<RemoteWorkTerminal> ControlledTerminals => controlled;

        public static bool IsControlled(RemoteWorkTerminal terminal) => terminal != null && controlled.Contains(terminal);

        /// <summary>现在有没有任何控制器由大肥鱼接管。</summary>
        public static bool AnyControlled => controlled.Count > 0;

        public static void SetControlled(RemoteWorkTerminal terminal, bool on)
        {
            if (terminal == null || controlled.Contains(terminal) == on)
            {
                return;
            }
            HashSet<RemoteWorkTerminal> next = new HashSet<RemoteWorkTerminal>(controlled);
            if (on)
            {
                next.Add(terminal);
            }
            else
            {
                next.Remove(terminal);
            }
            controlled = next;
        }

        // ---- #32：由大肥鱼接管的控制器能用到的机器人（调度器替坞挑活时，按大肥鱼的技能算）----

        private static readonly Dictionary<RemoteWorkTerminal, List<RemoteWorkerSM>> eligibleByTerminal =
            new Dictionary<RemoteWorkTerminal, List<RemoteWorkerSM>>();

        private static volatile Dictionary<ChoreConsumer, RemoteWorkerSM> eligible = new Dictionary<ChoreConsumer, RemoteWorkerSM>();

        /// <summary>
        /// 这台机器人归有磁盘的控制器（大肥鱼）用，而且现在没有复制人在操作它：挑活时按大肥鱼的技能算。
        /// 复制人正在操作时用复制人自己的技能（原版）。
        /// </summary>
        public static bool IsHologramCandidate(ChoreConsumer consumer)
        {
            return consumer != null && eligible.TryGetValue(consumer, out RemoteWorkerSM robot)
                && robot != null && !robot.ActivelyControlled;
        }

        /// <summary>主线程调用：登记（robots 为 null 时清掉）一台控制器能用到的机器人。没变化就什么都不做。</summary>
        public static void SetEligible(RemoteWorkTerminal terminal, List<RemoteWorkerSM> robots)
        {
            if (terminal == null)
            {
                return;
            }
            eligibleByTerminal.TryGetValue(terminal, out List<RemoteWorkerSM> old);
            if (SameRobots(old, robots))
            {
                return;
            }
            if (robots == null || robots.Count == 0)
            {
                eligibleByTerminal.Remove(terminal);
            }
            else
            {
                eligibleByTerminal[terminal] = robots;
            }
            Dictionary<ChoreConsumer, RemoteWorkerSM> next = new Dictionary<ChoreConsumer, RemoteWorkerSM>();
            foreach (List<RemoteWorkerSM> list in eligibleByTerminal.Values)
            {
                foreach (RemoteWorkerSM robot in list)
                {
                    ChoreConsumer c = robot != null ? robot.GetComponent<ChoreConsumer>() : null;
                    if (c != null)
                    {
                        next[c] = robot;
                    }
                }
            }
            eligible = next;
        }

        private static bool SameRobots(List<RemoteWorkerSM> a, List<RemoteWorkerSM> b)
        {
            int na = a != null ? a.Count : 0;
            int nb = b != null ? b.Count : 0;
            if (na != nb)
            {
                return false;
            }
            for (int i = 0; i < na; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
