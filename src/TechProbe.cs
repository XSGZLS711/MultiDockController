using System.Collections.Generic;
using System.Text;

namespace MultiDockController
{
    /// <summary>
    /// 临时诊断（#6）：进游戏时把解锁远程控制器的科技、以及它往上所有前置科技的层级写进 Player.log，
    /// 用来挑「第 3 级」的目标节点。#6 实现后删掉。
    /// </summary>
    internal static class TechProbe
    {
        private static bool logged;

        public static void LogOnce()
        {
            if (logged)
            {
                return;
            }
            logged = true;
            Tech tech = Db.Get().Techs.TryGetTechForTechItem(RemoteWorkTerminalConfig.ID);
            if (tech == null)
            {
                Debug.Log("[RemoteControllerPlus] tech probe: no tech unlocks " + RemoteWorkTerminalConfig.ID);
                return;
            }
            StringBuilder sb = new StringBuilder("[RemoteControllerPlus] tech probe (id / tier / unlocks):\n");
            HashSet<Tech> seen = new HashSet<Tech>();
            Walk(tech, 0, sb, seen);
            sb.Append("all tier-3 techs:\n");
            foreach (Tech t in Db.Get().Techs.resources)
            {
                if (t.tier == 3)
                {
                    sb.Append("  ").Append(t.Id).Append(" unlocks=").Append(string.Join(",", t.unlockedItemIDs)).Append('\n');
                }
            }
            Debug.Log(sb.ToString());
        }

        private static void Walk(Tech tech, int depth, StringBuilder sb, HashSet<Tech> seen)
        {
            sb.Append(' ', depth * 2).Append(tech.Id).Append(" tier=").Append(tech.tier)
              .Append(" unlocks=").Append(string.Join(",", tech.unlockedItemIDs)).Append('\n');
            if (!seen.Add(tech))
            {
                return;
            }
            foreach (Tech pre in tech.requiredTech)
            {
                Walk(pre, depth + 1, sb, seen);
            }
        }
    }
}
