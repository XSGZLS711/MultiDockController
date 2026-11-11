using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminal), "OnStopWork")]
internal static class RemoteWorkTerminal_OnStopWork_ApplyDeferredDockSwitch_Patch
{
	private static void Postfix(RemoteWorkTerminal __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		TerminalDeferredDockSwitch component = ((Component)__instance).GetComponent<TerminalDeferredDockSwitch>();
		if ((Object)(object)component == (Object)null || !component.HasPending)
		{
			return;
		}
		try
		{
			component.TryApplyPending(__instance, allowWhenWorked: true);
		}
		catch
		{
		}
	}
}
