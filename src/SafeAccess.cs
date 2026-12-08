using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace MultiDockController
{
    /// <summary>
    /// #93：对抗游戏更新。原版的私有字段、方法改名后，只关掉用到它的那个小功能、在日志里写一行，
    /// 不让整个模组加载失败，也不在每次调用时反复报错。
    /// </summary>
    internal static class SafeAccess
    {
        private static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>同一件事只记一次日志（避免每帧刷屏）。</summary>
        public static void WarnOnce(string key, string message)
        {
            lock (warned)
            {
                if (!warned.Add(key))
                {
                    return;
                }
            }
            Debug.LogWarning("[RemoteControllerPlus] " + message);
        }

        /// <summary>取私有字段的引用访问器；字段不存在（游戏改了名）时返回 null 并记一行日志。</summary>
        public static AccessTools.FieldRef<T, F> Field<T, F>(string name, string feature) where T : class
        {
            try
            {
                if (AccessTools.Field(typeof(T), name) == null)
                {
                    WarnOnce("field:" + typeof(T).Name + "." + name,
                        $"{feature}: field {typeof(T).Name}.{name} not found (game updated?), this feature is off.");
                    return null;
                }
                return AccessTools.FieldRefAccess<T, F>(name);
            }
            catch (Exception e)
            {
                WarnOnce("field:" + typeof(T).Name + "." + name,
                    $"{feature}: field {typeof(T).Name}.{name} unusable (game updated?), this feature is off. {e.Message}");
                return null;
            }
        }

        /// <summary>取私有方法；不存在时返回 null 并记一行日志。</summary>
        public static MethodInfo Method(Type type, string name, Type[] args, string feature)
        {
            MethodInfo m = null;
            try
            {
                m = AccessTools.Method(type, name, args);
            }
            catch (Exception)
            {
                m = null;
            }
            if (m == null)
            {
                WarnOnce("method:" + type.Name + "." + name,
                    $"{feature}: method {type.Name}.{name} not found (game updated?), this feature is off.");
            }
            return m;
        }

        /// <summary>
        /// 代替 UserMod2.OnLoad 里的 PatchAll：一个补丁类一个补丁类地装，某个装不上（游戏改了方法名、参数、重载）
        /// 只跳过它并记日志，其余照常。以前 PatchAll 遇到第一个失败就整个模组加载失败（U60 那次就是这样）。
        /// </summary>
        /// <summary>#98：这次加载没装上的补丁类（游戏更新后对不上）；主菜单据此提醒玩家一次（见 StartupNotice）。</summary>
        internal static readonly List<string> FailedPatches = new List<string>();

        public static void PatchEach(Harmony harmony, Assembly assembly)
        {
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            {
                // 和原版 Harmony.PatchAll 一样只处理带 Harmony 特性的类：
                // 手动打的补丁类和合进来的 PLib 类型不能交给 CreateClassProcessor。
                if (!HasHarmonyAttribute(type)) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    failed++;
                    lock (FailedPatches)
                    {
                        FailedPatches.Add(type.FullName);
                    }
                    Exception inner = e.InnerException ?? e;
                    Debug.LogWarning($"[RemoteControllerPlus] patch {type.FullName} failed, that feature is off: {inner.GetType().Name}: {inner.Message}");
                }
            }
            if (failed > 0)
            {
                Debug.LogWarning($"[RemoteControllerPlus] {failed} patch(es) could not be applied (game updated?). Everything else still works.");
            }
        }

        private static bool HasHarmonyAttribute(Type type)
        {
            try
            {
                foreach (object attr in type.GetCustomAttributes(true))
                {
                    if (attr is HarmonyAttribute) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }
    }
}
