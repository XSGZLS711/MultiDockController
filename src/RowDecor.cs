using System;
using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// 侧边栏行上的小装饰（#65）：勾选框、折叠箭头、分组标题的底色。
    /// 图案是用代码画的小贴图（白底深色描边的方框、对勾、横杠、尖角箭头），颜色照原版界面的深蓝灰。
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

        public const float CheckSize = 20f;
        public const float ArrowSize = 14f;
        /// <summary>勾选框占掉的宽度（含间距），算文字宽度时要扣。</summary>
        public const float CheckChrome = 26f;
        public const float ArrowChrome = 20f;

        private const string CheckName = "MDC_Check";
        private const string ArrowName = "MDC_Arrow";
        private const string ShadeName = "MDC_Shade";

        private static readonly Color32 Ink = new Color32(62, 67, 87, 255);
        private static readonly Color32 Paper = new Color32(255, 255, 255, 255);
        private static readonly Color ShadeColor = new Color(0.24f, 0.26f, 0.34f, 0.13f);

        private static Sprite checkEmpty;
        private static Sprite checkOn;
        private static Sprite checkPartial;
        private static Sprite arrowRight;
        private static Sprite arrowDown;

        /// <summary>
        /// 给一行设装饰。onCheckClick 不为空时勾选框自己能点（整颗星球勾选），点它不会触发这一行本身的点击。
        /// </summary>
        public static void Apply(GameObject row, Check check, System.Action onCheckClick, Arrow arrow, bool shade)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            Image icon = refs != null ? refs.GetReference<Image>("icon") : null;
            if (icon == null)
            {
                return;
            }
            Transform line = icon.transform.parent;
            EnsureSprites();

            Image box = FindOrAdd(line, CheckName, CheckSize, check != Check.None);
            if (box != null && check != Check.None)
            {
                box.transform.SetSiblingIndex(0);
                box.sprite = check == Check.Checked ? checkOn : check == Check.Partial ? checkPartial : checkEmpty;
                box.raycastTarget = onCheckClick != null;
                Button button = box.GetComponent<Button>();
                if (onCheckClick != null)
                {
                    if (button == null)
                    {
                        button = box.gameObject.AddComponent<Button>();
                        button.transition = Selectable.Transition.None;
                    }
                    button.enabled = true;
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => onCheckClick());
                }
                else if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    button.enabled = false;
                }
            }

            Image tip = FindOrAdd(line, ArrowName, ArrowSize, arrow != Arrow.None);
            if (tip != null && arrow != Arrow.None)
            {
                tip.transform.SetAsLastSibling();
                tip.sprite = arrow == Arrow.Down ? arrowDown : arrowRight;
                tip.raycastTarget = false;
            }

            Transform shadeT = row.transform.Find(ShadeName);
            if (shadeT == null && shade)
            {
                GameObject go = new GameObject(ShadeName, typeof(RectTransform));
                go.transform.SetParent(row.transform, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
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
                Image image = go.AddComponent<Image>();
                image.preserveAspect = true;
                t = go.transform;
            }
            if (t.gameObject.activeSelf != wanted)
            {
                t.gameObject.SetActive(wanted);
            }
            return t.GetComponent<Image>();
        }

        // ---- 画图 ----

        private const int Tex = 64;

        private static void EnsureSprites()
        {
            if (checkEmpty != null)
            {
                return;
            }
            checkEmpty = Make((x, y) => Box(x, y));
            checkOn = Make((x, y) =>
            {
                Color c = Box(x, y);
                // 对勾：两段线。
                float d = Mathf.Min(Segment(x, y, 17f, 33f, 28f, 21f), Segment(x, y, 28f, 21f, 47f, 44f));
                return Over(c, Ink, Coverage(d - 3.6f));
            });
            checkPartial = Make((x, y) => Over(Box(x, y), Ink, Coverage(Segment(x, y, 19f, 32f, 45f, 32f) - 3.6f)));
            arrowRight = Make((x, y) =>
                Over(Color.clear, Ink, Coverage(Mathf.Min(Segment(x, y, 24f, 50f, 42f, 32f), Segment(x, y, 42f, 32f, 24f, 14f)) - 4.2f)));
            arrowDown = Make((x, y) =>
                Over(Color.clear, Ink, Coverage(Mathf.Min(Segment(x, y, 14f, 40f, 32f, 22f), Segment(x, y, 32f, 22f, 50f, 40f)) - 4.2f)));
        }

        /// <summary>白底、深色描边的圆角方框。</summary>
        private static Color Box(float x, float y)
        {
            float d = RoundedBox(x - 32f, y - 32f, 25f, 7f);
            Color c = Over(Color.clear, Ink, Coverage(d));
            return Over(c, Paper, Coverage(d + 4f));
        }

        private static Sprite Make(Func<float, float, Color> pixel)
        {
            Texture2D texture = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Color32[] pixels = new Color32[Tex * Tex];
            for (int y = 0; y < Tex; y++)
            {
                for (int x = 0; x < Tex; x++)
                {
                    pixels[y * Tex + x] = pixel(x + 0.5f, y + 0.5f);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Tex, Tex), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>离边界的距离换成覆盖率（一像素宽的抗锯齿）。d &lt; 0 在图形里面。</summary>
        private static float Coverage(float d) => Mathf.Clamp01(0.5f - d);

        private static Color Over(Color under, Color over, float alpha)
        {
            float a = alpha * over.a;
            float outA = a + under.a * (1f - a);
            if (outA <= 0f)
            {
                return Color.clear;
            }
            Color c = (over * a + under * (under.a * (1f - a))) / outA;
            c.a = outA;
            return c;
        }

        private static float RoundedBox(float px, float py, float half, float radius)
        {
            float qx = Mathf.Abs(px) - (half - radius);
            float qy = Mathf.Abs(py) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax;
            float vy = by - ay;
            float t = Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy));
            float dx = px - (ax + vx * t);
            float dy = py - (ay + vy * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
