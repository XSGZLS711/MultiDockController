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

        public static bool ContainsRobot(UnityEngine.GameObject robot)
        {
            ChoreConsumer c = robot != null ? robot.GetComponent<ChoreConsumer>() : null;
            return Contains(c);
        }

        public static void Add(ChoreConsumer consumer)
        {
            if (consumer == null || robots.Contains(consumer))
            {
                return;
            }
            HashSet<ChoreConsumer> next = new HashSet<ChoreConsumer>(robots) { consumer };
            robots = next;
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

        public static bool IsControlled(RemoteWorkTerminal terminal) => terminal != null && controlled.Contains(terminal);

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
    }
}
