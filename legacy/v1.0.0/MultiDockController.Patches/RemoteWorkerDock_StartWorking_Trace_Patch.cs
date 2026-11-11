using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "StartWorking")]
internal static class RemoteWorkerDock_StartWorking_Trace_Patch
{
	private static readonly FieldInfo TerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Prefix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, out RemoteWorkTerminal __state)
	{
		__state = null;
		if ((Object)(object)__instance == (Object)null || (Object)(object)terminal == (Object)null)
		{
			return;
		}
		try
		{
			object? obj = TerminalField?.GetValue(__instance);
			__state = (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
		}
		catch
		{
			__state = null;
		}
		try
		{
			MultiDockControllerComponent component = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
			if (TraceLog.Enabled && (TraceLog.Verbose || (!((Object)(object)component == (Object)null) && component.oneToManyMode)))
			{
				RemoteWorkerDock val = null;
				try
				{
					val = terminal.CurrentDock;
				}
				catch
				{
					val = null;
				}
				TraceLog.Info("StartWorking:call dock=" + TraceLog.Dock(__instance) + " argTerm=" + TraceLog.Term(terminal) + " termCur=" + TraceLog.Dock(val) + " prevBound=" + TraceLog.Term(__state) + TraceLog.MaybeStack(), (Object)(object)terminal);
			}
		}
		catch
		{
		}
	}

	private static void Postfix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, bool __result, RemoteWorkTerminal __state)
	{
		if ((Object)(object)__instance == (Object)null || (Object)(object)terminal == (Object)null)
		{
			return;
		}
		try
		{
			MultiDockControllerComponent component = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
			if (TraceLog.Enabled && (TraceLog.Verbose || (!((Object)(object)component == (Object)null) && component.oneToManyMode)))
			{
				RemoteWorkTerminal val = null;
				try
				{
					object? obj = TerminalField?.GetValue(__instance);
					val = (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
				}
				catch
				{
					val = null;
				}
				RemoteWorkerDock val2 = null;
				try
				{
					val2 = terminal.CurrentDock;
				}
				catch
				{
					val2 = null;
				}
				TraceLog.Info($"StartWorking:ret ok={(__result ? 1 : 0)} dock={TraceLog.Dock(__instance)} prevBound={TraceLog.Term(__state)} nowBound={TraceLog.Term(val)} argTerm={TraceLog.Term(terminal)} termCur={TraceLog.Dock(val2)}", (Object)(object)terminal);
			}
		}
		catch
		{
		}
	}
}
