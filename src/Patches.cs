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
            HologramOperator.ConfigurePrefab(go);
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
    /// <summary>P12（#9）：全息操作时，机器人的属性表取全息的（原版取坐在控制器前的复制人，没人时是 null）。</summary>
    [HarmonyPatch(typeof(RemoteWorker), nameof(RemoteWorker.GetAttributes))]
    internal static class RemoteWorker_GetAttributes_Patch
    {
        private static void Postfix(RemoteWorker __instance, ref Klei.AI.Attributes __result)
        {
            if (__result == null && HologramRegistry.ContainsRobot(__instance.gameObject))
            {
                __result = HologramAbility.GetAttributes(__instance.gameObject);
            }
        }
    }

    /// <summary>P13（#9）：同上，属性换算（工作速度）取全息的。</summary>
    [HarmonyPatch(typeof(RemoteWorker), nameof(RemoteWorker.GetAttributeConverter))]
    internal static class RemoteWorker_GetAttributeConverter_Patch
    {
        private static void Postfix(RemoteWorker __instance, string id, ref Klei.AI.AttributeConverterInstance __result)
        {
            if (__result == null && HologramRegistry.ContainsRobot(__instance.gameObject))
            {
                __result = HologramAbility.GetAttributeConverter(__instance.gameObject, id);
            }
        }
    }

    /// <summary>
    /// P14（#9）：「需要技能」前置条件也认全息的技能。
    /// 任务创建时会把前置条件（结构体，连同检查函数）复制进去，所以要在 ChorePreconditions 建好时就换掉检查函数；
    /// 每局游戏会重新建一次，所以挂在构造函数上。只对 HologramRegistry 里的机器人放宽，其它照原版。
    /// </summary>
    [HarmonyPatch(typeof(ChorePreconditions), MethodType.Constructor)]
    internal static class ChorePreconditions_Ctor_Patch
    {
        private static void Postfix(ChorePreconditions __instance)
        {
            Chore.PreconditionFn original = __instance.HasSkillPerk.fn;
            __instance.HasSkillPerk.fn = (ref Chore.Precondition.Context context, object data) =>
            {
                if (original(ref context, data))
                {
                    return true;
                }
                if (!HologramRegistry.Contains(context.consumerState.consumer))
                {
                    return false;
                }
                switch (data)
                {
                    case Database.SkillPerk perk: return HologramAbility.HasPerk(new HashedString(perk.Id));
                    case HashedString id: return HologramAbility.HasPerk(id);
                    case string s: return HologramAbility.HasPerk(new HashedString(s));
                    default: return false;
                }
            };
        }
    }
}

namespace MultiDockController
{
    /// <summary>
    /// P15（#9）：控制器由全息接管（有磁盘）时，复制人收集不到它的远程任务，也就不会走过来。
    /// 已经领了、正在走过来或者坐着的复制人不受影响，做完这一单。
    /// </summary>
    [HarmonyPatch(typeof(RemoteChore), nameof(RemoteChore.CollectChores))]
    internal static class RemoteChore_CollectChores_Patch
    {
        private static readonly AccessTools.FieldRef<RemoteChore, RemoteWorkTerminal> Terminal =
            AccessTools.FieldRefAccess<RemoteChore, RemoteWorkTerminal>("terminal");

        private static bool Prefix(RemoteChore __instance)
        {
            return !HologramRegistry.IsControlled(Terminal(__instance));
        }
    }
}
