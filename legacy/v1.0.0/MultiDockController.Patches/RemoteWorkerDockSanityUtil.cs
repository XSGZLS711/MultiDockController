using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController.Patches;

internal static class RemoteWorkerDockSanityUtil
{
	private static MethodInfo anyNonIdleMi;

	private static bool anyNonIdleMiTried;

	public static bool IsSafeToRelease(RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)dock == (Object)null)
			{
				return false;
			}
			RemoteWorkerSM remoteWorker = dock.RemoteWorker;
			if ((Object)(object)remoteWorker == (Object)null)
			{
				return true;
			}
			try
			{
				ChoreDriver component = ((Component)remoteWorker).GetComponent<ChoreDriver>();
				if ((Object)(object)component != (Object)null && component.HasChore())
				{
					return false;
				}
			}
			catch
			{
				return false;
			}
			if (AnyNonIdleCompleteSafe(((Component)remoteWorker).gameObject))
			{
				return false;
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	public static bool IsAwayFromDock(GameObject workerGo, RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)workerGo == (Object)null || (Object)(object)dock == (Object)null)
			{
				return false;
			}
			int num = Grid.PosToCell(((Component)dock).gameObject);
			int num2 = Grid.PosToCell(workerGo);
			return num != Grid.InvalidCell && num2 != Grid.InvalidCell && num != num2;
		}
		catch
		{
			return false;
		}
	}

	private static bool AnyNonIdleCompleteSafe(GameObject go)
	{
		try
		{
			if ((Object)(object)go == (Object)null)
			{
				return false;
			}
			if (!anyNonIdleMiTried)
			{
				anyNonIdleMiTried = true;
				Type type = AccessTools.TypeByName("MultiDockController.Utils.RemoteWorkerCompleteStateUtil") ?? AccessTools.TypeByName("MultiDockController.RemoteWorkerCompleteStateUtil") ?? AccessTools.TypeByName("RemoteWorkerCompleteStateUtil");
				if (type != null)
				{
					anyNonIdleMi = AccessTools.Method(type, "AnyNonIdleComplete", (Type[])null, (Type[])null);
				}
			}
			if (anyNonIdleMi == null)
			{
				return false;
			}
			object[] parameters = new object[2] { go, null };
			object obj = anyNonIdleMi.Invoke(null, parameters);
			bool flag = default(bool);
			int num;
			if (obj is bool)
			{
				flag = (bool)obj;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)((uint)num & (flag ? 1u : 0u)) != 0;
		}
		catch
		{
			return false;
		}
	}
}
