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

        public static void ShowIfNeeded(GameObject parent)
        {
            if (!Conflict || shown || parent == null || ScreenPrefabs.Instance == null)
            {
                return;
            }
            shown = true;
            MdcStrings.EnsureLanguage();
            ConfirmDialogScreen dialog = Util.KInstantiateUI<ConfirmDialogScreen>(
                ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject, parent, true);
            dialog.PopupConfirmDialog(MdcStrings.LEGACY.CONFLICT, null, null);
        }
    }

    /// <summary>#93：主菜单出来时弹旧版冲突提醒（只弹一次）。</summary>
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
