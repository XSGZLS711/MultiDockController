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
