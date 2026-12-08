using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #22「作业机能操作更多设备」。
    ///
    /// 原版作业坞只收集 <c>Components.RemoteDockWorkTargets</c> 里登记过的设备的活（制造台、堆肥、仓鼠轮等），
    /// 每台设备用一个 <see cref="RemoteDockWorkTargetComponent"/> 把「现在这件活」交给作业坞。
    /// 这里给更多设备挂上同样的组件 <see cref="RemoteOperableDevice"/>，设备每新建一件指定类型的活，就记到组件上。
    /// 之后作业机怎么领活、走过去、干活、技能和属性怎么算，全走原版流程，不另外改。
    ///
    /// 望远镜（三种）没有加：原版望远镜开工时会去关操作者身上的 <c>CreatureSimTemperatureTransfer</c>，
    /// 作业机身上没有这个组件，会报错。
    /// </summary>
    internal static class MoreDevicesOption
    {
        /// <summary>#29 起固定开着（不再是选项）。</summary>
        public static bool Enabled => true;

        /// <summary>名单里的一台设备：交给作业机的活的类型（只有这些类型的活会记下来；拆除、维修等不算），和管它的那个设置开关（#90）。</summary>
        private sealed class Device
        {
            public readonly string[] Types;
            public readonly System.Func<PlusOptions, bool> On;

            public Device(System.Func<PlusOptions, bool> on, params string[] types)
            {
                On = on;
                Types = types;
            }
        }

        /// <summary>设备 ID → 设备。开关见 <see cref="PlusOptions"/> 的「作业机额外能做的活」一组，默认都开。</summary>
        private static readonly Dictionary<string, Device> Devices = new Dictionary<string, Device>
        {
            [ResearchCenterConfig.ID] = new Device(o => o.JobResearch, "Research"),                  // 研究站
            [AdvancedResearchCenterConfig.ID] = new Device(o => o.JobResearch, "Research"),          // 超级计算机
            [CosmicResearchCenterConfig.ID] = new Device(o => o.JobResearch, "Research"),            // 虚拟天象仪（基础版）
            [DLC1CosmicResearchCenterConfig.ID] = new Device(o => o.JobResearch, "Research"),        // 虚拟天象仪（眼冒金星）
            [NuclearResearchCenterConfig.ID] = new Device(o => o.JobResearch, "Research"),           // 材料研究终端（眼冒金星）
            [MissionControlConfig.ID] = new Device(o => o.JobMissionControl, "Research"),            // 任务控制站（基础版）
            [MissionControlClusterConfig.ID] = new Device(o => o.JobMissionControl, "Research"),     // 任务控制站（眼冒金星）
            [GeoTunerConfig.ID] = new Device(o => o.JobGeoTuner, "Research"),                        // 地热调谐器（只算调谐，不算切换间歇泉）
            [PowerControlStationConfig.ID] = new Device(o => o.JobPowerStation, "PowerFabricate"),   // 电力控制站：只做零件
            [FarmStationConfig.ID] = new Device(o => o.JobFarmStation, "FarmingFabricate"),          // 农业站：只做零件
            [SpiceGrinderConfig.ID] = new Device(o => o.JobSpiceGrinder, "Cook"),                    // 香料研磨机
            [EggIncubatorConfig.ID] = new Device(o => o.JobIncubator, "EggSing"),                    // 孵化器：唱摇篮曲
            [DoctorStationConfig.ID] = new Device(o => o.JobDoctor, "Doctor"),                       // 医务站：只算给病人治疗，病人自己来坐不算
            [AdvancedDoctorStationConfig.ID] = new Device(o => o.JobDoctor, "Doctor"),               // 病诊站：同上
            [MedicalCotConfig.ID] = new Device(o => o.JobDoctor, "Doctor"),                          // 分诊床：只算照顾躺着的病人
            [GroundTrapConfig.ID] = new Device(o => o.JobTraps, "ArmTrap"),                          // 小动物陷阱：布置
            [AirTrapConfig.ID] = new Device(o => o.JobTraps, "ArmTrap"),                             // 飞行小动物陷阱：布置
            [WaterTrapConfig.ID] = new Device(o => o.JobTraps, "ArmTrap"),                           // 捕鱼陷阱：布置
        };

        private static HashSet<ChoreType> choreTypes;

        /// <summary>所有建筑都注册完之后调用：给名单里的设备挂组件。</summary>
        public static void AddToPrefabs()
        {
            if (!Enabled)
            {
                return;
            }
            int added = 0;
            foreach (BuildingDef def in Assets.BuildingDefs)
            {
                if (def == null || def.BuildingComplete == null || !Devices.TryGetValue(def.PrefabID, out Device device))
                {
                    continue;
                }
                // #90：这类活在设置里关掉了，就不挂，作业机照原版不做（设置要重启才生效，所以挂不挂在启动时定死）。
                if (!device.On(PlusOptions.Instance))
                {
                    continue;
                }
                GameObject go = def.BuildingComplete;
                if (go.GetComponent<IRemoteDockWorkTarget>() != null)
                {
                    // 原版已经能做了（或者别的 mod 加过），不重复挂。
                    continue;
                }
                go.AddOrGet<RemoteOperableDevice>().choreTypeIds = device.Types;
                added++;
            }
            Debug.Log($"[RemoteControllerPlus] more devices: {added} building(s) can be operated by the remote worker.");
        }

        /// <summary>每件 chore 新建完调用（主线程）。只有名单里设备的指定类型的活才记下来。</summary>
        public static void OnChoreCreated(Chore chore)
        {
            if (!Enabled || chore == null || chore.choreType == null)
            {
                return;
            }
            if (choreTypes == null)
            {
                choreTypes = new HashSet<ChoreType>();
                Database.ChoreTypes db = Db.Get().ChoreTypes;
                foreach (string[] ids in Devices.Values.Select(d => d.Types).Concat(new[] { HarvestOption.ChoreTypeIds }))
                {
                    foreach (string id in ids)
                    {
                        ChoreType type = db.TryGet(id);
                        if (type != null)
                        {
                            choreTypes.Add(type);
                        }
                    }
                }
            }
            if (!choreTypes.Contains(chore.choreType))
            {
                return;
            }
            GameObject go = chore.gameObject;
            RemoteOperableDevice device = go != null ? go.GetComponent<RemoteOperableDevice>() : null;
            if (device != null)
            {
                device.Track(chore);
            }
        }
    }

    /// <summary>
    /// 挂在设备上，把设备当前的活交给作业坞（原版 <see cref="ManuallySetRemoteWorkTargetComponent"/> 的做法，
    /// 只是不需要设备自己调用 SetChore）。不存档：活在读档时会重新生成，重新记下来。
    /// </summary>
    [SkipSaveFileSerialization]
    public sealed class RemoteOperableDevice : RemoteDockWorkTargetComponent
    {
        /// <summary>要交给作业机的活的类型 ID（prefab 上设好，复制到每个实例）。</summary>
        public string[] choreTypeIds;

        // #57：植物身上除了收获还有「挖掉」等别的 Workable，作业坞判断范围时要用收获的那个。
        [MyCmpGet]
        private Harvestable harvestable;

        public override IApproachable Approachable => harvestable != null ? harvestable : base.Approachable;

        // 只在主线程（chore 新建时）改；作业坞收集任务时可能在别的线程读。#93：读写都加锁，免得读到一半被改。
        private readonly List<Chore> chores = new List<Chore>();

        public override Chore RemoteDockChore
        {
            get
            {
                lock (chores)
                {
                    Chore fallback = null;
                    for (int i = 0; i < chores.Count; i++)
                    {
                        Chore chore = chores[i];
                        if (!IsLive(chore))
                        {
                            continue;
                        }
                        if (chore.driver == null)
                        {
                            return chore;
                        }
                        if (fallback == null)
                        {
                            fallback = chore;
                        }
                    }
                    return fallback;
                }
            }
        }

        public void Track(Chore chore)
        {
            lock (chores)
            {
                chores.RemoveAll(c => !IsLive(c));
                if (!chores.Contains(chore))
                {
                    chores.Add(chore);
                }
            }
        }

        private static bool IsLive(Chore chore)
        {
            return chore != null && chore.provider != null && !chore.isComplete;
        }
    }

    /// <summary>P22a（#22）：所有建筑注册完后，给名单里的设备挂 <see cref="RemoteOperableDevice"/>。</summary>
    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    internal static class GeneratedBuildings_LoadGeneratedBuildings_Patch
    {
        /// <summary>#65：建筑名字在建 BuildingDef 时就读，中继器要先登记名字和建造菜单。</summary>
        private static void Prefix() => RemoteSignalRelayConfig.Register();

        private static void Postfix() => MoreDevicesOption.AddToPrefabs();
    }

    /// <summary>P22b（#22）：每件 chore 建好后，看看是不是名单里设备要交给作业机的活。开关关着时直接返回。</summary>
    [HarmonyPatch]
    internal static class StandardChoreBase_Ctor_Patch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            return AccessTools.GetDeclaredConstructors(typeof(StandardChoreBase));
        }

        private static void Postfix(StandardChoreBase __instance) => MoreDevicesOption.OnChoreCreated(__instance);
    }
}
