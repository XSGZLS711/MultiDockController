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
    }
}
