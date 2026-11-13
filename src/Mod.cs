using System.Collections.Generic;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace MultiDockController
{
    public sealed class Mod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            MdcStrings.Register();
            PUtil.InitLibrary();
            new POptions().RegisterOptions(this, typeof(PlusOptions));
            base.OnLoad(harmony);
            PlusOptions o = PlusOptions.Instance;
            Debug.Log($"[RemoteControllerPlus] loaded. options: lubricant={o.DockUsesLubricant} gunk={o.DockEmitsGunk} earlyTech={o.EarlyTech} databanks={o.TerminalUsesDatabanks} inherit={o.InheritOperatorAttributes} climb={o.WorkerClimbs} moreDevices={o.WorkerOperatesMoreDevices} skillHat={o.WorkerWearsSkillHat}");
        }

        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<KMod.Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            // 设置界面在主菜单打开，这时语言已经定了，把中文文字换上。
            MdcStrings.EnsureLanguage();
            // 这时所有 mod 的 dll（以及里面合并的 PLib）都加载完了。
            OptionsDialogTweaks.Apply(harmony);
        }
    }
}
