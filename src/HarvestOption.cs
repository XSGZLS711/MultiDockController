using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #57「作业机收获农作物」。
    ///
    /// 和 #22 一样：给所有能收获的植物（带原版 <see cref="Harvestable"/> 的 prefab）挂
    /// <see cref="RemoteOperableDevice"/>，把「收获」这件活交给作业坞。领活、走路、干活全走原版流程。
    /// 收获物和复制人收获时一样掉在植物那一格，由搬运工搬走。
    ///
    /// 原版有两处默认收获者是复制人，换成作业机会空引用，这里补上：
    /// - <see cref="PlantFiberProducer"/>：查收获者 <c>MinionResume</c> 有没有「回收植物纤维」技能；
    /// - <see cref="SeedProducer"/>：读收获者的 <c>AttributeConverters</c> 算掉种子的概率。
    /// 作业机改成按控制器上的操作者算：大肥鱼在操作就用她的技能和属性，复制人在操作就用复制人的。
    /// </summary>
    internal static class HarvestOption
    {
        public static readonly string[] ChoreTypeIds = { "Harvest" };

        /// <summary>#93：原版的私有方法；游戏改名后为 null（只是不掉纤维 / 种子，日志里有一行说明）。</summary>
        internal static readonly System.Reflection.MethodInfo SpawnPlantFiber =
            SafeAccess.Method(typeof(PlantFiberProducer), "SpawnPlantFiber", System.Type.EmptyTypes, "harvest plant fiber");

        internal static readonly System.Reflection.MethodInfo ProduceSeed =
            SafeAccess.Method(typeof(SeedProducer), "ProduceSeed", new[] { typeof(string), typeof(int), typeof(bool) }, "harvest seeds");

        /// <summary>所有实体注册完之后调用：给能收获的植物挂组件。</summary>
        public static void AddToPrefabs()
        {
            // #90：设置里关掉「收获作物」时不挂，作业机照原版不收获。
            if (!PlusOptions.Instance.JobHarvest)
            {
                Debug.Log("[RemoteControllerPlus] harvest: off in options.");
                return;
            }
            int added = 0;
            foreach (KPrefabID prefab in Assets.Prefabs)
            {
                if (prefab == null)
                {
                    continue;
                }
                GameObject go = prefab.gameObject;
                if (go.GetComponent<Harvestable>() == null || go.GetComponent<IRemoteDockWorkTarget>() != null)
                {
                    continue;
                }
                go.AddOrGet<RemoteOperableDevice>().choreTypeIds = ChoreTypeIds;
                added++;
            }
            Debug.Log($"[RemoteControllerPlus] harvest: {added} plant(s) can be harvested by the remote worker.");
        }

        /// <summary>收获者是不是作业机。</summary>
        public static bool IsRobot(WorkerBase worker) => worker is RemoteWorker;

        /// <summary>作业机收获时有没有这个技能：大肥鱼看她的技能合集，复制人操作看那个复制人。</summary>
        public static bool RobotHasPerk(WorkerBase robot, HashedString perkId)
        {
            if (HologramRegistry.ContainsRobot(robot.gameObject))
            {
                return HologramAbility.HasPerk(perkId);
            }
            RemoteWorkerSM sm = robot.GetComponent<RemoteWorkerSM>();
            WorkerBase op = sm != null && sm.HomeDepot != null ? sm.HomeDepot.GetActiveTerminalWorker() : null;
            MinionResume resume = op != null ? op.GetComponent<MinionResume>() : null;
            return resume != null && resume.HasPerk(perkId);
        }

        /// <summary>作业机的属性换算值（RemoteWorker.GetAttributeConverter 已经按大肥鱼 / 操作者给），拿不到算 0。</summary>
        public static float RobotConverter(WorkerBase robot, string converterId)
        {
            AttributeConverterInstance c = robot.GetAttributeConverter(converterId);
            return c != null ? c.Evaluate() : 0f;
        }
    }

    /// <summary>
    /// 所有实体注册完后：P57a 给能收获的植物挂 <see cref="RemoteOperableDevice"/>；
    /// P85b（#85）把复制人的工具枪挂点拷给作业机。
    /// </summary>
    [HarmonyPatch(typeof(EntityConfigManager), nameof(EntityConfigManager.LoadGeneratedEntities))]
    internal static class EntityConfigManager_LoadGeneratedEntities_Patch
    {
        private static void Postfix()
        {
            HarvestOption.AddToPrefabs();
            WorkerMultitool.CopyToolPoints();
        }
    }

    /// <summary>P57b：作业机收获时，「回收植物纤维」按操作者的技能判断（原版直接取收获者的 MinionResume，作业机没有）。</summary>
    [HarmonyPatch(typeof(PlantFiberProducer), "OnHarvest")]
    internal static class PlantFiberProducer_OnHarvest_Patch
    {
        private static bool Prefix(PlantFiberProducer __instance, object obj)
        {
            Harvestable harvestable = obj as Harvestable;
            WorkerBase worker = harvestable != null ? harvestable.completed_by : null;
            if (worker == null || !HarvestOption.IsRobot(worker))
            {
                return true;
            }
            if (HarvestOption.RobotHasPerk(worker, Db.Get().SkillPerks.CanSalvagePlantFiber.Id))
            {
                // #93：游戏改名后找不到方法时记一行日志（以前是静默不掉纤维）。
                HarvestOption.SpawnPlantFiber?.Invoke(__instance, null);
            }
            return false;
        }
    }

    /// <summary>
    /// P57c：作业机收获时，掉种子的概率按操作者的属性算（原版直接取收获者的 AttributeConverters，作业机没有）。其余照原版。
    /// #80：U60-763796 起原版有两个 CropPickedInternal：(WorkerBase) 只是转调 (WorkerBase, bool canMutate)，活都在后一个里。
    /// 只写名字 Harmony 分不出是哪个（Ambiguous match，整个模组加载失败），所以写明参数，补在真正干活的那个上。
    /// </summary>
    [HarmonyPatch(typeof(SeedProducer), "CropPickedInternal", typeof(WorkerBase), typeof(bool))]
    internal static class SeedProducer_CropPickedInternal_Patch
    {
        private static bool Prefix(SeedProducer __instance, WorkerBase worker, bool canMutate)
        {
            if (worker == null || !HarvestOption.IsRobot(worker))
            {
                return true;
            }
            SeedProducer.ProductionType type = __instance.seedInfo.productionType;
            if (type != SeedProducer.ProductionType.Harvest && type != SeedProducer.ProductionType.HarvestOnly)
            {
                return false;
            }
            float chance = __instance.seedDropChances
                + HarvestOption.RobotConverter(worker, Db.Get().AttributeConverters.SeedHarvestChance.Id);
            chance *= __instance.seedDropChanceMultiplier;
            if (Random.Range(0f, 1f) <= chance)
            {
                GameObject seed = HarvestOption.ProduceSeed?.Invoke(__instance, new object[] { __instance.seedInfo.seedId, 1, canMutate }) as GameObject;
                if (seed != null)
                {
                    seed.Trigger((int)GameHashes.WorkableEntombOffset, worker);
                }
            }
            return false;
        }
    }
}
