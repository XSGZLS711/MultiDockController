namespace MultiDockController
{
    /// <summary>
    /// #6「研究提前一级解锁」：打开后，远程控制器和远程作业坞改由原科技的直接前置科技解锁。
    ///
    /// 原版两个建筑在「数据科学」：眼冒金星 DLC 是 DataScience，本体是 DataScienceBaseGame。
    /// 眼冒金星 DLC 的科技链（Player.log 里记的层级）：
    ///   数据科学 DataScience（第 7 级）← 敏感微成像 AdvancedScanners（第 6 级）← 信息处理 DupeTrafficControl（第 5 级）
    ///   ← 高级自动化 LogicCircuits（第 4 级）← 通用传感器 GenericSensors（第 3 级）……
    /// 本体的前置不一样，所以默认不写死，而是取原科技的直接前置（有多个时取层级最高的）。
    /// 想固定挪到某个科技，只改 TargetTechOverride 这一行。
    ///
    /// Db.Initialize 里先 Techs.Load（读科技树，填好 requiredTech），之后建筑才登记 TechItem，
    /// 所以在 Db.Initialize 后缀里挪，研究界面和解锁判断都会跟着走。
    /// </summary>
    internal static class TechOption
    {
        /// <summary>固定的目标科技 id；null = 原科技的直接前置。</summary>
        public const string TargetTechOverride = null;

        private static readonly string[] Buildings = { RemoteWorkTerminalConfig.ID, RemoteWorkerDockConfig.ID };

        public static void Apply()
        {
            if (!PlusOptions.Instance.EarlyTech)
            {
                return;
            }
            Database.Techs techs = Db.Get().Techs;
            foreach (string id in Buildings)
            {
                Tech source = techs.TryGetTechForTechItem(id);
                if (source == null)
                {
                    continue;
                }
                Tech target = PickTarget(techs, source);
                if (target == null || target == source)
                {
                    Debug.LogWarning("[RemoteControllerPlus] early tech: no earlier tech for " + id + " (in " + source.Id + "), keeping vanilla");
                    continue;
                }
                source.RemoveUnlockedItemIDs(id);
                target.AddUnlockedItemIDs(id);
                Debug.Log("[RemoteControllerPlus] early tech: " + id + " " + source.Id + " -> " + target.Id);
            }
        }

        private static Tech PickTarget(Database.Techs techs, Tech source)
        {
            if (!string.IsNullOrEmpty(TargetTechOverride))
            {
                Tech fixedTarget = techs.TryGet(TargetTechOverride);
                if (fixedTarget != null)
                {
                    return fixedTarget;
                }
            }
            Tech best = null;
            foreach (Tech pre in source.requiredTech)
            {
                if (pre != null && (best == null || pre.tier > best.tier))
                {
                    best = pre;
                }
            }
            return best;
        }
    }
}
