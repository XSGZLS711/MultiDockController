using System.Collections.Generic;
using Database;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #24「作业机戴技能帽」。作业机开始做需要技能的活时，戴上提供这个技能的帽子；收工就摘掉。纯外观。
    ///
    /// 要哪个技能：先看设备的 <see cref="Workable.requiredSkillPerk"/>，没有的话再看这件活的
    /// 「需要技能」前置条件（电控站、农业站是这样加的）。
    /// 帽子：游戏里带这个技能许可、并且有帽子的技能里，等级最低的那个的帽子（和复制人学了这个技能后戴的一样）。
    /// 戴摘用原版复制人换帽子的同一个函数 <see cref="MinionResume.ApplyHat"/>，作业机身上本来就有复制人的帽子槽。
    /// </summary>
    internal static class WorkerHatOption
    {
        /// <summary>#29 起固定开着（不再是选项）。</summary>
        public static bool Enabled => true;

        private static Dictionary<string, string> hatByPerk;

        public static void OnStartWork(Workable workable, WorkerBase worker)
        {
            if (!Enabled || !IsRemoteWorker(worker))
            {
                return;
            }
            string perk = workable != null ? workable.requiredSkillPerk : null;
            if (string.IsNullOrEmpty(perk))
            {
                perk = PerkFromChore(worker);
            }
            Apply(worker, string.IsNullOrEmpty(perk) ? null : HatFor(perk));
        }

        public static void OnStopWork(WorkerBase worker)
        {
            if (Enabled && IsRemoteWorker(worker))
            {
                Apply(worker, null);
            }
        }

        /// <summary>作业机生成（包括读档）时摘掉帽子，免得存档时正好戴着，读档后一直顶着。</summary>
        public static void OnSpawn(GameObject go)
        {
            if (Enabled && go != null)
            {
                KBatchedAnimController anim = go.GetComponent<KBatchedAnimController>();
                if (anim != null)
                {
                    MinionResume.ApplyHat(null, anim);
                }
            }
        }

        private static bool IsRemoteWorker(WorkerBase worker)
        {
            return worker != null && worker.GetComponent<RemoteWorkerSM>() != null;
        }

        private static void Apply(WorkerBase worker, string hat)
        {
            KBatchedAnimController anim = worker.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                MinionResume.ApplyHat(hat, anim);
            }
        }

        private static string PerkFromChore(WorkerBase worker)
        {
            ChoreDriver driver = worker.GetComponent<ChoreDriver>();
            Chore chore = driver != null ? driver.GetCurrentChore() : null;
            if (chore == null)
            {
                return null;
            }
            string id = ChorePreconditions.instance.HasSkillPerk.id;
            foreach (Chore.PreconditionInstance p in chore.GetPreconditions())
            {
                if (p.condition.id != id)
                {
                    continue;
                }
                switch (p.data)
                {
                    case string s:
                        return s;
                    case SkillPerk perk:
                        return perk.Id;
                    case HashedString hash:
                        SkillPerk found = Db.Get().SkillPerks.TryGet(hash);
                        return found?.Id;
                }
            }
            return null;
        }

        private static string HatFor(string perkId)
        {
            if (hatByPerk == null)
            {
                hatByPerk = new Dictionary<string, string>();
                Dictionary<string, int> tierByPerk = new Dictionary<string, int>();
                foreach (Skill skill in Db.Get().Skills.resources)
                {
                    if (skill.deprecated || string.IsNullOrEmpty(skill.hat) || skill.perks == null)
                    {
                        continue;
                    }
                    foreach (SkillPerk perk in skill.perks)
                    {
                        if (!tierByPerk.TryGetValue(perk.Id, out int tier) || skill.tier < tier)
                        {
                            tierByPerk[perk.Id] = skill.tier;
                            hatByPerk[perk.Id] = skill.hat;
                        }
                    }
                }
            }
            return hatByPerk.TryGetValue(perkId, out string hat) ? hat : null;
        }
    }

    /// <summary>P24a（#24）：开工时，作业机按这件活要的技能戴帽子。</summary>
    [HarmonyPatch(typeof(Workable), nameof(Workable.StartWork))]
    internal static class Workable_StartWork_Patch
    {
        private static void Postfix(Workable __instance, WorkerBase worker_to_start) => WorkerHatOption.OnStartWork(__instance, worker_to_start);
    }

    /// <summary>P24b（#24）：收工（完成或中断）时摘帽子。</summary>
    [HarmonyPatch(typeof(Workable), nameof(Workable.StopWork))]
    internal static class Workable_StopWork_Patch
    {
        private static void Postfix(WorkerBase workerToStop) => WorkerHatOption.OnStopWork(workerToStop);
    }

    /// <summary>P24c（#24）：作业机生成时摘帽子。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnSpawn))]
    internal static class RemoteWorkerConfig_OnSpawn_HatPatch
    {
        private static void Postfix(GameObject go) => WorkerHatOption.OnSpawn(go);
    }
}
