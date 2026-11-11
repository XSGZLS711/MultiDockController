using System;
using System.Reflection;
using System.Text;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Utils;

internal static class TraceLog
{
	internal static bool Enabled = true;

	internal static bool Verbose = false;

	internal static bool IncludeStackTraceOnStartStop = false;

	private const string Prefix = "[MultiDockController][Trace]";

	internal static void Info(string msg, Object context = null)
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			Debug.Log((object)("[MultiDockController][Trace] " + msg), context);
		}
		catch
		{
		}
	}

	internal static void V(string msg, Object context = null)
	{
		if (!Enabled || !Verbose)
		{
			return;
		}
		try
		{
			Debug.Log((object)("[MultiDockController][Trace] " + msg), context);
		}
		catch
		{
		}
	}

	internal static void Warn(string msg, Object context = null)
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			Debug.LogWarning((object)("[MultiDockController][Trace] " + msg), context);
		}
		catch
		{
		}
	}

	internal static void Error(string msg, Object context = null)
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			Debug.LogError((object)("[MultiDockController][Trace] " + msg), context);
		}
		catch
		{
		}
	}

	internal static string Terminal(RemoteWorkTerminal t)
	{
		return Term(t);
	}

	internal static string Term(RemoteWorkTerminal t)
	{
		if ((Object)(object)t == (Object)null)
		{
			return "Terminal:<null>";
		}
		StringBuilder stringBuilder = new StringBuilder(192);
		stringBuilder.Append("Terminal:");
		stringBuilder.Append(SafeName(t));
		stringBuilder.Append("#").Append(SafeId(t));
		stringBuilder.Append(" cell=").Append(SafeCell(t));
		try
		{
			MultiDockControllerComponent component = ((Component)t).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)component != (Object)null)
			{
				stringBuilder.Append(" mode=").Append(component.oneToManyMode ? "1toN" : "1to1");
				int value = ((component.pairedDockCells != null) ? component.pairedDockCells.Count : 0);
				stringBuilder.Append(" paired=").Append(value);
			}
		}
		catch
		{
		}
		try
		{
			RemoteWorkerDock currentDock = t.CurrentDock;
			stringBuilder.Append(" curDock=").Append(((Object)(object)currentDock != (Object)null) ? $"{SafeName(currentDock)}#{SafeId(currentDock)}(cell={SafeCell(currentDock)})" : "<null>");
		}
		catch
		{
		}
		try
		{
			object field = ReflectionUtil.GetField<object>(t, "worker");
			if (field != null)
			{
				stringBuilder.Append(" worker=").Append(Worker(field));
			}
			else
			{
				stringBuilder.Append(" worker=<null>");
			}
		}
		catch
		{
		}
		try
		{
			TerminalDeferredDockSwitch component2 = ((Component)t).GetComponent<TerminalDeferredDockSwitch>();
			if ((Object)(object)component2 != (Object)null)
			{
				int field2 = ReflectionUtil.GetField<int>(component2, "pendingDockCell");
				stringBuilder.Append(" pendingCell=").Append(field2);
			}
		}
		catch
		{
		}
		return stringBuilder.ToString();
	}

	internal static string DockInfo(RemoteWorkerDock d)
	{
		return Dock(d);
	}

	internal static string Dock(RemoteWorkerDock d)
	{
		if ((Object)(object)d == (Object)null)
		{
			return "Dock:<null>";
		}
		StringBuilder stringBuilder = new StringBuilder(192);
		stringBuilder.Append("Dock:");
		stringBuilder.Append(SafeName(d));
		stringBuilder.Append("#").Append(SafeId(d));
		stringBuilder.Append(" cell=").Append(SafeCell(d));
		try
		{
			RemoteWorkerSM remoteWorker = d.RemoteWorker;
			if ((Object)(object)remoteWorker != (Object)null)
			{
				stringBuilder.Append(" rw=").Append(Worker(remoteWorker));
			}
			else
			{
				stringBuilder.Append(" rw=<null>");
			}
		}
		catch
		{
		}
		try
		{
			object obj2 = ReflectionUtil.GetField<object>(d, "workTerminal") ?? ReflectionUtil.GetField<object>(d, "terminal") ?? ReflectionUtil.GetProperty<object>(d, "WorkTerminal");
			if (obj2 != null)
			{
				stringBuilder.Append(" boundTo=").Append(SafeName(obj2)).Append("#")
					.Append(SafeId(obj2));
			}
		}
		catch
		{
		}
		return stringBuilder.ToString();
	}

	internal static string Worker(object w)
	{
		if (w == null)
		{
			return "<null>";
		}
		StringBuilder stringBuilder = new StringBuilder(128);
		stringBuilder.Append(SafeName(w)).Append("#").Append(SafeId(w));
		string value = TryGetStateString(w);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(" state=").Append(value);
		}
		TryAppendBool(stringBuilder, w, "Docked", "docked");
		TryAppendBool(stringBuilder, w, "ActivelyControlled", "activelyControlled");
		return stringBuilder.ToString();
	}

	internal static string RemoteWorker(RemoteWorker w)
	{
		return Worker(w);
	}

	internal static string RemoteWorker(RemoteWorkerSM w)
	{
		return Worker(w);
	}

	internal static string RemoteWorker(object w)
	{
		return Worker(w);
	}

	internal static string MaybeStack()
	{
		if (!IncludeStackTraceOnStartStop)
		{
			return string.Empty;
		}
		try
		{
			return Environment.StackTrace;
		}
		catch
		{
			return string.Empty;
		}
	}

	private static string SafeName(object o)
	{
		if (o == null)
		{
			return "<null>";
		}
		try
		{
			Component val = (Component)((o is Component) ? o : null);
			if (val != null && (Object)(object)val.gameObject != (Object)null)
			{
				return ((Object)val.gameObject).name ?? o.GetType().Name;
			}
		}
		catch
		{
		}
		try
		{
			return o.GetType().Name;
		}
		catch
		{
			return "<type?>";
		}
	}

	private static int SafeId(object o)
	{
		if (o == null)
		{
			return 0;
		}
		try
		{
			Object val = (Object)((o is Object) ? o : null);
			if (val != null)
			{
				return val.GetInstanceID();
			}
		}
		catch
		{
		}
		return 0;
	}

	private static int SafeCell(object o)
	{
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			Component val = (Component)((o is Component) ? o : null);
			if (val != null)
			{
				return Grid.PosToCell(val.transform.position);
			}
		}
		catch
		{
		}
		return Grid.InvalidCell;
	}

	private static string TryGetStateString(object obj)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			MethodInfo method = obj.GetType().GetMethod("GetState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method != null && method.GetParameters().Length == 0)
			{
				object obj2 = method.Invoke(obj, null);
				if (obj2 != null)
				{
					return obj2.ToString();
				}
			}
		}
		catch
		{
		}
		try
		{
			object obj4 = ReflectionUtil.GetField<object>(obj, "smi") ?? ReflectionUtil.GetField<object>(obj, "SMI") ?? ReflectionUtil.GetProperty<object>(obj, "smi") ?? ReflectionUtil.GetProperty<object>(obj, "SMI");
			if (obj4 != null)
			{
				MethodInfo method2 = obj4.GetType().GetMethod("GetCurrentState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (method2 != null && method2.GetParameters().Length == 0)
				{
					object obj5 = method2.Invoke(obj4, null);
					if (obj5 != null)
					{
						return obj5.ToString();
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void TryAppendBool(StringBuilder sb, object obj, string propName, string fieldName)
	{
		try
		{
			bool? flag = null;
			PropertyInfo property = obj.GetType().GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0)
			{
				flag = (bool)property.GetValue(obj);
			}
			if (!flag.HasValue)
			{
				FieldInfo field = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field != null && field.FieldType == typeof(bool))
				{
					flag = (bool)field.GetValue(obj);
				}
			}
			if (flag.HasValue)
			{
				sb.Append(" ").Append(propName).Append("=")
					.Append(flag.Value ? "1" : "0");
			}
		}
		catch
		{
		}
	}
}
