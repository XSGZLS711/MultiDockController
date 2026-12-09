using System;
using System.Collections.Generic;
using KSerialization;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #9 全息投影：控制器里有数据磁盘时，没有复制人操作就由全息代替复制人操作作业坞。
    /// #65 起大肥鱼按「饱腹值」吃控制器里（原版那个格）的数据磁盘：一顿 DisksPerMeal 张，管 SecondsPerMeal 秒操作；
    /// 只在作业机有活在做时扣，干外星的活扣双倍；待命不扣，没活就不用吃。饱腹值用完、又有活等着时才吃下一顿。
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
    /// 磁盘：原版的转换器和「有磁盘才运行」条件都去掉了（复制人操作免费、不受磁盘限制），
    /// 磁盘格和送磁盘保留（DataDiskOption），只有大肥鱼操作才扣。
    ///
    /// #102 每台控制器自己开关大肥鱼（控制器配置页「多端控制器」最上面那一行头像，SideScreenView.RenderAgentCard）：
    /// 关着时她像控制器被禁用时那样退场（屏幕熄掉），复制人照原版来操作（不吃磁盘），这台不再叫人送磁盘（已有的留着）。
    /// 新造的控制器默认开；老存档里已有的控制器沿用玩家原来在模组设置里的选择（#90 的全局开关）。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class HologramOperator : KMonoBehaviour, ISim1000ms
    {
        /// <summary>
        /// 每顿吃几张数据磁盘，默认 4，#90 起由设置决定（1–10）。参考：原版数据挖掘机常温每周期约 3 张，0°C 约 4.1 张。
        /// </summary>
        public static readonly float DisksPerMeal = PlusOptions.Instance.DisksPerMeal;

        /// <summary>#65：吃饱一顿（DisksPerMeal 张）管多少秒操作（1/3 周期）。不够一顿按比例。</summary>
        public const float SecondsPerMeal = 200f;

        /// <summary>#65：干别的星球的活时饱腹值掉得快几倍。</summary>
        public const float RemoteWorldBurnMultiplier = 2f;

        /// <summary>开饭至少要有这么多磁盘（kg，1 张 = 1 kg）；不够一顿就把剩下的吃掉。</summary>
        private const float MinDisksToStart = 1f;

        /// <summary>#46 旧的「吃到第几顿」，#65 起不再用；字段留着，读旧存档不出错。</summary>
        [Serialize]
#pragma warning disable CS0414
        private int lastMealSlot = int.MinValue;
#pragma warning restore CS0414

        /// <summary>
        /// #65：饱腹值，还能操作多少秒（本星球的活每秒扣 1，外星的活扣 RemoteWorldBurnMultiplier）。存进存档。
        /// 新控制器和 #65 之前的旧存档是 0：有活时先吃一顿。手上这单做到一半吃空了会稍微变成负的，下一顿补上。
        /// </summary>
        [Serialize]
        private float fedSeconds;

        /// <summary>
        /// #44：做完一单后机器人原地站着等这么多秒（原版 controlled.no_work 状态），期间每秒找下一单，
        /// 找到就从原地接着做，超时才收工回坞。原版没有这段宽限期，收工即回坞，所以两单之间会来回跑。
        /// </summary>
        public const float LingerSeconds = 5f;

        /// <summary>
        /// #102：这台控制器开不开大肥鱼。-1 = 存档里没有（#102 之前的老控制器），按老设置（#90 的全局开关）；0 关；1 开。
        /// 新造的控制器在 NewBuilding 时设成开。
        /// </summary>
        [Serialize]
        private int agentMode = -1;

        private static readonly System.Action<object, object> OnNewBuildingDelegate =
            (component, data) => ((HologramOperator)component).SetAgentOn(true);

        private static readonly System.Action<object, object> OnCopySettingsDelegate =
            (component, data) => ((HologramOperator)component).OnCopySettings(data);

        /// <summary>原版「禁止送货」是玩家自己点的，存在 userPaused 里；打开大肥鱼恢复送货时照它来，不替玩家改。</summary>
        private static readonly HarmonyLib.AccessTools.FieldRef<ManualDeliveryKG, bool> UserPausedRef =
            SafeAccess.Field<ManualDeliveryKG, bool>("userPaused", "agent switch: keep the player's delivery setting");

        /// <summary>#102：这台控制器开着大肥鱼。</summary>
        public bool AgentOn => agentMode < 0 ? PlusOptions.Instance.LegacyAgentEnabled : agentMode == 1;

        /// <summary>#102：开关大肥鱼（配置页的头像、复制设置）。下一秒 Sim1000ms 里生效（关掉时她退场）。</summary>
        public void SetAgentOn(bool on)
        {
            agentMode = on ? 1 : 0;
            if (isSpawned)
            {
                ApplyDelivery();
                Sim1000ms(0f);
            }
        }

        /// <summary>
        /// 再审 #104：老存档里的控制器（-1）第一次读进来时，把老设置的开关写进它自己的字段，下次存档就存进存档里，
        /// 不再每次读模组设置（存档换了电脑、设置文件没了时不会悄悄变）。新造的控制器随后收到 NewBuilding，照样设成开。
        /// </summary>
        internal void FreezeLegacy()
        {
            if (agentMode < 0)
            {
                agentMode = PlusOptions.Instance.LegacyAgentEnabled ? 1 : 0;
            }
        }

        private void OnCopySettings(object data)
        {
            GameObject source = data as GameObject;
            HologramOperator other = source != null ? source.GetComponent<HologramOperator>() : null;
            if (other != null && other != this)
            {
                SetAgentOn(other.AgentOn);
            }
        }

        /// <summary>关着大肥鱼的控制器不叫人送磁盘（磁盘只给她吃）；开着时照玩家自己的「禁止送货」设置。</summary>
        private void ApplyDelivery()
        {
            if (delivery == null)
            {
                return;
            }
            bool userPaused = UserPausedRef != null && UserPausedRef(delivery);
            delivery.Pause(!AgentOn || userPaused, AgentOn ? "Agent on" : "Agent off");
        }

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpReq]
        private RemoteWorkTerminal terminal;

        [MyCmpGet]
        private KSelectable selectable;

        [MyCmpGet]
        private Operational operational;
