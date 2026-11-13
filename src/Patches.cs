using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>P1：给远程控制器挂上调度组件；按设置去掉数据磁盘相关组件（#7）。</summary>
    [HarmonyPatch(typeof(RemoteWorkTerminalConfig), nameof(RemoteWorkTerminalConfig.DoPostConfigureComplete))]
    internal static class RemoteWorkTerminalConfig_DoPostConfigureComplete_Patch
    {
        private static void Postfix(GameObject go)
        {
            go.AddOrGet<MultiDockControllerComponent>();
            DataDiskOption.StripFromPrefab(go);
        }
    }

    /// <summary>
    /// P4：控制器手上没有坞（空闲）时，原版会转到「没有作业坞」并亮红色感叹号。
    /// 由本 mod 管的控制器一律当作有坞：控制器保持在线、不报警；
    /// 真没有可用的作业坞时，由我们自己的中性状态「没有可用的作业坞」提示。
    /// </summary>
    [HarmonyPatch(typeof(RemoteWorkTerminalSM.States), nameof(RemoteWorkTerminalSM.States.HasAssignedDock))]
    internal static class RemoteWorkTerminalSM_HasAssignedDock_Patch
    {
        private static void Postfix(RemoteWorkTerminalSM.StatesInstance smi, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            MultiDockControllerComponent owner = smi.master.GetComponent<MultiDockControllerComponent>();
            if (owner != null)
            {
                __result = true;
            }
        }
    }

    /// <summary>P2：侧边栏内容换成「模式 + 状态 + 作业坞列表」。</summary>
    [HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "RefreshOptions")]
    internal static class RemoteWorkTerminalSidescreen_RefreshOptions_Patch
    {
        private static bool Prefix(RemoteWorkTerminalSidescreen __instance)
        {
            return !SideScreenView.Render(__instance);
        }
    }

    /// <summary>P3：侧边栏标题。</summary>
    [HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), nameof(RemoteWorkTerminalSidescreen.GetTitle))]
    internal static class RemoteWorkTerminalSidescreen_GetTitle_Patch
    {
        private static bool Prefix(ref string __result)
        {
            MdcStrings.EnsureLanguage();
            __result = MdcStrings.UI.TITLE;
            return false;
        }
    }
}

namespace MultiDockController
{
    /// <summary>P6（#5）：作业坞的液体进口 / 出口按开关去掉。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.CreateBuildingDef))]
    internal static class RemoteWorkerDockConfig_CreateBuildingDef_Patch
    {
        private static void Postfix(BuildingDef __result) => LubricantOption.AdjustDef(__result);
    }

    /// <summary>P7（#5）：去掉作业坞的进油 / 排渣组件，挂上旧存档清理。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DoPostConfigureComplete))]
    internal static class RemoteWorkerDockConfig_DoPostConfigureComplete_Patch
    {
        private static void Postfix(GameObject go) => LubricantOption.AdjustPrefab(go);
    }

    /// <summary>P8（#5）：机器人每秒耗油 / 产粘渣按开关跳过。</summary>
    [HarmonyPatch(typeof(RemoteWorkerSM), nameof(RemoteWorkerSM.TickResources))]
    internal static class RemoteWorkerSM_TickResources_Patch
    {
        private static bool Prefix(RemoteWorkerSM __instance, float dt) => LubricantOption.TickResources(__instance, dt);
    }

    /// <summary>P9（#5）：回坞保养跳过排渣 / 加油两步（连动画一起）。</summary>
    [HarmonyPatch(typeof(RemoteWorkerSM.States), nameof(RemoteWorkerSM.States.InitializeStates))]
    internal static class RemoteWorkerSM_States_InitializeStates_Patch
    {
        private static void Postfix(RemoteWorkerSM.States __instance) => LubricantOption.RewireMaintenance(__instance);
    }

    /// <summary>P10（#5）：不需要润滑油时，机器人的「缺油」状态不再出现。</summary>
    [HarmonyPatch(typeof(RemoteWorkerOilMonitor), nameof(RemoteWorkerOilMonitor.Oil), MethodType.Getter)]
    internal static class RemoteWorkerOilMonitor_Oil_Patch
    {
        private const float PretendFull = 20f;

        private static void Postfix(ref float __result)
        {
            if (!LubricantOption.NeedsLubricant)
            {
                __result = PretendFull;
            }
        }
    }

    /// <summary>#20：登记作业机自己的寻路网格（从复制人的网格里筛出地面 / 梯子 / 滑竿的走法）。</summary>
    [HarmonyPatch(typeof(GameNavGrids), MethodType.Constructor, typeof(Pathfinding))]
    internal static class GameNavGrids_Ctor_Patch
    {
        private static void Postfix(GameNavGrids __instance, Pathfinding pathfinding) => WorkerClimbOption.CreateGrid(__instance, pathfinding);
    }

    /// <summary>#20：作业机 prefab 换寻路网格、放大探测窗口、补滑竿动画。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.CreatePrefab))]
    internal static class RemoteWorkerConfig_CreatePrefab_Patch
    {
        private static void Postfix(GameObject __result) => WorkerClimbOption.AdjustPrefab(__result);
    }

    /// <summary>#20：作业机的寻路能力（方框范围、滑竿只能往下、不过关着的门）。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnPrefabInit))]
    internal static class RemoteWorkerConfig_OnPrefabInit_Patch
    {
        private static void Postfix(GameObject go) => WorkerClimbOption.SetAbilities(go);
    }

    /// <summary>#20：作业机爬 / 跳时额外扣电，梯子和滑竿上的速度按复制人的比例。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnSpawn))]
    internal static class RemoteWorkerConfig_OnSpawn_Patch
    {
        private static void Postfix(GameObject go) => WorkerClimbOption.AddTransitionLayer(go);
    }

    /// <summary>#20：作业坞的范围显示改成 25×25 的方框（建造预览、施工中、建成后都走这个方法）。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), "AddVisualizer")]
    internal static class RemoteWorkerDockConfig_AddVisualizer_Patch
    {
        private static void Postfix(GameObject prefab) => WorkerClimbOption.AdjustVisualizer(prefab);
    }

    /// <summary>#20：原版只亮「坞那一行里站得住的格子」；方框范围下整块都亮。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DockPathBlockingCB))]
    internal static class RemoteWorkerDockConfig_DockPathBlockingCB_Patch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!WorkerClimbOption.Enabled)
            {
                return true;
            }
            __result = false;
            return false;
        }
    }
}
