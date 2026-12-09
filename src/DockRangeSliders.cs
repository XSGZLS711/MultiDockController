using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #102：作业坞「选项 › 配置」里的原版多滑条卡片（左右 / 上下两条），改的是同一台坞上的 <see cref="DockRange"/>。
    /// 和 DockRange 分开放（审查 #103）：原版 IMultiSliderControl / ISliderControl 以前改过签名，游戏更新再改的话，
    /// 只有这个类加载不了（DockRange.ConfigurePrefab 接住，只少了滑条），存范围、寻路、接活、范围显示都不受影响。
    /// 不存档（没有 SerializationConfig），卸载模组时存档里也没有它。
    /// </summary>
    public sealed class DockRangeSliders : KMonoBehaviour, IMultiSliderControl
    {
        private DockRange range;
        private ISliderControl[] sliders;

        /// <summary>同一台坞上的范围组件（两者一起挂、一起销毁）。</summary>
        internal DockRange Range
        {
            get
            {
                if (ReferenceEquals(range, null))
                {
                    range = GetComponent<DockRange>();
                }
                return range;
            }
        }

        public string SidescreenTitleKey => MdcStrings.Key(MdcStrings.UI.RANGE_TITLE);

        public ISliderControl[] sliderControls => sliders ?? (sliders = new ISliderControl[] { new Axis(this, false), new Axis(this, true) });

        public bool SidescreenEnabled() => !ReferenceEquals(Range, null);

        /// <summary>一条滑条：左右或上下。</summary>
        private sealed class Axis : ISliderControl
        {
            private readonly DockRangeSliders card;
            private readonly bool vertical;

            public Axis(DockRangeSliders card, bool vertical)
            {
                this.card = card;
                this.vertical = vertical;
            }

            public string SliderTitleKey => MdcStrings.Key(vertical ? MdcStrings.UI.RANGE_Y : MdcStrings.UI.RANGE_X);

            public string SliderUnits => MdcStrings.UI.RANGE_UNITS;

            public int SliderDecimalPlaces(int index) => 0;

            public float GetSliderMin(int index) => 0f;

            public float GetSliderMax(int index) => PlusOptions.MaxRange;

            public float GetSliderValue(int index)
            {
                DockRange owner = card.Range;
                return ReferenceEquals(owner, null) ? 0f : (vertical ? owner.Y : owner.X);
            }

            /// <summary>原版参数名叫 percent，其实传进来的就是滑条上的数值（SliderSet.SetValue）。</summary>
            public void SetSliderValue(float value, int index)
            {
                DockRange owner = card.Range;
                if (ReferenceEquals(owner, null))
                {
                    return;
                }
                int v = Mathf.RoundToInt(value);
                if (vertical)
                {
                    owner.Set(owner.X, v);
                }
                else
                {
                    owner.Set(v, owner.Y);
                }
            }

            public string GetSliderTooltipKey(int index) => "";

            public string GetSliderTooltip(int index)
            {
                MdcStrings.EnsureLanguage();
                DockRange owner = card.Range;
                int v = ReferenceEquals(owner, null) ? 0 : (vertical ? owner.Y : owner.X);
                string text = vertical ? MdcStrings.UI.RANGE_Y_TOOLTIP : MdcStrings.UI.RANGE_X_TOOLTIP;
                return text.Replace("{Range}", v.ToString()).Replace("{Size}", (v * 2 + 1).ToString());
            }
        }
    }
}
