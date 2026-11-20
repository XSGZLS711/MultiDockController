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

    /// <summary>P7（#5）：去掉作业坞的进油 / 排渣组件，挂上旧存档清理；#73 挂上运行时间统计。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DoPostConfigureComplete))]
    internal static class RemoteWorkerDockConfig_DoPostConfigureComplete_Patch
    {
        private static void Postfix(GameObject go)
        {
            LubricantOption.AdjustPrefab(go);
            go.AddOrGet<DockUptime>();
        }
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

    /// <summary>#20：作业机的寻路能力（方框范围、滑竿只能往下、锁住的门不过）。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnPrefabInit))]
    internal static class RemoteWorkerConfig_OnPrefabInit_Patch
    {
        private static void Postfix(GameObject go) => WorkerClimbOption.SetAbilities(go);
    }

    /// <summary>#20：作业机爬 / 跳时额外扣电，梯子和滑竿上的速度按复制人的比例；#40：会开门。</summary>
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

    /// <summary>
    /// #37：原版作业坞只收「和坞在同一行、左右 12 格内」的设备的活（RemoteWorkerDock.canWork，
    /// 设备登记时判一次）。#20 只放开了寻路，没放开这里，所以楼上楼下的设备根本进不了坞的活单。
    /// 打开「像复制人一样走」时改成和寻路一样的 25×25 方框；走不走得到由活本身的寻路前置条件判断。
    /// </summary>
    [HarmonyPatch(typeof(RemoteWorkerDock), "canWork")]
    internal static class RemoteWorkerDock_canWork_Patch
    {
        private static bool Prefix(RemoteWorkerDock __instance, IRemoteDockWorkTarget provider, ref bool __result)
        {
            if (!WorkerClimbOption.Enabled)
            {
                return true;
            }
            __result = WorkerClimbOption.InDockRange(__instance, provider);
            return false;
        }
    }

    /// <summary>#20 / #31：原版只亮「坞那一行里站得住的格子」；这里改成只亮作业机从坞出发真能走到的格子。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DockPathBlockingCB))]
    internal static class RemoteWorkerDockConfig_DockPathBlockingCB_Patch
    {
        private static bool Prefix(int cell, ref bool __result)
        {
            if (!WorkerClimbOption.Enabled)
            {
                return true;
            }
            __result = ReachableRangeView.IsBlocked(cell);
            return false;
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
    /// P14（#9 / #32 / #75）：「需要技能」「不能是机器人」两个前置条件也认全息（大肥鱼）。「需要技能」认全息的技能（大肥鱼会的 = 所有复制人会的合集）。
    /// 正在被大肥鱼操作的机器人，以及归有磁盘的控制器用、没有复制人在操作的机器人（调度器挑活时）都算。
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
                ChoreConsumer consumer = context.consumerState.consumer;
                if (!HologramRegistry.Contains(consumer) && !HologramRegistry.IsHologramCandidate(consumer)
                    && !DockPool.IsScanningForDuplicant(consumer))
                {
                    return false;
                }
                // #87：复制人操作、没人坐着时调度器替坞挑活，「有复制人会」就算，用的是同一份全体复制人技能合集。
                switch (data)
                {
                    case Database.SkillPerk perk: return HologramAbility.HasPerk(new HashedString(perk.Id));
                    case HashedString id: return HologramAbility.HasPerk(id);
                    case string s: return HologramAbility.HasPerk(new HashedString(s));
                    default: return false;
                }
            };

            // #75：「不能是机器人」只看有没有履历（原版作业机借坐在控制器上的复制人的履历过关）。
            // 大肥鱼操作时作业机没有履历，所以熏炉清空（原版唯一登记成远程任务、又带这条的活）永远接不到。
            // 和上面一样，只对大肥鱼在用 / 能用的作业机放行，扫地机、飞行搬运机等照原版。
            Chore.PreconditionFn originalNotARobot = __instance.IsNotARobot.fn;
            __instance.IsNotARobot.fn = (ref Chore.Precondition.Context context, object data) =>
            {
                if (originalNotARobot(ref context, data))
                {
                    return true;
                }
                ChoreConsumer consumer = context.consumerState.consumer;
                return HologramRegistry.Contains(consumer) || HologramRegistry.IsHologramCandidate(consumer)
                    || DockPool.IsScanningForDuplicant(consumer);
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
