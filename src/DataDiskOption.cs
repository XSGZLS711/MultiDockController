using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #7「控制器消耗数据磁盘」关掉时：控制器不再需要数据磁盘。
    /// 原版控制器靠三样东西吃磁盘：手动送货（ManualDeliveryKG）、元素转换器（每秒 1/75 个）、
    /// 「转换器有料才算能运行」的条件（ElementConverterOperationalRequirement）。加载时把这三样从建筑上去掉。
    /// 存储格保留（旧存档里的磁盘读进来有地方放），进游戏时把里面的磁盘掉到地上。
    /// </summary>
    internal static class DataDiskOption
    {
        public static bool Disabled => !PlusOptions.Instance.TerminalUsesDatabanks;

        /// <summary>在 RemoteWorkTerminalConfig.DoPostConfigureComplete 之后调用（建筑定义，只在启动时生效）。</summary>
        public static void StripFromPrefab(GameObject go)
        {
            if (!Disabled)
            {
                return;
            }
            DestroyIfPresent<ManualDeliveryKG>(go);
            DestroyIfPresent<ElementConverterOperationalRequirement>(go);
            DestroyIfPresent<ElementConverter>(go);
            Storage storage = go.GetComponent<Storage>();
            if (storage != null)
            {
                storage.showInUI = false;
            }
        }

        /// <summary>控制器生成时调用：旧存档里存着的数据磁盘掉到地上。</summary>
        public static void DropStoredDisks(GameObject terminal)
        {
            if (!Disabled)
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
