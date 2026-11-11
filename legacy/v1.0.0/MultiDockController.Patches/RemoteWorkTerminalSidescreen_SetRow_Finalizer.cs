using System;
using HarmonyLib;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "SetRow")]
internal static class RemoteWorkTerminalSidescreen_SetRow_Finalizer
{
	private static bool _loggedOnce;

	[HarmonyFinalizer]
	private static Exception Finalizer(Exception __exception)
	{
		if (__exception == null)
		{
			return null;
		}
		if (!_loggedOnce)
		{
			_loggedOnce = true;
			Debug.LogError((object)("[MultiDockController] Exception in RemoteWorkTerminalSidescreen.SetRow was swallowed to prevent crash. Stack:\n" + __exception));
		}
		return null;
	}
}
