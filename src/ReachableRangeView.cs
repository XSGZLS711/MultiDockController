using System.Collections.Generic;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #31「作业坞放置时按作业机实际能走到的格子显示范围」。
    ///
    /// 原版画范围的只有 RangeVisualizerEffect：它对坞身上 RangeVisualizer 的方框逐格调用 BlockingCb，
    /// 返回 false 的格子就亮（TestLineOfSight 关着时）。原版作业坞的 BlockingCb 是
    /// RemoteWorkerDockConfig.DockPathBlockingCB，只看「这一格站不站得住」。
    ///
    /// 这里不另画一套，只换掉这个回调的判断：从坞所在的格子出发，沿作业机自己那张寻路网格
    /// （<see cref="WorkerClimbOption.GridId"/>）的走法做一次广度优先搜索，规则和
    /// <see cref="WorkerClimbAbilities.TraversePath"/> 一样（活动范围的方框（#102 起每台坞自己的范围）、滑竿只下不上、锁住的门不过、门的访问权限），
    /// 走得到的格子亮，其余不亮。
    ///
    /// 原点和 RangeVisualizerEffect 取法一样：先看选中的东西，再看建造预览。
    /// 结果按「原点 + 帧号」缓存，同一帧里方框里每一格的回调只搜一次；每帧重算，所以挖开、搭梯子、开关门都会马上反映出来。
    /// </summary>
    internal static class ReachableRangeView
    {
        private static readonly HashSet<int> reachable = new HashSet<int>();

        private static readonly Queue<KeyValuePair<int, NavType>> queue = new Queue<KeyValuePair<int, NavType>>();

        private static readonly HashSet<long> visited = new HashSet<long>();

        private static int cachedFrame = -1;

        private static int cachedOrigin = Grid.InvalidCell;

        private static int cachedRangeX = -1;

        private static int cachedRangeY = -1;

        /// <summary>替代原版 DockPathBlockingCB：true = 这一格不亮。</summary>
        public static bool IsBlocked(int cell)
        {
            int origin = CurrentOrigin(out int rangeX, out int rangeY);
            if (origin == Grid.InvalidCell)
            {
                return true;
            }
            int frame = Time.frameCount;
            if (frame != cachedFrame || origin != cachedOrigin || rangeX != cachedRangeX || rangeY != cachedRangeY)
            {
                cachedFrame = frame;
                cachedOrigin = origin;
                cachedRangeX = rangeX;
                cachedRangeY = rangeY;
                Compute(origin, rangeX, rangeY);
            }
            return !reachable.Contains(cell);
        }

        /// <summary>
        /// 和 RangeVisualizerEffect.OnPostRender 取原点的顺序一样。范围（#102）：选中的建成坞用它自己的；
        /// 建造预览、施工中的坞是原版范围（新造的坞就是原版范围）。
        /// </summary>
        private static int CurrentOrigin(out int rangeX, out int rangeY)
        {
            rangeX = DockRange.VanillaX;
            rangeY = DockRange.VanillaY;
            if (SelectTool.Instance != null && SelectTool.Instance.selected != null
                && SelectTool.Instance.selected.GetComponent<RangeVisualizer>() != null)
            {
                GameObject selected = SelectTool.Instance.selected.gameObject;
                if (selected.GetComponent<DockRange>() != null)
                {
                    DockRange.Get(selected, out rangeX, out rangeY);
                }
                return Grid.PosToCell(selected.transform.GetPosition());
            }
            if (BuildTool.Instance != null && BuildTool.Instance.visualizer != null)
            {
                return Grid.PosToCell(BuildTool.Instance.visualizer.transform.GetPosition());
            }
            return Grid.InvalidCell;
        }

        private static void Compute(int origin, int rangeX, int rangeY)
        {
            reachable.Clear();
            visited.Clear();
            queue.Clear();
            if (!Grid.IsValidCell(origin) || Pathfinding.Instance == null)
            {
                return;
            }
            NavGrid grid = Pathfinding.Instance.GetNavGrid(WorkerClimbOption.GridId);
            if (grid == null || grid.Links == null)
            {
                return;
            }
            Grid.CellToXY(origin, out int dockX, out int dockY);

            // 作业机从坞里出来时站在坞那一格；坞那一格可能是地面、梯子或滑竿。
            Enqueue(origin, NavType.Floor, grid);
            Enqueue(origin, NavType.Ladder, grid);
            Enqueue(origin, NavType.Pole, grid);

            int stride = grid.maxLinksPerCell;
            while (queue.Count > 0)
            {
                KeyValuePair<int, NavType> node = queue.Dequeue();
                int fromCell = node.Key;
                NavType fromType = node.Value;
                int index = fromCell * stride;
                int end = index + stride;
                for (; index < end; index++)
                {
                    NavGrid.Link link = grid.Links[index];
                    if (link.link == NavGrid.InvalidCell)
                    {
                        break;
                    }
                    if (link.startNavType != fromType)
                    {
                        continue;
                    }
                    if (!WorkerClimbAbilities.CanStep(grid, fromCell, link.link, link.transitionId, true, dockX, dockY, rangeX, rangeY))
                    {
                        continue;
                    }
                    // #40：门的访问权限也算进去，和寻路（WorkerClimbAbilities.TraversePath）查的一样。
                    if (!DoorPermission.IsAccessPermitted(link.link, fromCell, fromType)
                        || !DoorPermission.AreVoidCellsPermitted(grid, fromCell, link.transitionId, fromType))
                    {
                        continue;
                    }
                    Enqueue(link.link, link.endNavType, grid);
                }
            }
        }

        private static void Enqueue(int cell, NavType type, NavGrid grid)
        {
            if (!grid.NavTable.IsValid(cell, type))
            {
                return;
            }
            if (WorkerClimbAbilities.IsWall(cell))
            {
                return;
            }
            long key = ((long)cell << 4) | (long)type;
            if (!visited.Add(key))
            {
                return;
            }
            reachable.Add(cell);
            queue.Enqueue(new KeyValuePair<int, NavType>(cell, type));
        }
    }
}
