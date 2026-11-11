using System.Collections.Generic;
using UnityEngine;

namespace MultiDockController;

public static class DockRegistry
{
	private static readonly object Gate = new object();

	private static readonly HashSet<RemoteWorkerDock> Docks = new HashSet<RemoteWorkerDock>();

	public static void Register(RemoteWorkerDock dock)
	{
		if ((Object)(object)dock == (Object)null)
		{
			return;
		}
		lock (Gate)
		{
			Docks.Add(dock);
		}
	}

	public static void Unregister(RemoteWorkerDock dock)
	{
		if ((Object)(object)dock == (Object)null)
		{
			return;
		}
		lock (Gate)
		{
			Docks.Remove(dock);
		}
	}

	public static List<RemoteWorkerDock> GetAllDocks()
	{
		lock (Gate)
		{
			List<RemoteWorkerDock> list = new List<RemoteWorkerDock>(Docks.Count);
			foreach (RemoteWorkerDock dock in Docks)
			{
				if ((Object)(object)dock != (Object)null)
				{
					list.Add(dock);
				}
			}
			return list;
		}
	}

	public static RemoteWorkerDock FindDockByCellSafe(int cell)
	{
		if (cell == Grid.InvalidCell)
		{
			return null;
		}
		List<RemoteWorkerDock> allDocks = GetAllDocks();
		for (int i = 0; i < allDocks.Count; i++)
		{
			RemoteWorkerDock val = allDocks[i];
			if ((Object)(object)val == (Object)null)
			{
				continue;
			}
			try
			{
				if (Grid.PosToCell((KMonoBehaviour)(object)val) == cell)
				{
					return val;
				}
			}
			catch
			{
			}
		}
		return null;
	}
}
