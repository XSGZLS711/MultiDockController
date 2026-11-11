using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteWorkerDock), "SetNextChore")]
internal static class RemoteWorkerDock_SetNextChore_SafeGuard_Patch
{
	private static bool Prefix(RemoteWorkerDock __instance, RemoteWorkTerminal terminal, Context chore_context)
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a7: Invalid comparison between Unknown and I4
		if ((Object)(object)__instance == (Object)null)
		{
			return true;
		}
		if ((Object)(object)terminal == (Object)null || chore_context.chore == null)
		{
			return false;
		}
		try
		{
			MultiDockControllerComponent component = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)component == (Object)null || !component.oneToManyMode)
			{
				return true;
			}
		}
		catch
		{
			return true;
		}
		try
		{
			Chore chore = chore_context.chore;
			RemoteWorkerSM remoteWorker = __instance.RemoteWorker;
			try
			{
				if ((Object)(object)remoteWorker != (Object)null)
				{
					StandardWorker component2 = ((Component)remoteWorker).GetComponent<StandardWorker>();
					if ((Object)(object)component2 != (Object)null && (int)((WorkerBase)component2).GetState() > 0)
					{
						return false;
					}
				}
			}
			catch
			{
				return false;
			}
			try
			{
				if ((Object)(object)remoteWorker != (Object)null && RemoteWorkerCompleteStateUtil.AnyNonIdleComplete((Component)(object)remoteWorker, out var _))
				{
					return false;
				}
			}
			catch
			{
				return false;
			}
			ChoreDriver val = null;
			try
			{
				val = (((Object)(object)remoteWorker != (Object)null) ? ((Component)remoteWorker).GetComponent<ChoreDriver>() : null);
			}
			catch
			{
				val = null;
			}
			ChoreDriver choreDriver = GetChoreDriver(chore);
			if ((Object)(object)choreDriver != (Object)null)
			{
				if ((Object)(object)val == (Object)null || choreDriver != val)
				{
					return false;
				}
				if (SafeHasChore(choreDriver))
				{
					return false;
				}
				TryClearChoreDriver(chore);
				if ((Object)(object)GetChoreDriver(chore) != (Object)null)
				{
					return false;
				}
			}
			if ((Object)(object)val != (Object)null && SafeHasChore(val))
			{
				return false;
			}
		}
		catch
		{
		}
		return true;
	}

	private static bool SafeHasChore(ChoreDriver driver)
	{
		try
		{
			return (Object)(object)driver != (Object)null && driver.HasChore();
		}
		catch
		{
			return true;
		}
	}

	private static ChoreDriver GetChoreDriver(Chore chore)
	{
		if (chore == null)
		{
			return null;
		}
		try
		{
			return chore.driver;
		}
		catch
		{
		}
		try
		{
			object? obj2 = (AccessTools.Field(((object)chore).GetType(), "driver") ?? AccessTools.Field(typeof(Chore), "driver"))?.GetValue(chore);
			return (ChoreDriver)((obj2 is ChoreDriver) ? obj2 : null);
		}
		catch
		{
			return null;
		}
	}

	private static void TryClearChoreDriver(Chore chore)
	{
		if (chore == null)
		{
			return;
		}
		try
		{
			chore.Reserve((ChoreDriver)null);
		}
		catch
		{
		}
		try
		{
			FieldInfo fieldInfo = AccessTools.Field(((object)chore).GetType(), "driver") ?? AccessTools.Field(typeof(Chore), "driver");
			if (fieldInfo != null)
			{
				fieldInfo.SetValue(chore, null);
			}
		}
		catch
		{
		}
	}
}
