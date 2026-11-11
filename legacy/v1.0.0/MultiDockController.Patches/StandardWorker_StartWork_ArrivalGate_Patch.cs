using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch(typeof(StandardWorker), "StartWork")]
internal static class StandardWorker_StartWork_ArrivalGate_Patch
{
	private sealed class StartWorkArrivalRetry : MonoBehaviour
	{
		private StandardWorker worker;

		private StartWorkInfo pendingInfo;

		private int targetCell = Grid.InvalidCell;

		private float armedTime;

		private const float MaxWaitSeconds = 6f;

		private float nextCheckTime;

		private const float CheckInterval = 0.1f;

		private Action beforeReplay;

		private bool loggedOnce;

		public void Arm(StandardWorker w, StartWorkInfo info, int cell, Action beforeReplayHook)
		{
			worker = w;
			pendingInfo = info;
			targetCell = cell;
			beforeReplay = beforeReplayHook;
			armedTime = Time.unscaledTime;
			nextCheckTime = 0f;
			loggedOnce = false;
		}

		private void Update()
		{
			try
			{
				if ((Object)(object)worker == (Object)null || pendingInfo == null || targetCell == Grid.InvalidCell)
				{
					return;
				}
				float unscaledTime = Time.unscaledTime;
				if (!(unscaledTime < nextCheckTime))
				{
					nextCheckTime = unscaledTime + 0.1f;
					int num = Grid.PosToCell(((Component)worker).gameObject);
					if (num == targetCell)
					{
						TryReplayStartWork();
					}
					else if (unscaledTime - armedTime > 6f)
					{
						TryReplayStartWork();
					}
					else if (!loggedOnce)
					{
						loggedOnce = true;
						Debug.Log((object)$"[MultiDockController] StartWork 提前触发：当前 cell={num}，目标 cell={targetCell}，已延迟到位后再开工。");
					}
				}
			}
			catch
			{
			}
		}

		private void TryReplayStartWork()
		{
			try
			{
				if ((Object)(object)worker == (Object)null || pendingInfo == null)
				{
					Clear();
					return;
				}
				if (IsAlreadyWorking(worker))
				{
					Clear();
					return;
				}
				if (beforeReplay != null)
				{
					beforeReplay();
				}
				((WorkerBase)worker).StartWork(pendingInfo);
				if (IsAlreadyWorking(worker))
				{
					Clear();
				}
			}
			catch
			{
			}
		}

		private static bool IsAlreadyWorking(StandardWorker w)
		{
			//IL_0013: Unknown result type (might be due to invalid IL or missing references)
			//IL_0019: Invalid comparison between Unknown and I4
			if ((Object)(object)w == (Object)null)
			{
				return false;
			}
			try
			{
				if ((int)((WorkerBase)w).GetState() > 0)
				{
					return true;
				}
			}
			catch
			{
			}
			try
			{
				ChoreDriver component = ((Component)w).GetComponent<ChoreDriver>();
				if ((Object)(object)component != (Object)null && component.HasChore())
				{
					return true;
				}
			}
			catch
			{
			}
			return false;
		}

		private void Clear()
		{
			worker = null;
			pendingInfo = null;
			targetCell = Grid.InvalidCell;
			beforeReplay = null;
			loggedOnce = false;
		}
	}

	private static readonly HashSet<int> BypassOnce = new HashSet<int>();

	[HarmonyPrefix]
	[HarmonyPriority(600)]
	private static bool Prefix(StandardWorker __instance, StartWorkInfo start_work_info)
	{
		try
		{
			if ((Object)(object)__instance == (Object)null)
			{
				return true;
			}
			if (start_work_info == null)
			{
				return true;
			}
			int instId = ((Object)__instance).GetInstanceID();
			if (BypassOnce.Contains(instId))
			{
				BypassOnce.Remove(instId);
				return true;
			}
			if ((Object)(object)((Component)__instance).GetComponent<RemoteWorkerSM>() == (Object)null)
			{
				return true;
			}
			if (!TryGetTargetCellFromStartWorkInfo(start_work_info, out var targetCell))
			{
				return true;
			}
			int num = Grid.PosToCell(((Component)__instance).gameObject);
			if (num != targetCell)
			{
				StartWorkArrivalRetry startWorkArrivalRetry = ((Component)__instance).gameObject.GetComponent<StartWorkArrivalRetry>();
				if ((Object)(object)startWorkArrivalRetry == (Object)null)
				{
					startWorkArrivalRetry = ((Component)__instance).gameObject.AddComponent<StartWorkArrivalRetry>();
				}
				startWorkArrivalRetry.Arm(__instance, start_work_info, targetCell, delegate
				{
					BypassOnce.Add(instId);
				});
				return false;
			}
			return true;
		}
		catch
		{
			return true;
		}
	}

	private static bool TryGetTargetCellFromStartWorkInfo(object info, out int targetCell)
	{
		targetCell = Grid.InvalidCell;
		if (info == null)
		{
			return false;
		}
		try
		{
			Type type = info.GetType();
			string[] array = new string[7] { "workCell", "targetCell", "destCell", "destinationCell", "navigationCell", "navCell", "cell" };
			string[] array2 = array;
			foreach (string name in array2)
			{
				if (TryReadIntMember(type, info, name, out var value) && IsValidCell(value))
				{
					targetCell = value;
					return true;
				}
			}
			FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (fields != null)
			{
				foreach (FieldInfo fieldInfo in fields)
				{
					if (fieldInfo == null || fieldInfo.FieldType != typeof(int) || string.IsNullOrEmpty(fieldInfo.Name))
					{
						continue;
					}
					string text = fieldInfo.Name.ToLowerInvariant();
					if (text.Contains("cell"))
					{
						int num = (int)fieldInfo.GetValue(info);
						if (IsValidCell(num))
						{
							targetCell = num;
							return true;
						}
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool TryReadIntMember(Type t, object instance, string name, out int value)
	{
		value = 0;
		try
		{
			FieldInfo fieldInfo = AccessTools.Field(t, name);
			if (fieldInfo != null && fieldInfo.FieldType == typeof(int))
			{
				value = (int)fieldInfo.GetValue(instance);
				return true;
			}
			PropertyInfo propertyInfo = AccessTools.Property(t, name);
			if (propertyInfo != null && propertyInfo.PropertyType == typeof(int) && propertyInfo.CanRead)
			{
				value = (int)propertyInfo.GetValue(instance, null);
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool IsValidCell(int cell)
	{
		return cell >= 0;
	}
}
