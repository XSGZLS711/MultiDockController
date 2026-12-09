using System.Collections.Generic;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 啾啾常驻控制器：有数据磁盘时她一直待在控制器上，没活就摘了头盔待机，有活戴上头盔操作，一天吃三顿米团（#46），
    /// 磁盘用完挥挥手化成蓝光回到屏幕里，屏幕上留一只睡着的小鲸鱼。
    ///
    /// 画面：全部是 tools/whale-vec 用代码画好、导出的逐帧动画（mod 自带的 rcplus_jiujiu_*_kanim，一个 kanim 一张图集），
    /// 每个 kanim 一个特效 controller，同一时间只开一个。戴头盔的帧里头盔和弹簧是占位 symbol，
    /// 运行时用 SymbolOverrideController 换成原版复制人交互动画里的 helmet_int / spring2（原版美术不进仓库）。
    ///
    /// 状态（都是播完一段动画再决定下一段，所以衔接处的姿势都对得上）：
    ///   不在 → 屏幕里的小鲸鱼醒来(wake) → 蓝光落到台子上、从脚往上扫描成形(enter) → 待机
    ///   待机：站着呼吸(idle_breathe)播一两遍，再随机来一段小剧情（看屏幕、哼歌、伸懒腰、挥手、打瞌睡），每段首尾都是同一个放松站姿
    ///   待机 → 有活：「！」一下握拳打气(notice) → 戴头盔(helmet_on) → 操作(loop_1..5 随机) → 没活了再多待几秒
    ///          → 摘头盔(helmet_off) → 甩甩头发(fluff) → 待机
    ///   小剧情比较长（最长 5 秒多），来活时不等它播完：还剩一秒以上就直接切到「！」那一段（像被叫了一声）。
    ///   待机 → 到饭点：吃米团(eat) → 待机。吃的时候不接新活（HoldsNewJobs），手上有活就做完再吃。
    ///   待机 → 没磁盘了：挥手(bye) → 化成蓝光(exit) → 飞回屏幕(exit_orb) → 不在，屏幕上是睡着的小鲸鱼(settle → mon_sleep)
    ///   控制器被禁用或断电（#63）：和没磁盘一样退场（干着活就先摘头盔），只是最后屏幕熄掉，不显示小鲸鱼
    ///
    /// 控制器自己的动画由这里带着播（她的动画是按原版每一帧对好位置的）：
    ///   她在台子上不干活时停在 working_pre 第 46 帧（机器亮着、前栏杆在她身前、头盔挂在上面）；
    ///   戴头盔 = working_pre 第 39 帧起，操作 = 同一个 working_loop_N，摘头盔 = working_pst 开头，退场 = working_pst 第 36 帧起再回 off。
    ///
    /// 复制人来接手：马上把她撤掉，控制器交还给原版。
    /// 不存档：读档后从「不在」开始，有磁盘就重新登场一次。
    /// #46 一日三餐：每顿就是吃一个米团，开吃时由 HologramOperator.EatMeal 扣这一顿的磁盘（#65 起不按钟点，饿了且有活才吃，见 HologramOperator）。
    /// 吃到第几顿记在 HologramOperator 里（存档）。错过的顿不补，但这一顿还没吃时她一回来就先吃。
    /// </summary>
    internal sealed class WhaleGirlView
    {
        private const string Prefix = "rcplus_jiujiu_";
        private const string MonitorFile = "mon";
        private const string InteractAnim = "anim_interacts_remote_terminal_kanim";
        private const string OffAnim = "off";
        private const string PreAnim = "working_pre";
        private const string PstAnim = "working_pst";
        private const string LoopPrefix = "working_loop_";
        private const float Fps = 30f;

        /// <summary>working_pre 的这一帧：机器亮着、前栏杆在前、头盔挂着，她不干活时控制器停在这儿。</summary>
        private const int PlatformFrame = 46;
        /// <summary>戴头盔那段的第 0 帧对着 working_pre 的这一帧。</summary>
        private const int HelmetOnPreFrame = 39;
        /// <summary>working_pst 从这一帧起前栏杆退回后面：她已经化成蓝光离开台子了才从这儿播。</summary>
        private const int LeavePstFrame = 36;
        private const int LoopCount = 5;

        /// <summary>活干完以后头盔再戴这么多秒，接连有活时不用反复摘戴。</summary>
        private const float LingerSeconds = 6f;
        /// <summary>为了让她吃米团最多把新活压这么多秒，超过就不吃了（正常十来秒就吃完）。</summary>
        private const float MaxHoldSeconds = 25f;

        private sealed class Clip
        {
            public readonly string File;
            public readonly int Frames;

            public Clip(string file, int frames)
            {
                File = file;
                Frames = frames;
            }
        }

        /// <summary>动画名 → 在哪个 kanim 里、多少帧（按 30 帧算的时长；慢动作在 kanim 里是 15 帧、帧数减半，时长一样）。和 tools/whale-vec/pack_kanim.py 的 GROUPS 对应。</summary>
        private static readonly Dictionary<string, Clip> Clips = new Dictionary<string, Clip>
        {
            { "wake", new Clip("flow", 16) },
            { "enter", new Clip("flow", 92) },
            { "bye", new Clip("flow", 64) },
            { "exit", new Clip("flow", 32) },
            { "exit_orb", new Clip("flow", 14) },
            { "idle_breathe", new Clip("idle_a", 90) },
            { "idle_look", new Clip("idle_a", 126) },
            { "notice", new Clip("idle_a", 26) },
            { "fluff", new Clip("idle_a", 34) },
            { "idle_hum", new Clip("idle_b", 150) },
            { "idle_wave", new Clip("idle_b", 104) },
            { "idle_stretch", new Clip("idle_c", 126) },
            { "idle_doze", new Clip("idle_c", 160) },
            { "eat", new Clip("eat", 262) },
            { "helmet_on", new Clip("work_a", 34) },
            { "helmet_off", new Clip("work_a", 33) },
            { "loop_1", new Clip("work_a", 64) },
            { "loop_2", new Clip("work_b", 85) },
            { "loop_3", new Clip("work_b", 75) },
            { "loop_4", new Clip("work_c", 57) },
            { "loop_5", new Clip("work_c", 61) },
        };

        private static readonly string[] Files = { "flow", "idle_a", "idle_b", "idle_c", "eat", "work_a", "work_b", "work_c", MonitorFile };
        private const string PlainIdle = "idle_breathe";
        /// <summary>待机的小剧情：站着呼吸播过一两遍以后随机挑一段，不连着挑同一段。</summary>
        private static readonly string[] IdleActs = { "idle_look", "idle_hum", "idle_stretch", "idle_wave", "idle_doze" };
        /// <summary>来活时待机那一段还剩不到这么多帧就让它播完，不然直接切到「！」。</summary>
        private const int CutIdleFrames = 30;
        private static readonly HashedString OffHash = new HashedString(OffAnim);
        private static readonly HashedString PreHash = new HashedString(PreAnim);
        private static bool warnedMissing;
        private static bool warnedHelmet;

        private enum State { Absent, Waking, Entering, Idle, Notice, HelmetOn, Working, HelmetOff, Eating, Bye, Exiting, ExitOrb }

        private readonly RemoteWorkTerminal terminal;
        private readonly HologramOperator owner;
        private readonly KBatchedAnimController building;
        private readonly Dictionary<string, KBatchedAnimController> controllers = new Dictionary<string, KBatchedAnimController>();
        private readonly HashSet<KBatchedAnimController> helmetReady = new HashSet<KBatchedAnimController>();
        private readonly bool available;

        private State state = State.Absent;
        /// <summary>现在显示着她的那个 controller。</summary>
        private KBatchedAnimController current;
        private KBatchedAnimController monitor;
        /// <summary>正在播的那一段；null = 没在播。</summary>
        private string clip;
        private float clipDeadline;
        private float clipStart;
        private string lastIdle;
        private string lastAct;
        private int plainRepeats;
        private int lastLoop;
        private bool wantPresent;
        private bool wantWork;
        private float lastWorkTime = float.NegativeInfinity;
        /// <summary>#65：为这一顿压活压太久了，先不压；吃上一顿（不饿了）后复位。</summary>
        private bool holdSkipped;
        private float holdSince = -1f;
        /// <summary>控制器能运行（没被禁用、有电）；不能运行时她退场后屏幕是黑的。</summary>
        private bool usable = true;
        /// <summary>控制器的动画现在归这里管（复制人接手后交还）。</summary>
        private bool ownsBuilding;
        /// <summary>正在自己切动画：这时候收到的「播完了」是被打断的那一段，不算。</summary>
        private bool switching;

        public WhaleGirlView(RemoteWorkTerminal terminal, HologramOperator owner)
        {
            this.terminal = terminal;
            this.owner = owner;
            building = terminal != null ? terminal.GetComponent<KBatchedAnimController>() : null;
            available = building != null && AssetsPresent();
        }

        /// <summary>她的动画素材都在、能播。</summary>
        public bool Available => available;

        /// <summary>#46：这一顿还没吃。</summary>
        private bool Hungry(float now)
        {
            return owner != null && owner.Hungry;
        }

        /// <summary>#65：该去吃饭了：饿了，而且有活等着（没活不吃）。</summary>
        private bool WantsMeal(float now)
        {
            return Hungry(now) && owner.WorkWaiting;
        }

        /// <summary>为了让她吃米团，先别接新活：正在吃，或者到点了、手上没活。</summary>
        public bool HoldsNewJobs { get; private set; }

        /// <summary>
        /// 每秒调一次。present：该不该在控制器上；working：全息现在是不是在干活；
        /// usable：控制器能运行（没被禁用、有电）。不能运行时调用方传 present = working = false，她照没磁盘时那样退场，
        /// 只是最后屏幕熄掉、不显示睡着的小鲸鱼（#63）。
        /// </summary>
        public void Tick(bool present, bool working, bool usable = true)
        {
            if (!available)
            {
                return;
            }
            this.usable = usable;
            float now = Now();
            wantPresent = present;
            wantWork = working;
            if (working)
            {
                lastWorkTime = now;
            }
            if (terminal.worker != null)
            {
                // 复制人在操作：控制器归他。
                Release();
                UpdateMonitor();
                return;
            }
            switch (state)
            {
                case State.Absent:
                    // #46：她不在的时候错过的顿不补；回来时这一顿还没吃就先吃（Decide）。
                    if (present || working)
                    {
                        StartWaking();
                    }
                    break;
                case State.Idle:
                    HoldBuildingAtPlatform();
                    if (working && clip != null && clip != "notice"
                        && Clips[clip].Frames - (now - clipStart) * Fps > CutIdleFrames)
                    {
                        // 来活了，这段待机还长：不等它播完，直接「！」一下去戴头盔。
                        StartNotice();
                    }
                    break;
                case State.Entering:
                case State.Notice:
                case State.Eating:
                case State.Bye:
                case State.Exiting:
                    HoldBuildingAtPlatform();
                    break;
            }
            if (state != State.Absent && clip != null && now > clipDeadline)
            {
                // 正常不会走到这儿：这一段早该播完了却没收到通知，直接往下走，免得卡住。
                Debug.LogWarning($"[RemoteControllerPlus] whale girl: '{clip}' did not finish, moving on");
                OnClipDone();
            }
            UpdateHold(now);
            UpdateMonitor();
        }

        public void Destroy()
        {
            switching = true;
            foreach (KBatchedAnimController k in controllers.Values)
            {
                if (k != null)
                {
                    k.onAnimComplete -= OnAnimComplete;
                    Util.KDestroyGameObject(k.gameObject);
                }
            }
            controllers.Clear();
            helmetReady.Clear();
            current = null;
            monitor = null;
            clip = null;
            state = State.Absent;
        }

        // ---- 状态切换 ----

        private void StartWaking()
        {
            ownsBuilding = true;
            lastIdle = null;
            if (!PlayClip("wake"))
            {
                return;
            }
            state = State.Waking;
            // 机器跟着亮起来（working_pre 的开头 16 帧正好是通电、头盔落位）。
            PlayBuilding(PreAnim, KAnim.PlayMode.Once);
        }

        private void OnClipDone()
        {
            clip = null;
            switch (state)
            {
                case State.Waking:
                    state = State.Entering;
                    HoldBuildingAtPlatform();
                    PlayClip("enter");
                    break;
                case State.Entering:
                case State.Idle:
                case State.Eating:
                    Decide();
                    break;
                case State.Notice:
                    state = State.HelmetOn;
                    PlayBuilding(PreAnim, KAnim.PlayMode.Once, FrameTime(HelmetOnPreFrame));
                    PlayClip("helmet_on");
                    break;
                case State.HelmetOn:
                    state = State.Working;
                    PlayLoop();
                    break;
                case State.Working:
                    if (KeepWorking())
                    {
                        PlayLoop();
                    }
                    else
                    {
                        state = State.HelmetOff;
                        PlayBuilding(PstAnim, KAnim.PlayMode.Once);
                        PlayClip("helmet_off");
                    }
                    break;
                case State.HelmetOff:
                    // working_pst 第 18–35 帧和 working_pre 第 46 帧是同一个画面，停回去不会跳。
                    HoldBuildingAtPlatform();
                    if (wantWork || !wantPresent)
                    {
                        Decide();
                    }
                    else
                    {
                        // 摘了头盔先甩甩头把头发抖开，再回到待机。
                        state = State.Idle;
                        lastIdle = null;
                        PlayClip("fluff");
                    }
                    break;
                case State.Bye:
                    state = State.Exiting;
                    PlayClip("exit");
                    break;
                case State.Exiting:
                    state = State.ExitOrb;
                    PlayBuilding(PstAnim, KAnim.PlayMode.Once, FrameTime(LeavePstFrame));
                    QueueBuilding(OffAnim, KAnim.PlayMode.Once);
                    PlayClip("exit_orb");
                    break;
                case State.ExitOrb:
                    state = State.Absent;
                    HideLater(current);
                    current = null;
                    if (usable)
                    {
                        ShowMonitor("settle");
                    }
                    break;
            }
        }

        /// <summary>站在台子上、一小段待机刚播完：接下来干什么。</summary>
        private void Decide()
        {
            float now = Now();
            if (!wantPresent && !wantWork)
            {
                state = State.Bye;
                PlayClip("bye");
                return;
            }
            if (wantWork)
            {
                StartNotice();
                return;
            }
            if (WantsMeal(now))
            {
                if (!owner.EatMeal())
                {
                    // 刚好一张都不剩了（磁盘被拿走）：这一顿吃不上，退场。
                    state = State.Bye;
                    PlayClip("bye");
                    return;
                }
                state = State.Eating;
                PlayClip("eat");
                return;
            }
            state = State.Idle;
            PlayClip(NextIdle());
        }

        /// <summary>来活了：「！」一下精神起来、握拳打气，播完去戴头盔。控制器这时还停在台子那一帧。</summary>
        private void StartNotice()
        {
            state = State.Notice;
            lastIdle = null;
            PlayClip("notice");
        }

        /// <summary>
        /// 待机：站着呼吸（重心在两只脚之间换、眨眼、偶尔看过来）是底子，播一两遍以后随机来一段小剧情，然后回到呼吸。
        /// 每一段导出时前面都垫过一遍呼吸，头发的摆动接得上。
        /// </summary>
        private string NextIdle()
        {
            string next;
            if (lastIdle == PlainIdle && (plainRepeats >= 2 || Random.value < 0.6f))
            {
                next = IdleActs[Random.Range(0, IdleActs.Length)];
                if (next == lastAct)
                {
                    next = IdleActs[(System.Array.IndexOf(IdleActs, next) + 1) % IdleActs.Length];
                }
                lastAct = next;
                plainRepeats = 0;
            }
            else
            {
                next = PlainIdle;
                plainRepeats = lastIdle == PlainIdle ? plainRepeats + 1 : 1;
            }
            lastIdle = next;
            return next;
        }

        private bool KeepWorking()
        {
            if (wantWork)
            {
                return true;
            }
            float now = Now();
            // 没磁盘了、或者该吃米团了：手上这件做完就摘头盔，不再多待。
            return wantPresent && !Hungry(now) && now - lastWorkTime < LingerSeconds;
        }

        private void PlayLoop()
        {
            int n = Random.Range(1, LoopCount + 1);
            if (n == lastLoop)
            {
                n = n % LoopCount + 1;
            }
            lastLoop = n;
            PlayBuilding(LoopPrefix + n, KAnim.PlayMode.Once);
            PlayClip("loop_" + n);
        }

        private void Release()
        {
            if (state == State.Absent && current == null && !ownsBuilding)
            {
                return;
            }
            switching = true;
            foreach (KeyValuePair<string, KBatchedAnimController> pair in controllers)
            {
                SetActive(pair.Value, false);
            }
            switching = false;
            current = null;
            clip = null;
            lastIdle = null;
            state = State.Absent;
            ownsBuilding = false;
            HoldsNewJobs = false;
            holdSince = -1f;
        }

        private void UpdateHold(float now)
        {
            if (!Hungry(now))
            {
                holdSkipped = false;
            }
            bool hold = state == State.Eating
                || (state != State.Absent && !wantWork && wantPresent && WantsMeal(now) && !holdSkipped);
            if (hold)
            {
                if (holdSince < 0f)
                {
                    holdSince = now;
                }
                else if (now - holdSince > MaxHoldSeconds)
                {
                    // 等太久了（比如她正在退场）：先不为这一顿压活，别耽误干活；她下次空下来还会去吃。
                    holdSkipped = true;
                    hold = false;
                    holdSince = -1f;
                }
            }
            else
            {
                holdSince = -1f;
            }
            HoldsNewJobs = hold;
        }

        // ---- 控制器自己的动画 ----

        /// <summary>
        /// 复制人正在操作这台控制器。这时控制器的动画归原版：原版只在控制器动画播完时给复制人换下一段动作
        /// （RemoteWorkTerminal.PlayNextWorkingAnim 挂在控制器的 onAnimComplete 上，复制人靠 synchronizeAnims 跟着控制器）。
        /// </summary>
        private bool DuplicantOperating => terminal != null && terminal.worker != null;

        /// <summary>
        /// 她改控制器动画只能走这里（和 QueueBuilding）。有复制人在操作时什么都不做：
        /// 以前她的动画回调（OnClipDone）在复制人刚接手、下一次 Tick 让开之前到来，会把控制器动画改掉，
        /// 停在台子那一帧（Paused）时控制器永远播不完，复制人做完手上这段就一动不动直到这单结束。
        /// </summary>
        private void PlayBuilding(string anim, KAnim.PlayMode mode, float timeOffset = 0f)
        {
            if (DuplicantOperating)
            {
                return;
            }
            building.Play(anim, mode, 1f, timeOffset);
        }

        private void QueueBuilding(string anim, KAnim.PlayMode mode)
        {
            if (DuplicantOperating)
            {
                return;
            }
            building.Queue(anim, mode);
        }

        /// <summary>复制人开始操作这台控制器（原版 WorkableEvent.WorkStarted）：她立刻让开，不等下一次每秒的 Tick。</summary>
        public void OnDuplicantStartedWork()
        {
            if (!available)
            {
                return;
            }
            Release();
            UpdateMonitor();
        }

        private void HoldBuildingAtPlatform()
        {
            if (building.currentAnim != PreHash || building.GetMode() != KAnim.PlayMode.Paused)
            {
                PlayBuilding(PreAnim, KAnim.PlayMode.Paused, FrameTime(PlatformFrame));
            }
        }

        /// <summary>从第 frame 帧开始播要给的时间偏移（稍微进去一点，免得取整落到前一帧）。</summary>
        private static float FrameTime(int frame)
        {
            return (frame + 0.05f) / Fps;
        }

        // ---- 屏幕上的小鲸鱼 ----

        private void UpdateMonitor()
        {
            // 她不在、没有复制人、控制器闲着（off，或者上一段动画播完停住了）时，屏幕上是睡着的小鲸鱼。
            // 控制器被禁用或断电（#63）时屏幕熄掉。
            bool show = usable && state == State.Absent && terminal.worker == null
                && (ownsBuilding || building.IsStopped() || building.currentAnim == OffHash);
            if (!show)
            {
                if (terminal.worker != null || (!usable && state == State.Absent))
                {
                    SetActive(monitor, false);
                }
                else if (monitor != null && monitor.gameObject.activeSelf)
                {
                    // 她正要出来：等她那一帧画出来再关，屏幕不会空一下。
                    HideLater(monitor);
                }
                return;
            }
            if (monitor == null || !monitor.gameObject.activeSelf)
            {
                ShowMonitor("mon_sleep");
            }
        }

        private void ShowMonitor(string anim)
        {
            if (monitor == null)
            {
                monitor = Controller(MonitorFile);
                if (monitor == null)
                {
                    return;
                }
            }
            switching = true;
            SetActive(monitor, true);
            if (anim == "settle")
            {
                monitor.Play("settle", KAnim.PlayMode.Once);
                monitor.Queue("mon_sleep", KAnim.PlayMode.Loop);
            }
            else
            {
                monitor.Play(anim, KAnim.PlayMode.Loop);
            }
            switching = false;
        }

        // ---- 她的动画 ----

        private bool PlayClip(string name)
        {
            Clip info = Clips[name];
            KBatchedAnimController k = Controller(info.File);
            if (k == null)
            {
                Release();
                return false;
            }
            switching = true;
            try
            {
                KBatchedAnimController old = current;
                current = k;
                SetActive(k, true);
                EnsureHelmet(info.File, k);
                k.Play(name, KAnim.PlayMode.Once);
                if (old != null && old != k)
                {
                    HideLater(old);
                }
            }
            finally
            {
                switching = false;
            }
            clip = name;
            clipStart = Now();
            clipDeadline = clipStart + info.Frames / Fps + 3f;
            return true;
        }

        private void OnAnimComplete(HashedString anim)
        {
            if (switching || clip == null || anim != new HashedString(clip))
            {
                return;
            }
            OnClipDone();
        }

        /// <summary>换 controller 时旧的晚一帧再关：新的要到下一次渲染才画出来，同一帧就关会闪一下空的。</summary>
        private void HideLater(KBatchedAnimController k)
        {
            if (k == null)
            {
                return;
            }
            if (GameScheduler.Instance == null)
            {
                SetActive(k, false);
                return;
            }
            GameScheduler.Instance.ScheduleNextGameTick("RCPlusWhaleGirlHide", _ =>
            {
                // 这一帧里又用上了就不关。
                if (k != null && k != current && !(k == monitor && state == State.Absent))
                {
                    switching = true;
                    SetActive(k, false);
                    switching = false;
                }
            });
        }

        private KBatchedAnimController Controller(string file)
        {
            if (controllers.TryGetValue(file, out KBatchedAnimController k) && k != null)
            {
                return k;
            }
            string kanim = Prefix + file + "_kanim";
            if (Assets.GetAnim(kanim) == null)
            {
                return null;
            }
            // 和复制人操作时同一层：在控制器前面、在它的前栏杆（BuildingFront）后面。
            Vector3 pos = terminal.transform.GetPosition();
            pos.z = Grid.GetLayerZ(Grid.SceneLayer.BuildingUse);
            // 带头盔的几个要能换 symbol，用带 SymbolOverrideController 的那个特效模板。
            k = file.StartsWith("work")
                ? FXHelpers.CreateEffectOverride(new[] { kanim }, pos, null, false, Grid.SceneLayer.BuildingUse, true)
                : FXHelpers.CreateEffect(kanim, pos, null, false, Grid.SceneLayer.BuildingUse, true);
            k.destroyOnAnimComplete = false;
            // 镜头不在这儿也照常播完：流程是靠「这一段播完了」往下走的。
            // 用 OffscreenUpdate 不用 Always：Always 走的是不受暂停影响的时间，游戏暂停了她还在动。
            k.visibilityType = KAnimControllerBase.VisibilityType.OffscreenUpdate;
            if (file != MonitorFile)
            {
                k.onAnimComplete += OnAnimComplete;
            }
            controllers[file] = k;
            return k;
        }

        /// <summary>把占位的头盔、弹簧换成原版复制人交互动画里的那两个 symbol。换不上就是没有头盔，别的不受影响。</summary>
        private void EnsureHelmet(string file, KBatchedAnimController k)
        {
            if (!file.StartsWith("work") || !helmetReady.Add(k))
            {
                return;
            }
            KAnimFile source = Assets.GetAnim(InteractAnim);
            KAnimFileData data = source != null ? source.GetData() : null;
            KAnim.Build build = data != null ? data.build : null;
            SymbolOverrideController overrides = k.GetComponent<SymbolOverrideController>();
            if (build == null || overrides == null)
            {
                WarnHelmet();
                return;
            }
            foreach (string name in new[] { "helmet_int", "spring2" })
            {
                KAnim.Build.Symbol symbol = build.GetSymbol(name);
                if (symbol == null)
                {
                    WarnHelmet();
                    continue;
                }
                overrides.AddSymbolOverride(name, symbol, 1);
            }
        }

        private static void WarnHelmet()
        {
            if (!warnedHelmet)
            {
                warnedHelmet = true;
                Debug.LogWarning("[RemoteControllerPlus] whale girl: vanilla helmet symbols not found, she works without the helmet");
            }
        }

        private static bool AssetsPresent()
        {
            foreach (string file in Files)
            {
                if (Assets.GetAnim(Prefix + file + "_kanim") == null)
                {
                    if (!warnedMissing)
                    {
                        warnedMissing = true;
                        Debug.LogWarning($"[RemoteControllerPlus] whale girl: {Prefix}{file}_kanim is missing, she will not be shown");
                    }
                    return false;
                }
            }
            return true;
        }

        private static void SetActive(KBatchedAnimController k, bool active)
        {
            if (k != null && k.gameObject.activeSelf != active)
            {
                k.gameObject.SetActive(active);
            }
        }

        private static float Now()
        {
            return GameClock.Instance != null ? GameClock.Instance.GetTime() : Time.time;
        }
    }
}
