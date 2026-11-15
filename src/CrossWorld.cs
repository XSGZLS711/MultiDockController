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
            /// <summary>太远（火箭飞远了也算）。</summary>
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
            List<Link> links = new List<Link>();
            AxialI homeLocation = WorldLocation(home);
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
                LinkState state = relay.State(homeLocation);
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
    /// #65 远程信号中继器的逻辑，照原版 LogicBroadcaster：每帧看头顶能不能看见太空（火箭舱内永远算看得见），
    /// 看不见就用原版的「无太空视野」状态并让建筑不运行；运行时播 on 动画，停下播 off。
    /// </summary>
    public sealed class RemoteSignalRelay : KMonoBehaviour, ISim200ms
    {
        public static readonly List<RemoteSignalRelay> All = new List<RemoteSignalRelay>();

        public static readonly Operational.Flag SpaceVisible = new Operational.Flag("rcplusRelaySpaceVisible", Operational.Flag.Type.Requirement);

#pragma warning disable CS0649 // 由游戏注入
        [MyCmpGet]
        private Operational operational;

        [MyCmpGet]
        private KBatchedAnimController animController;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private bool wasOperational;
        private bool spaceVisible;
        private Guid noSkyStatus = Guid.Empty;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            All.Add(this);
            CrossWorld.InvalidateLinks();
            Subscribe((int)GameHashes.OperationalChanged, OnOperationalChanged);
            UpdateSky();
            wasOperational = !operational.IsOperational;
            OnOperationalChanged(null);
        }

        protected override void OnCleanUp()
        {
            All.Remove(this);
            CrossWorld.InvalidateLinks();
            base.OnCleanUp();
        }

        public bool IsSpaceVisible()
        {
            WorldContainer world = gameObject.GetMyWorld();
            if (world != null && world.IsModuleInterior)
            {
                return true;
            }
            int cell = Grid.PosToCell(gameObject);
            return Grid.IsValidCell(cell) && Grid.ExposedToSunlight[cell] > 0;
        }

        public void Sim200ms(float dt)
        {
            UpdateSky();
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

        /// <summary>对某个控制器所在的星球（位置 home）来说，这台中继器的状态。</summary>
        public CrossWorld.LinkState State(AxialI home)
        {
            if (!spaceVisible)
            {
                return CrossWorld.LinkState.NoSky;
            }
            if (!operational.IsOperational)
            {
                return CrossWorld.LinkState.Offline;
            }
            if (AxialUtil.GetDistance(home, gameObject.GetMyWorldLocation()) > LogicBroadcaster.RANGE)
            {
                return CrossWorld.LinkState.OutOfRange;
            }
            return CrossWorld.LinkState.Online;
        }

        private void OnOperationalChanged(object _)
        {
            CrossWorld.InvalidateLinks();
            if (operational.IsOperational)
            {
                if (!wasOperational)
                {
                    wasOperational = true;
                    animController.Queue("on_pre");
                    animController.Queue("on", KAnim.PlayMode.Loop);
                }
            }
            else if (wasOperational)
            {
                wasOperational = false;
                animController.Queue("on_pst");
                animController.Queue("off", KAnim.PlayMode.Loop);
            }
        }
    }

    /// <summary>
    /// #65 远程信号中继器：1×1，外观借原版「自动化信号广播器」（inter_asteroid_automation_signal_sender_kanim）。
    /// 精炼金属 30 kg（同原版广播器），耗电 60 W，只在眼冒金星 DLC 下出现。
    /// </summary>
    public sealed class RemoteSignalRelayConfig : IBuildingConfig
    {
        public const string ID = "RCPlusRemoteRelay";

        /// <summary>解锁它的原版科技：「高级扫描」（和自动化信号广播器 / 接收器同一项）。</summary>
        public const string TechId = "AdvancedScanners";

        public const float Watts = 60f;

        public override string[] GetRequiredDlcIds()
        {
            return DlcManager.EXPANSION1;
        }

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "inter_asteroid_automation_signal_sender_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER0, NOISE_POLLUTION.NOISY.TIER0);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = true;
            def.AudioCategory = "Metal";
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.Unrotatable;
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = Watts;
            def.PowerInputOffset = new CellOffset(0, 0);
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

        public override void DoPostConfigureComplete(GameObject go) => AddVisualizer(go);

        /// <summary>放置时显示头顶那一格能不能看见太空（同原版广播器）。</summary>
        private static void AddVisualizer(GameObject go)
        {
            SkyVisibilityVisualizer v = go.AddOrGet<SkyVisibilityVisualizer>();
            v.RangeMin = 0;
            v.RangeMax = 0;
            v.SkipOnModuleInteriors = true;
        }

        /// <summary>建筑名字在建 BuildingDef 时就读，所以在 LoadGeneratedBuildings 之前登记，顺便加进建造菜单。</summary>
        public static void Register()
        {
            if (!DlcManager.IsExpansion1Active())
            {
                // 基础版没有这个建筑，建造菜单里也不放。
                return;
            }
            MdcStrings.EnsureLanguage();
            string root = "STRINGS.BUILDINGS.PREFABS." + ID.ToUpperInvariant() + ".";
            Strings.Add(root + "NAME", STRINGS.UI.FormatAsLink(MdcStrings.RELAY.NAME, ID));
            Strings.Add(root + "DESC", MdcStrings.RELAY.DESC);
            Strings.Add(root + "EFFECT", MdcStrings.RELAY.EFFECT);
            ModUtil.AddBuildingToPlanScreen("Automation", ID, "transmissions", "LogicInterasteroidReceiver");
        }

        /// <summary>挂进原版「高级扫描」。基础版没有这项科技，什么都不做。</summary>
        public static void AddToTech(Database.Techs techs)
        {
            Tech tech = techs.TryGet(TechId);
            if (tech != null && !tech.unlockedItemIDs.Contains(ID))
            {
                tech.unlockedItemIDs.Add(ID);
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

        public static bool Covers(int worldId) => worlds.Contains(worldId);

        /// <summary>主线程调用，一秒最多算一次。变了就发原版的「技能变了」事件，让设备重新算提示。</summary>
        public static void Refresh()
        {
            float now = Time.time;
            if (lastRefresh >= 0f && now >= lastRefresh && now - lastRefresh < 1f)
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
