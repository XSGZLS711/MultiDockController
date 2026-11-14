using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// 侧边栏行上的小装饰（#65）：勾选框、折叠箭头、分组标题的底色。
    /// 图用的是原版界面里现成的（经 PLib 的 PUITuning.Images 按名字取：勾选框边框、对勾、半选、向下 / 向右箭头），
    /// 搭法照 PLib 的 PCheckBox：白底 + 深色边框 + 深色对勾，和 mod 设置界面里的勾选框是同一套。
    /// 行是复用的，所以每次填行都要把这三样重新设一遍（不用的隐藏）。
    /// </summary>
    internal static class RowDecor
    {
        public enum Check
        {
            None,
            Empty,
            Checked,
            /// <summary>整颗星球里只勾了一部分。</summary>
            Partial,
        }

        public enum Arrow
        {
            None,
            Right,
            Down,
        }

        /// <summary>对勾 16，四周各留 2（PCheckBox 的默认尺寸）。</summary>
        private const float MarkSize = 16f;
        public const float CheckSize = 20f;
        public const float ArrowSize = 16f;
        /// <summary>勾选框占掉的宽度（含间距），算文字宽度时要扣。</summary>
        public const float CheckChrome = 26f;
        public const float ArrowChrome = 22f;

        private const string CheckName = "MDC_Check";
        private const string BorderName = "Border";
        private const string MarkName = "Mark";
        private const string ArrowName = "MDC_Arrow";
        private const string ShadeName = "MDC_Shade";

        /// <summary>原版界面的深蓝灰。</summary>
        private static readonly Color Ink = new Color32(62, 67, 87, 255);
        private static readonly Color ShadeColor = new Color(0.24f, 0.26f, 0.34f, 0.13f);

        /// <summary>给一行设装饰。checkClickable 为 true 时勾选框自己能点（回调用 SetCheckClick 设），点它不会触发这一行本身的点击。</summary>
        public static void Apply(GameObject row, Check check, bool checkClickable, Arrow arrow, bool shade)
        {
            Transform line = Line(row);
            if (line == null)
            {
                return;
            }

            Image box = FindOrAdd(line, CheckName, CheckSize, check != Check.None);
            if (box != null && check != Check.None)
            {
                box.transform.SetSiblingIndex(0);
                box.raycastTarget = checkClickable;
                Image mark = EnsureCheckParts(box);
                bool marked = check != Check.Empty;
                if (mark.gameObject.activeSelf != marked)
                {
                    mark.gameObject.SetActive(marked);
                }
                if (marked)
                {
                    mark.sprite = check == Check.Checked ? PUITuning.Images.Checked : PUITuning.Images.Partial;
                }
                Button button = box.GetComponent<Button>();
                if (checkClickable && button == null)
                {
                    button = box.gameObject.AddComponent<Button>();
                    button.transition = Selectable.Transition.None;
                }
                if (button != null)
                {
                    button.enabled = checkClickable;
                }
            }

            Image tip = FindOrAdd(line, ArrowName, ArrowSize, arrow != Arrow.None);
            if (tip != null && arrow != Arrow.None)
            {
                tip.transform.SetAsLastSibling();
                tip.sprite = arrow == Arrow.Down ? PUITuning.Images.Contract : PUITuning.Images.Expand;
                tip.color = Ink;
                tip.preserveAspect = true;
                tip.raycastTarget = false;
            }

            Transform shadeT = row.transform.Find(ShadeName);
            if (shadeT == null && shade)
            {
                GameObject go = new GameObject(ShadeName, typeof(RectTransform));
                go.transform.SetParent(row.transform, false);
                Stretch((RectTransform)go.transform);
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                Image image = go.AddComponent<Image>();
                image.color = ShadeColor;
                image.raycastTarget = false;
                go.transform.SetAsFirstSibling();
                shadeT = go.transform;
            }
            if (shadeT != null && shadeT.gameObject.activeSelf != shade)
            {
                shadeT.gameObject.SetActive(shade);
            }
        }

        /// <summary>换勾选框的点击回调（不动样子）。行不带能点的勾选框时什么都不做。</summary>
        public static void SetCheckClick(GameObject row, System.Action onClick)
        {
            Transform line = Line(row);
            Transform box = line != null ? line.Find(CheckName) : null;
            Button button = box != null ? box.GetComponent<Button>() : null;
            if (button == null)
            {
                return;
            }
            button.onClick.RemoveAllListeners();
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }
        }

        /// <summary>行里放图标和文字的那一排。</summary>
        private static Transform Line(GameObject row)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            Image icon = refs != null ? refs.GetReference<Image>("icon") : null;
            return icon != null ? icon.transform.parent : null;
        }

        /// <summary>勾选框三层：白底（box 自己）、边框、对勾。返回对勾那张图。</summary>
        private static Image EnsureCheckParts(Image box)
        {
            box.sprite = null;
            box.color = Color.white;
            Transform markT = box.transform.Find(MarkName);
            if (markT != null)
            {
                return markT.GetComponent<Image>();
            }

            GameObject borderGo = new GameObject(BorderName, typeof(RectTransform));
            borderGo.transform.SetParent(box.transform, false);
            Stretch((RectTransform)borderGo.transform);
            Image border = borderGo.AddComponent<Image>();
            border.sprite = PUITuning.Images.CheckBorder;
            border.type = Image.Type.Sliced;
            border.color = Ink;
            border.raycastTarget = false;

            GameObject markGo = new GameObject(MarkName, typeof(RectTransform));
            markGo.transform.SetParent(box.transform, false);
            ((RectTransform)markGo.transform).sizeDelta = new Vector2(MarkSize, MarkSize);
            Image mark = markGo.AddComponent<Image>();
            mark.preserveAspect = true;
            mark.color = Ink;
            mark.raycastTarget = false;
            return mark;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image FindOrAdd(Transform parent, string name, float size, bool wanted)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                if (!wanted)
                {
                    return null;
                }
                GameObject go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.minWidth = size;
                le.preferredWidth = size;
                le.flexibleWidth = 0f;
                le.minHeight = size;
                le.preferredHeight = size;
                le.flexibleHeight = 0f;
                go.AddComponent<Image>();
                t = go.transform;
            }
            if (t.gameObject.activeSelf != wanted)
            {
                t.gameObject.SetActive(wanted);
            }
            return t.GetComponent<Image>();
        }
    }
}
