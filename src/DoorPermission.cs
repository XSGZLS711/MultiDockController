using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #35「门的访问权限里加上远程作业机」。
    ///
    /// 原版已经给飞寻机、侦察者、生物机器人做了门禁，这里照它们的做法把作业机接进去，不另起炉灶：
    /// 1. 原版有作业机的 tag（<c>GameTags.Robots.Models.RemoteWorker</c>，就是作业机的 PrefabTag），
    ///    但门禁的编号表 <see cref="GridRestrictionSerializer"/> 里没有它。这里给它补一个编号。
    /// 2. 门的权限面板「机器人」分组里，原版写死只列三种机器人；这里在后面多列一行作业机。
    ///    这一行的显示、存档、复制设置全走原版机器人那一套代码。
    /// 3. 寻路：原版机器人的 <see cref="RobotPathFinderAbilities"/> 每走一步查一次
    ///    <c>Grid.HasPermission(格子, 型号编号, 机器人组编号, …)</c>。作业机照做：
    ///    像复制人一样走时在 <see cref="WorkerClimbAbilities"/> 里查（跳过的格子也查，和复制人一样，防止跳过门）；
    ///    原版走法时直接换成原版的 <see cref="RobotPathFinderAbilities"/>。
    /// 分组默认（表头那一行）就是原版的「机器人」组默认，作业机跟着它。
    /// </summary>
    internal static class DoorPermission
    {
        /// <summary>
        /// 作业机在门禁里的编号。原版用 -1 到 -6（复制人、仿生人、机器人组、三种机器人），
        /// 负数是为了不和复制人的 InstanceID 撞。取一个原版以后加新机器人也不太会用到的数。
        /// 存档里存的就是这个数，以后不能改。
        /// </summary>
        public const int RemoteWorkerId = -711;

        private static Tag WorkerTag => GameTags.Robots.Models.RemoteWorker;

        /// <summary>在编号表里登记作业机（原版已经登记过就不动）。</summary>
        public static void Register(GridRestrictionSerializer serializer)
        {
            var table = Traverse.Create(serializer).Field("tagToId").GetValue<List<KeyValuePair<Tag, int>>>();
            if (table == null)
            {
                Debug.LogWarning("[RemoteControllerPlus] door permission: GridRestrictionSerializer.tagToId not found");
                return;
            }
            foreach (KeyValuePair<Tag, int> item in table)
            {
                if (item.Key == WorkerTag)
                {
                    return;
                }
            }
            table.Add(new KeyValuePair<Tag, int>(WorkerTag, RemoteWorkerId));
        }

        private static Sprite workerIcon;

        /// <summary>
        /// 权限面板里作业机那一行的图标：作业机的头（原版贴图 head_swap_kanim 里的 headshape_006，作业机本体用的就是它）。
        /// 作业机自己的动画里没有 ui 图，原版的 Def.GetUISprite 取不到。取不到头时退回作业坞的图标。
        /// 只传动画名不传 symbol 名：原版的图标缓存不看 symbol 名，这样缓存的键才是唯一的。
        /// </summary>
        public static Sprite WorkerIcon()
        {
            if (workerIcon != null)
            {
                return workerIcon;
            }
            Sprite unknown = Assets.GetSprite("unknown");
            KAnimFile heads = Assets.GetAnim("head_swap_kanim");
            Sprite sprite = heads != null ? Def.GetUISpriteFromMultiObjectAnim(heads, "headshape_006") : null;
            if (sprite == null || sprite == unknown)
            {
                GameObject dock = Assets.GetPrefab(RemoteWorkerDockConfig.ID);
                sprite = dock != null ? Def.GetUISprite(dock)?.first : null;
            }
            if (sprite != null && sprite != unknown)
            {
                workerIcon = sprite;
            }
            return sprite;
        }

        private static bool sideScreenPatched;

        /// <summary>
        /// 给门的权限面板打补丁。进存档时才调用（这时语言已经加载完），只打一次。
        /// 为什么不在 mod 加载时打，见 <see cref="AccessControlSideScreen_PopulateRows_Patch"/>。
        /// </summary>
        public static void PatchSideScreen()
        {
            if (sideScreenPatched || Mod.HarmonyInstance == null)
            {
                return;
            }
            sideScreenPatched = true;
            System.Reflection.MethodInfo target = AccessTools.Method(typeof(AccessControlSideScreen), "PopulateRows");
            if (target == null)
            {
                Debug.LogWarning("[RemoteControllerPlus] door permission: AccessControlSideScreen.PopulateRows not found");
                return;
            }
            Mod.HarmonyInstance.Patch(target, postfix: new HarmonyMethod(typeof(AccessControlSideScreen_PopulateRows_Patch), nameof(AccessControlSideScreen_PopulateRows_Patch.Postfix)));
        }

        /// <summary>从 from_cell 走到 cell，门禁放不放作业机过去。</summary>
        public static bool IsAccessPermitted(int cell, int from_cell, NavType from_nav_type)
        {
            GridRestrictionSerializer serializer = GridRestrictionSerializer.Instance;
            if (serializer == null)
            {
                return true;
            }
            return Grid.HasPermission(cell, serializer.GetTagId(WorkerTag), serializer.GetTagId(GameTags.Robot), from_cell, from_nav_type);
        }

        /// <summary>这一步跳过 / 擦过的格子（voidOffsets）里有门时，也要门禁放行。复制人的寻路也是这样查的。</summary>
        public static bool AreVoidCellsPermitted(NavGrid grid, int from_cell, int transition_id, NavType from_nav_type)
        {
            if (grid == null || transition_id < 0 || transition_id >= grid.transitions.Length)
            {
                return true;
            }
            CellOffset[] voidOffsets = grid.transitions[transition_id].voidOffsets;
            for (int i = 0; i < voidOffsets.Length; i++)
            {
                int cell = Grid.OffsetCell(from_cell, voidOffsets[i]);
                if (Grid.IsValidCell(cell) && !IsAccessPermitted(cell, from_cell, from_nav_type))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>#35：门禁编号表里登记作业机。</summary>
    [HarmonyPatch(typeof(GridRestrictionSerializer), "OnPrefabInit")]
    internal static class GridRestrictionSerializer_OnPrefabInit_Patch
    {
        private static void Postfix(GridRestrictionSerializer __instance)
        {
            DoorPermission.Register(__instance);
            DoorPermission.PatchSideScreen();
        }
    }

    /// <summary>
    /// #35：门的权限面板「机器人」分组里，在原版三种机器人后面多列一行作业机（作业机是 DLC3 的东西，和原版一样按 DLC 判断）。
    ///
    /// #40：这个补丁不能用 [HarmonyPatch] 特性在 mod 加载时打。AccessControlSideScreen 有个静态字段
    /// categoryNames，初始化时把分组名（LocString）拷成字符串；给这个类打补丁会触发它的静态初始化，
    /// 而 mod 加载时游戏还没加载语言，分组表头就永远是英文。所以等进了存档（语言早就加载完）再手动打，
    /// 见 <see cref="DoorPermission.PatchSideScreen"/>。
    /// </summary>
    internal static class AccessControlSideScreen_PopulateRows_Patch
    {
        private static readonly System.Reflection.MethodInfo ConfigureRow =
            AccessTools.Method(typeof(AccessControlSideScreen), "ConfigureRow", new[] { typeof(object) });

        private static readonly System.Reflection.FieldInfo RobotRows =
            AccessTools.Field(typeof(AccessControlSideScreen), "robotRows");

        internal static void Postfix(AccessControlSideScreen __instance)
        {
            if (ConfigureRow == null || !Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
            {
                return;
            }
            Tag tag = GameTags.Robots.Models.RemoteWorker;
            ConfigureRow.Invoke(__instance, new object[] { tag });
            // 原版按 Def.GetUISprite(tag) 取图标，作业机没有 ui 图，取到的是空的；换成我们挑的图。
            Sprite icon = DoorPermission.WorkerIcon();
            if (icon == null || !(RobotRows?.GetValue(__instance) is Dictionary<Tag, GameObject> rows)
                || !rows.TryGetValue(tag, out GameObject row) || row == null)
            {
                return;
            }
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            RectTransform slot = refs != null ? refs.GetReference<RectTransform>("Icon") : null;
            UnityEngine.UI.Image image = slot != null ? slot.GetComponent<UnityEngine.UI.Image>() : null;
            if (image != null)
            {
                image.sprite = icon;
            }
        }
    }

    /// <summary>
    /// #35：作业机用原版走法（没开「像复制人一样走」）时，寻路能力从原版的 CreaturePathFinderAbilities（不看门禁）
    /// 换成原版机器人的 RobotPathFinderAbilities（看门禁）。开着时由 WorkerClimbAbilities 自己查。
    /// </summary>
    [HarmonyPatch(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.OnPrefabInit))]
    internal static class RemoteWorkerConfig_OnPrefabInit_DoorPatch
    {
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(GameObject go)
        {
            if (WorkerClimbOption.Enabled || go == null)
            {
                return;
            }
            Navigator navigator = go.GetComponent<Navigator>();
            if (navigator != null)
            {
                navigator.SetAbilities(new RobotPathFinderAbilities(navigator));
            }
        }
    }
}
