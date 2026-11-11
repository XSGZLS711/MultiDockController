namespace MultiDockController;

public class RemoteTerminalMultiDockSideScreen : RemoteWorkTerminalSidescreen
{
	public override int GetSideScreenSortOrder()
	{
		return 9999;
	}

	public override string GetTitle()
	{
		return "多端控制器";
	}

	protected override void OnShow(bool show)
	{
		((RemoteWorkTerminalSidescreen)this).OnShow(show);
		if (show)
		{
			Debug.Log((object)"[MultiDockController] RemoteTerminalMultiDockSideScreen shown.");
		}
	}
}
