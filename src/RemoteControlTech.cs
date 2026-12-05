using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 新科技「远程控制」：远程控制器和远程作业坞从原版的「数据科学」挪到这里。
    ///
    /// 位置：科技树里「信息处理」(DupeTrafficControl) 正下方，同一列。
    /// 前置：和信息处理一样（原版是「高级自动化」），所以层级一样，研究点数也就一样（原版按层级算点数）。
    ///
    /// 做法参考 Sgt_Imalas 的 UtilLibs/TechUtils 和 Robo Rockets（GitHub 上加科技的通用写法）：
    ///   1. ResourceTreeLoader 构造函数后缀：往科技树图里加一个节点，挂到信息处理的前置节点下面；
    ///   2. Techs.Init 后缀：建同名 Tech，把两个建筑从原来的科技里拿出来放进去；
    ///   3. Research.OnDeserialized 后缀：老存档里原科技已经研究完的，新科技直接算研究完，已经能造的不会变成不能造。
    /// Techs.Load 只认图里有节点的科技，没有节点的会被删掉，所以两步都要有。
    ///
    /// #90：设置「科技提前」（默认勾上）。不勾时三步都不做，两个建筑留在原版的科技里解锁（原版行为）。
    /// 从勾上换成不勾的老存档：存档里「远程控制」的研究记录对不上任何科技，原版读档时跳过；已经造好的建筑照常用，
    /// 新造要等原版那项科技研究完。
    /// </summary>
    internal static class RemoteControlTech
    {
        public const string ID = "RCPlusRemoteControl";

        /// <summary>摆在它下面的那个原版科技：信息处理。</summary>
        private const string AnchorTechId = "DupeTrafficControl";

        private static readonly string[] Buildings = { RemoteWorkTerminalConfig.ID, RemoteWorkerDockConfig.ID };

        /// <summary>原来解锁这两个建筑的科技（数据科学 / 本体的 DataScienceBaseGame），存档迁移用。</summary>
        private static readonly List<string> sourceTechIds = new List<string>();

        /// <summary>#90：设置里勾了「科技提前」才加新科技；启动时读一次（设置要重启才生效）。</summary>
        public static readonly bool Enabled = PlusOptions.Instance.EarlyTech;

        /// <summary>两个建筑现在由哪个科技解锁（新科技，或者设置关着时原版那个）。信号中转站跟着它们走。</summary>
        public static Tech UnlockingTech(Database.Techs techs)
        {
            Tech mine = techs.TryGet(ID);
            if (mine != null)
            {
                return mine;
            }
            foreach (Tech tech in techs.resources)
            {
                if (tech.unlockedItemIDs.Contains(RemoteWorkTerminalConfig.ID))
                {
                    return tech;
                }
            }
            return null;
        }

        /// <summary>科技名字在 Tech 构造时就读，所以要在 Techs.Init 之前登记。</summary>
        public static void RegisterStrings()
        {
            if (!Enabled)
            {
                return;
            }
            MdcStrings.EnsureLanguage();
            string root = "STRINGS.RESEARCH.TECHS." + ID.ToUpperInvariant() + ".";
            Strings.Add(root + "NAME", MdcStrings.TECH.NAME);
            Strings.Add(root + "DESC", MdcStrings.TECH.DESC);
        }

        /// <summary>步骤 1：在科技树图里加节点。</summary>
        public static void AddNode(ResourceTreeLoader<ResourceTreeNode> tree)
        {
            if (!Enabled)
            {
                return;
            }
            ResourceTreeNode anchor = null;
            foreach (ResourceTreeNode node in tree)
            {
                if (node.Id == ID)
                {
                    return;
                }
                if (node.Id == AnchorTechId)
                {
                    anchor = node;
                }
            }
            if (anchor == null)
            {
                // 不是科技树（或者这个版本没有信息处理），不动。
                return;
            }

            float gap = anchor.height * 0.15f;
            ResourceTreeNode added = new ResourceTreeNode
            {
                Id = ID,
                Name = ID,
                nodeX = anchor.nodeX,
                nodeY = FindFreeY(tree, anchor, gap),
                width = anchor.width,
                height = anchor.height,
                references = new List<ResourceTreeNode>(),
                edges = new List<ResourceTreeNode.Edge>(),
                Disabled = false,
            };

            // 前置和信息处理一样：所有指向信息处理的节点也指向新节点。
            int parents = 0;
            foreach (ResourceTreeNode node in tree)
            {
                if (node.references.Contains(anchor))
                {
                    node.references.Add(added);
                    parents++;
                }
            }
            tree.resources.Add(added);
            Debug.Log($"[RemoteControllerPlus] remote control tech: node added under {AnchorTechId} at ({added.nodeX}, {added.nodeY}), {parents} prerequisite(s)");
        }

        /// <summary>
        /// 信息处理正下方，和同一列别的节点挨得太近就继续往下挪。
        /// 节点坐标 y 朝上（读图时取了负号），nodeY 是上边沿。
        ///
        /// 注意：图里的 height 比研究界面实际画出来的卡片矮很多（卡片按里面的建筑行数撑高），
        /// 只按 height 隔开会叠在一起（#26 第一版就是这样）。所以用原版科技树自己的行距：
        /// 同一列上下相邻两个节点的最小间距（原版两行图标的卡片下面照样能放卡片，说明这个距离够）。
        /// 再保底不小于 2.6 倍 height（按截图量的两行卡片高度约 2.2 倍）。
        /// </summary>
        private static float FindFreeY(ResourceTreeLoader<ResourceTreeNode> tree, ResourceTreeNode anchor, float gap)
        {
            float pitch = RowPitch(tree, anchor);
            float top = anchor.nodeY - pitch;
            bool moved = true;
            for (int guard = 0; moved && guard < 50; guard++)
            {
                moved = false;
                foreach (ResourceTreeNode node in tree)
                {
                    if (node == anchor || node.Id.StartsWith("_") || !SameColumn(node, anchor))
                    {
                        continue;
                    }
                    if (System.Math.Abs(node.nodeY - top) < pitch - gap)
                    {
                        top = node.nodeY - pitch;
                        moved = true;
                    }
                }
            }
            Debug.Log($"[RemoteControllerPlus] remote control tech: row pitch {pitch}, node height {anchor.height}");
            return top;
        }

        private static bool SameColumn(ResourceTreeNode a, ResourceTreeNode b)
        {
            return a.nodeX < b.nodeX + b.width && a.nodeX + a.width > b.nodeX;
        }

        /// <summary>原版科技树同一列上下两个节点的最小间距，保底 2.6 倍 height。</summary>
        private static float RowPitch(ResourceTreeLoader<ResourceTreeNode> tree, ResourceTreeNode anchor)
        {
            float floor = anchor.height * 2.6f;
            float best = float.MaxValue;
            List<ResourceTreeNode> nodes = new List<ResourceTreeNode>();
            foreach (ResourceTreeNode node in tree)
            {
                if (!node.Id.StartsWith("_") && node.Id != ID)
                {
                    nodes.Add(node);
                }
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                for (int j = i + 1; j < nodes.Count; j++)
                {
                    if (!SameColumn(nodes[i], nodes[j]))
                    {
                        continue;
                    }
                    float d = System.Math.Abs(nodes[i].nodeY - nodes[j].nodeY);
                    if (d > anchor.height && d < best)
                    {
                        best = d;
                    }
                }
            }
            return best == float.MaxValue ? floor : System.Math.Max(best, floor);
        }

        /// <summary>步骤 2：建科技，挪建筑。</summary>
        public static void CreateTech(Database.Techs techs)
        {
            sourceTechIds.Clear();
            if (!Enabled)
            {
                Debug.Log("[RemoteControllerPlus] remote control tech: off in options, buildings stay in the vanilla tech");
                return;
            }
            List<string> items = new List<string>();
            foreach (string id in Buildings)
            {
                foreach (Tech tech in techs.resources)
                {
                    if (tech.unlockedItemIDs.Remove(id))
                    {
                        if (!sourceTechIds.Contains(tech.Id))
                        {
                            sourceTechIds.Add(tech.Id);
                        }
                        if (!items.Contains(id))
                        {
                            items.Add(id);
                        }
                    }
                }
            }
            if (items.Count == 0)
            {
                // 没开仿生增强包，原版就没有这两个建筑。
                return;
            }
            new Tech(ID, items, techs);
            Debug.Log("[RemoteControllerPlus] remote control tech: " + string.Join(",", items) + " moved from " + string.Join(",", sourceTechIds));
        }

        /// <summary>步骤 3：老存档里原科技已经研究完，新科技也算研究完。</summary>
        public static void MigrateSave(Research research)
        {
            Tech added = Db.Get().Techs.TryGet(ID);
            if (added == null)
            {
                return;
            }
            TechInstance mine = research.Get(added);
            if (mine != null && mine.IsComplete())
            {
                return;
            }
            foreach (string sourceId in sourceTechIds)
            {
                Tech source = Db.Get().Techs.TryGet(sourceId);
                TechInstance done = source == null ? null : research.Get(source);
                if (done != null && done.IsComplete())
                {
                    research.GetOrAdd(added).Purchased();
                    Debug.Log("[RemoteControllerPlus] remote control tech: marked complete because " + sourceId + " was already researched");
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(ResourceTreeLoader<ResourceTreeNode>), MethodType.Constructor, typeof(TextAsset))]
    internal static class ResourceTreeLoader_Ctor_Patch
    {
        private static void Postfix(ResourceTreeLoader<ResourceTreeNode> __instance) => RemoteControlTech.AddNode(__instance);
    }

    [HarmonyPatch(typeof(Database.Techs), nameof(Database.Techs.Init))]
    internal static class Techs_Init_Patch
    {
        private static void Prefix() => RemoteControlTech.RegisterStrings();

        private static void Postfix(Database.Techs __instance)
        {
            RemoteControlTech.CreateTech(__instance);
            RemoteSignalRelayConfig.AddToTech(__instance);
        }
    }

    [HarmonyPatch(typeof(Research), "OnDeserialized")]
    internal static class Research_OnDeserialized_Patch
    {
        private static void Postfix(Research __instance) => RemoteControlTech.MigrateSave(__instance);
    }
}
