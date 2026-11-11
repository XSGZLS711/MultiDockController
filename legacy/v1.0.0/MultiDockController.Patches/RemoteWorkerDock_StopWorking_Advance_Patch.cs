using System;
using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "StopWorking")]
internal static class RemoteWorkerDock_StopWorking_Advance_Patch
{
	private static readonly FieldInfo TerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Prefix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, ref bool __state)
	{
		__state = (Object)(object)__instance != (Object)null && (Object)(object)terminal != (Object)null && GetTerminal(__instance) == terminal;
		try
		{
			MultiDockControllerComponent multiDockControllerComponent = (((Object)(object)terminal != (Object)null) ? ((Component)terminal).GetComponent<MultiDockControllerComponent>() : null);
			if (TraceLog.Enabled && (TraceLog.Verbose || ((Object)(object)multiDockControllerComponent != (Object)null && multiDockControllerComponent.oneToManyMode)))
			{
				RemoteWorkTerminal t = (((Object)(object)__instance != (Object)null) ? GetTerminal(__instance) : null);
				TraceLog.Info($"StopWorking:call gate={(__state ? 1 : 0)} dock={TraceLog.Dock(__instance)} argTerm={TraceLog.Term(terminal)} boundTerm={TraceLog.Term(t)}{TraceLog.MaybeStack()}", (Object)(object)terminal);
			}
		}
		catch
		{
		}
	}

	private static void Postfix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, bool __state)
	{
		try
		{
			MultiDockControllerComponent multiDockControllerComponent = (((Object)(object)terminal != (Object)null) ? ((Component)terminal).GetComponent<MultiDockControllerComponent>() : null);
			if (TraceLog.Enabled && (TraceLog.Verbose || ((Object)(object)multiDockControllerComponent != (Object)null && multiDockControllerComponent.oneToManyMode)))
			{
				TraceLog.Info($"StopWorking:post enter gate={(__state ? 1 : 0)} dock={TraceLog.Dock(__instance)} term={TraceLog.Term(terminal)}", (Object)(object)terminal);
			}
		}
		catch
		{
		}
		if (!__state || (Object)(object)__instance == (Object)null || (Object)(object)terminal == (Object)null)
		{
			return;
		}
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
		ChoreDriver component2 = ((Component)remoteWorker).GetComponent<ChoreDriver>();
		if ((Object)(object)component2 == (Object)null)
		{
			return;
		}
		try
		{
			if (component2.HasChore())
			{
				return;
			}
		}
		catch
		{
			return;
		}
		try
		{
			Chore val = TryGetCurrentChore(component2);
			if (val != null)
			{
				ChoreDriver val2 = TryGetChoreDriver(val);
				if ((Object)(object)val2 != (Object)null && val2 == component2)
				{
					val.Reserve((ChoreDriver)null);
				}
			}
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal GetTerminal(RemoteWorkerDock dock)
	{
		object? obj = TerminalField?.GetValue(dock);
		return (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
	}

	private static Chore TryGetCurrentChore(ChoreDriver driver)
	{
		if ((Object)(object)driver == (Object)null)
		{
			return null;
		}
		Type type = ((object)driver).GetType();
		FieldInfo fieldInfo = AccessTools.Field(type, "chore") ?? AccessTools.Field(type, "currentChore");
		if (fieldInfo != null)
		{
			object? value = fieldInfo.GetValue(driver);
			return (Chore)((value is Chore) ? value : null);
		}
		PropertyInfo propertyInfo = AccessTools.Property(type, "Chore") ?? AccessTools.Property(type, "CurrentChore");
		if (propertyInfo != null)
		{
			object? value2 = propertyInfo.GetValue(driver, null);
			return (Chore)((value2 is Chore) ? value2 : null);
		}
		return null;
	}

	private static ChoreDriver TryGetChoreDriver(Chore chore)
	{
		if (chore == null)
		{
			return null;
		}
		Type type = ((object)chore).GetType();
		FieldInfo fieldInfo = AccessTools.Field(type, "driver");
		if (fieldInfo != null)
		{
			object? value = fieldInfo.GetValue(chore);
			return (ChoreDriver)((value is ChoreDriver) ? value : null);
		}
		PropertyInfo propertyInfo = AccessTools.Property(type, "driver") ?? AccessTools.Property(type, "Driver");
		if (propertyInfo != null)
		{
			object? value2 = propertyInfo.GetValue(chore, null);
			return (ChoreDriver)((value2 is ChoreDriver) ? value2 : null);
		}
		return null;
	}
}
