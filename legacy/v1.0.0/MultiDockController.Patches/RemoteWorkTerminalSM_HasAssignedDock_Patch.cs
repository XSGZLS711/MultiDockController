using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(States), "HasAssignedDock")]
internal static class RemoteWorkTerminalSM_HasAssignedDock_Patch
{
	private static bool Prefix(StatesInstance smi, ref bool __result)
	{
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Invalid comparison between Unknown and I4
		try
		{
			RemoteWorkTerminalSM val = ((GenericInstance<States, StatesInstance, RemoteWorkTerminalSM, object>)(object)smi)?.master;
			if ((Object)(object)val == (Object)null)
			{
				return true;
			}
			RemoteWorkTerminal component = ((Component)val).GetComponent<RemoteWorkTerminal>();
			if ((Object)(object)component == (Object)null)
			{
				return true;
			}
			MultiDockControllerComponent component2 = ((Component)component).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)component2 == (Object)null || !component2.oneToManyMode)
			{
				return true;
			}
			bool flag = false;
			try
			{
				WorkerBase worker = ((Workable)component).worker;
				if ((Object)(object)worker != (Object)null)
				{
					flag = (int)worker.GetState() == 1;
				}
			}
			catch
			{
				flag = false;
			}
			__result = component2.HasAnyDock || flag;
			return false;
		}
		catch
		{
			return true;
		}
	}
}
