using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #85「作业机一收获就崩溃」：给作业机补齐「拿工具枪干活」要用的东西。
    ///
    /// 原版干活分两种。操作建筑的活，<c>Workable.GetAnim</c> 只给一套覆盖动画；原版作业机只做这一种，
    /// 所以 <c>RemoteWorkerConfig</c> 没给它配别的。拿工具枪远远指着干的活（<c>multitoolContext</c> 有值：
    /// 收获、挖、建……），<c>Workable.GetAnim</c> 会新建一个 <c>MultitoolController</c>，它一进来就
    /// <c>root.ToggleSnapOn("dig")</c>：到干活的人身上找 <see cref="SnapOn"/>，把工具枪挂到右手，再播 <c>dig_*</c> 那套动作。
    /// 作业机身上没有 <see cref="SnapOn"/>，原版报「RemoteWorker does not have component SnapOn」后空引用，游戏崩溃。
    /// 模组交给作业机的活里，收获（#57，<c>Harvestable</c>）就是拿工具枪的。
    ///
    /// 这里让作业机和复制人用同一套：
    /// - <see cref="SnapOn"/> 组件，工具枪的挂点从复制人 prefab 上原样拷（不自己抄一份表，原版以后加工具也跟着有）；
    /// - 工具枪动作所在的动画文件（站在地上 / 梯子上的在 default 里，滑竿上的在 firepole 里）；
    /// - 光束：原版 <c>BaseMinionConfig.SetupLaserEffects</c>。
    /// </summary>
    internal static class WorkerMultitool
    {
        /// <summary><c>MultitoolController</c> 写死的挂点名：<c>root.ToggleSnapOn("dig")</c>，各种工具枪按 context 区分。</summary>
        private const string ToolPoint = "dig";

        private static readonly string[] ToolAnimFiles =
        {
            "anim_construction_default_kanim",
            "anim_construction_firepole_kanim"
        };

        /// <summary>作业机 prefab 建好时：补动画文件、挂 <see cref="SnapOn"/>、建光束。和原版给复制人配这些是同一个时机。</summary>
        public static void AdjustPrefab(GameObject prefab)
        {
            if (prefab == null)
            {
                return;
            }
            KBatchedAnimController controller = prefab.GetComponent<KBatchedAnimController>();
            if (controller != null)
            {
                List<KAnimFile> files = new List<KAnimFile>(controller.AnimFiles);
                foreach (string name in ToolAnimFiles)
                {
                    KAnimFile file = Assets.GetAnim(name);
                    if (file != null && !files.Contains(file))
                    {
                        files.Add(file);
                    }
                }
                controller.AnimFiles = files.ToArray();
            }
            prefab.AddOrGet<SnapOn>();
            BaseMinionConfig.SetupLaserEffects(prefab);
        }

        /// <summary>所有实体注册完之后（这时复制人的 prefab 一定在了）：把复制人的工具枪挂点拷给作业机。</summary>
        public static void CopyToolPoints()
        {
            GameObject robot = Assets.TryGetPrefab(RemoteWorkerConfig.ID);
            if (robot == null)
            {
                // 没有仿生 DLC 就没有作业机。
                return;
            }
            GameObject minion = Assets.TryGetPrefab(MinionConfig.ID);
            SnapOn source = minion != null ? minion.GetComponent<SnapOn>() : null;
            if (source == null)
            {
                Debug.LogWarning("[RemoteControllerPlus] multitool: duplicant prefab has no SnapOn; the remote worker gets no tool points.");
                return;
            }
            SnapOn target = robot.AddOrGet<SnapOn>();
            target.snapPoints.RemoveAll(p => p.pointName == ToolPoint);
            int copied = 0;
            foreach (SnapOn.SnapPoint point in source.snapPoints)
            {
                if (point.pointName != ToolPoint)
                {
                    continue;
                }
                target.snapPoints.Add(new SnapOn.SnapPoint
                {
                    pointName = point.pointName,
                    automatic = point.automatic,
                    context = point.context,
                    buildFile = point.buildFile,
                    overrideSymbol = point.overrideSymbol
                });
                copied++;
            }
            Debug.Log($"[RemoteControllerPlus] multitool: remote worker got {copied} tool point(s).");
        }
    }

    /// <summary>P85a（#85）：作业机 prefab 补工具枪动作、<see cref="SnapOn"/> 和光束。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.CreatePrefab))]
    internal static class RemoteWorkerConfig_CreatePrefab_MultitoolPatch
    {
        private static void Postfix(GameObject __result) => WorkerMultitool.AdjustPrefab(__result);
    }

    /// <summary>P85b（#85）：所有实体注册完后，把复制人的工具枪挂点拷给作业机。</summary>
    [HarmonyPatch(typeof(EntityConfigManager), nameof(EntityConfigManager.LoadGeneratedEntities))]
    internal static class EntityConfigManager_LoadGeneratedEntities_MultitoolPatch
    {
        private static void Postfix() => WorkerMultitool.CopyToolPoints();
    }
}
