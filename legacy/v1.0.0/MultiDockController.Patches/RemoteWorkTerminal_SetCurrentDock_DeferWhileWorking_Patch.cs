using System;
using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch]
internal static class RemoteWorkTerminal_SetCurrentDock_DeferWhileWorking_Patch
{
	private static MethodBase TargetMethod()
	{
		MethodInfo methodInfo = AccessTools.PropertySetter(typeof(RemoteWorkTerminal), "CurrentDock");
		if (methodInfo != null)
		{
			return methodInfo;
		}
		return AccessTools.Method(typeof(RemoteWorkTerminal), "set_CurrentDock", (Type[])null, (Type[])null);
	}

	private static bool Prefix(RemoteWorkTerminal __instance, RemoteWorkerDock value)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return true;
		}
		try
		{
			MultiDockControllerComponent component = ((Component)__instance).GetComponent<MultiDockControllerComponent>();
			if (TraceLog.Enabled && (TraceLog.Verbose || ((Object)(object)component != (Object)null && component.oneToManyMode)))
			{
				TraceLog.Info("CurrentDock.set called: " + TraceLog.Term(__instance) + " -> value=" + TraceLog.Dock(value), (Object)(object)__instance);
			}
		}
		catch
		{
		}
		RemoteWorkerDock val = null;
		try
		{
			val = __instance.CurrentDock;
		}
		catch
		{
			val = null;
		}
		if (val == value)
		{
			return true;
		}
		if ((Object)(object)val == (Object)null)
		{
			return true;
		}
		TerminalDeferredDockSwitch terminalDeferredDockSwitch = null;
		try
		{
			terminalDeferredDockSwitch = ((Component)__instance).GetComponent<TerminalDeferredDockSwitch>();
		}
		catch
		{
			terminalDeferredDockSwitch = null;
		}
		if (TerminalWorkStateUtil.IsTerminalBeingWorked(__instance))
		{
			if ((Object)(object)terminalDeferredDockSwitch == (Object)null)
			{
				try
				{
					terminalDeferredDockSwitch = ((Component)__instance).gameObject.AddComponent<TerminalDeferredDockSwitch>();
				}
				catch
				{
					terminalDeferredDockSwitch = null;
				}
			}
			if ((Object)(object)terminalDeferredDockSwitch != (Object)null)
			{
				terminalDeferredDockSwitch.SetPendingDock(value);
			}
			try
			{
				MultiDockControllerComponent component2 = ((Component)__instance).GetComponent<MultiDockControllerComponent>();
				if (TraceLog.Enabled && (TraceLog.Verbose || ((Object)(object)component2 != (Object)null && component2.oneToManyMode)))
				{
					TraceLog.Warn("CurrentDock.set DEFERRED (terminal Working). cur=" + TraceLog.Dock(val) + " pending=" + TraceLog.Dock(value) + " " + TraceLog.Term(__instance), (Object)(object)__instance);
				}
			}
			catch
			{
			}
			return false;
		}
		if ((Object)(object)terminalDeferredDockSwitch != (Object)null && terminalDeferredDockSwitch.HasPending)
		{
			try
			{
				terminalDeferredDockSwitch.SetPendingDock(value);
			}
			catch
			{
			}
		}
		return true;
	}
}
