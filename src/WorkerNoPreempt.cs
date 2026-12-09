using HarmonyLib;

namespace MultiDockController
{
    /// <summary>
    /// #98：远程作业机不会「抢活」，所以别人已经接下的活对它不算「可以抢」。
    ///
    /// 原版有些活是可以抢的（收获：<c>Harvestable</c> 建 <c>WorkChore</c> 时 <c>is_preemptable: true</c>）。
    /// 原版前置条件 <c>IsPreemptable</c> = <c>isAttemptingOverride || chore.CanPreempt(context) || chore.driver == null</c>，
    /// 所以别人接了的收获活照样能被挑中。复制人接活走 <c>ChoreDriver.BeginChore</c>，会先让对方 <c>Fail("Preemption!")</c> 再开工；
    /// 远程作业机接活却走 <c>RemoteWorkerSM.SetNextChore</c> → <c>chore.Reserve(driver)</c>，不抢，
    /// driver 已经有人时原版 <c>StandardChoreBase.Reserve</c> 报「driver already set」，游戏跳到错误界面。
    /// 原版作业机能做的设备活都不能抢，所以原版碰不到；#57 让作业机收获以后才有。
    ///
    /// 做法和 P14（Patches.ChorePreconditions_Ctor_Patch）一样：ChorePreconditions 建好时把 IsPreemptable 的检查函数包一层
    /// （任务创建时会把前置条件连同检查函数复制进去，所以要在这里换）。不去补 StandardChoreBase.CanPreempt：
    /// 它只有一行，子类 Chore&lt;T&gt;.CanPreempt 用 base 调它，JIT 可能把它内联掉，补丁就不生效。
    ///
    /// 在这里改，大肥鱼（<see cref="DockPool.TryFindBest"/>）和复制人（原版 <c>RemoteChore</c> → <c>RemoteWorkerDock.CollectChores</c>）
    /// 两条路都在原版前置条件这一步被挡住，任务页的原因栏里也照原版显示这一条前置条件（IS_PREEMPTABLE）。
    /// <c>IsPreemptable</c> 只在主线程跑；<c>RemoteChore</c> 开工前还会在主线程把子活的前置条件再跑一遍，没有线程时差。
    /// </summary>
    internal static class WorkerNoPreempt
    {
        /// <summary>这件活别人（另一台作业机或复制人）已经接了，而来挑活的是远程作业机。</summary>
        public static bool Blocks(Chore chore, ChoreConsumerState state)
        {
            if (chore == null || state == null)
            {
                return false;
            }
            ChoreDriver driver = chore.driver;
            if (driver == null || driver == state.choreDriver)
            {
                return false;
            }
            // 作业机身上的 WorkerBase 是原版 RemoteWorker（RemoteWorkerConfig 加的），复制人是 StandardWorker。
            return state.worker is RemoteWorker;
        }
    }

    [HarmonyPatch(typeof(ChorePreconditions), MethodType.Constructor)]
    internal static class ChorePreconditions_Ctor_NoPreemptPatch
    {
        private static void Postfix(ChorePreconditions __instance)
        {
            Chore.PreconditionFn original = __instance.IsPreemptable.fn;
            __instance.IsPreemptable.fn = (ref Chore.Precondition.Context context, object data) =>
                original(ref context, data) && !WorkerNoPreempt.Blocks(context.chore, context.consumerState);
        }
    }
}
