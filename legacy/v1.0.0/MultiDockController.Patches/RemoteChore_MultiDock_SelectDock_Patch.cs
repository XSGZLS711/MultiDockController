using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(RemoteChore))]
internal static class RemoteChore_MultiDock_SelectDock_Patch
{
	private sealed class DockBinding
	{
		public RemoteWorkTerminal terminal;

		public int dockCell;

		public int rrIndex;
	}

	private static class TerminalDockRefUtil
	{
		private static readonly FieldInfo DockField = AccessTools.Field(typeof(RemoteWorkTerminal), "dock");

		public static object GetDockRefObject(RemoteWorkTerminal terminal)
		{
			if ((Object)(object)terminal == (Object)null || DockField == null)
			{
				return null;
			}
			try
			{
				return DockField.GetValue(terminal);
			}
			catch
			{
				return null;
			}
		}

		public static void RestoreDockRefObject(RemoteWorkTerminal terminal, object original)
		{
			if ((Object)(object)terminal == (Object)null || DockField == null)
			{
				return;
			}
			try
			{
				DockField.SetValue(terminal, original);
			}
			catch
			{
			}
		}

		public static void SetDockSilently(RemoteWorkTerminal terminal, RemoteWorkerDock dock)
		{
			if ((Object)(object)terminal == (Object)null || DockField == null)
			{
				return;
			}
			try
			{
				DockField.SetValue(terminal, new Ref<RemoteWorkerDock>(dock));
			}
			catch
			{
			}
		}
	}

	private const string RRIndexFieldName = "roundRobinIndex";

	private const string SubchorePrecondId = "RemoteChorePreconditionsMet";

	private static readonly object MapGate = new object();

	private static readonly ConditionalWeakTable<object, DockBinding> ContextToDock = new ConditionalWeakTable<object, DockBinding>();

	private static readonly FieldInfo DockTerminalField = AccessTools.Field(typeof(RemoteWorkerDock), "terminal");

	private static void Remember(RemoteWorkTerminal terminal, object boxedSubContext, int dockCell, int rrIndex)
	{
		if ((Object)(object)terminal == (Object)null || boxedSubContext == null)
		{
			return;
		}
		lock (MapGate)
		{
			try
			{
				ContextToDock.Remove(boxedSubContext);
			}
			catch
			{
			}
			try
			{
				ContextToDock.Add(boxedSubContext, new DockBinding
				{
					terminal = terminal,
					dockCell = dockCell,
					rrIndex = rrIndex
				});
			}
			catch
			{
			}
		}
	}

	private static bool TryGetBinding(RemoteWorkTerminal terminal, object boxedSubContext, out DockBinding binding)
	{
		binding = null;
		if ((Object)(object)terminal == (Object)null || boxedSubContext == null)
		{
			return false;
		}
		lock (MapGate)
		{
			if (ContextToDock.TryGetValue(boxedSubContext, out var value) && value.terminal == terminal)
			{
				binding = value;
				return true;
			}
		}
		return false;
	}

	private static void Forget(RemoteWorkTerminal terminal, object boxedSubContext)
	{
		if ((Object)(object)terminal == (Object)null || boxedSubContext == null)
		{
			return;
		}
		lock (MapGate)
		{
			if (ContextToDock.TryGetValue(boxedSubContext, out var value) && value.terminal == terminal)
			{
				try
				{
					ContextToDock.Remove(boxedSubContext);
					return;
				}
				catch
				{
					return;
				}
			}
		}
	}

