using HarmonyLib;

namespace MultiDockController
{
    /// <summary>
    /// #78：作业机回坞后状态栏还挂着「正在前去制造」之类已经取消的活。
    ///
    /// 原版的顺序：
    /// - 活开始（StandardChoreBase.Begin）把「正在前去 xx」放进状态栏主栏；
    /// - 走到设备开始干（StandardWorker.StartWork）时，把主栏原来那行记成 previousStatusItem，换成「正在使用」；
    /// - 设备把活取消（比如农业站条件不满足、原油精炼器缺料）时，StandardChoreBase.End 先清主栏，
    ///   然后才停手；停手（InternalStopWork）又把记下的「正在前去 xx」贴回去。
    /// 复制人会马上接下一件活把它盖掉；作业机收工回坞、没人再盖，进坞和充电时还会照样把它「恢复」回来，
    /// 看上去就像一直卡在「正在前去制造」。
    ///
    /// 修法：作业机停手时，如果要恢复的那行属于一件已经不归它管的活（活已结束，driver 不再是它），就不恢复。
    /// 只改作业机（RemoteWorker），复制人照原版。
    /// </summary>
    [HarmonyPatch(typeof(RemoteWorker), "InternalStopWork")]
    internal static class RemoteWorker_InternalStopWork_StaleStatusPatch
    {
        private static readonly AccessTools.FieldRef<StandardWorker, StatusItemGroup.Entry> PreviousStatus =
            SafeAccess.Field<StandardWorker, StatusItemGroup.Entry>("previousStatusItem", "worker stale status fix");

        private static void Prefix(RemoteWorker __instance)
        {
            if (PreviousStatus == null)
            {
                return;
            }
            ref StatusItemGroup.Entry previous = ref PreviousStatus(__instance);
            if (previous.data is Chore chore && (chore.driver == null || chore.driver.gameObject != __instance.gameObject))
            {
                previous = default;
            }
        }
    }
}
