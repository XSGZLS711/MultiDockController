using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using STRINGS;

namespace MultiDockController
{
    /// <summary>
    /// #89：任务页里有的原因是英文（比如「为研究供应」下的「No pending deliveries」）。
    ///
    /// 原版不少活把前置条件放在类的静态字段里（FetchChore.IsFetchTargetAvailable、RemoteChore 的几条……），
    /// 说明文字在静态初始化时从 LocString 拷成 string。只要有模组在加载时碰到这些类（打补丁时编译到引用它们静态字段的方法就会触发），
    /// 静态初始化就会早于游戏载入中文，拷到的是英文，之后一直不变。
    ///
    /// 做法：mod 加载时（语言还没载入）记下 STRINGS.DUPLICANTS.CHORES 下每条的英文；
    /// 进存档时（Game.OnPrefabInit，任何活都还没造）把原版程序集里所有静态前置条件字段扫一遍（不只活类，诊所、太空服柜等也有），说明还是英文原文的换成当前语言。
    /// 前置条件是结构体，造活时按值拷，所以要赶在第一件活造出来之前换。游戏是英文时什么都不变。
    /// </summary>
    internal static class PreconditionText
    {
        /// <summary>英文原文 → 那条文字所在的字段。游戏载入语言时是给字段换一个新的 LocString（Localization.OverloadStrings 里 fieldInfo.SetValue），
        /// 不是改原来那个对象，所以只能记字段，用时再读。</summary>
        private static readonly Dictionary<string, FieldInfo> English = new Dictionary<string, FieldInfo>();

        /// <summary>Mod.OnLoad 一开始调用：这时 LocString 里还是英文。</summary>
        public static void CaptureEnglish()
        {
            Capture(typeof(DUPLICANTS.CHORES));
        }

        private static void Capture(Type type)
        {
            foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.GetValue(null) is LocString loc && !string.IsNullOrEmpty(loc.text) && !English.ContainsKey(loc.text))
                {
                    English[loc.text] = f;
                }
            }
            foreach (Type nested in type.GetNestedTypes(BindingFlags.Public))
            {
                Capture(nested);
            }
        }

        public static void Relocalize()
        {
            int changed = 0;
            Type precondition = typeof(Chore.Precondition);
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Chore).Assembly))
            {
                if (type.ContainsGenericParameters)
                {
                    continue;
                }
                foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (f.FieldType != precondition)
                    {
                        continue;
                    }
                    try
                    {
                        // 不少是 static readonly，用 Harmony 的引用访问直接改字段里的结构体。
                        var field = AccessTools.StaticFieldRefAccess<Chore.Precondition>(f);
                        ref Chore.Precondition p = ref field();
                        if (p.description != null && English.TryGetValue(p.description, out FieldInfo source)
                            && source.GetValue(null) is LocString loc && !string.IsNullOrEmpty(loc.text) && loc.text != p.description)
                        {
                            p.description = loc.text;
                            changed++;
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[MultiDockController] relocalize {type.Name}.{f.Name}: {e.Message}");
                    }
                }
            }
            Debug.Log($"[MultiDockController] relocalized {changed} chore precondition text(s)");
        }
    }

    [HarmonyPatch(typeof(Game), "OnPrefabInit")]
    internal static class Game_OnPrefabInit_PreconditionText_Patch
    {
        private static bool done;

        private static void Prefix()
        {
            if (done)
            {
                return;
            }
            done = true;
            PreconditionText.Relocalize();
        }
    }
}
