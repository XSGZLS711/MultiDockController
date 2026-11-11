using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "StartWorking")]
internal static class RemoteWorkerDock_StartWorking_ReleaseOrphans_Patch
{
	private static readonly FieldInfo TerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Postfix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal)
	{
		if ((Object)(object)__instance == (Object)null || (Object)(object)terminal == (Object)null)
		{
			return;
		}
		MultiDockControllerComponent multiDockControllerComponent = null;
		try
		{
			multiDockControllerComponent = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
		}
		catch
		{
			multiDockControllerComponent = null;
		}
		if ((Object)(object)multiDockControllerComponent == (Object)null || !multiDockControllerComponent.oneToManyMode)
		{
			return;
		}
		try
		{
			RemoteWorkerDock[] array = Object.FindObjectsOfType<RemoteWorkerDock>();
			if (array == null || array.Length == 0)
			{
				return;
			}
			foreach (RemoteWorkerDock val in array)
			{
				if ((Object)(object)val == (Object)null || val == __instance)
				{
					continue;
				}
				RemoteWorkTerminal terminal2 = GetTerminal(val);
				bool flag = terminal2 == terminal;
				RemoteWorkerSM remoteWorker = val.RemoteWorker;
				bool flag2 = false;
				try
				{
					flag2 = (Object)(object)terminal2 == (Object)null && (Object)(object)remoteWorker != (Object)null && remoteWorker.ActivelyControlled;
				}
				catch
				{
					flag2 = false;
				}
				if ((!flag && !flag2) || !IsSafeToRelease(val))
				{
					continue;
				}
				if (flag)
				{
					try
					{
						val.StopWorking(terminal);
					}
					catch
					{
					}
				}
				if (!((Object)(object)remoteWorker != (Object)null))
				{
					continue;
				}
				try
				{
					remoteWorker.ActivelyControlled = false;
				}
				catch
				{
				}
				if (IsAwayFromDock(((Component)remoteWorker).gameObject, val))
				{
					try
					{
						remoteWorker.Docked = false;
					}
					catch
					{
					}
				}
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

	private static bool IsSafeToRelease(RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)dock == (Object)null)
			{
				return false;
			}
			RemoteWorkerSM remoteWorker = dock.RemoteWorker;
			if ((Object)(object)remoteWorker == (Object)null)
			{
				return true;
			}
			try
			{
				ChoreDriver component = ((Component)remoteWorker).GetComponent<ChoreDriver>();
				if ((Object)(object)component != (Object)null && component.HasChore())
				{
					return false;
				}
			}
			catch
			{
				return false;
			}
			try
			{
				if (RemoteWorkerCompleteStateUtil.AnyNonIdleComplete(((Component)remoteWorker).gameObject, out var _))
				{
					return false;
				}
			}
			catch
			{
			}
			return true;
		}
		catch
		{
			return false;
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
