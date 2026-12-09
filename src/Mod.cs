using System.Collections.Generic;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    public sealed class Mod : UserMod2
    {
        /// <summary>有些补丁要等游戏加载完语言之后再打（见 DoorPermission.PatchSideScreen），所以把 Harmony 留着。</summary>
        internal static Harmony HarmonyInstance { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            HarmonyInstance = harmony;
            // 先记下活的前置条件文字的英文原文（这时游戏还没载入中文），进存档时用来把提前拷成英文的换回来（#89）。
            PreconditionText.CaptureEnglish();
            MdcStrings.Register();
            PUtil.InitLibrary();
            new POptions().RegisterOptions(this, typeof(PlusOptions));
            // #92：设置改存到更新不会删的共享位置；先把旧位置的文件搬过去再读。
            PlusOptions.MigrateLegacyFile();
            // #93：不用 base.OnLoad（它一次 PatchAll，一个补丁失败整个模组就加载失败），改成逐个装。
            SafeAccess.PatchEach(harmony, assembly);
            PlusOptions o = PlusOptions.Instance;
            Debug.Log($"[RemoteControllerPlus] loaded. options: noLubricant={o.DockNoLubricant} disksPerMeal={o.DisksPerMeal} legacy agent={o.LegacyAgentEnabled} range={o.LegacyX}x{o.LegacyY}");
        }

        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<KMod.Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            // 设置界面在主菜单打开，这时语言已经定了，把中文文字换上。
            MdcStrings.EnsureLanguage();
            // 这时所有 mod 的 dll（以及里面合并的 PLib）都加载完了。
            OptionsDialogTweaks.Apply(harmony);
            LegacyModCheck.Check(mods);
        }
    }
}
