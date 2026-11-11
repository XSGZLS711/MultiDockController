using HarmonyLib;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock))]
internal static class RemoteWorkerDock_DockRegistry_Patch
{
	[HarmonyPatch("OnSpawn")]
	[HarmonyPostfix]
	private static void OnSpawn_Postfix(RemoteWorkerDock __instance)
	{
		DockRegistry.Register(__instance);
	}

	[HarmonyPatch("OnCleanUp")]
	[HarmonyPrefix]
	private static void OnCleanUp_Prefix(RemoteWorkerDock __instance)
	{
		DockRegistry.Unregister(__instance);
	}
}
