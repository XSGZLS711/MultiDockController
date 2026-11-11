using System;
using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "OnRemoteWorkTick")]
internal static class RemoteWorkerDock_OnRemoteWorkTick_StrictBusy_Patch
{
	private const BindingFlags FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static FieldInfo cachedTerminalField;

	private static PropertyInfo cachedTerminalProp;

	private static void Postfix(RemoteWorkerDock __instance, ref bool __result)
	{
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Invalid comparison between Unknown and I4
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		RemoteWorkTerminal val = TryGetTerminal(__instance);
		if ((Object)(object)val == (Object)null)
		{
			return;
		}
		MultiDockControllerComponent component = ((Component)val).GetComponent<MultiDockControllerComponent>();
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
			StandardWorker component2 = ((Component)remoteWorker).GetComponent<StandardWorker>();
			if ((Object)(object)component2 != (Object)null && (int)((WorkerBase)component2).GetState() > 0)
			{
				__result = false;
				return;
			}
		}
		catch
		{
		}
		try
		{
			ChoreDriver component3 = ((Component)remoteWorker).GetComponent<ChoreDriver>();
			if ((Object)(object)component3 != (Object)null && component3.HasChore())
			{
				__result = false;
				return;
			}
		}
		catch
		{
		}
		try
		{
			if (RemoteWorkerCompleteStateUtil.AnyNonIdleComplete((Component)(object)remoteWorker, out var _))
			{
				__result = false;
			}
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal TryGetTerminal(RemoteWorkerDock dock)
	{
		try
		{
			if (cachedTerminalField == null && cachedTerminalProp == null)
			{
				Type type = ((object)dock).GetType();
				FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (FieldInfo fieldInfo in fields)
				{
					if (fieldInfo != null && typeof(RemoteWorkTerminal).IsAssignableFrom(fieldInfo.FieldType))
					{
						cachedTerminalField = fieldInfo;
						break;
					}
				}
				if (cachedTerminalField == null)
				{
					PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					foreach (PropertyInfo propertyInfo in properties)
					{
						if (!(propertyInfo == null) && propertyInfo.CanRead && typeof(RemoteWorkTerminal).IsAssignableFrom(propertyInfo.PropertyType) && (propertyInfo.GetIndexParameters() == null || propertyInfo.GetIndexParameters().Length == 0))
						{
							cachedTerminalProp = propertyInfo;
							break;
						}
					}
				}
			}
			if (cachedTerminalField != null)
			{
				object? value = cachedTerminalField.GetValue(dock);
				return (RemoteWorkTerminal)((value is RemoteWorkTerminal) ? value : null);
			}
			if (cachedTerminalProp != null)
			{
				object? value2 = cachedTerminalProp.GetValue(dock, null);
				return (RemoteWorkTerminal)((value2 is RemoteWorkTerminal) ? value2 : null);
			}
		}
		catch
		{
		}
		return null;
	}
}
