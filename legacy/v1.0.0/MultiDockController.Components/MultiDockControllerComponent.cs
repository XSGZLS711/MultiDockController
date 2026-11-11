using System.Collections.Generic;
using KSerialization;

namespace MultiDockController.Components;

[SerializationConfig(/*Could not decode attribute arguments.*/)]
public class MultiDockControllerComponent : KMonoBehaviour
{
	[Serialize]
	public bool oneToManyMode = false;

	[Serialize]
	public List<int> pairedDockCells = new List<int>();

	[Serialize]
	private int roundRobinIndex = 0;

	public bool HasAnyDock => pairedDockCells != null && pairedDockCells.Count > 0;

	public int PickDockForNextWork()
	{
		if (!HasAnyDock)
		{
			return Grid.InvalidCell;
		}
		ClampIndex();
		return pairedDockCells[roundRobinIndex];
	}

	public void AdvanceAfterWork()
	{
		if (HasAnyDock)
		{
			roundRobinIndex = (roundRobinIndex + 1) % pairedDockCells.Count;
		}
	}

	public void ClampIndex()
	{
		if (!HasAnyDock)
		{
			roundRobinIndex = 0;
		}
		else if (roundRobinIndex < 0 || roundRobinIndex >= pairedDockCells.Count)
		{
			roundRobinIndex = 0;
		}
	}
}
