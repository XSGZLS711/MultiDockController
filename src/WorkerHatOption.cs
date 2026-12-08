using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Database;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #24「作业机戴技能帽」。作业机做需要技能的活时，戴上提供这个技能的帽子。纯外观。
    ///
    /// 什么时候戴摘（#55）：出坞那一刻按这次要做的第一件活戴上；一件活做完不摘（走路、两单之间原地等都戴着）；
    /// 接到新活时新活要的帽子不一样才换，新活不需要技能就摘；进坞动画播完、完全回到坞里才摘。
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

        /// <summary>#55：每台作业机现在戴着的帽子（null = 没戴），用来判断要不要换，避免重复换同一顶。</summary>
        private sealed class HatBox
        {
            public string Hat;
        }

        private static readonly ConditionalWeakTable<WorkerBase, HatBox> current = new ConditionalWeakTable<WorkerBase, HatBox>();

        /// <summary>#93：游戏改名后为 null，这时按「没有排着的活」处理（帽子在真正开工时照样会换）。</summary>
        private static readonly AccessTools.FieldRef<RemoteWorkerSM, Chore.Precondition.Context?> NextChoreRef =
            SafeAccess.Field<RemoteWorkerSM, Chore.Precondition.Context?>("nextChore", "worker hat");

        private static Chore.Precondition.Context? NextChore(RemoteWorkerSM robot)
        {
            if (NextChoreRef == null || robot == null)
            {
                return null;
            }
            return NextChoreRef(robot);
        }

        /// <summary>
        /// #55：开始做某件「活」时。
        /// - 出坞（原版 ExitableDock）：按这次排好的第一件活戴帽子，出坞动画里就戴着。
        /// - 坞里的其它动作（进坞、充电、排粘渣油、加油、新机器人出场）：不动帽子。
        /// - 真正的活：按这件活要的帽子更新（一般接活时已经换好，这里只是兜底，比如读档后直接开工）。
        /// </summary>
        public static void OnStartWork(Workable workable, WorkerBase worker)
        {
            if (!Enabled || workable == null || !IsRemoteWorker(worker))
            {
                return;
            }
            if (workable is RemoteWorkerDock.ExitableDock)
            {
                RemoteWorkerSM robot = worker.GetComponent<RemoteWorkerSM>();
                Chore.Precondition.Context? next = NextChore(robot);
                Chore chore = next.HasValue ? next.Value.chore : CurrentChore(worker);
                if (chore != null)
                {
                    Set(worker, HatForChore(chore, null));
                }
                return;
            }
            if (IsDockWorkable(workable))
            {
                return;
            }
            Set(worker, HatForChore(CurrentChore(worker), workable));
        }

        /// <summary>#55：作业机接到下一件活、准备往那边走时（原版 RemoteWorkerSM.StartNextChore），按新活换帽子。</summary>
        public static void OnStartNextChore(RemoteWorkerSM robot)
        {
            if (!Enabled || robot == null)
            {
                return;
            }
            Chore.Precondition.Context? next = NextChore(robot);
            WorkerBase worker = robot.GetComponent<WorkerBase>();
            if (next.HasValue && worker != null)
            {
                Set(worker, HatForChore(next.Value.chore, null));
            }
        }

        /// <summary>#55：进坞动画播完、作业机完全进坞（原版 EnterableDock.OnCompleteWork 把 Docked 设为 true）后摘帽子。</summary>
        public static void OnDocked(WorkerBase worker)
        {
            if (Enabled && IsRemoteWorker(worker))
            {
                Set(worker, null);
            }
        }

        /// <summary>作业机生成（包括读档）时摘掉帽子；读档后作业机会重新回坞、出坞，那时再按活戴上。</summary>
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

        private static bool IsDockWorkable(Workable workable)
        {
            return workable is RemoteWorkerDock.EnterableDock || workable is RemoteWorkerDock.NewWorker
                || workable is RemoteWorkerDock.WorkerRecharger || workable is RemoteWorkerDock.WorkerGunkRemover
                || workable is RemoteWorkerDock.WorkerOilRefiller;
        }

        private static Chore CurrentChore(WorkerBase worker)
        {
            ChoreDriver driver = worker.GetComponent<ChoreDriver>();
            return driver != null ? driver.GetCurrentChore() : null;
        }

        /// <summary>这件活要戴的帽子；不需要技能（或那个技能没有帽子）就是 null。</summary>
        private static string HatForChore(Chore chore, Workable workable)
        {
            string perk = workable != null ? workable.requiredSkillPerk : null;
            if (string.IsNullOrEmpty(perk))
            {
                perk = PerkFromChore(chore);
            }
            return string.IsNullOrEmpty(perk) ? null : HatFor(perk);
        }

        private static void Set(WorkerBase worker, string hat)
        {
            HatBox box = current.GetOrCreateValue(worker);
            if (box.Hat == hat)
            {
                return;
            }
            box.Hat = hat;
            Apply(worker, hat);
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

        /// <summary>这件活的「需要技能」前置条件（原版 WorkChore 会把设备的 requiredSkillPerk 加成这个条件）。</summary>
        private static string PerkFromChore(Chore chore)
        {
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

    /// <summary>P24a（#24/#55）：出坞或开工时更新帽子。</summary>
    [HarmonyPatch(typeof(Workable), nameof(Workable.StartWork))]
    internal static class Workable_StartWork_Patch
    {
        private static void Postfix(Workable __instance, WorkerBase worker_to_start) => WorkerHatOption.OnStartWork(__instance, worker_to_start);
    }

    /// <summary>P24b（#55）：作业机接到下一件活时按新活换帽子。前缀：原版这个函数会把排着的活清掉。</summary>
    [HarmonyPatch(typeof(RemoteWorkerSM), nameof(RemoteWorkerSM.StartNextChore))]
    internal static class RemoteWorkerSM_StartNextChore_HatPatch
    {
        private static void Prefix(RemoteWorkerSM __instance) => WorkerHatOption.OnStartNextChore(__instance);
    }

    /// <summary>P24d（#55）：进坞完成后摘帽子（取代 #24 的「收工就摘」）。</summary>
    [HarmonyPatch(typeof(RemoteWorkerDock.EnterableDock), "OnCompleteWork")]
    internal static class EnterableDock_OnCompleteWork_HatPatch
    {
        private static void Postfix(WorkerBase worker) => WorkerHatOption.OnDocked(worker);
    }

    /// <summary>P24c（#24）：作业机生成时摘帽子。</summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnSpawn))]
    internal static class RemoteWorkerConfig_OnSpawn_HatPatch
    {
        private static void Postfix(GameObject go) => WorkerHatOption.OnSpawn(go);
    }
}
