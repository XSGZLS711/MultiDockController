using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MultiDockController.Components;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MultiDockController.Patches;

[HarmonyPatch]
internal static class RemoteWorkTerminalSidescreen_AddModeButtons
{
	private sealed class ModeButtonHover : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
	{
		public TextMeshProUGUI label;

		private static readonly Color NormalText = Color.white;

		private static readonly Color HoverText = new Color(1f, 0.92f, 0.6f, 1f);

		private static readonly Color SelectedText = new Color(1f, 0.95f, 0.75f, 1f);

		private bool hovering;

		private bool selected;

		public void SetSelected(bool value)
		{
			selected = value;
			Apply();
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			hovering = true;
			Apply();
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			hovering = false;
			Apply();
		}

		private void OnDisable()
		{
			hovering = false;
			Apply();
		}

		private void Apply()
		{
			//IL_0024: Unknown result type (might be due to invalid IL or missing references)
			//IL_0072: Unknown result type (might be due to invalid IL or missing references)
			//IL_0050: Unknown result type (might be due to invalid IL or missing references)
			if (!((Object)(object)label == (Object)null))
			{
				if (selected)
				{
					((Graphic)label).color = SelectedText;
					((TMP_Text)label).fontStyle = (FontStyles)1;
				}
				else if (hovering)
				{
					((Graphic)label).color = HoverText;
					((TMP_Text)label).fontStyle = (FontStyles)1;
				}
				else
				{
					((Graphic)label).color = NormalText;
					((TMP_Text)label).fontStyle = (FontStyles)0;
				}
			}
		}
	}

	private sealed class ModeButtonsUI : MonoBehaviour
	{
		public bool IsBuilt;

		public GameObject buttonsRow;

		public Button btnOneToOne;

		public Button btnOneToMany;

		public LocText instructionLabel;
	}

	private const string InstructionText = "为这台控制器选择远程作业坞目标。";

	private static readonly Color BtnNormalBg = new Color(0.357f, 0.369f, 0.431f, 1f);

	private static readonly Color BtnActiveBg = new Color(0.6f, 0.63f, 0.74f, 1f);

	private static readonly Color BtnPressedBg = new Color(0.255f, 0.265f, 0.31f, 1f);

