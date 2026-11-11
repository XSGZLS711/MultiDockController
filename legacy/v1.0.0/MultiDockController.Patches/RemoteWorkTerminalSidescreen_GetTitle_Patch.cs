using HarmonyLib;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "GetTitle")]
public static class RemoteWorkTerminalSidescreen_GetTitle_Patch
{
	public static bool Prefix(ref string __result)
	{
		__result = "多端控制器";
		return false;
	}
}
