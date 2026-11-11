using HarmonyLib;
using KMod;

namespace MultiDockController
{
    public sealed class Mod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            MdcStrings.Register();
            base.OnLoad(harmony);
            Debug.Log("[MultiDockController] v2 loaded");
        }
    }
}
