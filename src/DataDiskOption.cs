using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #7「控制器消耗数据磁盘」关掉时：控制器不再需要数据磁盘。
    /// 原版控制器靠三样东西吃磁盘：手动送货（ManualDeliveryKG）、元素转换器（每秒 1/75 个）、
    /// 「转换器有料才算能运行」的条件（ElementConverterOperationalRequirement）。加载时把这三样从建筑上去掉。
    /// 存储格保留（旧存档里的磁盘读进来有地方放），进游戏时把里面的磁盘掉到地上。
    /// 例外：全息投影（#9）打开时，磁盘格和送磁盘都保留，磁盘只给全息用。
    /// </summary>
    internal static class DataDiskOption
    {
        /// <summary>#29 起固定：控制器本身不吃磁盘（不再是选项）。</summary>
        public static bool Disabled => true;

        /// <summary>#65：控制器里最多存多少张数据磁盘（原版 10）。</summary>
        public const float DiskCapacity = 20f;

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用（建筑定义，只在启动时生效）。</summary>
        public static void StripFromPrefab(GameObject go)
        {
            if (!Disabled)
            {
                return;
            }
            // 全息投影（#9）要用磁盘当代币：磁盘格和送磁盘留着，只去掉原版的消耗和「有磁盘才运行」条件，
            // 这样复制人操作免费、不受磁盘限制，只有全息操作才扣。
            if (!HologramOperator.Enabled)
            {
                DestroyIfPresent<ManualDeliveryKG>(go);
            }
            else
            {
                // #65：大肥鱼一顿吃 4 张，原版只存 10 张不够看：改成存 20 张，少于 10 张时叫人送。
                ManualDeliveryKG delivery = go.GetComponent<ManualDeliveryKG>();
                if (delivery != null)
                {
                    delivery.capacity = DiskCapacity;
                    delivery.refillMass = DiskCapacity * 0.5f;
                    // #82：控制器没磁盘也照常运行，磁盘只管大肥鱼来不来。原版送货单缺料时会在建筑上挂红色
                    //「资源不足 · 数据磁盘xN」（FetchList2 的 MaterialsUnavailable），看着像控制器停了。
                    // 用原版自带的开关不挂这条状态；送货单照常下，磁盘照常送。缺磁盘只由「大肥鱼：缺少大白饭」提示。
                    delivery.ShowStatusItem = false;
                    // #89：送磁盘改成只算「供应」的活，特质禁止研究的复制人和生物机器人也能送。
                    if (AgentFetchChoreType.Instance != null)
                    {
                        delivery.choreTypeIDHash = AgentFetchChoreType.Instance.IdHash;
                    }
                }
            }
            DestroyIfPresent<ElementConverterOperationalRequirement>(go);
            DestroyIfPresent<ElementConverter>(go);
            Storage storage = go.GetComponent<Storage>();
            if (storage != null && !HologramOperator.Enabled)
            {
                storage.showInUI = false;
            }
        }

        /// <summary>控制器生成时调用：旧存档里存着的数据磁盘掉到地上。</summary>
        public static void DropStoredDisks(GameObject terminal)
        {
            if (!Disabled || HologramOperator.Enabled)
            {
                return;
            }
            Storage storage = terminal.GetComponent<Storage>();
            if (storage != null && storage.items.Count > 0)
            {
                storage.DropAll();
            }
        }

        private static void DestroyIfPresent<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            if (component != null)
            {
                Object.DestroyImmediate(component);
            }
        }
    }
}
