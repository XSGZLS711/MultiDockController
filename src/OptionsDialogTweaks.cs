using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 只改本 mod 的设置对话框：去掉「手动配置」按钮，「好的」改成「保存」。
    ///
    /// PLib 会被合并进很多 mod 的 dll，运行时由 PLib 的注册表挑最新的那份来画对话框，
    /// 所以真正执行的 PDialog 不一定是我们 dll 里的那份。这里给所有已加载的 PLib PDialog.Build 挂后缀，
    /// 只在对话框标题里有本 mod 名字时才动手，其它 mod 的设置对话框完全不受影响。
    /// PLib 没有提供隐藏按钮、改按钮文字的开关，只能这样。
    /// </summary>
    internal static class OptionsDialogTweaks
    {
        private const string DialogName = "ModOptions";
        private const string OkButtonName = "ok";
        private const string ManualConfigButtonName = "ManualConfig";
        /// <summary>对话框标题里出现这个就认为是本 mod 的（mod.yaml 的标题里有）。</summary>
        private const string TitleMarker = "Remote Controller Plus";

        public static void Apply(Harmony harmony)
        {
            HarmonyMethod postfix = new HarmonyMethod(typeof(OptionsDialogTweaks), nameof(BuildPostfix));
            int patched = 0;
            foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type pdialog;
                try
                {
                    pdialog = asm.GetType("PeterHan.PLib.UI.PDialog", false);
                }
                catch (Exception)
                {
                    continue;
                }
                System.Reflection.MethodInfo build = pdialog != null ? AccessTools.Method(pdialog, "Build", Type.EmptyTypes) : null;
                if (build == null)
                {
                    continue;
                }
                harmony.Patch(build, postfix: postfix);
                patched++;
            }
            Debug.Log("[RemoteControllerPlus] options dialog tweaks attached to " + patched + " PLib copies");
        }

        private static void BuildPostfix(GameObject __result)
        {
            if (__result == null || __result.name != DialogName || !IsOurDialog(__result))
            {
                return;
            }
            Transform manual = FindDeep(__result.transform, ManualConfigButtonName);
            if (manual != null)
            {
                manual.gameObject.SetActive(false);
            }
            Transform ok = FindDeep(__result.transform, OkButtonName);
            LocText label = ok != null ? ok.GetComponentInChildren<LocText>(true) : null;
            if (label != null)
            {
                MdcStrings.EnsureLanguage();
                label.text = MdcStrings.OPTIONS.BUTTON_SAVE;
            }
        }

        private static bool IsOurDialog(GameObject dialog)
        {
            return dialog.GetComponentsInChildren<LocText>(true)
                .Any(t => t.text != null && t.text.Contains(TitleMarker));
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
