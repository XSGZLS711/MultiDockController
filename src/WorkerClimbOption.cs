using System.Collections.Generic;
using Klei.AI;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #20「作业机像复制人一样走」。
    ///
    /// 原版作业机用的是小动物幼崽的寻路网格 WalkerBabyNavGrid，只有左右平走一种走法；
    /// 范围靠 Navigator 的探测窗口卡（左右 12、上下 1，以作业机自己为中心）。
    ///
    /// 开关打开时：
    /// 1. 另建一张网格：从复制人的 MinionNavGrid 里筛出地面 / 梯子 / 滑竿之间的走法
    ///    （上下一格、爬两格、跨一格空隙、往下跳、上下梯子、滑竿）。不含运输管道、游泳、喷气背包。
    ///    动画名和复制人一样（floor_floor_1_2 之类），作业机本来就加载了 anim_loco_new_kanim，
    ///    这里再补上滑竿的 anim_loco_firepole_kanim。
    /// 2. 寻路能力换成 <see cref="WorkerClimbAbilities"/>：范围是以坞为中心的方框（#102 起每台坞自己调，见 <see cref="DockRange"/>）；
    ///    滑竿只能往下；会开门，锁住的门过不去，门的访问权限照查（#35、#40）。
    /// 3. 爬比走费电：见 <see cref="WorkerClimbLayer"/>。
    /// 4. 作业坞的范围显示改成同样的方框，方框里只亮作业机真能走到的格子（#31，见 <see cref="ReachableRangeView"/>）。
    /// </summary>
    internal static class WorkerClimbOption
    {
        /// <summary>#29 起固定开着（不再是选项）。</summary>
        public static bool Enabled => true;

        public const string GridId = "RcPlusRemoteWorkerNavGrid";

        /// <summary>
        /// 每个 cell 最多存多少条走法：一格里同时成立的走法类型最多是「地面 + 梯子」或「地面 + 滑竿」
        /// （梯子和滑竿是同一层的建筑，不会在同一格），所以上限 = 从地面出发的走法数 + max(从梯子、从滑竿出发的)。
        /// 原版按这个数给全图每一格预留位置（全图格数 × 上限），以前固定 32，实测最多用到 8，白占几十 MB 内存。
        /// 原版不够用时报「Out of nav links」，按上面的算法不会不够。
        /// </summary>
        private static int MaxLinksPerCell(NavGrid.Transition[] transitions)
        {
            int floor = 0, ladder = 0, pole = 0;
            foreach (NavGrid.Transition t in transitions)
            {
                switch (t.start)
                {
                    case NavType.Floor: floor++; break;
                    case NavType.Ladder: ladder++; break;
                    case NavType.Pole: pole++; break;
                }
            }
            return floor + System.Math.Max(ladder, pole);
        }

        /// <summary>除了平地走路和顺滑竿下滑，每做一次爬 / 跳额外扣的电（焦）。原版平时每秒扣 0.1，电池 60。</summary>
        public const float ClimbEnergy = 0.1f;

        /// <summary>复制人的速度比例：地面 3.325，梯子 2.5，滑竿下滑 15。作业机按自己的地面速度等比换算。</summary>
        public const float LadderSpeedFactor = 2.5f / 3.325f;

        public const float PoleSlideSpeedFactor = 15f / 3.325f;

        /// <summary>我们这张网格里，按走法编号查：是不是「顺着滑竿往上」。</summary>
        private static bool[] poleUp = new bool[0];

        public static bool IsPoleUp(int transitionId)
        {
            bool[] table = poleUp;
            return transitionId >= 0 && transitionId < table.Length && table[transitionId];
        }

        private static bool Allowed(NavType type)
        {
            return type == NavType.Floor || type == NavType.Ladder || type == NavType.Pole;
        }

        /// <summary>GameNavGrids 构造完之后调用：建我们的网格并登记。</summary>
        public static void CreateGrid(GameNavGrids grids, Pathfinding pathfinding)
        {
            if (!Enabled || grids == null || grids.DuplicantGrid == null || pathfinding == null)
            {
                return;
            }
            List<NavGrid.Transition> picked = new List<NavGrid.Transition>();
            foreach (NavGrid.Transition transition in grids.DuplicantGrid.transitions)
            {
                if (Allowed(transition.start) && Allowed(transition.end))
                {
                    picked.Add(transition);
                }
            }
            NavGrid.Transition[] transitions = picked.ToArray();
            // 占位和复制人一样是 1×2（#53）：作业机的身体本来就和复制人一样高（原版 KBoxCollider2D 1×2），
            // 原版 WalkerBabyNavGrid 是 1×1，只会平走时问题不大；会爬会跳以后，1×1 让它能站进只有一格高的地方，
            // 头卡进上面的砖里（窗户砖透明，看着像穿过去），也能钻进地板里的通风口这种一格高的坑。
            // 复制人的这些走法本来就是按 1×2 的身体配的（跳跃时头顶那格不在 voidOffsets 里，靠占位挡）。
            CellOffset[] bounding = { new CellOffset(0, 0), new CellOffset(0, 1) };
            NavGrid grid = new NavGrid(GridId, transitions, grids.DuplicantGrid.navTypeData, bounding, new NavTableValidator[]
            {
                new GameNavGrids.FloorValidator(is_dupe: true),
                new GameNavGrids.LadderValidator(),
                new GameNavGrids.PoleValidator()
            }, 2, 3, MaxLinksPerCell(transitions));
            grid.updateEveryFrame = true;
            pathfinding.AddNavGrid(grid);

            bool[] table = new bool[grid.transitions.Length];
            for (int i = 0; i < grid.transitions.Length; i++)
            {
                NavGrid.Transition t = grid.transitions[i];
                table[i] = t.y > 0 && (t.start == NavType.Pole || t.end == NavType.Pole);
            }
            poleUp = table;
            Debug.Log($"[RemoteControllerPlus] worker nav grid: {transitions.Length} transitions, {MaxLinksPerCell(transitions)} links per cell");
        }

        /// <summary>作业机 prefab：换网格、放大探测窗口、补滑竿动画。</summary>
        public static void AdjustPrefab(GameObject prefab)
        {
            if (!Enabled || prefab == null)
            {
                return;
            }
            Navigator navigator = prefab.GetComponent<Navigator>();
            if (navigator != null)
            {
                navigator.NavGridName = GridId;
                // 探测窗口以作业机自己为中心。真正的范围由 WorkerClimbAbilities 按坞的位置卡，窗口只要够大能看全就行。
                // 以前是范围的两倍（站在方框一角能看到对角）。#101：游戏中途把范围改小后，作业机可能站在离坞最远
                // 「范围上限」（20 格）的地方，要看得到坞、还要能绕路回来，所以窗口按上限的两倍开。
                // 窗口只决定探测用的格子表多大；每次探测只走作业机能走到的格子（被方框卡住），范围小时不会多走。
                navigator.maxProbeRadiusX = PlusOptions.MaxRange * 2;
                navigator.maxProbeRadiusY = PlusOptions.MaxRange * 2;
            }
            KBatchedAnimController controller = prefab.GetComponent<KBatchedAnimController>();
            KAnimFile firepole = Assets.GetAnim("anim_loco_firepole_kanim");
            if (controller != null && firepole != null)
            {
                List<KAnimFile> files = new List<KAnimFile>(controller.AnimFiles);
                if (!files.Contains(firepole))
                {
                    files.Add(firepole);
                    controller.AnimFiles = files.ToArray();
                }
            }
        }

        public static void SetAbilities(GameObject go)
        {
            if (!Enabled || go == null)
            {
                return;
            }
            Navigator navigator = go.GetComponent<Navigator>();
            if (navigator != null)
            {
                navigator.SetAbilities(new WorkerClimbAbilities(navigator));
            }
        }

        public static void AddTransitionLayer(GameObject go)
        {
            if (!Enabled || go == null)
            {
                return;
            }
            Navigator navigator = go.GetComponent<Navigator>();
            if (navigator != null && navigator.transitionDriver != null)
            {
                navigator.transitionDriver.overrideLayers.Add(new WorkerClimbLayer(navigator));
                // #40：和复制人、侦察者、飞寻机一样会开门（原版的 DoorTransitionLayer：走到门前先开门，等门开了再走，过去后关上）。
                // 哪些门让不让过由门的访问权限管，锁住的门过不去。
                navigator.transitionDriver.overrideLayers.Add(new DoorTransitionLayer(navigator));
            }
        }

        /// <summary>#37：设备（按它的操作位置）在不在坞的方框里（#102 起每台坞自己的范围，见 <see cref="DockRange"/>）。</summary>
        public static bool InDockRange(RemoteWorkerDock dock, IRemoteDockWorkTarget provider)
        {
            IApproachable approachable = provider?.Approachable;
            if (dock == null || approachable == null)
            {
                return false;
            }
            int dockCell = Grid.PosToCell(dock);
            int targetCell = approachable.GetCell();
            if (!Grid.IsValidCell(dockCell) || !Grid.IsValidCell(targetCell))
            {
                return false;
            }
            Grid.CellToXY(dockCell, out int x, out int y);
            Grid.CellToXY(targetCell, out int x2, out int y2);
            DockRange.Get(dock.gameObject, out int rangeX, out int rangeY);
            return System.Math.Abs(x - x2) <= rangeX && System.Math.Abs(y - y2) <= rangeY;
        }

        /// <summary>
        /// 作业坞的范围显示：和活动范围一样的方框；哪些格子亮由 <see cref="ReachableRangeView"/> 按可达性决定。
        /// 这里改的是 prefab（建造预览、施工中、建成后都走这个方法），用原版范围（新造的坞就是原版范围）；
        /// 建成的坞生成后由 <see cref="DockRange"/> 按它自己的范围改。
        /// </summary>
        public static void AdjustVisualizer(GameObject prefab)
        {
            if (!Enabled || prefab == null)
            {
                return;
            }
            RangeVisualizer visualizer = prefab.GetComponent<RangeVisualizer>();
            if (visualizer == null)
            {
                return;
            }
            SetBox(visualizer, DockRange.VanillaX, DockRange.VanillaY);
            visualizer.TestLineOfSight = false;
        }

        public static void SetBox(RangeVisualizer visualizer, int rangeX, int rangeY)
        {
            visualizer.RangeMin.x = -rangeX;
            visualizer.RangeMin.y = -rangeY;
            visualizer.RangeMax.x = rangeX;
            visualizer.RangeMax.y = rangeY;
        }
    }

    /// <summary>
    /// 作业机的寻路能力。寻路可能在别的线程上跑，所以用到的东西都在 Refresh（主线程）里先取好。
    /// </summary>
    internal sealed class WorkerClimbAbilities : PathFinderAbilities
    {
        private bool canTraverseSubmerged;

        private bool hasDock;

        private int dockX;

        private int dockY;

        private int rangeX;

        private int rangeY;

        private bool ownGrid;

        public WorkerClimbAbilities(Navigator navigator)
            : base(navigator)
        {
        }

        protected override void Refresh(Navigator navigator)
        {
            // 水下：和原版作业机用的 CreaturePathFinderAbilities 一样。
            if (PathFinder.IsSubmerged(navigator.cachedCell))
            {
                canTraverseSubmerged = true;
            }
            else
            {
                AttributeInstance attribute = Db.Get().Attributes.MaxUnderwaterTravelCost.Lookup(navigator);
                canTraverseSubmerged = attribute == null;
            }
            ownGrid = navigator.NavGrid != null && navigator.NavGrid.id == WorkerClimbOption.GridId;
            hasDock = false;
            RemoteWorkerSM worker = navigator.GetComponent<RemoteWorkerSM>();
            RemoteWorkerDock dock = worker != null ? worker.HomeDepot : null;
            if (dock != null)
            {
                int cell = Grid.PosToCell(dock);
                if (Grid.IsValidCell(cell))
                {
                    Grid.CellToXY(cell, out dockX, out dockY);
                    // #102：每台坞自己的范围；寻路可能在别的线程上跑，所以在这里（主线程）先读好。
                    DockRange.Get(dock.gameObject, out rangeX, out rangeY);
                    hasDock = true;
                }
            }
        }

        public override bool TraversePath(ref PathFinder.PotentialPath path, int from_cell, NavType from_nav_type, int cost, int transition_id, bool submerged)
        {
            if (submerged && !canTraverseSubmerged)
            {
                return false;
            }
            // #35：门的访问权限（和原版机器人一样查；在我们的网格上跳过的格子也查，和复制人一样）。
            if (!DoorPermission.IsAccessPermitted(path.cell, from_cell, from_nav_type)
                || (ownGrid && !DoorPermission.AreVoidCellsPermitted(navigator.NavGrid, from_cell, transition_id, from_nav_type)))
            {
                return false;
            }
            if (!ownGrid)
            {
                return !hasDock || BoxAllows(from_cell, path.cell, dockX, dockY, rangeX, rangeY);
            }
            return CanStep(navigator.NavGrid, from_cell, path.cell, transition_id, hasDock, dockX, dockY, rangeX, rangeY);
        }

        /// <summary>这一格在范围框外面差几格（左右差的 + 上下差的）；在框里是 0。</summary>
        private static int OutsideBy(int cell, int dockX, int dockY, int rangeX, int rangeY)
        {
            Grid.CellToXY(cell, out int x, out int y);
            int dx = System.Math.Max(0, System.Math.Abs(x - dockX) - rangeX);
            int dy = System.Math.Max(0, System.Math.Abs(y - dockY) - rangeY);
            return dx + dy;
        }

        /// <summary>
        /// 范围框允不允许从 from_cell 走到 to_cell：落在框里总可以；落在框外，只有本来就站在框外、
        /// 而且没出「范围上限」（坞左右、上下各 20 格）才行。
        /// #101（A3-1）：作业范围改小后（#102 起在作业坞面板里随时能改），正在外面干活的作业机站在新框外面。
        /// 以前要求每一步都落在框里，它一步都走不了，原版判它「到不了坞」一直求救；现在它能走回框里再回坞。
        /// 回去的路常常要先往外绕（比如先走到梯子那边），所以框外的格子之间随便走，只是不出上限
        /// （改小之前的范围最大就到这里，作业机不会站在更远的地方）。
        /// 从框里往外走照样不行，所以作业范围的本意不变：框里的作业机出不去，框外的活也不会派给作业坞
        /// （RemoteWorkerDock.canWork 补丁用同一个框），#31 的范围显示从坞出发，结果也不变。
        /// </summary>
        private static bool BoxAllows(int from_cell, int to_cell, int dockX, int dockY, int rangeX, int rangeY)
        {
            if (OutsideBy(to_cell, dockX, dockY, rangeX, rangeY) == 0)
            {
                return true;
            }
            if (!Grid.IsValidCell(from_cell) || OutsideBy(from_cell, dockX, dockY, rangeX, rangeY) == 0)
            {
                return false;
            }
            Grid.CellToXY(to_cell, out int x, out int y);
            return System.Math.Abs(x - dockX) <= PlusOptions.MaxRange && System.Math.Abs(y - dockY) <= PlusOptions.MaxRange;
        }

        /// <summary>
        /// 在我们这张网格上从 from_cell 走一步到 to_cell 行不行。寻路和 #31 的范围显示（<see cref="ReachableRangeView"/>）共用这一个判断，
        /// 所以显示出来亮的格子就是作业机真能走到的格子。
        /// </summary>
        internal static bool CanStep(NavGrid grid, int from_cell, int to_cell, int transition_id, bool hasDock, int dockX, int dockY, int rangeX, int rangeY)
        {
            if (hasDock && !BoxAllows(from_cell, to_cell, dockX, dockY, rangeX, rangeY))
            {
                return false;
            }
            if (WorkerClimbOption.IsPoleUp(transition_id))
            {
                return false;
            }
            // 实心的格子不走也不跳过去；关着但能开的门除外（#40：作业机会开门）。
            if (IsWall(to_cell))
            {
                return false;
            }
            CellOffset[] voidOffsets = grid.transitions[transition_id].voidOffsets;
            for (int i = 0; i < voidOffsets.Length; i++)
            {
                int cell = Grid.OffsetCell(from_cell, voidOffsets[i]);
                if (Grid.IsValidCell(cell) && IsWall(cell))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 这一格对作业机来说是不是墙。关着的气闸在格子上也是实心的，但没锁（DupePassable）时能开，不算墙；
        /// 锁住的门在寻路网格里本来就是不能走的格子。
        /// </summary>
        internal static bool IsWall(int cell)
        {
            return Grid.Solid[cell] && !(Grid.HasDoor[cell] && Grid.DupePassable[cell]);
        }

        public override PathFinderAbilities Clone()
        {
            return new WorkerClimbAbilities(navigator)
            {
                prefabInstanceID = prefabInstanceID,
                canTraverseSubmerged = canTraverseSubmerged,
                hasDock = hasDock,
                dockX = dockX,
                dockY = dockY,
                rangeX = rangeX,
                rangeY = rangeY,
                ownGrid = ownGrid
            };
        }

        public override void RecycleClone()
        {
        }
    }

    /// <summary>
    /// 作业机每走一步时：梯子、滑竿上的速度按复制人的比例换算；爬 / 跳额外扣电。
    /// </summary>
    internal sealed class WorkerClimbLayer : TransitionDriver.OverrideLayer
    {
        private readonly RemoteWorkerCapacitor power;

        public WorkerClimbLayer(Navigator navigator)
            : base(navigator)
        {
            power = navigator.GetComponent<RemoteWorkerCapacitor>();
        }

        public override void BeginTransition(Navigator navigator, Navigator.ActiveTransition transition)
        {
            base.BeginTransition(navigator, transition);
            bool onPole = transition.start == NavType.Pole || transition.end == NavType.Pole;
            bool slide = onPole && transition.y < 0 && transition.x == 0;
            bool vertical = transition.x == 0 && transition.start == transition.end
                && (transition.start == NavType.Ladder || transition.start == NavType.Pole);
            if (vertical)
            {
                if (slide)
                {
                    transition.speed *= WorkerClimbOption.PoleSlideSpeedFactor;
                }
                else
                {
                    transition.speed *= WorkerClimbOption.LadderSpeedFactor;
                    // 塑料梯子之类的快慢倍率，和复制人一样吃。
                    GameObject building = Grid.Objects[Grid.PosToCell(navigator), 1];
                    Ladder ladder = building != null ? building.GetComponent<Ladder>() : null;
                    if (ladder != null)
                    {
                        float multiplier = transition.y < 0 ? ladder.downwardsMovementSpeedMultiplier : ladder.upwardsMovementSpeedMultiplier;
                        transition.speed *= multiplier;
                        transition.animSpeed *= multiplier;
                    }
                }
            }
            bool plainWalk = transition.start == NavType.Floor && transition.end == NavType.Floor && transition.y == 0
                && (transition.x == 1 || transition.x == -1);
            if (!plainWalk && !slide && power != null)
            {
                power.ApplyDeltaEnergy(-WorkerClimbOption.ClimbEnergy);
            }
        }
    }
}
