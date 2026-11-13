using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #41：作业机在梯子 / 滑竿上被判成悬空、掉回地面。
    ///
    /// 原版作业机挂的是动物用的 CreatureFallMonitor：导航器一停下（路走完、换目标、活被取消……），
    /// 只要「当前格对当前走法无效」且脚下不是实心格就开始掉。它不认梯子（落地后也只会切回地面 / 悬浮 / 游泳），
    /// 原版作业机只会平地走，所以没问题；我们让它爬梯子之后，停在梯子上（尤其是刚从地面踏上梯子、
    /// 走法还记着「地面」的那一下）就会被判成悬空。
    ///
    /// 复制人用的 FallMonitor 在这种情况下会「抓住梯子」（recoverladder：切成梯子走法、对齐到格子）。
    /// 这里照着做：作业机在我们的网格上、要掉的这一格有梯子（或滑竿）时，不掉，改成抓住它。
    /// </summary>
    internal static class WorkerLadderFall
    {
        /// <summary>要掉的这一格能不能抓住梯子 / 滑竿；能的话抓住并返回 true。</summary>
        public static bool TryMount(Navigator navigator)
        {
            if (navigator == null || navigator.NavGrid == null || navigator.NavGrid.id != WorkerClimbOption.GridId)
            {
                return false;
            }
            if (navigator.GetComponent<RemoteWorkerSM>() == null)
            {
                return false;
            }
            int cell = Grid.PosToCell(navigator);
            if (!Grid.IsValidCell(cell))
            {
                return false;
            }
            NavType mount;
            if (navigator.NavGrid.NavTable.IsValid(cell, NavType.Ladder))
            {
                mount = NavType.Ladder;
            }
            else if (navigator.NavGrid.NavTable.IsValid(cell, NavType.Pole))
            {
                mount = NavType.Pole;
            }
            else
            {
                return false;
            }
            navigator.transform.SetPosition(Grid.CellToPosCBC(cell, navigator.sceneLayer));
            navigator.SetCurrentNavType(mount);
            KBatchedAnimController anim = navigator.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.Play(navigator.NavGrid.GetIdleAnim(mount), KAnim.PlayMode.Loop);
            }
            Debug.Log($"[RemoteControllerPlus] worker grabbed {mount} at cell {cell} instead of falling");
            return true;
        }
    }

    /// <summary>#41：作业机不挂 Pickupable 的掉落器（原版 Pickupable 只在这里加掉落器）。</summary>
    [HarmonyPatch(typeof(Pickupable), "AddFaller")]
    internal static class Pickupable_AddFaller_Patch
    {
        private static bool Prefix(Pickupable __instance)
        {
            if (!WorkerClimbOption.Enabled || __instance == null || __instance.GetComponent<RemoteWorkerSM>() == null)
            {
                return true;
            }
            // 万一之前（老存档、补丁生效前）已经挂上了，摘掉。
            if (GameComps.Fallers.Has(__instance.gameObject))
            {
                GameComps.Fallers.Remove(__instance.gameObject);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(CreatureFallMonitor.Instance), nameof(CreatureFallMonitor.Instance.ShouldFall))]
    internal static class CreatureFallMonitor_ShouldFall_Patch
    {
        private static void Postfix(CreatureFallMonitor.Instance __instance, ref bool __result)
        {
            if (!__result || !WorkerClimbOption.Enabled || __instance == null)
            {
                return;
            }
            if (WorkerLadderFall.TryMount(__instance.GetComponent<Navigator>()))
            {
                __result = false;
            }
        }
    }
}
