namespace MultiDockController
{
    /// <summary>
    /// #6「研究提前一级解锁」：打开后，远程控制器和远程作业坞改由「数据科学」的直接前置科技解锁。
    ///
    /// 原版科技链（眼冒金星 DLC，Player.log 里记的层级）：
    ///   数据科学 DataScience（第 7 级）← 敏感微成像 AdvancedScanners（第 6 级）← 信息处理 DupeTrafficControl（第 5 级）
    ///   ← 高级自动化 LogicCircuits（第 4 级）← 通用传感器 GenericSensors（第 3 级）……
    /// 想换目标节点，只改 TargetTechId 这一行。
    ///
    /// 建筑的「由哪个科技解锁」是在建 TechItem 时按 Tech.unlockedItemIDs 定下的，
    /// 所以要在 Db.Initialize 刚结束（科技已建、建筑还没登记）时挪。
    /// </summary>
    internal static class TechOption
    {
        /// <summary>挪到哪个科技。</summary>
        public const string TargetTechId = "AdvancedScanners";

        private static readonly string[] Buildings = { RemoteWorkTerminalConfig.ID, RemoteWorkerDockConfig.ID };

        public static void Apply()
        {
            if (!PlusOptions.Instance.EarlyTech)
            {
                return;
            }
            Database.Techs techs = Db.Get().Techs;
            Tech target = techs.TryGet(TargetTechId);
            if (target == null)
            {
                // 没装眼冒金星 DLC 时没有这个科技：保持原版，不报错。
                Debug.LogWarning("[RemoteControllerPlus] early tech: target tech " + TargetTechId + " not found, keeping vanilla");
                return;
            }
            foreach (string id in Buildings)
            {
                Tech source = techs.TryGetTechForTechItem(id);
                if (source == null || source == target)
                {
                    continue;
                }
                source.RemoveUnlockedItemIDs(id);
                target.AddUnlockedItemIDs(id);
                Debug.Log("[RemoteControllerPlus] early tech: " + id + " " + source.Id + " -> " + target.Id);
            }
        }
    }
}