#pragma warning restore CS0649

        private Storage diskStorage;
        private ManualDeliveryKG delivery;
        private WhaleGirlView girl;
        private RemoteWorkerDock activeDock;
        /// <summary>#44：机器人做完上一单后已经原地等了多久（秒）；在干活时为 0。</summary>
        private float lingerTime;
        private Guid statusHandle;
        private StatusItem shownStatus;

        public bool Active => activeDock != null;

        /// <summary>控制器能运行：没被禁用、有电。不能运行时作业机收工回坞，大肥鱼像磁盘吃光时那样播退场动画回到屏幕里。</summary>
        private bool Usable => operational == null || operational.IsOperational;

        private bool HasDisks => diskStorage != null && diskStorage.GetMassAvailable(DatabankHelper.TAG) >= MinDisksToStart;

        /// <summary>#65：还饱着（饱腹值没用完）。</summary>
        public bool Fed => fedSeconds > 0f;

        /// <summary>#65：饿了：饱腹值用完了。</summary>
        public bool Hungry => !Fed;

        /// <summary>#65：还能操作多少秒（向下取整，不小于 0）。</summary>
        public int FedSecondsLeft => Mathf.Max(0, Mathf.FloorToInt(fedSeconds));

        /// <summary>#65：大肥鱼能上岗：还饱着，或者有磁盘可以吃。</summary>
        private bool CanOperate => HasDisks || Fed;

        /// <summary>
        /// #65：有活在等她：调度器这一轮给这台控制器挑到了要做的活。饿了的时候只有这时才去吃饭（没活不吃）。
        /// </summary>
        public bool WorkWaiting
        {
            get
            {
                DockPool.Snapshot snap = GetComponent<MultiDockControllerComponent>()?.LastSnapshot;
                return snap != null && snap.Pick != null;
            }
        }

        /// <summary>
        /// 开吃一顿：扣 DisksPerMeal 张（不够就把剩下的吃掉），饱腹值按吃了多少加。由 WhaleGirlView 在开始播吃饭动画时调。
        /// 一张都没有就不吃，返回 false。
        /// </summary>
        public bool EatMeal()
        {
            float amount = diskStorage != null ? Mathf.Min(DisksPerMeal, diskStorage.GetMassAvailable(DatabankHelper.TAG)) : 0f;
            if (amount <= 0f)
            {
                return false;
            }
            diskStorage.ConsumeIgnoringDisease(DatabankHelper.TAG, amount);
            fedSeconds = Mathf.Max(fedSeconds, -SecondsPerMeal) + SecondsPerMeal * amount / DisksPerMeal;
            Debug.Log($"[RemoteControllerPlus] hologram: {terminal.GetProperName()} ate {amount:0.##} disks, fed {fedSeconds:0}s, {DiskCount} left");
            return true;
        }

        /// <summary>控制器里还有几张数据磁盘（向下取整）。</summary>
        public int DiskCount => diskStorage != null ? Mathf.FloorToInt(diskStorage.GetMassAvailable(DatabankHelper.TAG) + 0.001f) : 0;

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用。组件一直挂，开关关着时什么都不做。</summary>
        public static void ConfigurePrefab(GameObject go)
        {
            go.AddOrGet<HologramOperator>();
            // #102：原版控制器没有「复制设置」按钮（RemoteWorkTerminalConfig 不挂 CopyBuildingSettings），
            // 不加的话上面订阅的 CopySettings 永远收不到。只在同种建筑之间复制（原版 ApplyCopy 比 PrefabID），不存档。
            go.AddOrGet<CopyBuildingSettings>();
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.NewBuilding, OnNewBuildingDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // 原版控制器只有一个 Storage，就是放数据磁盘的那个。
            diskStorage = GetComponent<Storage>();
            delivery = GetComponent<ManualDeliveryKG>();
            FreezeLegacy();
            // #102：她的画面一直建着（每台控制器能随时开关）；关着时不出来，控制器的动画归原版管（复制人来操作）。
            girl = new WhaleGirlView(terminal, this);
            // 复制人一开工她就让开（她的动画回调不能再去动控制器动画，否则复制人会定住）。
            terminal.OnWorkableEventCB += OnTerminalWorkableEvent;
            ApplyDelivery();
        }

        protected override void OnCleanUp()
        {
            if (activeDock != null)
            {
                // #93：退出游戏 / 读档时所有东西按不确定的顺序清理，坞可能已经先没了，这时不叫它收工。
                bool tearingDown = App.IsExiting || KMonoBehaviour.isLoadingScene;
                EndSession(stopDock: !tearingDown && activeDock != null);
            }
            SetStatus(null);
            HologramRegistry.SetControlled(terminal, false);
            HologramRegistry.SetEligible(terminal, null);
            if (!App.IsExiting && !KMonoBehaviour.isLoadingScene)
            {
                // #101（A3-2）：控制器被拆掉，也许没有别的控制器每秒刷新了，这里立刻重算一次。
                HologramCoverage.Refresh(force: true);
            }
            if (terminal != null)
            {
                terminal.OnWorkableEventCB -= OnTerminalWorkableEvent;
            }
            girl?.Destroy();
            base.OnCleanUp();
        }

        private void OnTerminalWorkableEvent(Workable workable, Workable.WorkableEvent ev)
        {
            if (ev == Workable.WorkableEvent.WorkStarted)
            {
                girl?.OnDuplicantStartedWork();
            }
        }

        public void Sim1000ms(float dt)
        {
            if (diskStorage == null)
            {
                return;
            }
            if (!Usable || !AgentOn)
            {
                // 控制器被禁用（或断电）：手上的活不做了，作业机立刻回坞，状态栏不再显示她。
                // #63：大肥鱼不再突然消失，而是像磁盘吃光时那样（摘头盔 → 挥手 → 化成蓝光飞回屏幕）退场，屏幕随后熄掉。
                // 重新启用后下一秒照常回来。
                // #102：这台控制器关掉大肥鱼时也走这里：她退场、屏幕熄掉，复制人照原版来操作（不吃磁盘）。
                if (activeDock != null)
                {
                    EndSession(stopDock: true);
                }
                HologramRegistry.SetControlled(terminal, false);
                HologramRegistry.SetEligible(terminal, null);
                // #101（A3-2）：这台不再接管了，大肥鱼照看的星球要跟着变（全停下时清空），否则「缺少技能」提示一直按她会的算。
                HologramCoverage.Refresh();
                SetStatus(null);
                girl?.Tick(false, false, usable: false);
                return;
            }
            // 有磁盘（或这一顿吃过了）就由全息接管：告诉 RemoteChore 补丁，复制人不用来了。
            HologramRegistry.SetControlled(terminal, CanOperate);
            // #32：大肥鱼的属性每秒按复制人重算；有磁盘时，调度器替这些坞挑活就按大肥鱼的技能算。
            HologramAbility.Refresh();
            HologramRegistry.SetEligible(terminal, CanOperate ? WorldRobots() : null);
            HologramCoverage.Refresh();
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
        /// 她的动画没加载出来（缺素材）时没人播吃饭，就在这里直接吃：饿了、有活等着、手上没活、有磁盘就吃。
        /// 正常情况由 WhaleGirlView 在播吃饭动画时调 EatMeal。
        /// </summary>
        private void EatWithoutView()
        {
            if ((girl == null || !girl.Available) && !Active && Hungry && HasDisks && WorkWaiting && terminal.worker == null)
            {
                EatMeal();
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
            if (!CrossWorld.Connected(terminal, dock))
            {
                // #65：外星的中继器断了（断电、被挡住、飞出范围）：信号没了，作业机收工回坞。
                EndSession(stopDock: true);
                return;
            }
            if (!dock.OnRemoteWorkTick(dt))
            {
                // 还在干（或者下一单已经排上）：#65 只有这时扣饱腹值，外星的活扣双倍。
                lingerTime = 0f;
                fedSeconds -= dt * (CrossWorld.IsRemote(terminal, dock) ? RemoteWorldBurnMultiplier : 1f);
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
        /// 坞停用、调度器已经换了坞、饱腹值用完了（#65，回去吃饭）。
        /// </summary>
        private bool MustStopLingering(RemoteWorkerDock dock)
        {
            RemoteWorkerSM robot = dock.RemoteWorker;
            return robot == null || robot.RequiresMaintnence || !CanOperate || !dock.IsOperational
                || terminal.CurrentDock != dock || Hungry;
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
                // #18：啾啾在吃米团，吃完再接活（十来秒）。
                return;
            }
            RemoteWorkerDock dock = terminal.CurrentDock;
            RemoteWorkerSM robot = dock != null ? dock.RemoteWorker : null;
            if (robot == null || !dock.IsOperational || !dock.AvailableForWorkBy(terminal)
                || !robot.Available || robot.RequiresMaintnence || !Fed)
            // #65：饿着不开工，等她吃完这一顿（有活等着时 WhaleGirlView 会去吃）。
            {
                return;
            }

            ChoreConsumer consumer = robot.GetComponent<ChoreConsumer>();
            HologramRegistry.Add(consumer);
            // 用全息自己的技能挑活：清掉上一个复制人留在机器人身上的履历。
            robot.ConsumerState.resume = null;
            // #98：别人已经接下的活在原版前置条件里就被挡住了（WorkerNoPreempt），TryFindBest 也会再跳过一次，这里不用再查。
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
            return text.Replace("{Disks}", (op != null ? op.DiskCount : 0).ToString())
                .Replace("{Fed}", (op != null ? op.FedSecondsLeft : 0).ToString());
        }
    }
}