	[HarmonyPatch("CollectChores")]
	[HarmonyPrefix]
	private static bool CollectChores_Prefix(RemoteChore __instance, ChoreConsumerState duplicantState, List<Context> succeeded_contexts, List<Context> incomplete_contexts, List<Context> failed_contexts, bool is_attempting_override)
	{
		//IL_03da: Unknown result type (might be due to invalid IL or missing references)
		//IL_0157: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_0185: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0311: Unknown result type (might be due to invalid IL or missing references)
		//IL_031f: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0365: Unknown result type (might be due to invalid IL or missing references)
		//IL_036a: Unknown result type (might be due to invalid IL or missing references)
		//IL_036d: Unknown result type (might be due to invalid IL or missing references)
		//IL_036f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0371: Unknown result type (might be due to invalid IL or missing references)
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_0394: Unknown result type (might be due to invalid IL or missing references)
		//IL_0237: Unknown result type (might be due to invalid IL or missing references)
		//IL_023c: Unknown result type (might be due to invalid IL or missing references)
		//IL_023f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0241: Unknown result type (might be due to invalid IL or missing references)
		//IL_0243: Unknown result type (might be due to invalid IL or missing references)
		//IL_0257: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Unknown result type (might be due to invalid IL or missing references)
		RemoteWorkTerminal field = ReflectionUtil.GetField<RemoteWorkTerminal>(__instance, "terminal");
		if ((Object)(object)field == (Object)null)
		{
			return true;
		}
		MultiDockControllerComponent component = ((Component)field).GetComponent<MultiDockControllerComponent>();
		if ((Object)(object)component == (Object)null || !component.oneToManyMode || !component.HasAnyDock)
		{
			return true;
		}
		if (TerminalWorkStateUtil.IsTerminalBeingWorked(field))
		{
			return true;
		}
		int num = component.pairedDockCells?.Count ?? 0;
		if (num <= 0)
		{
			return true;
		}
		object dockRefObject = TerminalDockRefUtil.GetDockRefObject(field);
		int rRIndex = GetRRIndex(component, num);
		Context ctx = default(Context);
		for (int i = 0; i < num; i++)
		{
			int num2 = (rRIndex + i) % num;
			int num3 = component.pairedDockCells[num2];
			if (num3 == Grid.InvalidCell)
			{
				continue;
			}
			RemoteWorkerDock val = FindDockByCell(num3, field);
			if ((Object)(object)val == (Object)null)
			{
				continue;
			}
			TerminalDockRefUtil.SetDockSilently(field, val);
			((Context)(ref ctx))._002Ector((Chore)(object)__instance, duplicantState, is_attempting_override, (object)null);
			((Context)(ref ctx)).RunPreconditions();
			if (!((Context)(ref ctx)).IsComplete())
			{
				PooledList<Context, Precondition> val2 = ListPool<Context, Precondition>.Allocate();
				PooledList<Context, Precondition> val3 = ListPool<Context, Precondition>.Allocate();
				PooledList<Context, Precondition> val4 = ListPool<Context, Precondition>.Allocate();
				val.CollectChores(duplicantState, (List<Context>)(object)val2, (List<Context>)(object)val3, (List<Context>)(object)val4, is_attempting_override);
				foreach (Context item6 in (List<Context>)(object)val2)
				{
					Context item = ctx;
					object boxedSubContext = (item.data = item6);
					((Context)(ref item)).SetPriority(item6.chore);
					incomplete_contexts.Add(item);
					Remember(field, boxedSubContext, num3, num2);
				}
				foreach (Context item7 in (List<Context>)(object)val3)
				{
					Context item2 = ctx;
					object boxedSubContext2 = (item2.data = item7);
					((Context)(ref item2)).SetPriority(item7.chore);
					incomplete_contexts.Add(item2);
					Remember(field, boxedSubContext2, num3, num2);
				}
				PointFailedPreconditionToSubchore(ref ctx);
				foreach (Context item8 in (List<Context>)(object)val4)
				{
					Context item3 = ctx;
					object boxedSubContext3 = (item3.data = item8);
					((Context)(ref item3)).SetPriority(item8.chore);
					failed_contexts.Add(item3);
					Remember(field, boxedSubContext3, num3, num2);
				}
				val2.Recycle();
				val3.Recycle();
				val4.Recycle();
			}
			else if (((Context)(ref ctx)).IsSuccess())
			{
				PooledList<Context, Precondition> val5 = ListPool<Context, Precondition>.Allocate();
				PooledList<Context, Precondition> val6 = ListPool<Context, Precondition>.Allocate();
				val.CollectChores(duplicantState, (List<Context>)(object)val5, (List<Context>)null, (List<Context>)(object)val6, is_attempting_override);
				foreach (Context item9 in (List<Context>)(object)val5)
				{
					Context item4 = ctx;
					object boxedSubContext4 = (item4.data = item9);
					((Context)(ref item4)).SetPriority(item9.chore);
					succeeded_contexts.Add(item4);
					Remember(field, boxedSubContext4, num3, num2);
				}
				PointFailedPreconditionToSubchore(ref ctx);
				foreach (Context item10 in (List<Context>)(object)val6)
				{
					Context item5 = ctx;
					object boxedSubContext5 = (item5.data = item10);
					((Context)(ref item5)).SetPriority(item10.chore);
					failed_contexts.Add(item5);
					Remember(field, boxedSubContext5, num3, num2);
				}
				val5.Recycle();
				val6.Recycle();
			}
			else
			{
				failed_contexts.Add(ctx);
			}
		}
		TerminalDockRefUtil.RestoreDockRefObject(field, dockRefObject);
		return false;
	}

	private static void PointFailedPreconditionToSubchore(ref Context ctx)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			List<PreconditionInstance> preconditions = ctx.chore.GetPreconditions();
			ctx.failedPreconditionId = 0;
			while (ctx.failedPreconditionId < preconditions.Count && preconditions[ctx.failedPreconditionId].condition.id != "RemoteChorePreconditionsMet")
			{
				ctx.failedPreconditionId++;
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch("PrepareChore")]
	[HarmonyPrefix]
	private static void PrepareChore_Prefix(RemoteChore __instance, ref Context context)
	{
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		RemoteWorkTerminal field = ReflectionUtil.GetField<RemoteWorkTerminal>(__instance, "terminal");
		if ((Object)(object)field == (Object)null)
		{
			return;
		}
		MultiDockControllerComponent component = ((Component)field).GetComponent<MultiDockControllerComponent>();
		if ((Object)(object)component == (Object)null || !component.oneToManyMode || !component.HasAnyDock || TerminalWorkStateUtil.IsTerminalBeingWorked(field))
		{
			return;
		}
		object data = context.data;
		if (data != null && data is Context val && val.chore != null && TryGetBinding(field, data, out var binding))
		{
			RemoteWorkerDock val2 = FindDockByCell(binding.dockCell, field);
			if (!((Object)(object)val2 == (Object)null))
			{
				TerminalDockRefUtil.SetDockSilently(field, val2);
				SetRRIndex(component, binding.rrIndex);
				Forget(field, data);
			}
		}
	}

