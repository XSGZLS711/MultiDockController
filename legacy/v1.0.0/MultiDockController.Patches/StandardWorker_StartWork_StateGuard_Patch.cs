using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MultiDockController.Utils;
using UnityEngine;

namespace MultiDockController.Patches;

[HarmonyPatch]
internal static class StandardWorker_StartWork_StateGuard_Patch
{
	[CompilerGenerated]
	private sealed class _003CTargetMethods_003Ed__1 : IEnumerable<MethodBase>, IEnumerable, IEnumerator<MethodBase>, IDisposable, IEnumerator
	{
		private int _003C_003E1__state;

		private MethodBase _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private Type _003Ct_003E5__1;

		private MethodInfo[] _003Cmethods_003E5__2;

		private int _003Ci_003E5__3;

		private MethodInfo _003Cm_003E5__4;

		private ParameterInfo[] _003Cps_003E5__5;

		MethodBase IEnumerator<MethodBase>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CTargetMethods_003Ed__1(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003Ct_003E5__1 = null;
			_003Cmethods_003E5__2 = null;
			_003Cm_003E5__4 = null;
			_003Cps_003E5__5 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			int num = _003C_003E1__state;
			if (num != 0)
			{
				if (num != 1)
				{
					return false;
				}
				_003C_003E1__state = -1;
				goto IL_0108;
			}
			_003C_003E1__state = -1;
			_003Ct_003E5__1 = typeof(StandardWorker);
			_003Cmethods_003E5__2 = _003Ct_003E5__1.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			_003Ci_003E5__3 = 0;
			goto IL_0129;
			IL_0117:
			_003Ci_003E5__3++;
			goto IL_0129;
			IL_0108:
			_003Cm_003E5__4 = null;
			_003Cps_003E5__5 = null;
			goto IL_0117;
			IL_0129:
			if (_003Ci_003E5__3 < _003Cmethods_003E5__2.Length)
			{
				_003Cm_003E5__4 = _003Cmethods_003E5__2[_003Ci_003E5__3];
				if (!(_003Cm_003E5__4 == null) && _003Cm_003E5__4.Name.StartsWith("StartWork", StringComparison.Ordinal))
				{
					_003Cps_003E5__5 = _003Cm_003E5__4.GetParameters();
					if (_003Cps_003E5__5 != null && _003Cps_003E5__5.Length == 1)
					{
						if (_003Cps_003E5__5[0].ParameterType == typeof(StartWorkInfo))
						{
							_003C_003E2__current = _003Cm_003E5__4;
							_003C_003E1__state = 1;
							return true;
						}
						goto IL_0108;
					}
				}
				goto IL_0117;
			}
			return false;
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<MethodBase> IEnumerable<MethodBase>.GetEnumerator()
		{
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				return this;
			}
			return new _003CTargetMethods_003Ed__1(0);
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<MethodBase>)this).GetEnumerator();
		}
	}

	private static readonly Dictionary<int, float> _lastLogTimeByGO = new Dictionary<int, float>();

	[IteratorStateMachine(typeof(_003CTargetMethods_003Ed__1))]
	private static IEnumerable<MethodBase> TargetMethods()
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CTargetMethods_003Ed__1(-2);
	}

	[HarmonyPriority(800)]
	private static bool Prefix(StandardWorker __instance, StartWorkInfo start_work_info)
	{
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Invalid comparison between Unknown and I4
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Invalid comparison between Unknown and I4
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)__instance == (Object)null)
		{
			return true;
		}
		GameObject gameObject = ((Component)__instance).gameObject;
		if ((Object)(object)gameObject == (Object)null)
		{
			return true;
		}
		if (!LooksLikeRemoteWorker(gameObject))
		{
			return true;
		}
		if (start_work_info == null)
		{
			return true;
		}
		bool flag = false;
		string nonIdleStateName;
		string completeTypeName;
		try
		{
			flag = RemoteWorkerCompleteStateUtil.HasNonIdleCompleteOnGO(gameObject, out nonIdleStateName, out completeTypeName);
		}
		catch
		{
			flag = false;
			nonIdleStateName = null;
			completeTypeName = null;
		}
		State val;
		try
		{
			val = ((WorkerBase)__instance).GetState();
		}
		catch
		{
			val = (State)0;
		}
		if (flag)
		{
			ThrottledLog(gameObject, "BlockStartWork: CompleteNotIdle", (nonIdleStateName ?? "Unknown") + " = " + (completeTypeName ?? "Unknown"));
			return false;
		}
		if ((int)val > 0)
		{
			ChoreDriver driver = SafeGetChoreDriver(gameObject);
			if (SafeHasChore(driver))
			{
				ThrottledLog(gameObject, "BlockStartWork: WorkerNotIdle", "State=" + ((object)(State)(ref val)).ToString() + ", driver.HasChore=true");
				return false;
			}
			try
			{
				((WorkerBase)__instance).StopWork();
			}
			catch
			{
			}
			State val2;
			try
			{
				val2 = ((WorkerBase)__instance).GetState();
			}
			catch
			{
				val2 = val;
			}
			if ((int)val2 == 0)
			{
				ThrottledLog(gameObject, "RecoverToIdle: AllowStartWork", "Was=" + ((object)(State)(ref val)).ToString() + ", Now=Idle");
				return true;
			}
			ThrottledLog(gameObject, "BlockStartWork: ResetFailed", "State=" + ((object)(State)(ref val)).ToString() + " -> " + ((object)(State)(ref val2)).ToString());
			return false;
		}
		return true;
	}

	private static ChoreDriver SafeGetChoreDriver(GameObject go)
	{
		try
		{
			return ((Object)(object)go != (Object)null) ? go.GetComponent<ChoreDriver>() : null;
		}
		catch
		{
			return null;
		}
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

	private static bool LooksLikeRemoteWorker(GameObject go)
	{
		try
		{
			Component[] components = go.GetComponents<Component>();
			if (components == null)
			{
				return false;
			}
			foreach (Component val in components)
			{
				if (!((Object)(object)val == (Object)null))
				{
					string name = ((object)val).GetType().Name;
					if (!string.IsNullOrEmpty(name) && name.IndexOf("RemoteWorker", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static void ThrottledLog(GameObject go, string reason, string detail)
	{
		try
		{
			int instanceID = ((Object)go).GetInstanceID();
			float unscaledTime = Time.unscaledTime;
			if (!_lastLogTimeByGO.TryGetValue(instanceID, out var value) || !(unscaledTime - value < 1f))
			{
				_lastLogTimeByGO[instanceID] = unscaledTime;
				Debug.LogWarning((object)("[MultiDockController] " + reason + " @ " + ((Object)go).name + " | " + detail));
			}
		}
		catch
		{
		}
	}
}
