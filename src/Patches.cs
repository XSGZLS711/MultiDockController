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
}

namespace MultiDockController
{
    /// <summary>P11（#6）：科技刚建好时，把远程控制器和远程作业坞挪到更早的科技。</summary>
    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    internal static class Db_Initialize_Patch
    {
        private static void Postfix() => TechOption.Apply();
    }
}
