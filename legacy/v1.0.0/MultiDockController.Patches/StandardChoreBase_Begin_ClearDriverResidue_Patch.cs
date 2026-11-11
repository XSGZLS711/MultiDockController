using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(StandardChoreBase), "Begin")]
internal static class StandardChoreBase_Begin_ClearDriverResidue_Patch
{
	private static readonly Dictionary<Type, FieldInfo[]> CachedDriverFields = new Dictionary<Type, FieldInfo[]>();

	[HarmonyPriority(800)]
	private static void Prefix(StandardChoreBase __instance, Context context)
	{
		if (__instance == null)
		{
			return;
		}
		try
		{
			FieldInfo[] driverFields = GetDriverFields(((object)__instance).GetType());
			if (driverFields == null || driverFields.Length == 0)
			{
				return;
			}
			bool flag = false;
			foreach (FieldInfo fieldInfo in driverFields)
			{
				if (!(fieldInfo == null))
				{
					object? value = fieldInfo.GetValue(__instance);
					ChoreDriver val = (ChoreDriver)((value is ChoreDriver) ? value : null);
					if ((Object)(object)val != (Object)null)
					{
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				return;
			}
			TryReserveNull(__instance);
			foreach (FieldInfo fieldInfo2 in driverFields)
			{
				if (!(fieldInfo2 == null))
				{
					try
					{
						fieldInfo2.SetValue(__instance, null);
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

	private static FieldInfo[] GetDriverFields(Type t)
	{
		if (t == null)
		{
			return Array.Empty<FieldInfo>();
		}
		lock (CachedDriverFields)
		{
			if (CachedDriverFields.TryGetValue(t, out var value))
			{
				return value;
			}
		}
		List<FieldInfo> list = new List<FieldInfo>(2);
		try
		{
			Type type = t;
			while (type != null && type != typeof(object))
			{
				FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (FieldInfo fieldInfo in fields)
				{
					if (!(fieldInfo == null) && typeof(ChoreDriver).IsAssignableFrom(fieldInfo.FieldType))
					{
						list.Add(fieldInfo);
					}
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		FieldInfo[] array = list.ToArray();
		lock (CachedDriverFields)
		{
			CachedDriverFields[t] = array;
		}
		return array;
	}

	private static void TryReserveNull(object choreObj)
	{
		try
		{
			MethodInfo methodInfo = AccessTools.Method(choreObj.GetType(), "Reserve", new Type[1] { typeof(ChoreDriver) }, (Type[])null) ?? AccessTools.Method(typeof(Chore), "Reserve", new Type[1] { typeof(ChoreDriver) }, (Type[])null);
			if (methodInfo != null)
			{
				methodInfo.Invoke(choreObj, new object[1]);
			}
		}
		catch
		{
		}
	}
}
