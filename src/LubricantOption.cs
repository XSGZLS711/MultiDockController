using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #5「作业坞需要润滑油」/「作业坞排放粘渣油」。
    ///
    /// 原版：机器人被操作期间每秒消耗 1/30 kg 润滑油（齿轮油等），变成等量粘渣油存在身上；
    /// 回坞后依次「充电 → 排粘渣 → 加油」，坞有液体进口（润滑油）和出口（粘渣油）。
    ///
    /// 两个开关的关系：粘渣油只由消耗的润滑油变来。
    /// - 关「需要润滑油」：不耗油也就不产粘渣油，进口、出口、排渣、加油全部去掉（「排放粘渣油」开关此时不起作用）。
    /// - 只关「排放粘渣油」：照常耗油、照常加油，但不产生粘渣油，出口和排渣这一步去掉。
    /// 改建筑定义只能在启动时生效，所以要重启游戏。
    /// </summary>
    internal static class LubricantOption
    {
        public static bool NeedsLubricant => PlusOptions.Instance.DockUsesLubricant;

        /// <summary>会不会产生粘渣油：要耗油、而且没关排放。</summary>
        public static bool MakesGunk => NeedsLubricant && PlusOptions.Instance.DockEmitsGunk;

        public static bool IsVanilla => NeedsLubricant && MakesGunk;

        /// <summary>原版每秒耗油量（RemoteWorkerSM.TickResources 里的常数）。</summary>
        private const float OilPerSecond = 1f / 30f;

        /// <summary>原版每秒耗电（同上）。</summary>
        private const float PowerPerSecond = 0.1f;

        // ---- 建筑定义 ----

        public static void AdjustDef(BuildingDef def)
        {
            if (!NeedsLubricant)
            {
                def.InputConduitType = ConduitType.None;
            }
            if (!MakesGunk)
            {
                def.OutputConduitType = ConduitType.None;
            }
            if (def.InputConduitType == ConduitType.None && def.OutputConduitType == ConduitType.None)
            {
                def.ViewMode = OverlayModes.Power.ID;
            }
        }

        public static void AdjustPrefab(GameObject go)
        {
            if (!NeedsLubricant)
            {
                Destroy<ConduitConsumer>(go);
            }
            if (!MakesGunk)
            {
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
            if (IsVanilla)
            {
                return true;
            }
            RemoteWorkerCapacitor power = worker.GetComponent<RemoteWorkerCapacitor>();
            if (power != null)
            {
                power.ApplyDeltaEnergy(-PowerPerSecond * dt);
            }
            if (NeedsLubricant)
            {
                // 照常耗油，但不产生粘渣油。
                Storage storage = worker.GetComponent<Storage>();
                if (storage != null)
                {
                    storage.ConsumeAndGetDisease(GameTags.LubricatingOil, OilPerSecond * dt,
                        out float _, out var _, out float _);
                }
            }
            return false;
        }

        // ---- 回坞保养：跳过排渣 / 加油 ----

        /// <summary>RemoteWorkerSM.States.InitializeStates 后缀：在要跳过的保养状态最前面插一个「直接跳走」。</summary>
        public static void RewireMaintenance(RemoteWorkerSM.States sm)
        {
            if (IsVanilla)
            {
                return;
            }
            var working = sm.uncontrolled.working;
            GameStateMachine<RemoteWorkerSM.States, RemoteWorkerSM.StatesInstance, RemoteWorkerSM, object>.State afterDrain =
                NeedsLubricant ? working.fill_oil : sm.uncontrolled.idle;
            if (!MakesGunk)
            {
                SkipTo(working.drain_gunk, afterDrain);
            }
            if (!NeedsLubricant)
            {
                SkipTo(working.fill_oil, sm.uncontrolled.idle);
            }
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

    /// <summary>作业坞生成时：按开关把坞里存着、已经用不上的润滑油 / 粘渣油掉出来（旧存档）。炼机器人用的钢不动。</summary>
    internal sealed class LubricantCleanup : KMonoBehaviour
    {
        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (LubricantOption.IsVanilla)
            {
                return;
            }
            Storage storage = GetComponent<Storage>();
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
                if ((oil && !LubricantOption.NeedsLubricant) || (gunk && !LubricantOption.MakesGunk))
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
