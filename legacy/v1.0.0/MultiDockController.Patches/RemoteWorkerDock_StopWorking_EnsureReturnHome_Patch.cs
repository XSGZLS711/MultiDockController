using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "StopWorking")]
internal static class RemoteWorkerDock_StopWorking_EnsureReturnHome_Patch
{
	private static readonly FieldInfo TerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Prefix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, ref bool __state)
	{
		try
		{
			__state = (Object)(object)__instance != (Object)null && (Object)(object)terminal != (Object)null && GetTerminal(__instance) == terminal;
		}
		catch
		{
			__state = false;
		}
	}

	private static void Postfix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, bool __state)
	{
		if (!__state || (Object)(object)__instance == (Object)null || (Object)(object)terminal == (Object)null)
		{
			return;
		}
		try
		{
			MultiDockControllerComponent component = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)component == (Object)null || !component.oneToManyMode)
			{
				return;
			}
			RemoteWorkerSM remoteWorker = __instance.RemoteWorker;
			if ((Object)(object)remoteWorker == (Object)null)
			{
				return;
			}
			try
			{
				remoteWorker.ActivelyControlled = false;
			}
			catch
			{
			}
			if (!IsAwayFromDock(((Component)remoteWorker).gameObject, __instance))
			{
				return;
			}
			try
			{
				remoteWorker.Docked = false;
			}
			catch
			{
			}
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal GetTerminal(RemoteWorkerDock dock)
	{
		try
		{
			object? obj = TerminalField?.GetValue(dock);
			return (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static bool IsAwayFromDock(GameObject workerGo, RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)workerGo == (Object)null || (Object)(object)dock == (Object)null)
			{
				return false;
			}
			int num = Grid.PosToCell(((Component)dock).gameObject);
			int num2 = Grid.PosToCell(workerGo);
			return num != Grid.InvalidCell && num2 != Grid.InvalidCell && num != num2;
		}
		catch
		{
			return false;
		}
	}
}
