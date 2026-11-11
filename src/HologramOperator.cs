using System;
using System.Collections.Generic;
using KSerialization;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #9 全息投影：给控制器喂食后，没有复制人操作时，由全息代替复制人操作作业坞。
    ///
    /// 怎么当操作者：
    /// - 原版一次「远程会话」= 复制人坐在控制器前 → 坞 StartWorking（机器人受控）→ 坞 SetNextChore（把一件活交给机器人）
    ///   → 每帧 OnRemoteWorkTick 看机器人做完没有 → StopWorking。这里由本组件每秒做同样的几步。
    /// - 选哪个坞、哪件活：用调度器已经选好的 CurrentDock，再按全息的能力（HologramAbility）重新挑一次最该做的活。
    /// - 属性和技能：机器人在 HologramRegistry 里时，RemoteWorker 的属性取 HologramAbility（补丁），技能前置条件也认全息的技能（补丁）。
    ///
    /// 复制人优先：机器人回坞待机后，先等 DuplicantGraceSeconds 秒，让复制人有机会来领活；复制人一坐下，全息就退出。
    /// 吃完：手上这件活做完再停，控制器回到原版「等复制人」的状态。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class HologramOperator : KMonoBehaviour, ISim1000ms
    {
        /// <summary>
        /// 全息能吃的食物（prefab id）。只改这里。
        /// 【临时】先用寿司台的三种寿司测试；#15 的新食物「三角饭团」做好后，这里换成它一个。
        /// 每种食物对应一个送餐请求（ManualDeliveryKG 一次只能请求一种东西），所以用名单而不是单个标签。
        /// </summary>
        public static readonly string[] Foods = { "Nigiri", "Maki", "Sushi" };

        /// <summary>每周期消耗多少卡路里（游戏内部单位：千卡 × 1000）。默认 1000 千卡，相当于一个复制人一天的饭量。</summary>
        public const float CaloriesPerCycle = 1000f * 1000f;

        /// <summary>只在全息真正在操作时消耗。</summary>
        private const float CaloriesPerSecond = CaloriesPerCycle / 600f;

        /// <summary>机器人回坞待机后，先给复制人留这么久来领活。</summary>
        private const float DuplicantGraceSeconds = 5f;

        public const float FoodStorageCapacityKg = 4f;

        public static bool Enabled => PlusOptions.Instance.HologramOperator;

        [Serialize]
        private float calories;

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpReq]
        private RemoteWorkTerminal terminal;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Storage foodStorage;
        private RemoteWorkerDock activeDock;
        private float robotIdleSeconds;
        private Guid statusHandle;
        private StatusItem shownStatus;

        public bool Active => activeDock != null;
        public float Calories => calories;

        /// <summary>食物格：控制器上的第二个 Storage（第一个是原版放数据磁盘的）。</summary>
        public static Storage FindFoodStorage(GameObject go)
        {
            Storage[] storages = go.GetComponents<Storage>();
            return storages.Length >= 2 ? storages[storages.Length - 1] : null;
        }

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用：开关打开时加食物格和送餐。</summary>
        public static void ConfigurePrefab(GameObject go)
        {
            go.AddOrGet<HologramOperator>();
            if (!Enabled)
            {
                return;
            }
            Storage storage = go.AddComponent<Storage>();
            storage.capacityKg = FoodStorageCapacityKg;
            storage.showInUI = true;
            storage.SetDefaultStoredItemModifiers(new List<Storage.StoredItemModifier>
            {
                Storage.StoredItemModifier.Hide,
                Storage.StoredItemModifier.Preserve,
                Storage.StoredItemModifier.Insulate,
                Storage.StoredItemModifier.Seal,
            });
            foreach (string food in Foods)
            {
                ManualDeliveryKG delivery = go.AddComponent<ManualDeliveryKG>();
                delivery.SetStorage(storage);
                delivery.RequestedItemTag = new Tag(food);
                delivery.capacity = FoodStorageCapacityKg / Foods.Length;
                delivery.refillMass = 1f;
                delivery.MinimumMass = 1f;
                delivery.RoundFetchAmountToInt = true;
                delivery.choreTypeIDHash = Db.Get().ChoreTypes.FoodFetch.IdHash;
                delivery.operationalRequirement = Operational.State.None;
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            foodStorage = FindFoodStorage(gameObject);
        }

        protected override void OnCleanUp()
        {
            if (activeDock != null)
            {
                EndSession(stopDock: true);
            }
            SetStatus(null);
            base.OnCleanUp();
        }

        public void Sim1000ms(float dt)
        {
            if (!Enabled || foodStorage == null)
            {
                return;
            }
            if (activeDock != null)
            {
                TickSession(dt);
            }
            else
            {
                TryStartSession(dt);
            }
            UpdateStatus();
        }

        // ---- 会话 ----

        private void TickSession(float dt)
        {
            if (terminal.worker != null)
            {
                // 复制人坐下来了：会话交给他（同一个控制器、同一把坞锁），全息退出，不收工。
                EndSession(stopDock: false);
                return;
            }
            RemoteWorkerDock dock = activeDock;
            if (dock == null || dock.RemoteWorker == null)
            {
                EndSession(stopDock: dock != null);
                return;
            }
            calories = Mathf.Max(0f, calories - CaloriesPerSecond * dt);
            if (dock.OnRemoteWorkTick(dt))
            {
                // 这件活做完了（机器人没在干、也没有排着的活）。
                EndSession(stopDock: true);
            }
        }

        private void TryStartSession(float dt)
        {
            if (terminal.worker != null || DockPool.IsSessionActive(terminal))
            {
                robotIdleSeconds = 0f;
                return;
            }
            RemoteWorkerDock dock = terminal.CurrentDock;
            RemoteWorkerSM robot = dock != null ? dock.RemoteWorker : null;
            if (robot == null || !dock.IsOperational || !dock.AvailableForWorkBy(terminal)
                || !robot.Available || robot.RequiresMaintnence)
            {
                robotIdleSeconds = 0f;
                return;
            }
            robotIdleSeconds += dt;
            if (robotIdleSeconds < DuplicantGraceSeconds || !EnsureCalories())
            {
                return;
            }

            ChoreConsumer consumer = robot.GetComponent<ChoreConsumer>();
            HologramRegistry.Add(consumer);
            // 用全息自己的技能挑活：清掉上一个复制人留在机器人身上的履历。
            robot.ConsumerState.resume = null;
            if (!DockPool.TryFindBest(dock, out Chore.Precondition.Context best))
            {
                HologramRegistry.Remove(consumer);
                return;
            }
            dock.SetNextChore(terminal, best);
            dock.StartWorking(terminal);
            activeDock = dock;
            robotIdleSeconds = 0f;
            Debug.Log($"[RemoteControllerPlus] hologram: {terminal.GetProperName()} -> {dock.GetProperName()} : {DockPool.TaskName(best.chore)}");
        }

        private void EndSession(bool stopDock)
        {
            RemoteWorkerDock dock = activeDock;
            activeDock = null;
            if (dock == null)
            {
                return;
            }
            RemoteWorkerSM robot = dock.RemoteWorker;
            if (robot != null)
            {
                HologramRegistry.Remove(robot.GetComponent<ChoreConsumer>());
            }
            if (stopDock)
            {
                dock.StopWorking(terminal);
            }
        }

        /// <summary>热量用完了就吃一份食物；没有食物返回 false。</summary>
        private bool EnsureCalories()
        {
            if (calories > 0f)
            {
                return true;
            }
            foreach (GameObject item in foodStorage.items)
            {
                Edible edible = item != null ? item.GetComponent<Edible>() : null;
                if (edible == null || edible.Calories <= 0f)
                {
                    continue;
                }
                calories += edible.Calories;
                foodStorage.Remove(item);
                Util.KDestroyGameObject(item);
                return true;
            }
            return false;
        }

        // ---- 状态栏 ----

        private void UpdateStatus()
        {
            bool hasFood = calories > 0f || HasFoodItem();
            SetStatus(Active ? HologramStatus.Running : hasFood ? HologramStatus.Ready : HologramStatus.NoFood);
        }

        private bool HasFoodItem()
        {
            foreach (GameObject item in foodStorage.items)
            {
                if (item != null && item.GetComponent<Edible>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void SetStatus(StatusItem item)
        {
            if (selectable == null || item == shownStatus)
            {
                return;
            }
            if (statusHandle != Guid.Empty)
            {
                selectable.RemoveStatusItem(statusHandle);
                statusHandle = Guid.Empty;
            }
            shownStatus = item;
            if (item != null)
            {
                statusHandle = selectable.AddStatusItem(item, this);
            }
        }
    }

    /// <summary>控制器状态栏里的全息提示（中性信息，不是警告）。</summary>
    internal static class HologramStatus
    {
        private static StatusItem running;
        private static StatusItem ready;
        private static StatusItem noFood;

        public static StatusItem Running => running ?? (running = Make("Running", MdcStrings.HOLOGRAM.RUNNING, MdcStrings.HOLOGRAM.RUNNING_TOOLTIP));
        public static StatusItem Ready => ready ?? (ready = Make("Ready", MdcStrings.HOLOGRAM.READY, MdcStrings.HOLOGRAM.READY_TOOLTIP));
        public static StatusItem NoFood => noFood ?? (noFood = Make("NoFood", MdcStrings.HOLOGRAM.NO_FOOD, MdcStrings.HOLOGRAM.NO_FOOD_TOOLTIP));

        private static StatusItem Make(string id, string name, string tooltip)
        {
            MdcStrings.EnsureLanguage();
            StatusItem item = new StatusItem("RCPlus_Hologram" + id, name, tooltip, "", StatusItem.IconType.Info,
                NotificationType.Neutral, false, OverlayModes.None.ID);
            item.resolveStringCallback = (str, data) => Fill(str, data);
            item.resolveTooltipCallback = (str, data) => Fill(str, data);
            return item;
        }

        private static string Fill(string text, object data)
        {
            HologramOperator op = data as HologramOperator;
            float kcal = op != null ? op.Calories / 1000f : 0f;
            return text.Replace("{Kcal}", Mathf.RoundToInt(kcal).ToString());
        }
    }
}
