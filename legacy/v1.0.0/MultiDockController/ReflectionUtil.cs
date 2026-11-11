using System;
using System.Reflection;

namespace MultiDockController;

public static class ReflectionUtil
{
	private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	public static T GetField<T>(object obj, string fieldName)
	{
		if (obj == null || string.IsNullOrEmpty(fieldName))
		{
			return default(T);
		}
		try
		{
			Type type = obj.GetType();
			while (type != null)
			{
				FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field != null)
				{
					return (T)field.GetValue(obj);
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		return default(T);
	}

	public static void SetField<T>(object obj, string fieldName, T value)
	{
		if (obj == null || string.IsNullOrEmpty(fieldName))
		{
			return;
		}
		try
		{
			Type type = obj.GetType();
			while (type != null)
			{
				FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field != null)
				{
					field.SetValue(obj, value);
					break;
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
	}

	public static T GetProperty<T>(object obj, string propName)
	{
		if (obj == null || string.IsNullOrEmpty(propName))
		{
			return default(T);
		}
		try
		{
			Type type = obj.GetType();
			while (type != null)
			{
				PropertyInfo property = type.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (property != null)
				{
					return (T)property.GetValue(obj);
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		return default(T);
	}
}
