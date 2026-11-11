using HarmonyLib;
using KMod;

namespace MultiDockController;

public sealed class Mod : UserMod2
{
	public override void OnLoad(Harmony harmony)
	{
		((UserMod2)this).OnLoad(harmony);
		Strings.Add(new string[2] { "STRINGS.UI.DETAILSSCREEN.SIDESCREENS.MULTIDOCKCONTROLLER.TITLE", "多端控制器" });
	}
}
