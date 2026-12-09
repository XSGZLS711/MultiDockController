using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 控制器和数据磁盘：复制人操作一律不吃磁盘，磁盘只给大肥鱼当饭（#29；#102 起不再跟着大肥鱼开关回原版）。
    /// 原版控制器靠三样东西吃磁盘：手动送货（ManualDeliveryKG）、元素转换器（每秒 1/75 个）、
    /// 「转换器有料才算能运行」的条件（ElementConverterOperationalRequirement）。加载时去掉后两样，
    /// 磁盘格和送磁盘留着给大肥鱼用。某台控制器关掉大肥鱼时，由 HologramOperator 暂停它的送货（已有的磁盘留在里面）。
    /// </summary>
    internal static class DataDiskOption
    {
        /// <summary>#65：控制器里最多存多少张数据磁盘（原版 10）。</summary>
        public const float DiskCapacity = 20f;

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用（建筑定义，只在启动时生效）。</summary>
        public static void StripFromPrefab(GameObject go)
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
            }
            DestroyIfPresent<ElementConverterOperationalRequirement>(go);
            DestroyIfPresent<ElementConverter>(go);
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
