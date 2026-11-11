using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkTerminal), "OnWorkTick")]
internal static class RemoteWorkTerminal_OnWorkTick_DockSanitySweep_Patch
{
	private static readonly FieldInfo DockTerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Postfix(RemoteWorkTerminal __instance, WorkerBase worker, float dt, ref bool __result)
	{
		try
		{
			MultiDockControllerComponent multiDockControllerComponent = (((Object)(object)__instance != (Object)null) ? ((Component)__instance).GetComponent<MultiDockControllerComponent>() : null);
			if (TraceLog.Enabled && TraceLog.Verbose && (Object)(object)multiDockControllerComponent != (Object)null && multiDockControllerComponent.oneToManyMode)
			{
				TraceLog.Info(string.Format("SanitySweep:enter {0} worker={1} dt={2}", TraceLog.Term(__instance), ((Object)(object)worker != (Object)null) ? ((Object)worker).name : "null", dt), (Object)(object)__instance);
			}
		}
		catch
		{
		}
		try
		{
			if ((Object)(object)__instance == (Object)null)
			{
				return;
			}
			MultiDockControllerComponent component = ((Component)__instance).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)component == (Object)null || !component.oneToManyMode || component.pairedDockCells == null || component.pairedDockCells.Count == 0)
			{
				return;
			}
			RemoteWorkerDock currentDock = __instance.CurrentDock;
			for (int i = 0; i < component.pairedDockCells.Count; i++)
			{
				int num = component.pairedDockCells[i];
				if (num == Grid.InvalidCell)
				{
					continue;
				}
				RemoteWorkerDock val = DockRegistry.FindDockByCellSafe(num);
				if ((Object)(object)val == (Object)null || val == currentDock)
				{
					continue;
				}
				RemoteWorkTerminal boundTerminalSafe = GetBoundTerminalSafe(val);
				if ((Object)(object)boundTerminalSafe != (Object)null && boundTerminalSafe != __instance)
				{
					continue;
				}
				RemoteWorkerSM remoteWorker = val.RemoteWorker;
				if ((Object)(object)remoteWorker == (Object)null)
				{
					continue;
				}
				if (boundTerminalSafe == __instance)
				{
					if (RemoteWorkerDockSanityUtil.IsSafeToRelease(val))
					{
						try
						{
							if (TraceLog.Enabled)
							{
								TraceLog.Warn("SanitySweep:StopWorking nonCurrentDock=" + TraceLog.Dock(val) + " boundTerminal=self currentDock=" + TraceLog.Dock(currentDock) + " safe=1 " + TraceLog.Term(__instance), (Object)(object)__instance);
							}
						}
						catch
						{
						}
						try
						{
							val.StopWorking(__instance);
						}
						catch
						{
						}
					}
				}
				else if (remoteWorker.ActivelyControlled && RemoteWorkerDockSanityUtil.IsSafeToRelease(val))
				{
					try
					{
						if (TraceLog.Enabled)
						{
							TraceLog.Warn("SanitySweep:ForceACFalse dock=" + TraceLog.Dock(val) + " boundTerminal=<null/other> currentDock=" + TraceLog.Dock(currentDock) + " safe=1 " + TraceLog.Term(__instance), (Object)(object)__instance);
						}
					}
					catch
					{
					}
					try
					{
						remoteWorker.ActivelyControlled = false;
					}
					catch
					{
					}
				}
				if (!remoteWorker.Docked || !RemoteWorkerDockSanityUtil.IsAwayFromDock(((Component)remoteWorker).gameObject, val))
				{
					continue;
				}
				try
				{
					if (TraceLog.Enabled)
					{
						TraceLog.Warn("SanitySweep:ForceDockedFalse dock=" + TraceLog.Dock(val) + " rw=" + TraceLog.RemoteWorker(remoteWorker), (Object)(object)__instance);
					}
				}
				catch
				{
				}
				try
				{
					remoteWorker.Docked = false;
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal GetBoundTerminalSafe(RemoteWorkerDock dock)
	{
		try
		{
			object? obj = DockTerminalField?.GetValue(dock);
			return (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
		}
		catch
		{
			return null;
		}
	}
}
