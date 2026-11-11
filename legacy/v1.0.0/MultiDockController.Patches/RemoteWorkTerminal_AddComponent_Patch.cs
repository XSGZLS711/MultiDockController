using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminal), "OnPrefabInit")]
internal static class RemoteWorkTerminal_AddComponent_Patch
{
	private static void Postfix(RemoteWorkTerminal __instance)
	{
		if ((Object)(object)((Component)__instance).GetComponent<MultiDockControllerComponent>() == (Object)null)
		{
			((Component)__instance).gameObject.AddComponent<MultiDockControllerComponent>();
		}
	}
}
