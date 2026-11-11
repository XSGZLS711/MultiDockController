using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController.Patches;

[HarmonyPatch]
internal static class RemoteWorkTerminalSidescreen_MultiSelect
{
	[HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "SetRow")]
	[HarmonyPostfix]
	private static void SetRow_Postfix(RemoteWorkTerminalSidescreen __instance, int idx, string name, Sprite icon, RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)__instance == (Object)null)
			{
				return;
			}
			RemoteWorkTerminal terminal = GetTargetTerminalSafe(__instance);
			if ((Object)(object)terminal == (Object)null)
			{
				return;
			}
			MultiDockControllerComponent comp = GetOrAddCompSafe(terminal);
			if ((Object)(object)comp == (Object)null)
			{
				return;
			}
			GameObject rowGameObjectSafe = GetRowGameObjectSafe(__instance, idx);
			if ((Object)(object)rowGameObjectSafe == (Object)null)
			{
				return;
			}
			MultiToggle component = rowGameObjectSafe.GetComponent<MultiToggle>();
			if ((Object)(object)component == (Object)null)
			{
				return;
			}
			if (comp.oneToManyMode)
			{
				DetachExclusiveToggleGroup(rowGameObjectSafe, component);
			}
			bool isNothingRow = (Object)(object)dock == (Object)null;
			int dockCell = Grid.InvalidCell;
			if (!isNothingRow)
			{
				try
				{
					dockCell = Grid.PosToCell((KMonoBehaviour)(object)dock);
				}
				catch
				{
					dockCell = Grid.InvalidCell;
				}
			}
			bool flag = SafeIsSelected(terminal, comp, isNothingRow, dockCell, dock);
			try
			{
				component.ChangeState(flag ? 1 : 0);
			}
			catch
			{
			}
			component.onClick = delegate
			{
				try
				{
					HandleClickSafe(__instance, terminal, comp, isNothingRow, dockCell);
				}
				catch
				{
				}
			};
		}
		catch
		{
		}
	}

	private static void HandleClickSafe(RemoteWorkTerminalSidescreen ss, RemoteWorkTerminal terminal, MultiDockControllerComponent comp, bool isNothingRow, int dockCell)
	{
		if ((Object)(object)ss == (Object)null || (Object)(object)terminal == (Object)null || (Object)(object)comp == (Object)null)
		{
			return;
		}
		if (isNothingRow)
		{
			ClearSelection(comp);
			if (!comp.oneToManyMode)
			{
				try
				{
					terminal.CurrentDock = null;
				}
				catch
				{
				}
				try
				{
					terminal.FutureDock = null;
				}
				catch
				{
				}
			}
			else
			{
				try
				{
					terminal.FutureDock = null;
				}
				catch
				{
				}
			}
			RefreshSafe(ss);
			return;
		}
		if (dockCell == Grid.InvalidCell)
		{
			RefreshSafe(ss);
			return;
		}
		RemoteWorkerDock val = FindDockByCellSafe(dockCell);
		if ((Object)(object)val == (Object)null)
		{
			RefreshSafe(ss);
		}
		else if (!comp.oneToManyMode)
		{
			EnsureDockUniqueAndSyncOthersSafe(terminal, dockCell);
			comp.pairedDockCells.Clear();
			comp.pairedDockCells.Add(dockCell);
			try
			{
				terminal.FutureDock = val;
			}
			catch
			{
			}
			comp.ClampIndex();
			RefreshSafe(ss);
		}
		else
		{
			if (comp.pairedDockCells != null && comp.pairedDockCells.Contains(dockCell))
			{
				comp.pairedDockCells.Remove(dockCell);
			}
			else
			{
				EnsureDockUniqueAndSyncOthersSafe(terminal, dockCell);
				comp.pairedDockCells.Add(dockCell);
			}
			comp.ClampIndex();
			RefreshSafe(ss);
		}
	}

	private static void DetachExclusiveToggleGroup(GameObject row, MultiToggle mt)
	{
		try
		{
			try
			{
				Toggle[] componentsInChildren = row.GetComponentsInChildren<Toggle>(true);
				if (componentsInChildren != null)
				{
					for (int i = 0; i < componentsInChildren.Length; i++)
					{
						if ((Object)(object)componentsInChildren[i] != (Object)null)
						{
							componentsInChildren[i].group = null;
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				ToggleGroup[] componentsInChildren2 = row.GetComponentsInChildren<ToggleGroup>(true);
				if (componentsInChildren2 != null)
				{
					for (int j = 0; j < componentsInChildren2.Length; j++)
					{
						if ((Object)(object)componentsInChildren2[j] != (Object)null)
						{
							((Behaviour)componentsInChildren2[j]).enabled = false;
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				Type type = ((object)mt).GetType();
				FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (FieldInfo fieldInfo in fields)
				{
					if (fieldInfo == null)
					{
						continue;
					}
					Type fieldType = fieldInfo.FieldType;
					if (fieldType == null || fieldType.IsValueType || fieldType == typeof(string))
					{
						continue;
					}
					string text = fieldType.Name ?? "";
					string text2 = fieldInfo.Name ?? "";
					if (text.IndexOf("Group", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Group", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						try
						{
							fieldInfo.SetValue(mt, null);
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
		catch
		{
		}
	}

	private static void EnsureDockUniqueAndSyncOthersSafe(RemoteWorkTerminal selfTerminal, int dockCell)
	{
		try
		{
			if ((Object)(object)selfTerminal == (Object)null)
			{
				return;
			}
			MultiDockControllerComponent[] array = Object.FindObjectsOfType<MultiDockControllerComponent>();
			if (array == null)
			{
				return;
			}
			MultiDockControllerComponent[] array2 = array;
			foreach (MultiDockControllerComponent multiDockControllerComponent in array2)
			{
				if ((Object)(object)multiDockControllerComponent == (Object)null || (Object)(object)((Component)multiDockControllerComponent).gameObject == (Object)(object)((Component)selfTerminal).gameObject || multiDockControllerComponent.pairedDockCells == null || multiDockControllerComponent.pairedDockCells.Count == 0 || !multiDockControllerComponent.pairedDockCells.Contains(dockCell))
				{
					continue;
				}
				multiDockControllerComponent.pairedDockCells.Remove(dockCell);
				multiDockControllerComponent.ClampIndex();
				try
				{
					RemoteWorkTerminal component = ((Component)multiDockControllerComponent).GetComponent<RemoteWorkTerminal>();
					if ((Object)(object)component != (Object)null)
					{
						SyncTerminalDockWithSelection(component, multiDockControllerComponent);
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}

	private static void SyncTerminalDockWithSelection(RemoteWorkTerminal terminal, MultiDockControllerComponent comp)
	{
		try
		{
			if ((Object)(object)terminal == (Object)null || (Object)(object)comp == (Object)null)
			{
				return;
			}
			if (comp.pairedDockCells == null || comp.pairedDockCells.Count == 0)
			{
				SetTerminalDockSafe(terminal, null);
				try
				{
					terminal.FutureDock = null;
					return;
				}
				catch
				{
					return;
				}
			}
			RemoteWorkerDock val = null;
			int num = Grid.InvalidCell;
			try
			{
				val = terminal.CurrentDock;
			}
			catch
			{
				val = null;
			}
			if ((Object)(object)val != (Object)null)
			{
				try
				{
					num = Grid.PosToCell((KMonoBehaviour)(object)val);
				}
				catch
				{
					num = Grid.InvalidCell;
				}
			}
			if ((Object)(object)val != (Object)null && num != Grid.InvalidCell && comp.pairedDockCells.Contains(num))
			{
				return;
			}
			RemoteWorkerDock val2 = null;
			for (int i = 0; i < comp.pairedDockCells.Count; i++)
			{
				int num2 = comp.pairedDockCells[i];
				if (num2 != Grid.InvalidCell)
				{
					val2 = FindDockByCellSafe(num2);
					if ((Object)(object)val2 != (Object)null)
					{
						break;
					}
				}
			}
			SetTerminalDockSafe(terminal, val2);
			try
			{
				terminal.FutureDock = val2;
			}
			catch
			{
			}
		}
		catch
		{
		}
	}

	private static void SetTerminalDockSafe(RemoteWorkTerminal terminal, RemoteWorkerDock target)
	{
		if ((Object)(object)terminal == (Object)null)
		{
			return;
		}
		if (TerminalWorkStateUtil.IsTerminalBeingWorked(terminal))
		{
			try
			{
				TerminalDeferredDockSwitch terminalDeferredDockSwitch = ((Component)terminal).GetComponent<TerminalDeferredDockSwitch>();
				if ((Object)(object)terminalDeferredDockSwitch == (Object)null)
				{
					terminalDeferredDockSwitch = ((Component)terminal).gameObject.AddComponent<TerminalDeferredDockSwitch>();
				}
				terminalDeferredDockSwitch.SetPendingDock(target);
				return;
			}
			catch
			{
				return;
			}
		}
		try
		{
			terminal.CurrentDock = target;
		}
		catch
		{
		}
	}

	private static void ClearSelection(MultiDockControllerComponent comp)
	{
		if (!((Object)(object)comp == (Object)null))
		{
			if (comp.pairedDockCells == null)
			{
				comp.pairedDockCells = new List<int>();
			}
			comp.pairedDockCells.Clear();
			comp.ClampIndex();
		}
	}

	private static bool SafeIsSelected(RemoteWorkTerminal terminal, MultiDockControllerComponent comp, bool isNothingRow, int dockCell, RemoteWorkerDock dock)
	{
		try
		{
			if ((Object)(object)terminal == (Object)null || (Object)(object)comp == (Object)null)
			{
				return false;
			}
			if (!comp.oneToManyMode)
			{
				return (Object)(object)terminal.FutureDock == (Object)(object)dock;
			}
			if (isNothingRow)
			{
				return comp.pairedDockCells == null || comp.pairedDockCells.Count == 0;
			}
			return dockCell != Grid.InvalidCell && comp.pairedDockCells != null && comp.pairedDockCells.Contains(dockCell);
		}
		catch
		{
			return false;
		}
	}

	private static void RefreshSafe(RemoteWorkTerminalSidescreen ss)
	{
		try
		{
			AccessTools.Method(typeof(RemoteWorkTerminalSidescreen), "RefreshOptions", (Type[])null, (Type[])null)?.Invoke(ss, new object[1]);
		}
		catch
		{
		}
	}

	private static RemoteWorkTerminal GetTargetTerminalSafe(RemoteWorkTerminalSidescreen ss)
	{
		try
		{
			FieldInfo fieldInfo = AccessTools.Field(typeof(RemoteWorkTerminalSidescreen), "targetTerminal");
			return (RemoteWorkTerminal)((fieldInfo != null) ? /*isinst with value type is only supported in some contexts*/: null);
		}
		catch
		{
			return null;
		}
	}

	private static MultiDockControllerComponent GetOrAddCompSafe(RemoteWorkTerminal terminal)
	{
		try
		{
			if ((Object)(object)terminal == (Object)null)
			{
				return null;
			}
			MultiDockControllerComponent multiDockControllerComponent = ((Component)terminal).GetComponent<MultiDockControllerComponent>();
			if ((Object)(object)multiDockControllerComponent == (Object)null)
			{
				multiDockControllerComponent = ((Component)terminal).gameObject.AddComponent<MultiDockControllerComponent>();
			}
			if (multiDockControllerComponent.pairedDockCells == null)
			{
				multiDockControllerComponent.pairedDockCells = new List<int>();
			}
			return multiDockControllerComponent;
		}
		catch
		{
			return null;
		}
	}

	private static GameObject GetRowGameObjectSafe(RemoteWorkTerminalSidescreen ss, int idx)
	{
		try
		{
			RectTransform val = null;
			try
			{
				val = ss.rowContainer;
			}
			catch
			{
				FieldInfo fieldInfo = AccessTools.Field(typeof(RemoteWorkTerminalSidescreen), "rowContainer");
				val = (RectTransform)((fieldInfo != null) ? /*isinst with value type is only supported in some contexts*/: null);
			}
			if ((Object)(object)val == (Object)null)
			{
				return null;
			}
			if (idx < 0 || idx >= ((Transform)val).childCount)
			{
				return null;
			}
			Transform child = ((Transform)val).GetChild(idx);
			if ((Object)(object)child == (Object)null)
			{
				return null;
			}
			return ((Component)child).gameObject;
		}
		catch
		{
			return null;
		}
	}

	private static RemoteWorkerDock FindDockByCellSafe(int cell)
	{
		try
		{
			foreach (RemoteWorkerDock allDock in DockRegistry.GetAllDocks())
			{
				if (!((Object)(object)allDock == (Object)null))
				{
					int invalidCell = Grid.InvalidCell;
					try
					{
						invalidCell = Grid.PosToCell((KMonoBehaviour)(object)allDock);
					}
					catch
					{
						invalidCell = Grid.InvalidCell;
					}
					if (invalidCell == cell)
					{
						return allDock;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}
}
