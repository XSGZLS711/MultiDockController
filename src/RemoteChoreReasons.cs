using HarmonyLib;
using STRINGS;

namespace MultiDockController
{
    /// <summary>
    /// #84：复制人「任务」页里远程作业的原因写错、还是英文（比如「Remote Worker Already Busy」）。
    ///
    /// 原版 RemoteChore 有四个查坞的前置条件（有坞、坞里有作业机、坞没被别的控制器占、坞能运行），坞是空的时四个都不成立。
    /// 原版控制器总是绑着一个坞，所以这不成问题；本模组没活时把控制器的 CurrentDock 设成空（DockPool），
    /// 这时四个一起失败。原版 StandardChoreBase.GetPreconditions 用 List.Sort 按 sortOrder 排（不稳定排序，
    /// 这四个 sortOrder 都是 0），排在前面的那个就是显示出来的原因，于是显示成「作业机已忙」。
    /// 修法：没坞时只让「有坞」这一条失败，它的说明改成「作业坞没有可完成的任务」（模组下没坞就是没活可做）。
    ///
    /// 英文：这几个前置条件是 RemoteChore 的静态字段，说明文字在静态初始化时从 LocString 拷成 string。
    /// 模组加载时打 RemoteChore 的补丁会让它提前初始化，早于游戏载入中文（和 #40 门禁表头同一个坑），拷到的是英文。
    /// 所以在第一次造 RemoteChore 时（已经进了存档，语言早定了）重新读一遍文字。前置条件是结构体，造任务时按值拷进去，
    /// 所以改静态字段只影响之后造的任务，必须赶在第一个任务造出来之前改。
    /// </summary>
    [HarmonyPatch(typeof(RemoteChore), MethodType.Constructor, typeof(RemoteWorkTerminal))]
    internal static class RemoteChore_Ctor_Reasons_Patch
    {
        private static bool done;

        private static void Prefix()
        {
            if (done)
            {
                return;
            }
            done = true;
            MdcStrings.EnsureLanguage();
            // 排在原版通用条件（未被允许、日程、到不了、控制器停用……，sortOrder 0~1）后面，彼此也定好先后：
            // 原版这五条 sortOrder 都是 0，排序又不稳定，显示哪条全凭运气（#89：未被允许的复制人也显示成没活）。
            Set("RemoteTerminalHasDock", MdcStrings.REMOTE_CHORE.NO_WORK, passWithoutDock: false, sortOrder: 5);
            Set("RemoteDockOperational", DUPLICANTS.CHORES.PRECONDITIONS.REMOTE_CHORE_DOCK_INOPERABLE, passWithoutDock: true, sortOrder: 6);
            Set("RemoteDockHasWorker", DUPLICANTS.CHORES.PRECONDITIONS.REMOTE_CHORE_NO_REMOTE_WORKER, passWithoutDock: true, sortOrder: 7);
            Set("RemoteDockAvailable", DUPLICANTS.CHORES.PRECONDITIONS.REMOTE_CHORE_DOCK_UNAVAILABLE, passWithoutDock: true, sortOrder: 8);
            Set("RemoteChoreSubchorePreconditions", DUPLICANTS.CHORES.PRECONDITIONS.REMOTE_CHORE_SUBCHORE_PRECONDITIONS, passWithoutDock: false, sortOrder: 9);
        }

        /// <summary>
        /// P15（#9，#89 起改成前置条件）：大肥鱼接管的控制器，复制人不来领它的远程任务；任务页显示「大肥鱼代理中」。
        /// 以前是 CollectChores 前缀直接不给任务，任务页里复制人就整行消失。排在原版通用条件（未被允许等）后面、查坞的条件前面。
        /// HologramRegistry 是写时复制的集合，后台线程可以读。
        /// </summary>
        private static Chore.Precondition hologramIdle;

        private static void Postfix(RemoteChore __instance, RemoteWorkTerminal terminal)
        {
            if (hologramIdle.id == null)
            {
                hologramIdle = new Chore.Precondition
                {
                    id = "RCPlusNotAgentControlled",
                    description = MdcStrings.REMOTE_CHORE.AGENT,
                    sortOrder = 2,
                    fn = (ref Chore.Precondition.Context context, object data) => !HologramRegistry.IsControlled((RemoteWorkTerminal)data),
                    canExecuteOnAnyThread = true,
                };
            }
            __instance.AddPrecondition(hologramIdle, terminal);
        }

        /// <param name="passWithoutDock">控制器没坞时这一条算通过，让「有坞」那条单独报原因。</param>
        private static void Set(string field, string description, bool passWithoutDock, int sortOrder)
        {
            if (AccessTools.Field(typeof(RemoteChore), field) == null)
            {
                // #93：游戏改了名：这一条原因就用原版的文字，不影响别的。
                SafeAccess.WarnOnce("remotechore:" + field, $"task reasons: RemoteChore.{field} not found (game updated?), kept vanilla text.");
                return;
            }
            ref Chore.Precondition condition = ref AccessTools.StaticFieldRefAccess<RemoteChore, Chore.Precondition>(field);
            condition.description = description;
            condition.sortOrder = sortOrder;
            if (passWithoutDock)
            {
                Chore.PreconditionFn original = condition.fn;
                condition.fn = (ref Chore.Precondition.Context context, object data) =>
                    ((RemoteWorkTerminal)data).CurrentDock == null || original(ref context, data);
            }
        }
    }
}
