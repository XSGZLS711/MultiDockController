namespace MultiDockController
{
    /// <summary>
    /// #73：详情面板里的「运行时间」（本周期 / 上周期 / 上 5 周期）。
    /// 原版只按 Operational.IsActive 记时间（Operational.AddTimeData），谁调 Operational.SetActive 谁才算在运行；
    /// 耗电（EnergyConsumer.WattsUsed）和发热也看同一个 IsActive。
    /// 原版远程控制器、作业坞从不调 SetActive（反编译查过：RemoteWorkTerminal / RemoteWorkerDock 及其状态机都没有），
    /// 所以运行时间永远 0%，定好的 120 W 也从没用上；信号中转站照抄了自动化信号广播器，同样没调。
    /// 这里按原版其它建筑的做法（如电池充电器、研究站：干活时 SetActive(true)，停下 SetActive(false)）补上。
    /// </summary>
    internal static class BuildingUptime
    {
        /// <summary>
        /// 不能运行（禁用、断电……）时原版 UpdateOperational 已经把 IsActive 关掉；这里也绝不在不能运行时打开，
        /// 否则会记成在运行。
        /// </summary>
        public static void Set(Operational operational, bool working)
        {
            if (operational == null)
            {
                return;
            }
            bool active = working && operational.IsOperational;
            if (operational.IsActive != active)
            {
                operational.SetActive(active);
            }
        }
    }

    /// <summary>
    /// #73：作业坞的运行时间 = 坞里的机器人被控制器操作着（原版 RemoteWorkerDock.StartWorking 置 ActivelyControlled，
    /// StopWorking 清掉；复制人和大肥鱼都走这两步）。每秒对一次，和控制器的调度节奏一样。
    /// </summary>
    public sealed class DockUptime : KMonoBehaviour, ISim1000ms
    {
#pragma warning disable CS0649 // 由游戏注入
        [MyCmpGet]
        private Operational operational;

        [MyCmpGet]
        private RemoteWorkerDock dock;
#pragma warning restore CS0649

        public void Sim1000ms(float dt)
        {
            RemoteWorkerSM robot = dock != null ? dock.RemoteWorker : null;
            BuildingUptime.Set(operational, robot != null && robot.ActivelyControlled);
        }
    }
}
