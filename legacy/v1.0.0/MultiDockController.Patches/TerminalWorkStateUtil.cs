using System;
using System.Reflection;
using UnityEngine;

namespace MultiDockController.Patches;

public static class TerminalWorkStateUtil
{
	public static bool IsTerminalBeingWorked(RemoteWorkTerminal terminal)
	{
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Invalid comparison between Unknown and I4
		if ((Object)(object)terminal == (Object)null)
		{
			return false;
		}
		WorkerBase val = null;
		try
		{
			val = ((Workable)terminal).worker;
		}
		catch
		{
			val = null;
		}
		if ((Object)(object)val == (Object)null)
		{
			try
			{
				Type type = ((object)terminal).GetType();
				while (type != null)
				{
					FieldInfo fieldInfo = type.GetField("worker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetField("Worker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (fieldInfo != null)
					{
						object value = fieldInfo.GetValue(terminal);
						val = (WorkerBase)((value is WorkerBase) ? value : null);
						if ((Object)(object)val != (Object)null)
						{
							break;
						}
					}
					type = type.BaseType;
				}
			}
			catch
			{
				val = null;
			}
		}
		if ((Object)(object)val == (Object)null)
		{
			return false;
		}
		try
		{
			return (int)val.GetState() == 1;
		}
		catch
		{
			return true;
		}
	}

	internal static WorkerBase TryGetWorkerUnsafe(RemoteWorkTerminal terminal)
	{
		if ((Object)(object)terminal == (Object)null)
		{
			return null;
		}
		try
		{
			return ((Workable)terminal).worker;
		}
		catch
		{
		}
		try
		{
			Type type = ((object)terminal).GetType();
			while (type != null)
			{
				FieldInfo fieldInfo = type.GetField("worker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetField("Worker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (fieldInfo != null)
				{
					object value = fieldInfo.GetValue(terminal);
					WorkerBase val = (WorkerBase)((value is WorkerBase) ? value : null);
					if (val != null)
					{
						return val;
					}
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		return null;
	}
}
