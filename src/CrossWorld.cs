using System;
using System.Collections.Generic;
using HarmonyLib;
using TUNING;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #65 跨星球（眼冒金星 DLC）：控制器能用别的星球上的作业坞，前提是那颗星球上有一台在线的「远程信号中继器」。
    ///
    /// 原版其实没把控制器和坞按星球绑死：RemoteWorkTerminal.CurrentDock 只是一个 Ref，RemoteChore 的前置条件只看坞的状态，
    /// 子活由 dock.CollectChores 用作业机自己的 ConsumerState 在坞那颗星球上收，作业机也在那颗星球上走。
    /// 限制只在「坞列表」：原版 Components.RemoteWorkerDocks 按 WorldId 分组。所以这里只改调度器看到的坞列表。
    ///
    /// 中继器在线 = 原版 Operational.IsOperational（启用、通电、看得见太空）且和控制器所在星球的距离不超过
    /// LogicBroadcaster.RANGE（原版自动化信号广播器的范围，5 格星图六边形，算法同 LogicBroadcastReceiver.CheckRange）。
    /// </summary>
    public static class CrossWorld
    {
        public enum LinkState
        {
            Online,
            /// <summary>中继器都停用或断电了。</summary>
            Offline,
            /// <summary>中继器头顶看不见太空。</summary>
            NoSky,
            /// <summary>太远：直接够不着，也没有别的中转站能接力过来（火箭飞远了也算）。</summary>
            OutOfRange,
        }

        public struct Link
        {
            public int WorldId;
            public LinkState State;
        }

        /// <summary>眼冒金星：多星球。基础版只有一个星球，什么都不做。</summary>
        public static bool Enabled => DlcManager.FeatureClusterSpaceEnabled();

        public static bool IsRemote(KMonoBehaviour terminal, KMonoBehaviour dock)
        {
            return terminal != null && dock != null && terminal.GetMyWorldId() != dock.GetMyWorldId();
        }

        /// <summary>
        /// 控制器调度用的所有作业坞：本星球的在前（原版顺序），然后是连上了的外星，按星球编号排。
        /// </summary>
        public static List<RemoteWorkerDock> Docks(RemoteWorkTerminal terminal)
        {
            int home = terminal.GetMyWorldId();
            List<RemoteWorkerDock> home_docks = global::Components.RemoteWorkerDocks.GetItems(home);
            if (!Enabled || RemoteSignalRelay.All.Count == 0)
            {
                return home_docks;
            }
            List<RemoteWorkerDock> docks = new List<RemoteWorkerDock>(home_docks);
            foreach (Link link in Links(terminal))
            {
                if (link.State == LinkState.Online)
                {
                    docks.AddRange(global::Components.RemoteWorkerDocks.GetItems(link.WorldId));
                }
            }
            return docks;
        }

        /// <summary>这个坞现在是不是在控制器的池子里（本星球，或者外星且连着）。</summary>
        public static bool Connected(RemoteWorkTerminal terminal, RemoteWorkerDock dock)
        {
            if (dock == null)
            {
                return false;
            }
            if (!IsRemote(terminal, dock))
            {
                return true;
            }
            int world = dock.GetMyWorldId();
            foreach (Link link in Links(terminal))
            {
                if (link.WorldId == world)
                {
                    return link.State == LinkState.Online;
                }
            }
            return false;
        }

        /// <summary>
        /// 造了中继器的外星（不含控制器自己的星球），每颗一条，取那颗星上最好的那台中继器的状态。按星球编号排。
        /// </summary>
        public static List<Link> Links(RemoteWorkTerminal terminal)
        {
            if (!Enabled || RemoteSignalRelay.All.Count == 0)
            {
                return NoLinks;
            }
            // 同一颗星球上的控制器结果都一样，而且一秒里要问好几遍（调度、面板、大肥鱼）：算一次大家共用半秒。
            // 返回的表是共用的，只读，不要改。
            int home = terminal.GetMyWorldId();
            float now = Time.unscaledTime;
            if (LinkCache.TryGetValue(home, out CachedLinks cached) && now >= cached.Time && now - cached.Time < LinkCacheSeconds)
            {
                return cached.Links;
            }
            // 每颗造了中转站的外星取最好的那台：能用（Online）、断电（Offline）还是看不见太空（NoSky）。
            List<Link> links = new List<Link>();
            foreach (RemoteSignalRelay relay in RemoteSignalRelay.All)
            {
                if (relay == null)
                {
                    continue;
                }
                int world = relay.GetMyWorldId();
                if (world == home || world < 0)
                {
                    continue;
                }
                LinkState state = relay.Status();
                int i = links.FindIndex(l => l.WorldId == world);
                if (i < 0)
                {
                    links.Add(new Link { WorldId = world, State = state });
                }
                else if (state < links[i].State)
                {
                    links[i] = new Link { WorldId = world, State = state };
                }
            }
            // 接力：信号从控制器所在的星球出发，每一跳不超过 RANGE 格，落脚点必须是有中转站在运行的星球或火箭。
            // 所以相距 9 格的两颗星球，中间停一艘造了中转站的火箭就能连上。一圈圈往外扩，直到没有新的星球连上。
            List<AxialI> reached = new List<AxialI> { WorldLocation(home) };
            bool[] linked = new bool[links.Count];
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int i = 0; i < links.Count; i++)
                {
                    if (linked[i] || links[i].State != LinkState.Online)
                    {
                        continue;
                    }
                    AxialI at = WorldLocation(links[i].WorldId);
                    foreach (AxialI from in reached)
                    {
                        if (AxialUtil.GetDistance(from, at) <= LogicBroadcaster.RANGE)
                        {
                            linked[i] = true;
                            reached.Add(at);
                            grew = true;
                            break;
                        }
                    }
                }
            }
            for (int i = 0; i < links.Count; i++)
            {
                if (!linked[i] && links[i].State == LinkState.Online)
                {
                    links[i] = new Link { WorldId = links[i].WorldId, State = LinkState.OutOfRange };
                }
            }
            links.Sort((a, b) => a.WorldId.CompareTo(b.WorldId));
            LinkCache[home] = new CachedLinks { Time = now, Links = links };
            return links;
        }

        private struct CachedLinks
        {
            public float Time;
            public List<Link> Links;
        }

        private const float LinkCacheSeconds = 0.5f;
        private static readonly List<Link> NoLinks = new List<Link>();
        private static readonly Dictionary<int, CachedLinks> LinkCache = new Dictionary<int, CachedLinks>();

        /// <summary>中继器造好 / 拆掉 / 开关了：下次问就重新算。</summary>
        public static void InvalidateLinks() => LinkCache.Clear();

        public static AxialI WorldLocation(int worldId)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldId) : null;
            ClusterGridEntity entity = world != null ? world.GetComponent<ClusterGridEntity>() : null;
            return entity != null ? entity.Location : AxialI.ZERO;
        }

        /// <summary>星球（或火箭）的小图标，就是右上角星球列表里那张（原版 WorldSelector 的取法）。</summary>
        public static Sprite WorldIcon(int worldId)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldId) : null;
            ClusterGridEntity entity = world != null ? world.GetComponent<ClusterGridEntity>() : null;
            return entity != null ? entity.GetUISprite() : null;
        }

        /// <summary>星球（或火箭舱）的名字，面板分组标题用。</summary>
        public static string WorldName(int worldId)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldId) : null;
            if (world == null)
            {
                return "?";
            }
            ClusterGridEntity entity = world.GetComponent<ClusterGridEntity>();
            string name = entity != null ? entity.Name : world.worldName;
            return STRINGS.UI.StripLinkFormatting(name ?? "?");
        }
    }

    /// <summary>
    /// #65 信号中转站（原「远程信号中继器」）的逻辑，照原版 LogicBroadcaster：每 0.2 秒看头顶能不能看见太空
    /// （火箭舱内永远算看得见），看不见就用原版的「无太空视野」状态并让建筑不运行。
    ///
    /// #69 自己的外观和动画（rcplus_signal_relay，画法和动画在 tools/relay-anim）。四个稳定的样子：
    /// 断电 off、待命 on、中转中 working_loop、看不见太空 nosky；中间靠过渡段接起来，别的切换都经过 on：
    ///   off ─on_pre→ on ─on_pst→ off；on ─working_pre→ working_loop ─working_pst→ on；on ─nosky_pre→ nosky ─nosky_pst→ on
    /// 每段都播完整再决定下一段（循环段也是一圈一圈地播），所以首尾总能接上，不会跳。
    /// </summary>
    public sealed class RemoteSignalRelay : KMonoBehaviour, ISim200ms
    {
        public static readonly List<RemoteSignalRelay> All = new List<RemoteSignalRelay>();

        public static readonly Operational.Flag SpaceVisible = new Operational.Flag("rcplusRelaySpaceVisible", Operational.Flag.Type.Requirement);

        /// <summary>建筑的样子。数值就是 LoopAnims 的下标。</summary>
        private enum Look
        {
            Off = 0,
            On = 1,
            Working = 2,
            NoSky = 3,
        }

        private static readonly string[] LoopAnims = { "off", "on", "working_loop", "nosky" };

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpGet]
        private Operational operational;

        [MyCmpGet]
        private KBatchedAnimController animController;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private bool spaceVisible;
        private Guid noSkyStatus = Guid.Empty;

        /// <summary>现在停在哪个稳定的样子上（播过渡段时是出发的那个）。</summary>
        private Look node = Look.Off;

        /// <summary>过渡段播完后到哪个样子。</summary>
        private Look going = Look.Off;

        private bool inTransition;
        private string clip;
        private bool switching;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            All.Add(this);
            CrossWorld.InvalidateLinks();
            Subscribe((int)GameHashes.OperationalChanged, OnOperationalChanged);
            UpdateSky();
            animController.onAnimComplete += OnAnimComplete;
            // 读档进来直接摆成该有的样子，不演过渡。
            node = Target();
            PlayLoop();
        }

        protected override void OnCleanUp()
        {
            if (animController != null)
            {
                animController.onAnimComplete -= OnAnimComplete;
            }
            All.Remove(this);
            CrossWorld.InvalidateLinks();
            base.OnCleanUp();
        }

        /// <summary>占的两列头顶都要看得见太空（火箭舱内永远算看得见）。</summary>
        public bool IsSpaceVisible()
        {
            WorldContainer world = gameObject.GetMyWorld();
            if (world != null && world.IsModuleInterior)
            {
                return true;
            }
            int cell = Grid.PosToCell(gameObject);
            for (int x = 0; x < RemoteSignalRelayConfig.Width; x++)
            {
                int column = Grid.OffsetCell(cell, x, 0);
                if (!Grid.IsValidCell(column) || Grid.ExposedToSunlight[column] <= 0)
                {
                    return false;
                }
            }
            return true;
        }

        public void Sim200ms(float dt)
        {
            UpdateSky();
            // 看不见太空时再断电，「能不能运行」本来就是否，不会有 OperationalChanged，所以这里也查一次。
            CutPower();
            // #73：正在中转（有别的星球的控制器在操作这颗星球的作业坞，播 working 那段）时算在运行，
            // 详情里的「运行时间」才有数，120 W 也只在这时耗。
            BuildingUptime.Set(operational, Target() == Look.Working);
            // 断电的样子是一帧静止画面，没有「播完」这回事：该亮了就直接起步。
            if (!inTransition && node == Look.Off && Target() != Look.Off)
            {
                Advance();
            }
        }

        private void UpdateSky()
        {
            spaceVisible = IsSpaceVisible();
            operational.SetFlag(SpaceVisible, spaceVisible);
            if (!spaceVisible && noSkyStatus == Guid.Empty)
            {
                noSkyStatus = selectable.AddStatusItem(Db.Get().BuildingStatusItems.NoSurfaceSight);
            }
            else if (spaceVisible && noSkyStatus != Guid.Empty)
            {
                selectable.RemoveStatusItem(noSkyStatus);
                noSkyStatus = Guid.Empty;
            }
        }

        /// <summary>这台中转站自己的状态（不管远近；够不够得着由 CrossWorld.Links 按接力来算）。</summary>
        public CrossWorld.LinkState Status()
        {
            if (!spaceVisible)
            {
                return CrossWorld.LinkState.NoSky;
            }
            return operational.IsOperational ? CrossWorld.LinkState.Online : CrossWorld.LinkState.Offline;
        }

        private void OnOperationalChanged(object _)
        {
            CrossWorld.InvalidateLinks();
            CutPower();
        }

        /// <summary>
        /// 断电、禁用、自动化关掉：不等当前这一段播完，立刻演关机。别的切换照旧等一段播完，首尾才接得上；
        /// 断电是「啪」地一下，画面跳一点正合适。看不见太空的样子（红灯、光环垂着）有自己的关机段。
        /// </summary>
        private void CutPower()
        {
            if (clip == null || clip == "off" || clip == "on_pst" || clip == "nosky_off" || Target() != Look.Off)
            {
                return;
            }
            string shutdown = clip == "nosky" || clip == "nosky_pre" ? "nosky_off" : "on_pst";
            going = Look.Off;
            inTransition = true;
            PlayClip(shutdown, KAnim.PlayMode.Once);
        }

        /// <summary>现在该是什么样子。</summary>
        private Look Target()
        {
            if (operational.IsOperational)
            {
                return Components.MultiDockControllerComponent.AnyRemoteSession(gameObject.GetMyWorldId())
                    ? Look.Working
                    : Look.On;
            }
            return !spaceVisible && OnlySkyMissing() ? Look.NoSky : Look.Off;
        }

        /// <summary>别的条件（启用、通电、自动化信号）都满足，只差看不见太空。</summary>
        private bool OnlySkyMissing()
        {
            foreach (KeyValuePair<Operational.Flag, bool> flag in operational.Flags)
            {
                if (!flag.Value && flag.Key != SpaceVisible)
                {
                    return false;
                }
            }
            return true;
        }

        private static string Transition(Look from, Look to)
        {
            if (from == Look.On)
            {
                return to == Look.Off ? "on_pst" : to == Look.Working ? "working_pre" : "nosky_pre";
            }
            return from == Look.Off ? "on_pre" : from == Look.Working ? "working_pst" : "nosky_pst";
        }

        /// <summary>一段播完了（或者从断电起步）：已经是该有的样子就接着循环，否则往目标走一步（别的切换都经过待命）。</summary>
        private void Advance()
        {
            Look target = Target();
            if (target == node)
            {
                PlayLoop();
                return;
            }
            going = node == Look.On ? target : Look.On;
            inTransition = true;
            PlayClip(Transition(node, going), KAnim.PlayMode.Once);
        }

        private void PlayLoop()
        {
            inTransition = false;
            // 循环段也按一圈一圈地播：每圈播完回到 OnAnimComplete，要换状态时正好停在这一圈的结尾。
            PlayClip(LoopAnims[(int)node], node == Look.Off ? KAnim.PlayMode.Loop : KAnim.PlayMode.Once);
        }

        private void PlayClip(string name, KAnim.PlayMode mode)
        {
            // Play 会先替被打断的那段发一次「播完」，这一下不算数。
            switching = true;
            clip = name;
            animController.Play(name, mode);
            switching = false;
        }

        private void OnAnimComplete(HashedString anim)
        {
            if (switching || clip == null || anim != new HashedString(clip))
            {
                return;
            }
            if (inTransition)
            {
                node = going;
                inTransition = false;
            }
            Advance();
        }
    }

    /// <summary>
    /// #65 信号中转站（存档里的 ID 还是 RCPlusRemoteRelay）。#69 起有自己的外观：信标塔，2 格宽 3 格高，
    /// 精炼金属 200 kg，耗电 120 W，带一个自动化输入口。要同时开着眼冒金星和仿生增强包才出现。
    /// </summary>
    public sealed class RemoteSignalRelayConfig : IBuildingConfig
    {
        public const string ID = "RCPlusRemoteRelay";

        /// <summary>没有「远程控制」科技时（没开仿生增强包）退回的原版科技：「高级扫描」（和自动化信号广播器 / 接收器同一项）。</summary>
        public const string FallbackTechId = "AdvancedScanners";

        public const float Watts = 120f;

        public const int Width = 2;

        public const int Height = 3;

        /// <summary>
        /// 要眼冒金星（才有别的星球）和仿生增强包（才有远程控制器和作业坞）。研究界面图标左上角的角标颜色
        /// 取这个数组的最后一项（ResearchEntry），所以仿生增强包放最后，角标和远程控制器、作业坞一样是紫色。
        /// </summary>
        private static readonly string[] RequiredDlc = { DlcManager.EXPANSION1_ID, DlcManager.DLC3_ID };

        public override string[] GetRequiredDlcIds()
        {
            return RequiredDlc;
        }

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, Width, Height, "rcplus_signal_relay_kanim", 30, 60f,
                new float[] { 200f }, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER0, NOISE_POLLUTION.NOISY.TIER0);
            def.Overheatable = false;
            def.Entombable = true;
            def.AudioCategory = "Metal";
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.Unrotatable;
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = Watts;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            def.ViewMode = OverlayModes.Power.ID;
            def.AlwaysOperational = false;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.AddOrGet<RemoteSignalRelay>();
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => AddVisualizer(go);

        public override void DoPostConfigureUnderConstruction(GameObject go) => AddVisualizer(go);

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            AddVisualizer(go);
        }

        /// <summary>放置时显示占的两列头顶能不能看见太空（同原版广播器，只是宽了一列）。</summary>
        private static void AddVisualizer(GameObject go)
        {
            SkyVisibilityVisualizer v = go.AddOrGet<SkyVisibilityVisualizer>();
            v.RangeMin = 0;
            v.RangeMax = Width - 1;
            v.SkipOnModuleInteriors = true;
        }

        /// <summary>建筑名字在建 BuildingDef 时就读，所以在 LoadGeneratedBuildings 之前登记，顺便加进建造菜单。</summary>
        public static void Register()
        {
            if (!DlcManager.IsExpansion1Active() || !DlcManager.IsContentSubscribed(DlcManager.DLC3_ID))
            {
                // 没有眼冒金星或没有仿生增强包就没有这个建筑，建造菜单里也不放。
                return;
            }
            MdcStrings.EnsureLanguage();
            string root = "STRINGS.BUILDINGS.PREFABS." + ID.ToUpperInvariant() + ".";
            Strings.Add(root + "NAME", STRINGS.UI.FormatAsLink(MdcStrings.RELAY.NAME, ID));
            Strings.Add(root + "DESC", MdcStrings.RELAY.DESC);
            Strings.Add(root + "EFFECT", MdcStrings.RELAY.EFFECT);
            // 建造菜单：「站台」(Equipment) 里「operations」那一组，紧跟在原版远程作业坞后面。
            ModUtil.AddBuildingToPlanScreen("Equipment", ID, "operations", RemoteWorkerDockConfig.ID);
            RelaySounds.Install();
        }

        /// <summary>
        /// 挂进本模组的「远程控制」科技（和远程控制器、远程作业坞一起解锁）。要在 RemoteControlTech.CreateTech 之后调。
        /// #90：设置里不勾「科技提前」时，跟着这两个建筑留在原版的科技里。
        /// </summary>
        public static void AddToTech(Database.Techs techs)
        {
            Tech tech = RemoteControlTech.UnlockingTech(techs) ?? techs.TryGet(FallbackTechId);
            if (tech != null && !tech.unlockedItemIDs.Contains(ID))
            {
                tech.unlockedItemIDs.Add(ID);
            }
        }
    }

    /// <summary>
    /// #69 信号中转站的音效：借原版太空扫描仪（meteor_detector_kanim）的。
    ///
    /// 原版建筑的音效不写在代码里，而是一张表（GameAudioSheets）：「哪个动画文件的哪段动画播到第几帧，放哪个声音」，
    /// 游戏播动画时按「文件名.动画名」去表里查（AnimEventManager.PlayAnim）。镜头离得远听不见、暂停不响，
    /// 都是那套系统自带的。所以这里不自己放声音，只往表里给中转站登记几行。思路同 PLib 的
    /// PGameUtils.CopySoundsToAnim（Sgt_Imalas 的 UtilLibs 里也有一份）；没直接调它，是因为两边动画的长短和节拍
    /// 完全不一样（扫描仪待命一圈五百多帧、每 30 帧一声；中转站一圈 60 帧），整行照抄会挤成一堆，
    /// 所以声音用扫描仪的，放在第几帧按中转站自己的动作来定。
    ///
    /// 扫描仪在表里的原样（2026-11 的版本，从日志里读到的）：on_pre 第 0 帧 pre_short、第 36 帧 pre_long；
    /// on 每 30 帧一声 beep_searching；on_pst 第 0 帧 pst_long、第 29 帧 pst_short；detect_pre 先几声 arm_finding、
    /// 再连着五声 beep_found_first；detect_loop 每 21 帧左右一声 beep_found。
    /// </summary>
    internal static class RelaySounds
    {
        private const string Source = "meteor_detector_kanim";

        private const string Target = "rcplus_signal_relay_kanim";

        /// <summary>中转站的哪段动画、第几帧、放扫描仪的哪个声音。</summary>
        private static readonly (string anim, int frame, string sound)[] Cues =
        {
            // 启动：通电「咔」一声，光环开始浮起时接上长的那声
            ("on_pre", 0, "MeteorDetector_pre_short"),
            ("on_pre", 9, "MeteorDetector_pre_long"),
            // 待命：每圈（2 秒）灯球放电波的那一帧「嘀」一声
            ("on", 24, "MeteorDetector_beep_searching"),
            // 开始中转：光环一缩时机械声，弹开那一帧「发现了」
            ("working_pre", 0, "MeteorDetector_arm_finding"),
            ("working_pre", 6, "MeteorDetector_beep_found_first"),
            // 中转中：0.8 秒一声，和原版扫描仪发现目标时差不多的节奏
            ("working_loop", 0, "MeteorDetector_beep_found"),
            ("working_loop", 24, "MeteorDetector_beep_found"),
            // 关机：灯灭的长声，光环落到底座上时短的那声
            ("on_pst", 0, "MeteorDetector_pst_long"),
            ("on_pst", 18, "MeteorDetector_pst_short"),
            ("nosky_off", 0, "MeteorDetector_pst_long"),
            ("nosky_off", 13, "MeteorDetector_pst_short"),
        };

        private static bool installed;

        /// <summary>要在 GameAudioSheets.Initialize 之后调（Assets.OnPrefabInit 里它排在建筑登记前面）。</summary>
        public static void Install()
        {
            if (installed)
            {
                return;
            }
            installed = true;
            try
            {
                GameAudioSheets sheets = GameAudioSheets.Get();
                System.Reflection.MethodInfo create = AccessTools.Method(typeof(AudioSheets), "CreateSound");
                if (sheets == null || create == null)
                {
                    Debug.LogWarning("[RemoteControllerPlus] relay sounds: audio sheets not available, the relay stays silent");
                    return;
                }
                // 扫描仪的每个声音在表里是什么类型、最短间隔多少：登记中转站的行时照着填。表里没有的声音就不登记。
                Dictionary<string, (string type, float minInterval, string dlc)> known = new Dictionary<string, (string, float, string)>();
                foreach (AudioSheet sheet in sheets.sheets)
                {
                    if (sheet.soundInfos == null)
                    {
                        continue;
                    }
                    foreach (AudioSheet.SoundInfo row in sheet.soundInfos)
                    {
                        if (row.File != Source || !DlcManager.IsContentSubscribed(row.RequiredDlcId))
                        {
                            continue;
                        }
                        string type = string.IsNullOrEmpty(row.Type) ? sheet.defaultType : row.Type;
                        foreach (string sound in new[] { row.Name0, row.Name1, row.Name2, row.Name3, row.Name4, row.Name5,
                            row.Name6, row.Name7, row.Name8, row.Name9, row.Name10, row.Name11 })
                        {
                            if (!string.IsNullOrEmpty(sound) && !known.ContainsKey(sound))
                            {
                                known[sound] = (type, row.MinInterval, row.RequiredDlcId);
                            }
                        }
                    }
                }
                List<string> added = new List<string>(), missing = new List<string>();
                foreach ((string anim, int frame, string sound) in Cues)
                {
                    if (!known.TryGetValue(sound, out (string type, float minInterval, string dlc) info))
                    {
                        missing.Add(sound);
                        continue;
                    }
                    create.Invoke(sheets, new object[] { Target, anim, info.type, info.minInterval, sound, frame, info.dlc });
                    added.Add(anim + ":" + sound + "@" + frame);
                }
                Debug.Log("[RemoteControllerPlus] relay sounds: " + (added.Count == 0 ? "none" : string.Join(", ", added))
                    + (missing.Count == 0 ? "" : "; not in the game's sheet for " + Source + ": " + string.Join(", ", missing)));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[RemoteControllerPlus] relay sounds failed, the relay stays silent: " + e);
            }
        }
    }

    /// <summary>
    /// #65：大肥鱼现在能照看到的星球（她接管的控制器所在的星球，加上这些控制器经中继器连着的星球）。
    /// 原版设备上的「这颗星球没有人掌握对应技能」只看本星球的复制人；大肥鱼会这项技能、又照看得到这颗星球时不该报。
    /// </summary>
    internal static class HologramCoverage
    {
        private static HashSet<int> worlds = new HashSet<int>();
        private static float lastRefresh = -1f;

        /// <summary>
        /// #101（A3-2）：列表是上一次 Refresh 算的；没有任何控制器由大肥鱼接管时一律不算覆盖。
        /// 控制器全被拆掉、或读了另一个存档时没人再调 Refresh，旧列表会留着，这里不能再信它。
        /// </summary>
        public static bool Covers(int worldId) => HologramRegistry.AnyControlled && worlds.Contains(worldId);

        /// <summary>
        /// 主线程调用，一秒最多算一次（force 时不限）。变了就发原版的「技能变了」事件，让设备重新算提示。
        /// 能运行的控制器每秒调一次；#101 起禁用 / 断电的控制器也调，被拆掉时强制调一次，所以大肥鱼全停下后列表会清空。
        /// </summary>
        public static void Refresh(bool force = false)
        {
            float now = Time.time;
            if (!force && lastRefresh >= 0f && now >= lastRefresh && now - lastRefresh < 1f)
            {
                return;
            }
            lastRefresh = now;
            HashSet<int> next = new HashSet<int>();
            foreach (RemoteWorkTerminal terminal in HologramRegistry.ControlledTerminals)
            {
                if (terminal == null)
                {
                    continue;
                }
                next.Add(terminal.GetMyWorldId());
                foreach (CrossWorld.Link link in CrossWorld.Links(terminal))
                {
                    if (link.State == CrossWorld.LinkState.Online)
                    {
                        next.Add(link.WorldId);
                    }
                }
            }
            if (next.SetEquals(worlds))
            {
                return;
            }
            worlds = next;
            if (Game.Instance != null)
            {
                // -1523247426：原版 SkillPerkMissingComplainer / Workable 订阅的「复制人技能变了」。
                Game.Instance.Trigger(-1523247426);
            }
        }
    }

    [HarmonyPatch(typeof(MinionResume), nameof(MinionResume.AnyMinionHasPerk))]
    internal static class MinionResume_AnyMinionHasPerk_Patch
    {
        private static void Postfix(string perk, int worldId, ref bool __result)
        {
            if (!__result && worldId >= 0 && HologramCoverage.Covers(worldId) && HologramAbility.HasPerk(new HashedString(perk)))
            {
                __result = true;
            }
        }
    }
}
