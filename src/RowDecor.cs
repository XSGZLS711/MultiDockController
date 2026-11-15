using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// 侧边栏行上的小装饰（#65）：勾选框、折叠箭头、分组标题的底色。
    /// 图用的是原版界面里现成的（经 PLib 的 PUITuning.Images 按名字取：勾选框边框、对勾、半选、向下 / 向右箭头），
    /// 搭法照 PLib 的 PCheckBox：白底 + 深色边框 + 深色对勾，和 mod 设置界面里的勾选框是同一套。
    /// 行是复用的，所以每次填行都要把这几样重新设一遍（不用的隐藏）。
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
        /// <summary>行右边的图标（状态区的优先级图标）：框的宽高，和它占掉的宽度。</summary>
        public const float BadgeWidth = 26f;
        public const float BadgeHeight = 38f;
        public const float BadgeChrome = 34f;

        private const string CheckName = "MDC_Check";
        private const string BorderName = "Border";
        private const string MarkName = "Mark";
        private const string ArrowName = "MDC_Arrow";
        private const string ShadeName = "MDC_Shade";
        private const string BadgeName = "MDC_Badge";
        private const string DotName = "MDC_Dot";
        private const string IndentName = "MDC_Indent";
        /// <summary>分组里的作业坞往右缩多少，和它占掉的宽度（含间距）。</summary>
        public const float IndentWidth = 10f;
        public const float IndentChrome = 14f;
        private const string DotFillName = "Fill";
        /// <summary>图标角上的小圆点：外面一圈白边，里面是颜色。</summary>
        private const float DotRingSize = 12f;
        private const float DotFillSize = 8f;

        /// <summary>原版界面的深蓝灰。</summary>
        private static readonly Color Ink = new Color32(62, 67, 87, 255);
        private static readonly Color ShadeColor = new Color(0.24f, 0.26f, 0.34f, 0.13f);

        /// <summary>给一行设装饰。这些图都不接鼠标：点击由整行接，点在不在勾选框上用 PointerOnCheck 判断。</summary>
        public static void Apply(GameObject row, Check check, Arrow arrow, bool shade, Sprite badge = null, Color? dot = null, float indent = 0f)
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
                box.raycastTarget = false;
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
            }

            Image tip = FindOrAdd(line, ArrowName, ArrowSize, arrow != Arrow.None);
            if (tip != null && arrow != Arrow.None)
            {
                // 箭头在最左边（原版树形列表的样子）。
                tip.transform.SetSiblingIndex(0);
                tip.sprite = arrow == Arrow.Down ? PUITuning.Images.Contract : PUITuning.Images.Expand;
                tip.color = Ink;
                tip.preserveAspect = true;
                tip.raycastTarget = false;
            }

            // 行最左边的空白（分组里的作业坞往右缩）：一个不画东西的占位，排在最前面。
            Transform gap = line.Find(IndentName);
            if (gap == null && indent > 0f)
            {
                GameObject go = new GameObject(IndentName, typeof(RectTransform));
                go.transform.SetParent(line, false);
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.minWidth = indent;
                le.preferredWidth = indent;
                le.flexibleWidth = 0f;
                gap = go.transform;
            }
            if (gap != null)
            {
                if (gap.gameObject.activeSelf != indent > 0f)
                {
                    gap.gameObject.SetActive(indent > 0f);
                }
                gap.SetSiblingIndex(0);
            }

            // 行最右边的一张图（原样的颜色，按比例缩进框里）。
            Image badgeImage = FindOrAdd(line, BadgeName, BadgeWidth, badge != null, BadgeHeight);
            if (badgeImage != null && badge != null)
            {
                badgeImage.transform.SetAsLastSibling();
                badgeImage.sprite = badge;
                badgeImage.color = Color.white;
                badgeImage.preserveAspect = true;
                badgeImage.raycastTarget = false;
            }

            ApplyDot(row, dot);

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

        /// <summary>图标右下角的小圆点（像头像角上的在线状态点）。挂在图标下面，不参与排版。</summary>
        private static void ApplyDot(GameObject row, Color? dot)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            Image icon = refs != null ? refs.GetReference<Image>("icon") : null;
            if (icon == null)
            {
                return;
            }
            Transform ring = icon.transform.Find(DotName);
            if (ring == null)
            {
                if (!dot.HasValue)
                {
                    return;
                }
                GameObject ringGo = new GameObject(DotName, typeof(RectTransform));
                ringGo.transform.SetParent(icon.transform, false);
                RectTransform rt = (RectTransform)ringGo.transform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(DotRingSize, DotRingSize);
                rt.anchoredPosition = new Vector2(-3f, 3f);
                ringGo.AddComponent<LayoutElement>().ignoreLayout = true;
                Image ringImage = ringGo.AddComponent<Image>();
                ringImage.sprite = Circle();
                ringImage.color = Color.white;
                ringImage.raycastTarget = false;

                GameObject fillGo = new GameObject(DotFillName, typeof(RectTransform));
                fillGo.transform.SetParent(ringGo.transform, false);
                ((RectTransform)fillGo.transform).sizeDelta = new Vector2(DotFillSize, DotFillSize);
                Image fillImage = fillGo.AddComponent<Image>();
                fillImage.sprite = Circle();
                fillImage.raycastTarget = false;
                ring = ringGo.transform;
            }
            if (ring.gameObject.activeSelf != dot.HasValue)
            {
                ring.gameObject.SetActive(dot.HasValue);
            }
            if (dot.HasValue)
            {
                ring.Find(DotFillName).GetComponent<Image>().color = dot.Value;
            }
        }

        private static Sprite circle;

        /// <summary>一个抗锯齿的白色圆（用的时候再上色）。</summary>
        private static Sprite Circle()
        {
            if (circle != null)
            {
                return circle;
            }
            const int n = 32;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[n * n];
            float radius = n / 2f - 1f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f;
                    float dy = y + 0.5f - n / 2f;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            circle.name = "mdc_dot";
            return circle;
        }

        /// <summary>勾选框四周多算这么多像素，好点一些。</summary>
        private const float CheckHitPadding = 6f;

        /// <summary>
        /// 鼠标现在是不是点在这一行的勾选框上。
        /// 不给勾选框单独挂按钮：行上盖着一层接悬停提示的透明图，勾选框排在它下面，自己接不到点击。
        /// </summary>
        public static bool PointerOnCheck(GameObject row)
        {
            Transform line = Line(row);
            Transform box = line != null ? line.Find(CheckName) : null;
            if (box == null || !box.gameObject.activeInHierarchy)
            {
                return false;
            }
            RectTransform rt = (RectTransform)box;
            Canvas canvas = box.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, KInputManager.GetMousePos(), cam, out Vector2 local))
            {
                return false;
            }
            Rect r = rt.rect;
            return local.x >= r.xMin - CheckHitPadding && local.x <= r.xMax + CheckHitPadding
                && local.y >= r.yMin - CheckHitPadding && local.y <= r.yMax + CheckHitPadding;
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

        private static Image FindOrAdd(Transform parent, string name, float size, bool wanted, float height = 0f)
        {
            if (height <= 0f)
            {
                height = size;
            }
            Transform t = parent.Find(name);
            if (t == null)
            {
                if (!wanted)
                {
                    return null;
                }
                GameObject go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                ((RectTransform)go.transform).sizeDelta = new Vector2(size, height);
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.minWidth = size;
                le.preferredWidth = size;
                le.flexibleWidth = 0f;
                le.minHeight = height;
                le.preferredHeight = height;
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