	[HarmonyPatch(typeof(RemoteChore), "End", new Type[] { typeof(string) })]
	[HarmonyPrefix]
	private static void End_Prefix(RemoteChore __instance, out (RemoteWorkTerminal terminal, bool sessionActive) __state)
	{
		__state = default((RemoteWorkTerminal, bool));
		if (__instance == null)
		{
			return;
		}
		RemoteWorkTerminal field = ReflectionUtil.GetField<RemoteWorkTerminal>(__instance, "terminal");
		if ((Object)(object)field == (Object)null)
		{
			return;
		}
		bool item = false;
		try
		{
			foreach (RemoteWorkerDock allDock in DockRegistry.GetAllDocks())
			{
				if ((Object)(object)allDock == (Object)null)
				{
					continue;
				}
				try
				{
					if (ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)allDock) != ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)field))
					{
						continue;
					}
				}
				catch
				{
				}
				RemoteWorkTerminal boundTerminal = GetBoundTerminal(allDock);
				if (boundTerminal == field)
				{
					RemoteWorkerSM remoteWorker = allDock.RemoteWorker;
					if ((Object)(object)remoteWorker != (Object)null && remoteWorker.ActivelyControlled)
					{
						item = true;
						break;
					}
				}
			}
		}
		catch
		{
		}
		__state = (terminal: field, sessionActive: item);
	}

	[HarmonyPatch(typeof(RemoteChore), "End", new Type[] { typeof(string) })]
	[HarmonyPostfix]
	private static void End_Postfix(RemoteChore __instance, (RemoteWorkTerminal terminal, bool sessionActive) __state)
	{
		var (val, _) = __state;
		if ((Object)(object)val == (Object)null)
		{
			return;
		}
		MultiDockControllerComponent component = ((Component)val).GetComponent<MultiDockControllerComponent>();
		if ((Object)(object)component == (Object)null || !component.oneToManyMode || !component.HasAnyDock)
		{
			return;
		}
		if (!__state.sessionActive)
		{
			try
			{
				foreach (RemoteWorkerDock allDock in DockRegistry.GetAllDocks())
				{
					if (!((Object)(object)allDock == (Object)null))
					{
						try
						{
							if (ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)allDock) != ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)val))
							{
								continue;
							}
						}
						catch
						{
						}
						RemoteWorkTerminal boundTerminal = GetBoundTerminal(allDock);
						if (boundTerminal == val)
						{
							allDock.StopWorking(val);
						}
					}
				}
				return;
			}
			catch
			{
				return;
			}
		}
		try
		{
			component.AdvanceAfterWork();
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal GetBoundTerminal(RemoteWorkerDock dock)
	{
		try
		{
			object? obj = DockTerminalField?.GetValue(dock);
			return (RemoteWorkTerminal)((obj is RemoteWorkTerminal) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static int GetRRIndex(MultiDockControllerComponent comp, int n)
	{
		try
		{
			FieldInfo fieldInfo = AccessTools.Field(((object)comp).GetType(), "roundRobinIndex");
			if (fieldInfo != null)
			{
				int num = (int)fieldInfo.GetValue(comp);
				if (n > 0)
				{
					num %= n;
					if (num < 0)
					{
						num += n;
					}
				}
				return num;
			}
		}
		catch
		{
		}
		return 0;
	}

	private static void SetRRIndex(MultiDockControllerComponent comp, int rrIndex)
	{
		try
		{
			FieldInfo fieldInfo = AccessTools.Field(((object)comp).GetType(), "roundRobinIndex");
			if (fieldInfo != null)
			{
				fieldInfo.SetValue(comp, rrIndex);
			}
		}
		catch
		{
		}
	}

	private static RemoteWorkerDock FindDockByCell(int cell, RemoteWorkTerminal terminal)
	{
		foreach (RemoteWorkerDock allDock in DockRegistry.GetAllDocks())
		{
			if ((Object)(object)allDock == (Object)null || Grid.PosToCell((KMonoBehaviour)(object)allDock) != cell)
			{
				continue;
			}
			try
			{
				if (ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)allDock) != ClusterUtil.GetMyWorldId((KMonoBehaviour)(object)terminal))
				{
					continue;
				}
			}
			catch
			{
			}
			return allDock;
		}
		return null;
	}
}
