using HarmonyLib;

namespace MultiDockController
{
    /// <summary>
    /// #89：给控制器送数据磁盘的活，原版用的是「为研究供应」（ResearchFetch，属于研究 + 供应两类）。
    /// 原版判断允不允许：优先级界面里开着任意一类就行，但特质要求两类都没被禁用（ChoreConsumer.IsPermittedOrEnabled），
    /// 所以特质禁止研究的复制人、生物机器人（BaseRoverConfig 的特质禁止研究等十几类）都送不了，任务页显示「未被允许」。
    /// 磁盘现在只给大肥鱼当饭，和研究无关：新建一个只属于「供应」的活「为大肥鱼送饭」给控制器用。
    /// 原版研究站等仍用 ResearchFetch，不受影响。活的类型不进存档（送货单每次读档重建），去掉模组也没有残留。
    /// </summary>
    internal static class AgentFetchChoreType
    {
        public const string Id = "RCPlusAgentFetch";

        public static ChoreType Instance { get; private set; }

        internal static void Register(Database.ChoreTypes types)
        {
            if (Instance != null || types.TryGet(Id) != null)
            {
                return;
            }
            MdcStrings.EnsureLanguage();
            // 原版 Add 是私有的，而且在构造函数末尾补上会排到 IdleChore 后面（隐式优先级最低）。
            // 直接用公开的 ChoreType 构造函数（会自己登记进 ChoreTypes 和「供应」组），优先级抄 ResearchFetch：
            // 同一优先级下和原版「为研究供应」一样先后，不影响原版其它活的次序。
            ChoreType research = types.ResearchFetch;
            Instance = new ChoreType(Id, types, new[] { "Hauling" }, "",
                MdcStrings.AGENT_FETCH.NAME, MdcStrings.AGENT_FETCH.STATUS, MdcStrings.AGENT_FETCH.TOOLTIP,
                new Tag[0], research.priority, research.explicitPriority);
            Instance.interruptPriority = research.interruptPriority;
        }
    }

    [HarmonyPatch(typeof(Database.ChoreTypes), MethodType.Constructor, typeof(ResourceSet))]
    internal static class ChoreTypes_Ctor_AgentFetch_Patch
    {
        private static void Postfix(Database.ChoreTypes __instance) => AgentFetchChoreType.Register(__instance);
    }
}
