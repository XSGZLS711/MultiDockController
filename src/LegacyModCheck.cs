using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #93：旧版「多端远程控制器」（创意工坊 3625975736，staticID Lucian.MultiDockController）和 Plus 改的是同一套东西，
    /// 程序名、存档组件名都一样，同时启用会打架。发现两个都启用着，就在日志里写明，并在主菜单弹一次提醒。
    /// </summary>
    internal static class LegacyModCheck
    {
        private const string LegacyStaticId = "Lucian.MultiDockController";
        private const string LegacyWorkshopId = "3625975736";

        internal static bool Conflict { get; private set; }
        private static bool shown;

        public static void Check(IReadOnlyList<KMod.Mod> mods)
        {
            if (mods == null)
            {
                return;
            }
            foreach (KMod.Mod mod in mods)
            {
                if (mod == null || !mod.IsEnabledForActiveDlc())
                {
                    continue;
                }
                if (mod.staticID == LegacyStaticId || mod.label.id == LegacyWorkshopId)
                {
                    Conflict = true;
                    Debug.LogWarning("[RemoteControllerPlus] the old MultiDock Controller mod (" + mod.label.id + ") is enabled too. Disable it: the two mods must not run together.");
                    return;
                }
            }
        }

        /// <summary>
        /// 主菜单要提醒玩家的话；没有就返回 null。
        /// #93：旧版也启用着。#98：游戏更新后有补丁没装上（以前只写日志，玩家只看到「某个功能不灵了」）。
        /// </summary>
        internal static string NoticeText()
        {
            List<string> parts = new List<string>();
            if (Conflict)
            {
                parts.Add(MdcStrings.LEGACY.CONFLICT);
            }
            int failed;
            lock (SafeAccess.FailedPatches)
            {
                failed = SafeAccess.FailedPatches.Count;
            }
            if (failed > 0)
            {
                parts.Add(string.Format(MdcStrings.LEGACY.PATCH_FAILED, failed));
            }
            return parts.Count > 0 ? string.Join("\n\n", parts) : null;
        }

        public static void ShowIfNeeded(GameObject parent)
        {
            if (shown || parent == null || ScreenPrefabs.Instance == null)
            {
                return;
            }
            MdcStrings.EnsureLanguage();
            string text = NoticeText();
            if (text == null)
            {
                return;
            }
            shown = true;
            ConfirmDialogScreen dialog = Util.KInstantiateUI<ConfirmDialogScreen>(
                ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject, parent, true);
            dialog.PopupConfirmDialog(text, null, null);
        }
    }

    /// <summary>#93 / #98：主菜单出来时弹提醒（旧版冲突、补丁没装上），只弹一次。</summary>
    [HarmonyPatch(typeof(MainMenu), "OnSpawn")]
    internal static class MainMenu_OnSpawn_LegacyCheckPatch
    {
        private static void Postfix(MainMenu __instance)
        {
            Transform parent = __instance.transform.parent;
            LegacyModCheck.ShowIfNeeded(parent != null ? parent.gameObject : __instance.gameObject);
        }
    }
}
