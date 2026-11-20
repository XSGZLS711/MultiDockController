using HarmonyLib;

namespace MultiDockController
{
    /// <summary>
    /// P86（#86）「造出新作业机时，先冒出一台求救、消失，再重新组装」。
    ///
    /// 原版作业机的状态机（<c>RemoteWorkerSM.States</c>）一启动就进 <c>uncontrolled</c>，第一条进入动作要转去
    /// <c>new_worker</c> 播组装动画；转到子状态前，状态机会先把 <c>uncontrolled</c> 剩下的进入动作跑完，
    /// 其中一条是 <c>Transition(incapacitated.lost, Not(CanReachDepot))</c>。
    /// <c>CanReachDepot</c> 查 <see cref="Navigator.PathGrid"/>，而作业机身上没有定时探路的东西，只有状态机 <c>root</c>
    /// 每 4 秒调一次 <see cref="Navigator.UpdateProbe"/>：刚生成时一次都没探过，查哪一格都是「到不了」。
    /// 于是它先进了 <c>lost</c>（求救动画 + 警告），等最多 4 秒探过路才恢复，绕一圈回到 <c>new_worker</c>。
    /// 读档时每台作业机也会这样闪一下。
    ///
    /// 这里在状态机启动前先探一次路。作业机就生成在作业坞那一格，探完自己这一格一定可达，直接进组装。
    /// 探路要用的东西（网格、寻路能力）都是 prefab 初始化阶段配好的，早于任何组件的 OnSpawn；
    /// 当前格子由原版 <c>PathFinderAbilities.Refresh</c> 在探路时自己取，不依赖 <see cref="Navigator"/> 先生成。
    /// </summary>
    [HarmonyPatch(typeof(RemoteWorkerSM), "OnSpawn")]
    internal static class RemoteWorkerSM_OnSpawn_FirstProbePatch
    {
        private static void Prefix(RemoteWorkerSM __instance)
        {
            Navigator navigator = __instance.GetComponent<Navigator>();
            if (navigator != null && navigator.PathGrid != null && navigator.NavGrid != null)
            {
                navigator.UpdateProbe(forceUpdate: true);
            }
        }
    }
}
