using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace MultiDockController.Utils;

internal static class RemoteWorkerCompleteStateUtil
{
	private sealed class ReferenceComparer : IEqualityComparer<object>
	{
		public static readonly ReferenceComparer Instance = new ReferenceComparer();

		public new bool Equals(object x, object y)
		{
			return x == y;
		}

		public int GetHashCode(object obj)
		{
			return (obj != null) ? RuntimeHelpers.GetHashCode(obj) : 0;
		}
	}

	private const int MaxDepth = 3;

	private static readonly List<object> Candidates = new List<object>(256);

	private static readonly HashSet<object> Seen = new HashSet<object>(ReferenceComparer.Instance);

	public static bool HasNonIdleComplete(Component root, out string nonIdleStateName, out string completeTypeName)
	{
		nonIdleStateName = null;
		completeTypeName = null;
		if ((Object)(object)root == (Object)null)
		{
			return false;
		}
		if (root != null && (Object)(object)root == (Object)null)
		{
			return false;
		}
		try
		{
			try
			{
				RemoteWorker val = (RemoteWorker)(object)((root is RemoteWorker) ? root : null);
				if (val != null && TryGetNonIdleFromNamedCompleteMembers(val, out nonIdleStateName, out completeTypeName))
				{
					return true;
				}
			}
			catch
			{
			}
			Candidates.Clear();
			Seen.Clear();
			Collect(root, 0);
			try
			{
				GameObject gameObject = root.gameObject;
				if ((Object)(object)gameObject != (Object)null)
				{
					Component[] components = gameObject.GetComponents<Component>();
					if (components != null)
					{
						for (int i = 0; i < components.Length; i++)
						{
							Collect(components[i], 1);
						}
					}
				}
			}
			catch
			{
			}
			for (int j = 0; j < Candidates.Count; j++)
			{
				object obj3 = Candidates[j];
				if (obj3 != null && TryGetStateName(obj3, out var stateName) && !IsIdleStateName(stateName))
				{
					nonIdleStateName = stateName;
					completeTypeName = obj3.GetType().FullName;
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	public static bool HasNonIdleComplete(Component root, out string nonIdleStateName)
	{
		string completeTypeName;
		return HasNonIdleComplete(root, out nonIdleStateName, out completeTypeName);
	}

	public static bool HasNonIdleComplete(GameObject go, out string nonIdleStateName, out string completeTypeName)
	{
		nonIdleStateName = null;
		completeTypeName = null;
		if ((Object)(object)go == (Object)null)
		{
			return false;
		}
		try
		{
			RemoteWorker component = go.GetComponent<RemoteWorker>();
			if ((Object)(object)component != (Object)null)
			{
				return HasNonIdleComplete((Component)(object)component, out nonIdleStateName, out completeTypeName);
			}
		}
		catch
		{
		}
		try
		{
			Component component2 = go.GetComponent<Component>();
			if ((Object)(object)component2 != (Object)null)
			{
				return HasNonIdleComplete(component2, out nonIdleStateName, out completeTypeName);
			}
		}
		catch
		{
		}
		return false;
	}

	public static bool HasNonIdleComplete(GameObject go, out string nonIdleStateName)
	{
		string completeTypeName;
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(Component root)
	{
		string nonIdleStateName;
		string completeTypeName;
		return HasNonIdleComplete(root, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(Component root, out string nonIdleStateName)
	{
		string completeTypeName;
		return HasNonIdleComplete(root, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(Component root, out string nonIdleStateName, out string completeTypeName)
	{
		return HasNonIdleComplete(root, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(GameObject go)
	{
		string nonIdleStateName;
		string completeTypeName;
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(GameObject go, out string nonIdleStateName)
	{
		string completeTypeName;
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool AnyNonIdleComplete(GameObject go, out string nonIdleStateName, out string completeTypeName)
	{
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool HasNonIdleCompleteOnGO(GameObject go)
	{
		string nonIdleStateName;
		string completeTypeName;
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool HasNonIdleCompleteOnGO(GameObject go, out string nonIdleStateName)
	{
		string completeTypeName;
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	public static bool HasNonIdleCompleteOnGO(GameObject go, out string nonIdleStateName, out string completeTypeName)
	{
		return HasNonIdleComplete(go, out nonIdleStateName, out completeTypeName);
	}

	private static bool TryGetNonIdleFromNamedCompleteMembers(RemoteWorker rw, out string nonIdleStateName, out string completeTypeName)
	{
		nonIdleStateName = null;
		completeTypeName = null;
		if ((Object)(object)rw == (Object)null)
		{
			return false;
		}
		if (rw != null && (Object)(object)rw == (Object)null)
		{
			return false;
		}
		try
		{
			Type type = ((object)rw).GetType();
			while (type != null)
			{
				FieldInfo[] array = null;
				try
				{
					array = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				catch
				{
					array = null;
				}
				if (array != null)
				{
					foreach (FieldInfo fieldInfo in array)
					{
						if (fieldInfo == null)
						{
							continue;
						}
						string name = fieldInfo.Name ?? string.Empty;
						if (!LooksLikeCompleteMemberName(name))
						{
							continue;
						}
						object obj2 = null;
						try
						{
							obj2 = fieldInfo.GetValue(rw);
						}
						catch
						{
							obj2 = null;
						}
						if (obj2 != null)
						{
							Object val = (Object)((obj2 is Object) ? obj2 : null);
							if ((val == null || !(val == (Object)null)) && TryGetStateName(obj2, out var stateName) && !IsIdleStateName(stateName))
							{
								nonIdleStateName = stateName;
								completeTypeName = obj2.GetType().FullName;
								return true;
							}
						}
					}
				}
				PropertyInfo[] array2 = null;
				try
				{
					array2 = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				catch
				{
					array2 = null;
				}
				if (array2 != null)
				{
					foreach (PropertyInfo propertyInfo in array2)
					{
						if (propertyInfo == null || !propertyInfo.CanRead || propertyInfo.GetIndexParameters().Length != 0)
						{
							continue;
						}
						string name2 = propertyInfo.Name ?? string.Empty;
						if (!LooksLikeCompleteMemberName(name2))
						{
							continue;
						}
						object obj5 = null;
						try
						{
							obj5 = propertyInfo.GetValue(rw, null);
						}
						catch
						{
							obj5 = null;
						}
						if (obj5 != null)
						{
							Object val2 = (Object)((obj5 is Object) ? obj5 : null);
							if ((val2 == null || !(val2 == (Object)null)) && TryGetStateName(obj5, out var stateName2) && !IsIdleStateName(stateName2))
							{
								nonIdleStateName = stateName2;
								completeTypeName = obj5.GetType().FullName;
								return true;
							}
						}
					}
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool LooksLikeCompleteMemberName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		return name.IndexOf("Complete", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static void Collect(object node, int depth)
	{
		if (node == null || depth > 3)
		{
			return;
		}
		Object val = (Object)((node is Object) ? node : null);
		if ((val != null && val == (Object)null) || !Seen.Add(node))
		{
			return;
		}
		Type type = null;
		try
		{
			type = node.GetType();
		}
		catch
		{
			type = null;
		}
		if (type == null || type.IsPrimitive || type.IsEnum || type == typeof(string))
		{
			return;
		}
		if (LooksLikeSmi(node))
		{
			Candidates.Add(node);
		}
		if (!LooksLikeRelevantContainerType(type))
		{
			return;
		}
		FieldInfo[] array = null;
		try
		{
			array = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}
		catch
		{
			array = null;
		}
		if (array != null)
		{
			foreach (FieldInfo fieldInfo in array)
			{
				if (!(fieldInfo == null))
				{
					object obj3 = null;
					try
					{
						obj3 = fieldInfo.GetValue(node);
					}
					catch
					{
						obj3 = null;
					}
					if (obj3 != null)
					{
						CollectChild(obj3, depth + 1);
					}
				}
			}
		}
		PropertyInfo[] array2 = null;
		try
		{
			array2 = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}
		catch
		{
			array2 = null;
		}
		if (array2 == null)
		{
			return;
		}
		foreach (PropertyInfo propertyInfo in array2)
		{
			if (propertyInfo == null || !propertyInfo.CanRead)
			{
				continue;
			}
			ParameterInfo[] array3 = null;
			try
			{
				array3 = propertyInfo.GetIndexParameters();
			}
			catch
			{
				array3 = null;
			}
			if (array3 == null || array3.Length == 0)
			{
				object obj7 = null;
				try
				{
					obj7 = propertyInfo.GetValue(node, null);
				}
				catch
				{
					obj7 = null;
				}
				if (obj7 != null)
				{
					CollectChild(obj7, depth + 1);
				}
			}
		}
	}

	private static void CollectChild(object v, int depth)
	{
		if (v == null)
		{
			return;
		}
		Object val = (Object)((v is Object) ? v : null);
		if (val != null && val == (Object)null)
		{
			return;
		}
		if (v is IEnumerable enumerable && !(v is string))
		{
			int num = 0;
			{
				foreach (object item in enumerable)
				{
					if (item != null)
					{
						Collect(item, depth);
						if (++num >= 16)
						{
							break;
						}
					}
				}
				return;
			}
		}
		Collect(v, depth);
	}

	private static bool LooksLikeRelevantContainerType(Type t)
	{
		string text = t.Namespace ?? string.Empty;
		if (text.StartsWith("UnityEngine", StringComparison.Ordinal))
		{
			return true;
		}
		if (text.StartsWith("Klei", StringComparison.Ordinal))
		{
			return true;
		}
		string text2 = t.FullName ?? t.Name ?? string.Empty;
		if (text2.IndexOf("StateMachine", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		if (text2.IndexOf("StatesInstance", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		if (text2.IndexOf("Worker", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		if (text2.IndexOf("Remote", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		return false;
	}

	private static bool LooksLikeSmi(object obj)
	{
		try
		{
			Type type = obj.GetType();
			if (type == null)
			{
				return false;
			}
			if (type.GetField("state", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null)
			{
				return true;
			}
			PropertyInfo property = type.GetProperty("state", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanRead)
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool TryGetStateName(object smi, out string stateName)
	{
		stateName = null;
		if (smi == null)
		{
			return false;
		}
		try
		{
			Type type = smi.GetType();
			if (type == null)
			{
				return false;
			}
			object obj = null;
			FieldInfo field = type.GetField("state", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				try
				{
					obj = field.GetValue(smi);
				}
				catch
				{
					obj = null;
				}
			}
			else
			{
				PropertyInfo property = type.GetProperty("state", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (property != null && property.CanRead)
				{
					try
					{
						obj = property.GetValue(smi, null);
					}
					catch
					{
						obj = null;
					}
				}
			}
			if (obj == null)
			{
				return false;
			}
			stateName = obj.ToString();
			return !string.IsNullOrEmpty(stateName);
		}
		catch
		{
			return false;
		}
	}

	private static bool IsIdleStateName(string stateName)
	{
		if (string.IsNullOrEmpty(stateName))
		{
			return true;
		}
		return stateName.Equals("idle", StringComparison.OrdinalIgnoreCase) || stateName.EndsWith(".idle", StringComparison.OrdinalIgnoreCase) || stateName.EndsWith(" idle", StringComparison.OrdinalIgnoreCase) || stateName.IndexOf("idle", StringComparison.OrdinalIgnoreCase) == 0;
	}
}
