using UnityEngine;
using UnityEngine.UI;

namespace MultiDockController
{
    /// <summary>
    /// #102：控制器的左边面板（选项 › 配置）顶端和右边详情面板顶端对齐，多出来的高度给作业坞列表（Lucian 要的）。
    /// 原版左边面板贴着屏幕下边、跟内容一样高，列表区域的高度是 prefab 里写死的（ValidContent 366），所以常常和右边不一样高。
    /// 做法：量两个面板顶边在屏幕上差多少，把列表区域（滚动框外面那层定高的布局元素）加高 / 减矮这么多。
    ///
    /// 审查 #103（游戏里量到的）：
    /// - 面板刚打开的几帧，左右两边的大小都还在变（原版同一帧里开关好几张侧边栏，右边详情面板也跟着内容变高），
    ///   在那时量会量错。所以挂在侧边栏上每帧看一眼（LateUpdate：Unity 在这之后才排版，读到的是上一帧排好的结果），
    ///   两边大小连续两帧不变了才量、才调。
    /// - 列表加高 1 个单位，左边顶端不一定刚好升 1 个单位：按上一次调整实际升了多少来换算（自校准），几帧内收敛。
    /// - 调了连续 3 次顶端都不动（游戏更新改了界面？）才关掉，恢复原来的高度。出异常也关掉，不影响别的。
    /// 只在面板开着时跑（侧边栏关着时 Unity 不调 LateUpdate）；每帧只是读两个矩形，调整时才改布局。
    /// </summary>
    internal sealed class PanelTopAligner : MonoBehaviour
    {
        private const float MinListHeight = 160f;
        private const float MaxListHeight = 4000f;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>对不齐（或出错）时整局关掉，不反复试。</summary>
        internal static bool Disabled { get; private set; }

        private static bool logged;

        private LayoutElement layout;
        private float original = -1f;
        private float originalMin = -1f;
        private float lastLeftHeight = -1f;
        private float lastRightHeight = -1f;
        /// <summary>上一次把列表加高了多少（本地单位，0 = 没有待核对的调整），和那时左边顶端在哪（世界坐标）。</summary>
        private float pendingChange;
        private float pendingLeftTop;
        /// <summary>列表加高 1 个单位，左边顶端升多少（世界坐标）。先按缩放猜，调过之后按实际量的改。</summary>
        private float gain;
        private int failures;

        /// <summary>每次重画时告诉它列表区域是哪个布局元素（换了就恢复旧的那个）。</summary>
        public void Track(LayoutElement list)
        {
            if (list == layout)
            {
                return;
            }
            Restore();
            layout = list;
            original = list != null ? list.preferredHeight : -1f;
            originalMin = list != null ? list.minHeight : -1f;
            gain = 0f;
            pendingChange = 0f;
        }

        private void OnDisable()
        {
            // 面板关了：下次打开重新等它排好版。
            pendingChange = 0f;
            lastLeftHeight = -1f;
            lastRightHeight = -1f;
        }

        private void LateUpdate()
        {
            if (Disabled || layout == null)
            {
                return;
            }
            try
            {
                Step();
            }
            catch (System.Exception e)
            {
                TurnOff("error " + e.GetType().Name + ": " + e.Message);
            }
        }

        private void Step()
        {
            GameObject panel = SideScreenView.SidePanelRef != null && DetailsScreen.Instance != null ? SideScreenView.SidePanelRef(DetailsScreen.Instance) : null;
            RectTransform left = panel != null ? panel.transform as RectTransform : null;
            RectTransform right = DetailsScreen.Instance != null ? DetailsScreen.Instance.transform as RectTransform : null;
            float scale = layout.transform.lossyScale.y;
            if (left == null || right == null || scale <= 0f)
            {
                return;
            }
            if (gain <= 0f)
            {
                gain = scale;
            }
            float leftHeight = left.rect.height;
            float rightHeight = right.rect.height;
            bool settled = Mathf.Abs(leftHeight - lastLeftHeight) < 1f && Mathf.Abs(rightHeight - lastRightHeight) < 1f;
            lastLeftHeight = leftHeight;
            lastRightHeight = rightHeight;
            if (!settled || leftHeight < 10f || rightHeight < 10f)
            {
                return;
            }
            left.GetWorldCorners(Corners);
            float leftTop = Corners[1].y;
            right.GetWorldCorners(Corners);
            float rightTop = Corners[1].y;
            float delta = rightTop - leftTop;
            if (!logged)
            {
                logged = true;
                Debug.Log("[MultiDockController] panel align: left=" + left.name + " h=" + leftHeight + " | right=" + right.name + " h=" + rightHeight
                    + " | list=" + layout.name + " le=" + layout.minHeight + "/" + layout.preferredHeight + "/" + layout.flexibleHeight
                    + " | delta=" + (delta / scale) + " scale=" + scale);
            }
            if (pendingChange != 0f)
            {
                // 上一次调整让左边顶端实际升了多少（只看左边，右边这期间变不变都不影响）。
                float moved = leftTop - pendingLeftTop;
                float change = pendingChange;
                pendingChange = 0f;
                // 动得太少，或者往反方向动（游戏更新后面板改成往下长？）都算没用：反方向时不能拿它当换算比例，
                // 不然比例被夹到最小值，下一次一下子调到最高 4000 / 最矮 160 卡住（第二轮审查）。
                if (moved * change <= 0f || Mathf.Abs(moved) < Mathf.Abs(change * gain) * 0.25f)
                {
                    if (++failures >= 3)
                    {
                        TurnOff("top did not move (change " + change + ", moved " + moved + ")");
                    }
                    return;
                }
                failures = 0;
                gain = Mathf.Clamp(moved / change, scale * 0.1f, scale * 10f);
            }
            if (Mathf.Abs(delta) < 2f * scale)
            {
                return;
            }
            float current = layout.preferredHeight > 0f ? layout.preferredHeight : ((RectTransform)layout.transform).rect.height;
            float target = Mathf.Clamp(current + delta / gain, MinListHeight, MaxListHeight);
            if (Mathf.Abs(target - current) < 1f)
            {
                // 已经到最矮 / 最高了，调不动，不算失败。
                return;
            }
            layout.minHeight = Mathf.Min(layout.minHeight, target);
            layout.preferredHeight = target;
            pendingChange = target - current;
            pendingLeftTop = leftTop;
        }

        private void TurnOff(string why)
        {
            Disabled = true;
            Restore();
            Debug.LogWarning("[MultiDockController] panel align: " + why + ", turned off");
        }

        private void Restore()
        {
            if (layout != null && original > 0f)
            {
                layout.preferredHeight = original;
                // 调矮时 minHeight 也跟着降过，一起还原（再审 #104）。
                layout.minHeight = originalMin;
            }
        }
    }
}
