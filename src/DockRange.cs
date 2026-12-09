using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #102：每台作业坞自己的作业范围（以坞为中心，左右各 X 格、上下各 Y 格）。以前（#90）是模组设置里一个全局值、要重启。
    ///
    /// 范围：左右、上下都是 0–20 格（Lucian 2026-12-09 定的；都是 0 时作业机只管坞那一格）。
    /// 界面：实现原版的 <see cref="IMultiSliderControl"/>，作业坞的「选项 › 配置」里就会出现原版的多滑条卡片
    /// （MultiSliderSideScreen，原版开发者灯调半径用的那张）：每行一条滑条，旁边的框可以直接输数字。
    ///
    /// 初值：
    /// - 新造的坞：原版范围，左右 12、上下 0（原版 RemoteWorkerDock.canWork：同一行、左右 12 格内）。
    ///   原版 BuildingDef.Build 造好建筑后会对它发 NewBuilding；只有真造出来时才发，读档出来的不发。
    /// - 老存档（#102 之前）里已有的坞：存档里没有这两个数（-1），沿用玩家原来在模组设置里的值（没改过就是 12 × 12），玩家无感。
    /// - 「复制设置」照原版 CopySettings 事件复制过来。
    ///
    /// 改了以后马上生效：接活范围（重新筛一遍坞的设备单，原版只在设备登记时判一次）、寻路（WorkerClimbAbilities 每次寻路前读）、
    /// 范围显示（坞身上的 RangeVisualizer 方框，选中时 ReachableRangeView 按它亮格子）。
    /// 范围改小时正在框外干活的作业机照 #101 能走回框里。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class DockRange : KMonoBehaviour, IMultiSliderControl
    {
        /// <summary>原版：左右 12 格。</summary>
        public const int VanillaX = 12;

        /// <summary>原版：只管坞那一行。</summary>
        public const int VanillaY = 0;

        /// <summary>-1 = 存档里没有（#102 之前的老坞），按老设置算。</summary>
        [Serialize]
        private int rangeX = -1;

        [Serialize]
        private int rangeY = -1;

        private static readonly EventSystem.IntraObjectHandler<DockRange> OnNewBuildingDelegate =
            new EventSystem.IntraObjectHandler<DockRange>((component, data) => component.OnNewBuilding());

        private static readonly EventSystem.IntraObjectHandler<DockRange> OnCopySettingsDelegate =
            new EventSystem.IntraObjectHandler<DockRange>((component, data) => component.OnCopySettings(data));

        private static readonly AccessTools.FieldRef<RemoteWorkerDock, List<IRemoteDockWorkTarget>> ProvidersRef =
            SafeAccess.Field<RemoteWorkerDock, List<IRemoteDockWorkTarget>>("providers", "dock range: refresh work targets");

        private ISliderControl[] sliders;

        /// <summary>左右各几格（0–20，Lucian 定的；左右、上下都是 0 时只管坞那一格）。</summary>
        public int X => rangeX >= 0 ? PlusOptions.Clamp(rangeX, 0, PlusOptions.MaxRange) : PlusOptions.Instance.LegacyX;

        /// <summary>上下各几格（0–20）。</summary>
        public int Y => rangeY >= 0 ? PlusOptions.Clamp(rangeY, 0, PlusOptions.MaxRange) : PlusOptions.Instance.LegacyY;

        /// <summary>坞的范围；坞上没有这个组件（不该发生）时按原版。</summary>
        public static void Get(GameObject dock, out int x, out int y)
        {
            DockRange range = dock != null ? dock.GetComponent<DockRange>() : null;
            x = range != null ? range.X : VanillaX;
            y = range != null ? range.Y : VanillaY;
        }

        /// <summary>在 RemoteWorkerDockConfig.DoPostConfigureComplete 之后调用。</summary>
        public static void ConfigurePrefab(GameObject go)
        {
            go.AddOrGet<DockRange>();
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.NewBuilding, OnNewBuildingDelegate);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ApplyVisualizer();
        }

        private void OnNewBuilding()
        {
            Set(VanillaX, VanillaY);
        }

        private void OnCopySettings(object data)
        {
            GameObject source = data as GameObject;
            DockRange other = source != null ? source.GetComponent<DockRange>() : null;
            if (other != null && other != this)
            {
                Set(other.X, other.Y);
            }
        }

        public void Set(int x, int y)
        {
            x = PlusOptions.Clamp(x, 0, PlusOptions.MaxRange);
            y = PlusOptions.Clamp(y, 0, PlusOptions.MaxRange);
            bool changed = x != X || y != Y;
            rangeX = x;
            rangeY = y;
            if (changed && isSpawned)
            {
                ApplyVisualizer();
                RefreshWorkTargets();
            }
        }

        /// <summary>坞身上的范围方框（选中坞时画出来的那个）跟着变。</summary>
        private void ApplyVisualizer()
        {
            RangeVisualizer visualizer = GetComponent<RangeVisualizer>();
            if (visualizer != null)
            {
                WorkerClimbOption.SetBox(visualizer, X, Y);
            }
        }

        /// <summary>
        /// 原版作业坞只在设备登记时用 canWork 判一次收不收它的活（RemoteWorkerDock.considerProvider），
        /// 范围变了要照同样的规则把这颗星球上登记过的设备重新筛一遍。
        /// </summary>
        private void RefreshWorkTargets()
        {
            RemoteWorkerDock dock = GetComponent<RemoteWorkerDock>();
            if (dock == null || ProvidersRef == null)
            {
                return;
            }
            List<IRemoteDockWorkTarget> providers = ProvidersRef(dock);
            if (providers == null)
            {
                return;
            }
            providers.Clear();
            foreach (IRemoteDockWorkTarget target in Components.RemoteDockWorkTargets.GetItems(dock.GetMyWorldId()))
            {
                if (target != null && WorkerClimbOption.InDockRange(dock, target))
                {
                    providers.Add(target);
                }
            }
        }

        // ---- 原版多滑条卡片 ----

        public string SidescreenTitleKey => MdcStrings.Key(MdcStrings.UI.RANGE_TITLE);

        public ISliderControl[] sliderControls => sliders ?? (sliders = new ISliderControl[] { new Axis(this, false), new Axis(this, true) });

        public bool SidescreenEnabled() => true;

        /// <summary>一条滑条：左右或上下。</summary>
        private sealed class Axis : ISliderControl
        {
            private readonly DockRange owner;
            private readonly bool vertical;

            public Axis(DockRange owner, bool vertical)
            {
                this.owner = owner;
                this.vertical = vertical;
            }

            public string SliderTitleKey => MdcStrings.Key(vertical ? MdcStrings.UI.RANGE_Y : MdcStrings.UI.RANGE_X);

            public string SliderUnits => MdcStrings.UI.RANGE_UNITS;

            public int SliderDecimalPlaces(int index) => 0;

            public float GetSliderMin(int index) => 0f;

            public float GetSliderMax(int index) => PlusOptions.MaxRange;

            public float GetSliderValue(int index) => vertical ? owner.Y : owner.X;

            /// <summary>原版参数名叫 percent，其实传进来的就是滑条上的数值（SliderSet.SetValue）。</summary>
            public void SetSliderValue(float value, int index)
            {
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
                int v = vertical ? owner.Y : owner.X;
                string text = vertical ? MdcStrings.UI.RANGE_Y_TOOLTIP : MdcStrings.UI.RANGE_X_TOOLTIP;
                return text.Replace("{Range}", v.ToString()).Replace("{Size}", (v * 2 + 1).ToString());
            }
        }
    }
}
