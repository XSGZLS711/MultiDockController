using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminal), "OnStartWork")]
internal static class RemoteWorkTerminal_OnStartWork_Patch
{
	private static void Prefix(RemoteWorkTerminal __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			MultiDockControllerComponent component = ((Component)__instance).GetComponent<MultiDockControllerComponent>();
			if (!((Object)(object)component == (Object)null) && component.oneToManyMode)
			{
			}
		}
	}
}
