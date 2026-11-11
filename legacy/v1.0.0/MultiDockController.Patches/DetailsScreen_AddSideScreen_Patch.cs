using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
internal static class DetailsScreen_AddSideScreen_Patch
{
	private const string SideScreenName = "MultiDockController";

	private static void Postfix(DetailsScreen __instance)
	{
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0122: Unknown result type (might be due to invalid IL or missing references)
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0129: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Expected O, but got Unknown
		FieldInfo fieldInfo = AccessTools.Field(typeof(DetailsScreen), "sideScreens");
		if (!(fieldInfo.GetValue(__instance) is List<SideScreenRef> list) || list.Any((SideScreenRef r) => r != null && r.name == "MultiDockController"))
		{
			return;
		}
		SideScreenRef val = ((IEnumerable<SideScreenRef>)list).FirstOrDefault((Func<SideScreenRef, bool>)((SideScreenRef r) => r != null && r.screenPrefab is RemoteWorkTerminalSidescreen));
		if (val == null || (Object)(object)val.screenPrefab == (Object)null)
		{
			Debug.LogWarning((object)"[MultiDockController] Vanilla RemoteWorkTerminalSidescreen not found; skip adding custom sidescreen.");
			return;
		}
		list.Remove(val);
		GameObject val2 = Object.Instantiate<GameObject>(((Component)val.screenPrefab).gameObject);
		((Object)val2).name = "MultiDockControllerSideScreenPrefab";
		val2.SetActive(false);
		RemoteWorkTerminalSidescreen component = val2.GetComponent<RemoteWorkTerminalSidescreen>();
		if ((Object)(object)component == (Object)null)
		{
			Debug.LogWarning((object)"[MultiDockController] Cloned prefab has no RemoteWorkTerminalSidescreen; skip.");
			Object.Destroy((Object)(object)val2);
			return;
		}
		list.Add(new SideScreenRef
		{
			name = "MultiDockController",
			screenPrefab = (SideScreenContent)(object)component,
			offset = val.offset,
			tab = (SidescreenTabTypes)0,
			screenInstance = null
		});
		fieldInfo.SetValue(__instance, list);
	}
}
