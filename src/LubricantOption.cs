using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #5 + #29「作业坞不再需要润滑油，也不排放粘渣油」。
    ///
    /// 原版：机器人被操作期间每秒消耗 1/30 kg 润滑油（齿轮油等），变成等量粘渣油存在身上；
    /// 回坞后依次「充电 → 排粘渣 → 加油」，坞有液体进口（润滑油）和出口（粘渣油）。
    ///
    /// 勾上时：不耗油也就不产粘渣油（粘渣油只由消耗的润滑油变来），进口、出口、排渣、加油全部去掉。
    /// 改建筑定义只能在启动时生效，所以要重启游戏。
    /// </summary>
    internal static class LubricantOption
    {
        /// <summary>
        /// 开着就是原版行为；关掉时进口、出口、耗油、排渣、加油全部去掉。
        /// 设置要重启才生效（建筑定义启动时就定了），所以第一次读到就记住：作业机每帧都要问（TickResources）。
        /// </summary>
        public static bool NeedsLubricant => needsLubricant ?? (needsLubricant = !PlusOptions.Instance.DockNoLubricant).Value;

        private static bool? needsLubricant;

        /// <summary>原版每秒耗电（RemoteWorkerSM.TickResources 里的常数）。</summary>
        private const float PowerPerSecond = 0.1f;

        // ---- 建筑定义 ----

        public static void AdjustDef(BuildingDef def)
        {
            if (!NeedsLubricant)
            {
                def.InputConduitType = ConduitType.None;
                def.OutputConduitType = ConduitType.None;
                def.ViewMode = OverlayModes.Power.ID;
            }
        }

        public static void AdjustPrefab(GameObject go)
        {
            if (!NeedsLubricant)
            {
                Destroy<ConduitConsumer>(go);
                Destroy<ConduitDispenser>(go);
            }
            go.AddOrGet<LubricantCleanup>();
        }

        private static void Destroy<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c != null)
            {
                Object.DestroyImmediate(c);
            }
        }

        // ---- 机器人每秒消耗 ----

        /// <summary>RemoteWorkerSM.TickResources 前缀：按开关只做该做的部分。返回 false 表示原版那段不再跑。</summary>
        public static bool TickResources(RemoteWorkerSM worker, float dt)
        {
            if (NeedsLubricant)
            {
                return true;
            }
            RemoteWorkerCapacitor power = worker.GetComponent<RemoteWorkerCapacitor>();
            if (power != null)
            {
                power.ApplyDeltaEnergy(-PowerPerSecond * dt);
            }
            return false;
        }

        // ---- 回坞保养：跳过排渣 / 加油 ----

        /// <summary>
        /// RemoteWorkerSM.States.InitializeStates 后缀调用。
        /// #101（A3-4）：下面按名字用到原版的状态字段（uncontrolled.working.drain_gunk 之类）。游戏更新改了名字时，
        /// 出错发生在原版作业机状态机初始化的半路上，逐个装补丁（SafeAccess.PatchEach）管不到，所有作业机都会坏掉。
        /// 所以在这里兜住：出错只关掉「跳过保养」这一项（作业机照原版回坞排渣 / 加油），记一条警告。
        /// 真正碰原版字段的代码放在单独的方法里（不内联），字段对不上时 JIT 编译那个方法才抛错，这里接得住。
        /// </summary>
        public static void RewireMaintenanceSafely(RemoteWorkerSM.States sm)
        {
            if (NeedsLubricant)
            {
                return;
            }
            try
            {
                RewireMaintenance(sm);
            }
            catch (System.Exception e)
            {
                SafeAccess.WarnOnce("lubricant:rewire",
                    "skipping the dock's drain / refill steps failed (game updated?), robots do the vanilla maintenance: "
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>在要跳过的保养状态最前面插一个「直接跳走」。</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RewireMaintenance(RemoteWorkerSM.States sm)
        {
            var working = sm.uncontrolled.working;
            SkipTo(working.drain_gunk, sm.uncontrolled.idle);
            SkipTo(working.fill_oil, sm.uncontrolled.idle);
        }

        private static void SkipTo(
            GameStateMachine<RemoteWorkerSM.States, RemoteWorkerSM.StatesInstance, RemoteWorkerSM, object>.State state,
            GameStateMachine<RemoteWorkerSM.States, RemoteWorkerSM.StatesInstance, RemoteWorkerSM, object>.State target)
        {
            state.Enter(smi => smi.GoTo(target));
            // Enter 加在最后；挪到最前，这样原版的 ToggleWork（开始排渣 / 加油的动画）还没开始就跳走了。
            List<StateMachine.Action> actions = state.enterActions;
            StateMachine.Action skip = actions[actions.Count - 1];
            actions.RemoveAt(actions.Count - 1);
            actions.Insert(0, skip);
        }
    }

    /// <summary>
    /// 旧存档清理：按开关把已经用不上的润滑油 / 粘渣油掉出来。
    /// - 作业坞自己的存储：坞生成时清一次（炼机器人用的钢不动）。
    /// - 坞里机器人身上的存储：机器人可能比坞晚生成，所以每秒看一眼，每台机器人清一次。
    /// </summary>
    internal sealed class LubricantCleanup : KMonoBehaviour, ISim1000ms
    {
#pragma warning disable CS0649 // 由游戏注入
        [MyCmpGet]
        private RemoteWorkerDock dock;
#pragma warning restore CS0649

        private RemoteWorkerSM cleanedRobot;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (!LubricantOption.NeedsLubricant)
            {
                DropUnused(GetComponent<Storage>());
            }
        }

        public void Sim1000ms(float dt)
        {
            if (LubricantOption.NeedsLubricant || dock == null)
            {
                return;
            }
            RemoteWorkerSM robot = dock.RemoteWorker;
            if (robot == null || robot == cleanedRobot)
            {
                return;
            }
            cleanedRobot = robot;
            DropUnused(robot.GetComponent<Storage>());
        }

        /// <summary>把存储里用不上的润滑油 / 粘渣油掉出来（液体会装成瓶掉在地上）。</summary>
        private static void DropUnused(Storage storage)
        {
            if (storage == null)
            {
                return;
            }
            List<GameObject> drop = new List<GameObject>();
            foreach (GameObject item in storage.items)
            {
                if (item == null)
                {
                    continue;
                }
                KPrefabID id = item.GetComponent<KPrefabID>();
                PrimaryElement element = item.GetComponent<PrimaryElement>();
                bool oil = id != null && id.HasTag(GameTags.LubricatingOil);
                bool gunk = element != null && element.ElementID == SimHashes.LiquidGunk;
                if (oil || gunk)
                {
                    drop.Add(item);
                }
            }
            foreach (GameObject item in drop)
            {
                storage.Drop(item, true);
            }
        }
    }
}
