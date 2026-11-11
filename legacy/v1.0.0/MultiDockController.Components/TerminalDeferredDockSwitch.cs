using KSerialization;
using MultiDockController.Patches;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Components;

[SerializationConfig(/*Could not decode attribute arguments.*/)]
public sealed class TerminalDeferredDockSwitch : KMonoBehaviour
{
	[Serialize]
	private int pendingDockCell = Grid.InvalidCell;

	[Serialize]
	private bool hasPending = false;

	public bool HasPending => hasPending;

	public int PendingDockCell => pendingDockCell;

	public void SetPendingDock(RemoteWorkerDock dock)
	{
		if ((Object)(object)dock == (Object)null)
		{
			hasPending = true;
			pendingDockCell = Grid.InvalidCell;
			return;
		}
		try
		{
			pendingDockCell = Grid.PosToCell((KMonoBehaviour)(object)dock);
			hasPending = true;
		}
		catch
		{
			pendingDockCell = Grid.InvalidCell;
			hasPending = true;
		}
		try
		{
			if (TraceLog.Enabled)
			{
				TraceLog.Info(string.Format("DeferredDockSwitch:SetPendingDock hasPending={0} cell={1} dock={2}", hasPending, pendingDockCell, ((Object)(object)dock != (Object)null) ? TraceLog.Dock(dock) : "null"), (Object)(object)this);
			}
		}
		catch
		{
		}
	}

	public bool TryApplyPending(RemoteWorkTerminal terminal, bool allowWhenWorked = false)
	{
		try
		{
			if (TraceLog.Enabled)
			{
				TraceLog.Info($"DeferredDockSwitch:TryApplyPending enter allowWhenWorked={(allowWhenWorked ? 1 : 0)} hasPending={(hasPending ? 1 : 0)} pendingCell={pendingDockCell} terminal={TraceLog.Term(terminal)}", (Object)(object)terminal);
			}
		}
		catch
		{
		}
		if (!hasPending || (Object)(object)terminal == (Object)null)
		{
			return false;
		}
		try
		{
			if (TraceLog.Enabled && TerminalWorkStateUtil.IsTerminalBeingWorked(terminal))
			{
				TraceLog.Warn("DeferredDockSwitch:TryApplyPending blocked (terminal Working) terminal=" + TraceLog.Term(terminal), (Object)(object)terminal);
			}
		}
		catch
		{
		}
		if (!allowWhenWorked)
		{
			try
			{
				if (TerminalWorkStateUtil.IsTerminalBeingWorked(terminal))
				{
					return false;
				}
			}
			catch
			{
				return false;
			}
		}
		ApplyOnce(terminal);
		return true;
	}

	private void ApplyOnce(RemoteWorkTerminal terminal)
	{
		try
		{
			if (TraceLog.Enabled)
			{
				TraceLog.Info($"DeferredDockSwitch:ApplyOnce pendingCell={pendingDockCell} terminalBefore={TraceLog.Term(terminal)}", (Object)(object)terminal);
			}
		}
		catch
		{
		}
		try
		{
			if (pendingDockCell == Grid.InvalidCell)
			{
				terminal.CurrentDock = null;
				return;
			}
			RemoteWorkerDock currentDock = DockRegistry.FindDockByCellSafe(pendingDockCell);
			terminal.CurrentDock = currentDock;
			try
			{
				if (TraceLog.Enabled)
				{
					TraceLog.Info("DeferredDockSwitch:ApplyOnce APPLIED terminalAfter=" + TraceLog.Term(terminal), (Object)(object)terminal);
				}
			}
			catch
			{
			}
		}
		catch
		{
		}
		finally
		{
			hasPending = false;
			pendingDockCell = Grid.InvalidCell;
		}
	}

	private void Update()
	{
		if (!hasPending)
		{
			return;
		}
		RemoteWorkTerminal component = ((Component)this).GetComponent<RemoteWorkTerminal>();
		if ((Object)(object)component == (Object)null)
		{
			return;
		}
		try
		{
			if (TerminalWorkStateUtil.IsTerminalBeingWorked(component))
			{
				return;
			}
		}
		catch
		{
			return;
		}
		TryApplyPending(component);
	}
}
