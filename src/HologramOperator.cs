using System;
using System.Collections.Generic;
using KSerialization;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #9 全息投影：控制器里有数据磁盘时，没有复制人操作就由全息代替复制人操作作业坞。
    /// #46 起大肥鱼按「一日三餐」吃控制器里（原版那个格）的数据磁盘：每顿 DisksPerMeal 张，见 Meals；
    /// 干活时不再按秒扣。吃过这一顿就管到下一顿，下一顿没饭吃才退场。
    ///
    /// 怎么当操作者：
    /// - 原版一次「远程会话」= 复制人坐在控制器前 → 坞 StartWorking（机器人受控）→ 坞 SetNextChore（把一件活交给机器人）
    ///   → 每帧 OnRemoteWorkTick 看机器人做完没有 → StopWorking。这里由本组件每秒做同样的几步。
    /// - 选哪个坞、哪件活：用调度器已经选好的 CurrentDock，再按全息的能力（HologramAbility）重新挑一次最该做的活。
    /// - 属性和技能：机器人在 HologramRegistry 里时，RemoteWorker 的属性取 HologramAbility（补丁：每项取复制人里最高的，#32），
    ///   技能前置条件也认全息的技能（补丁：全部技能，#32）。
    ///
    /// 有磁盘时全息优先：控制器里有磁盘时，复制人不会来领这台控制器的远程任务（HologramRegistry.ControlledTerminals + RemoteChore 补丁），
    /// 由全息操作。没有磁盘（或开关关着）时，复制人按原版来操作。
    /// 磁盘送到时如果已经有复制人坐在控制器前（或正在走过来），让他把这一单做完，然后全息接手。
    /// 磁盘用完：手上这件活做完再停，控制器回到原版「等复制人」的状态。
    ///
    /// 和 #7「控制器消耗数据磁盘」的关系：
    /// - #7 开（原版）：复制人操作时原版照常消耗；全息操作时先暂停原版的磁盘转换器（SetAllConsumedActive(false)），
    ///   由全息按自己的速度扣，收工后恢复，所以不会扣两次。
    /// - #7 关：原版的转换器和「有磁盘才运行」条件都去掉（复制人操作免费、不受磁盘限制），
    ///   但磁盘格和送磁盘保留（DataDiskOption），只有全息操作才扣。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class HologramOperator : KMonoBehaviour, ISim1000ms
    {
        /// <summary>
        /// #46：每顿吃几张数据磁盘。一天三顿 = 每周期 12 张（原版复制人操作控制器是 8 张/周期，大肥鱼贪吃，多一半）。
        /// 参考：原版数据挖掘机常温每周期约 3 张，0°C 约 4.1 张。只改这里。
        /// </summary>
        public const float DisksPerMeal = 4f;

        /// <summary>开饭至少要有这么多磁盘（kg，1 张 = 1 kg）；不够一顿就把剩下的吃掉。</summary>
        private const float MinDisksToStart = 1f;

        /// <summary>
        /// #46：最后吃过的是第几顿（Meals.Slot 的编号）。存进存档，读档后这一顿吃过就不会再吃。
        /// 新建的控制器（和 #46 之前的旧存档）是 int.MinValue：还没吃过，第一次有磁盘时先吃一顿。
        /// </summary>
        [Serialize]
        private int lastMealSlot = int.MinValue;

        /// <summary>
        /// #44：做完一单后机器人原地站着等这么多秒（原版 controlled.no_work 状态），期间每秒找下一单，
        /// 找到就从原地接着做，超时才收工回坞。原版没有这段宽限期，收工即回坞，所以两单之间会来回跑。
        /// </summary>
        public const float LingerSeconds = 5f;

        /// <summary>#29 起固定开着（不再是选项）。</summary>
        public static bool Enabled => true;

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpReq]
        private RemoteWorkTerminal terminal;

        [MyCmpGet]
        private KSelectable selectable;

        [MyCmpGet]
        private Operational operational;