	[HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "OnShow")]
	[HarmonyPostfix]
	private static void OnShow_Postfix(RemoteWorkTerminalSidescreen __instance, bool show)
	{
		if (show && !((Object)(object)__instance == (Object)null))
		{
			ModeButtonsUI modeButtonsUI = ((Component)__instance).gameObject.GetComponent<ModeButtonsUI>();
			if ((Object)(object)modeButtonsUI == (Object)null)
			{
				modeButtonsUI = ((Component)__instance).gameObject.AddComponent<ModeButtonsUI>();
			}
			if (!modeButtonsUI.IsBuilt)
			{
				BuildUI(__instance, modeButtonsUI);
			}
			RemoteWorkTerminal targetTerminal = GetTargetTerminal(__instance);
			if ((Object)(object)targetTerminal != (Object)null)
			{
				MultiDockControllerComponent orAddComp = GetOrAddComp(targetTerminal);
				EnsureInstructionLabel(modeButtonsUI);
				UpdateVisual(modeButtonsUI, orAddComp);
			}
		}
	}

	[HarmonyPatch(typeof(RemoteWorkTerminalSidescreen), "SetTarget")]
	[HarmonyPostfix]
	private static void SetTarget_Postfix(RemoteWorkTerminalSidescreen __instance, GameObject target)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		ModeButtonsUI component = ((Component)__instance).gameObject.GetComponent<ModeButtonsUI>();
		if (!((Object)(object)component == (Object)null) && component.IsBuilt)
		{
			RemoteWorkTerminal targetTerminal = GetTargetTerminal(__instance);
			if (!((Object)(object)targetTerminal == (Object)null))
			{
				MultiDockControllerComponent orAddComp = GetOrAddComp(targetTerminal);
				EnsureInstructionLabel(component);
				UpdateVisual(component, orAddComp);
			}
		}
	}

	private static void BuildUI(RemoteWorkTerminalSidescreen ss, ModeButtonsUI ui)
	{
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ba: Expected O, but got Unknown
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d7: Expected O, but got Unknown
		ui.instructionLabel = FindInstructionLabel(ss);
		Transform val = (((Object)(object)ui.instructionLabel != (Object)null) ? ((TMP_Text)ui.instructionLabel).transform.parent : ((KMonoBehaviour)ss).transform);
		GameObject val2 = new GameObject("MultiDock_ModeButtonsRow", new Type[1] { typeof(RectTransform) });
		val2.transform.SetParent(val, false);
		if ((Object)(object)ui.instructionLabel != (Object)null)
		{
			val2.transform.SetSiblingIndex(((TMP_Text)ui.instructionLabel).transform.GetSiblingIndex() + 1);
		}
		RectTransform component = val2.GetComponent<RectTransform>();
		component.anchorMin = new Vector2(0f, 1f);
		component.anchorMax = new Vector2(1f, 1f);
		component.pivot = new Vector2(0.5f, 1f);
		component.sizeDelta = new Vector2(0f, 36f);
		HorizontalLayoutGroup val3 = val2.AddComponent<HorizontalLayoutGroup>();
		((HorizontalOrVerticalLayoutGroup)val3).spacing = 8f;
		((LayoutGroup)val3).childAlignment = (TextAnchor)0;
		((HorizontalOrVerticalLayoutGroup)val3).childForceExpandWidth = true;
		((HorizontalOrVerticalLayoutGroup)val3).childForceExpandHeight = true;
		ContentSizeFitter val4 = val2.AddComponent<ContentSizeFitter>();
		val4.horizontalFit = (FitMode)0;
		val4.verticalFit = (FitMode)2;
		ui.btnOneToOne = CreateModeButton(val2.transform, "一对一");
		ui.btnOneToMany = CreateModeButton(val2.transform, "一对多");
		((UnityEventBase)ui.btnOneToOne.onClick).RemoveAllListeners();
		((UnityEventBase)ui.btnOneToMany.onClick).RemoveAllListeners();
		((UnityEvent)ui.btnOneToOne.onClick).AddListener((UnityAction)delegate
		{
			RemoteWorkTerminal targetTerminal2 = GetTargetTerminal(ss);
			if (!((Object)(object)targetTerminal2 == (Object)null))
			{
				MultiDockControllerComponent orAddComp2 = GetOrAddComp(targetTerminal2);
				SetMode(ss, targetTerminal2, orAddComp2, oneToMany: false);
			}
		});
		((UnityEvent)ui.btnOneToMany.onClick).AddListener((UnityAction)delegate
		{
			RemoteWorkTerminal targetTerminal = GetTargetTerminal(ss);
			if (!((Object)(object)targetTerminal == (Object)null))
			{
				MultiDockControllerComponent orAddComp = GetOrAddComp(targetTerminal);
				SetMode(ss, targetTerminal, orAddComp, oneToMany: true);
			}
		});
		ui.buttonsRow = val2;
		ui.IsBuilt = true;
		EnsureInstructionLabel(ui);
	}

	private static void EnsureInstructionLabel(ModeButtonsUI ui)
	{
		if (!((Object)(object)ui.instructionLabel == (Object)null) && ((TMP_Text)ui.instructionLabel).text != "为这台控制器选择远程作业坞目标。")
		{
			((TMP_Text)ui.instructionLabel).text = "为这台控制器选择远程作业坞目标。";
		}
	}

	private static void SetMode(RemoteWorkTerminalSidescreen ss, RemoteWorkTerminal terminal, MultiDockControllerComponent comp, bool oneToMany)
	{
		if (comp.oneToManyMode == oneToMany)
		{
			ModeButtonsUI component = ((Component)ss).gameObject.GetComponent<ModeButtonsUI>();
			if ((Object)(object)component != (Object)null)
			{
				UpdateVisual(component, comp);
			}
			RefreshSideScreen(ss);
			return;
		}
		comp.oneToManyMode = oneToMany;
		if (!oneToMany)
		{
			int num = Grid.InvalidCell;
			if ((Object)(object)terminal.CurrentDock != (Object)null)
			{
				num = Grid.PosToCell((KMonoBehaviour)(object)terminal.CurrentDock);
			}
			else if (comp.pairedDockCells.Count > 0)
			{
				num = comp.pairedDockCells[0];
			}
			comp.pairedDockCells.Clear();
			if (num != Grid.InvalidCell)
			{
				EnsureDockUnique(terminal, num);
				comp.pairedDockCells.Add(num);
				RemoteWorkerDock futureDock = FindDockByCell(num);
				terminal.FutureDock = futureDock;
			}
			else
			{
				terminal.CurrentDock = null;
				terminal.FutureDock = null;
			}
		}
		else
		{
			if (comp.pairedDockCells.Count == 0 && (Object)(object)terminal.CurrentDock != (Object)null)
			{
				int num2 = Grid.PosToCell((KMonoBehaviour)(object)terminal.CurrentDock);
				if (num2 != Grid.InvalidCell)
				{
					EnsureDockUnique(terminal, num2);
					comp.pairedDockCells.Add(num2);
				}
			}
			comp.ClampIndex();
		}
		ModeButtonsUI component2 = ((Component)ss).gameObject.GetComponent<ModeButtonsUI>();
		if ((Object)(object)component2 != (Object)null)
		{
			UpdateVisual(component2, comp);
		}
		RefreshSideScreen(ss);
	}

	private static void UpdateVisual(ModeButtonsUI ui, MultiDockControllerComponent comp)
	{
		bool flag = (Object)(object)comp != (Object)null && comp.oneToManyMode;
		ApplyModeButtonPalette(ui.btnOneToOne, !flag);
		ApplyModeButtonPalette(ui.btnOneToMany, flag);
		SetButtonSelected(ui.btnOneToOne, !flag);
		SetButtonSelected(ui.btnOneToMany, flag);
	}

	private static void ApplyModeButtonPalette(Button btn, bool selected)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)btn == (Object)null))
		{
			ColorBlock colors = ((Selectable)btn).colors;
			((ColorBlock)(ref colors)).colorMultiplier = 1f;
			((ColorBlock)(ref colors)).fadeDuration = 0.08f;
			((ColorBlock)(ref colors)).normalColor = (selected ? BtnActiveBg : BtnNormalBg);
			((ColorBlock)(ref colors)).highlightedColor = BtnActiveBg;
			((ColorBlock)(ref colors)).selectedColor = BtnActiveBg;
			((ColorBlock)(ref colors)).pressedColor = BtnPressedBg;
			((ColorBlock)(ref colors)).disabledColor = BtnNormalBg;
			((Selectable)btn).colors = colors;
			if ((Object)(object)((Selectable)btn).targetGraphic != (Object)null)
			{
				((Selectable)btn).targetGraphic.color = ((ColorBlock)(ref colors)).normalColor;
			}
		}
	}

	private static void SetButtonSelected(Button btn, bool selected)
	{
		if (!((Object)(object)btn == (Object)null))
		{
			ModeButtonHover component = ((Component)btn).GetComponent<ModeButtonHover>();
			if ((Object)(object)component != (Object)null)
			{
				component.SetSelected(selected);
			}
		}
	}

	private static Button CreateModeButton(Transform parent, string text)
	{
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00db: Expected O, but got Unknown
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_013c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		//IL_0156: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		GameObject val = new GameObject("Btn_" + text, new Type[4]
		{
			typeof(RectTransform),
			typeof(Image),
			typeof(Button),
			typeof(LayoutElement)
		});
		val.transform.SetParent(parent, false);
		LayoutElement component = val.GetComponent<LayoutElement>();
		component.minHeight = 32f;
		component.preferredHeight = 32f;
		component.flexibleWidth = 1f;
		Image component2 = val.GetComponent<Image>();
		((Graphic)component2).color = Color.white;
		Button component3 = val.GetComponent<Button>();
		((Selectable)component3).transition = (Transition)1;
		ApplyModeButtonPalette(component3, selected: false);
		GameObject val2 = new GameObject("Label", new Type[2]
		{
			typeof(RectTransform),
			typeof(TextMeshProUGUI)
		});
		val2.transform.SetParent(val.transform, false);
		TextMeshProUGUI component4 = val2.GetComponent<TextMeshProUGUI>();
		((TMP_Text)component4).text = text;
		((TMP_Text)component4).fontSize = 16f;
		((TMP_Text)component4).alignment = (TextAlignmentOptions)514;
		((Graphic)component4).color = Color.white;
		((Graphic)component4).raycastTarget = false;
		RectTransform rectTransform = ((TMP_Text)component4).rectTransform;
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		rectTransform.offsetMin = Vector2.zero;
		rectTransform.offsetMax = Vector2.zero;
		ModeButtonHover modeButtonHover = val.AddComponent<ModeButtonHover>();
		modeButtonHover.label = component4;
		return component3;
	}

	private static RemoteWorkTerminal GetTargetTerminal(RemoteWorkTerminalSidescreen ss)
	{
		FieldInfo fieldInfo = AccessTools.Field(typeof(RemoteWorkTerminalSidescreen), "targetTerminal");
		return (RemoteWorkTerminal)((fieldInfo != null) ? /*isinst with value type is only supported in some contexts*/: null);
	}

	private static MultiDockControllerComponent GetOrAddComp(RemoteWorkTerminal terminal)
	{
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

	private static void RefreshSideScreen(RemoteWorkTerminalSidescreen ss)
	{
		AccessTools.Method(typeof(RemoteWorkTerminalSidescreen), "RefreshOptions", (Type[])null, (Type[])null)?.Invoke(ss, new object[1]);
	}

	private static LocText FindInstructionLabel(RemoteWorkTerminalSidescreen ss)
	{
		LocText[] componentsInChildren = ((Component)ss).GetComponentsInChildren<LocText>(true);
		return ((IEnumerable<LocText>)componentsInChildren).FirstOrDefault((Func<LocText, bool>)((LocText l) => (Object)(object)l != (Object)null && ((TMP_Text)l).text != null && ((TMP_Text)l).text.Contains("为这台控制器选择")));
	}

	private static void EnsureDockUnique(RemoteWorkTerminal selfTerminal, int dockCell)
	{
		MultiDockControllerComponent[] array = Object.FindObjectsOfType<MultiDockControllerComponent>();
		MultiDockControllerComponent[] array2 = array;
		foreach (MultiDockControllerComponent multiDockControllerComponent in array2)
		{
			if (!((Object)(object)multiDockControllerComponent == (Object)null) && !((Object)(object)((Component)multiDockControllerComponent).gameObject == (Object)(object)((Component)selfTerminal).gameObject) && multiDockControllerComponent.pairedDockCells != null && multiDockControllerComponent.pairedDockCells.Count != 0 && multiDockControllerComponent.pairedDockCells.Contains(dockCell))
			{
				multiDockControllerComponent.pairedDockCells.Remove(dockCell);
				multiDockControllerComponent.ClampIndex();
			}
		}
	}

	private static RemoteWorkerDock FindDockByCell(int cell)
	{
		if (cell == Grid.InvalidCell)
		{
			return null;
		}
		foreach (RemoteWorkerDock allDock in DockRegistry.GetAllDocks())
		{
			if ((Object)(object)allDock == (Object)null || Grid.PosToCell((KMonoBehaviour)(object)allDock) != cell)
			{
				continue;
			}
			return allDock;
		}
		return null;
	}
}