#pragma warning restore CS0649

        private Storage diskStorage;
        private WhaleGirlView girl;
        private float mealOffset;
        private ElementConverter vanillaConverter;
        private RemoteWorkerDock activeDock;
        /// <summary>#44：机器人做完上一单后已经原地等了多久（秒）；在干活时为 0。</summary>
        private float lingerTime;
        private Guid statusHandle;
        private StatusItem shownStatus;

        public bool Active => activeDock != null;

        /// <summary>控制器能运行：没被禁用、有电。不能运行时作业机收工回坞，大肥鱼像磁盘吃光时那样播退场动画回到屏幕里。</summary>
        private bool Usable => operational == null || operational.IsOperational;

        private bool HasDisks => diskStorage != null && diskStorage.GetMassAvailable(DatabankHelper.TAG) >= MinDisksToStart;

        /// <summary>#46：这一顿已经吃过了（管到下一顿，中间磁盘被吃光也照样干活）。</summary>
        public bool AteThisMeal => lastMealSlot == MealSlotNow;

        /// <summary>#46：现在是第几顿（这台控制器错开后的）。</summary>
        public int MealSlotNow => Meals.Slot(Meals.Now(), mealOffset);

        /// <summary>#46：大肥鱼能上岗：这一顿吃过了，或者有磁盘可以吃。</summary>
        private bool CanOperate => HasDisks || AteThisMeal;

        /// <summary>#46：最后吃过的是第几顿。</summary>
        public int LastMealSlot => lastMealSlot;

        /// <summary>
        /// #46：开吃这一顿：扣 DisksPerMeal 张（不够就把剩下的吃掉），记下吃过了。由 WhaleGirlView 在开始播吃饭动画时调。
        /// 一张都没有就不吃，返回 false（这一顿还算没吃）。
        /// </summary>
        public bool EatMeal(int slot)
        {
            float amount = diskStorage != null ? Mathf.Min(DisksPerMeal, diskStorage.GetMassAvailable(DatabankHelper.TAG)) : 0f;
            if (amount <= 0f)
            {
                return false;
            }
            diskStorage.ConsumeIgnoringDisease(DatabankHelper.TAG, amount);
            lastMealSlot = slot;
            Debug.Log($"[RemoteControllerPlus] hologram: {terminal.GetProperName()} meal {slot} ate {amount:0.##} disks, {DiskCount} left");
            return true;
        }

        /// <summary>控制器里还有几张数据磁盘（向下取整）。</summary>
        public int DiskCount => diskStorage != null ? Mathf.FloorToInt(diskStorage.GetMassAvailable(DatabankHelper.TAG) + 0.001f) : 0;

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用。组件一直挂，开关关着时什么都不做。</summary>
        public static void ConfigurePrefab(GameObject go)
        {
            go.AddOrGet<HologramOperator>();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // 原版控制器只有一个 Storage，就是放数据磁盘的那个。
            diskStorage = GetComponent<Storage>();
            vanillaConverter = GetComponent<ElementConverter>();
            mealOffset = Meals.Offset(terminal);
            girl = new WhaleGirlView(terminal, this);
        }

        protected override void OnCleanUp()
        {
            if (activeDock != null)
            {
                EndSession(stopDock: true);
            }
            SetStatus(null);
            HologramRegistry.SetControlled(terminal, false);
            HologramRegistry.SetEligible(terminal, null);
            girl?.Destroy();
            base.OnCleanUp();
        }

        public void Sim1000ms(float dt)
        {
            if (!Enabled || diskStorage == null)
            {
                return;
            }
            if (!Usable)
            {
                // 控制器被禁用（或断电）：手上的活不做了，作业机立刻回坞，状态栏不再显示她。
                // #63：大肥鱼不再突然消失，而是像磁盘吃光时那样（摘头盔 → 挥手 → 化成蓝光飞回屏幕）退场，屏幕随后熄掉。
                // 重新启用后下一秒照常回来。
                if (activeDock != null)
                {
                    EndSession(stopDock: true);
                }
                HologramRegistry.SetControlled(terminal, false);
                HologramRegistry.SetEligible(terminal, null);
                SetStatus(null);
                girl?.Tick(false, false, usable: false);
                return;
            }
            // 有磁盘（或这一顿吃过了）就由全息接管：告诉 RemoteChore 补丁，复制人不用来了。
            HologramRegistry.SetControlled(terminal, CanOperate);
            // #32：大肥鱼的属性每秒按复制人重算；有磁盘时，调度器替这些坞挑活就按大肥鱼的技能算。
            HologramAbility.Refresh();
            HologramRegistry.SetEligible(terminal, CanOperate ? WorldRobots() : null);
            EatWithoutView();
            if (activeDock != null)
            {
                TickSession(dt);
            }
            else
            {
                TryStartSession(dt);
            }
            UpdateStatus();
            UpdateGirl();
        }

        /// <summary>
        /// #46：她的动画没加载出来（缺素材）时没人播吃饭，就在这里直接按顿扣：到点、手上没活、有磁盘就吃。
        /// 正常情况由 WhaleGirlView 在播吃饭动画时调 EatMeal。
        /// </summary>
        private void EatWithoutView()
        {
            if ((girl == null || !girl.Available) && !Active && !AteThisMeal && HasDisks && terminal.worker == null)
            {
                EatMeal(MealSlotNow);
            }
        }

        /// <summary>
        /// #18：有磁盘、控制器能运行、没有复制人在操作时啾啾常驻在控制器上（没活就待机）；全息在干活时她戴着头盔操作。
        /// 下一顿没饭吃（#46），她做完手上这件就退场；控制器被禁用或断电时也一样退场（见 Sim1000ms）。
        /// </summary>
        private void UpdateGirl()
        {
            girl?.Tick(Active || (CanOperate && terminal.worker == null), Active);
        }

        /// <summary>这台控制器所在星球上所有作业坞里的机器人。</summary>
        private List<RemoteWorkerSM> WorldRobots()
        {
            List<RemoteWorkerSM> robots = new List<RemoteWorkerSM>();
            foreach (RemoteWorkerDock dock in DockPool.WorldDocks(terminal))
            {
                if (dock != null && dock.RemoteWorker != null)
                {
                    robots.Add(dock.RemoteWorker);
                }
            }
            return robots;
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
            if (!dock.OnRemoteWorkTick(dt))
            {
                // 还在干（或者下一单已经排上）。
                lingerTime = 0f;
                return;
            }
            // 这件活做完了（机器人没在干、也没有排着的活）：#44 先别收工，原地等一会儿找下一单。
            if (MustStopLingering(dock))
            {
                EndSession(stopDock: true);
                return;
            }
            switch (TryQueueNext(dock))
            {
                case NextJob.Queued:
                    lingerTime = 0f;
                    return;
                case NextJob.YieldToOtherDock:
                    EndSession(stopDock: true);
                    return;
            }
            lingerTime += dt;
            if (lingerTime >= LingerSeconds)
            {
                EndSession(stopDock: true);
            }
        }

        /// <summary>
        /// #44：原地等的时候遇到这些情况立刻收工回坞：电量低（原版 &lt; 12 焦就不再接活，回坞充电）、磁盘用完、
        /// 坞停用、调度器已经换了坞、到饭点了这一顿还没吃（#46）。
        /// </summary>
        private bool MustStopLingering(RemoteWorkerDock dock)
        {
            RemoteWorkerSM robot = dock.RemoteWorker;
            return robot == null || robot.RequiresMaintnence || !CanOperate || !dock.IsOperational
                || terminal.CurrentDock != dock || !AteThisMeal;
        }

        private enum NextJob
        {
            None,
            Queued,
            YieldToOtherDock,
        }

        /// <summary>
        /// #44：给原地等着的机器人排下一单。别的坞有同样或更高优先级的活（或者这个坞没活、别的坞有）时不排，
        /// 照旧收工，让调度器按原来的规则轮到别的坞（多坞时不会一直霸着这一个坞）。
        /// </summary>
        private NextJob TryQueueNext(RemoteWorkerDock dock)
        {
            RemoteWorkerSM robot = dock.RemoteWorker;
            robot.ConsumerState.resume = null;
            bool found = DockPool.TryFindBest(dock, out Chore.Precondition.Context best);
            DockPool.Snapshot snap = GetComponent<MultiDockControllerComponent>()?.LastSnapshot;
            if (snap != null)
            {
                foreach (DockPool.Entry e in snap.Entries)
                {
                    if (e.Dock != dock && e.HasWork && (!found || e.Best.CompareTo(best) >= 0))
                    {
                        return NextJob.YieldToOtherDock;
                    }
                }
            }
            if (!found)
            {
                return NextJob.None;
            }
            dock.SetNextChore(terminal, best);
            Debug.Log($"[RemoteControllerPlus] hologram: {terminal.GetProperName()} -> {dock.GetProperName()} : {DockPool.TaskName(best.chore)} (chained)");
            return NextJob.Queued;
        }

        private void TryStartSession(float dt)
        {
            if (terminal.worker != null || DockPool.IsSessionActive(terminal))
            {
                // 复制人正坐着或者正走过来：让他做完这一单。
                return;
            }
            if (girl != null && girl.HoldsNewJobs)
            {
                // #18：啾啾到点吃米团，吃完再接活（十来秒）。
                return;
            }
            RemoteWorkerDock dock = terminal.CurrentDock;
            RemoteWorkerSM robot = dock != null ? dock.RemoteWorker : null;
            if (robot == null || !dock.IsOperational || !dock.AvailableForWorkBy(terminal)
                || !robot.Available || robot.RequiresMaintnence || !CanOperate)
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
            lingerTime = 0f;
            // #32：和「继承操作者属性」一致，大肥鱼操作时机器人按最高的运动属性走（回坞后恢复，见 MultiDockControllerComponent）。
            MultiDockControllerComponent owner = GetComponent<MultiDockControllerComponent>();
            if (owner != null)
            {
                owner.BeginSpeedBoost(dock, HologramAbility.MovementMultiplier(robot.gameObject));
            }
            SetVanillaConsumption(false);
            Debug.Log($"[RemoteControllerPlus] hologram: {terminal.GetProperName()} -> {dock.GetProperName()} : {DockPool.TaskName(best.chore)}");
        }

        private void EndSession(bool stopDock)
        {
            RemoteWorkerDock dock = activeDock;
            activeDock = null;
            SetVanillaConsumption(true);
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

        /// <summary>全息操作期间暂停原版的磁盘转换器（#7 关时转换器已经被去掉，这里什么都不做）。</summary>
        private void SetVanillaConsumption(bool active)
        {
            if (vanillaConverter != null)
            {
                vanillaConverter.SetAllConsumedActive(active);
            }
        }

        // ---- 状态栏 ----

        private void UpdateStatus()
        {
            SetStatus(Active ? HologramStatus.Running : CanOperate ? HologramStatus.Ready : HologramStatus.NoDisks);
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
        private static StatusItem noDisks;

        public static StatusItem Running => running ?? (running = Make("Running", MdcStrings.HOLOGRAM.RUNNING, MdcStrings.HOLOGRAM.RUNNING_TOOLTIP));
        public static StatusItem Ready => ready ?? (ready = Make("Ready", MdcStrings.HOLOGRAM.READY, MdcStrings.HOLOGRAM.READY_TOOLTIP));
        public static StatusItem NoDisks => noDisks ?? (noDisks = Make("NoDisks", MdcStrings.HOLOGRAM.NO_DISKS, MdcStrings.HOLOGRAM.NO_DISKS_TOOLTIP));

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
            return text.Replace("{Disks}", (op != null ? op.DiskCount : 0).ToString());
        }
    }
}
