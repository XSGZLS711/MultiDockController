using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 控制器里的啾啾（全息投影的样子）。动画是 mod 自带的 rcplus_whale_kanim（anim/assets/rcplus_whale/，由 tools/build-kanim 生成）：
    /// - eat：开工前吃一口数据磁盘（原型里暂用「喝茶」图）；
    /// - work：一直工作的循环（原型里用「写字」图上下轻浮）。
    /// 她的位置已经烘进动画里（站在圆台中间、头盔下面），所以特效物体就放在控制器的原点，层级和复制人操作时一样（BuildingUse）。
    /// 不存档：每次根据全息的状态现算显示与否。
    /// </summary>
    internal sealed class WhaleGirlView
    {
        public const string AnimName = "rcplus_whale_kanim";
        private const string EatAnim = "eat";
        private const string WorkAnim = "work";

        private readonly Transform owner;
        private KBatchedAnimController kbac;

        public WhaleGirlView(Transform owner)
        {
            this.owner = owner;
        }

        private bool Ensure()
        {
            if (kbac != null)
            {
                return true;
            }
            if (Assets.GetAnim(AnimName) == null)
            {
                return false;
            }
            Vector3 pos = owner.GetPosition();
            pos.z = Grid.GetLayerZ(Grid.SceneLayer.BuildingUse);
            kbac = FXHelpers.CreateEffect(AnimName, pos, null, false, Grid.SceneLayer.BuildingUse, true);
            kbac.destroyOnAnimComplete = false;
            kbac.gameObject.SetActive(false);
            return true;
        }

        /// <summary>开工：先吃一口，再一直工作。</summary>
        public void PlayEatThenWork()
        {
            if (!Ensure())
            {
                return;
            }
            Show();
            kbac.Play(EatAnim, KAnim.PlayMode.Once);
            kbac.Queue(WorkAnim, KAnim.PlayMode.Loop);
        }

        /// <summary>待命或正在干：显示工作循环（已经在播就不打断）。</summary>
        public void ShowWorking()
        {
            if (!Ensure())
            {
                return;
            }
            bool wasHidden = !kbac.gameObject.activeSelf;
            Show();
            if (wasHidden)
            {
                kbac.Play(WorkAnim, KAnim.PlayMode.Loop);
            }
        }

        public void Hide()
        {
            if (kbac != null && kbac.gameObject.activeSelf)
            {
                kbac.gameObject.SetActive(false);
            }
        }

        public void Destroy()
        {
            if (kbac != null)
            {
                Util.KDestroyGameObject(kbac.gameObject);
                kbac = null;
            }
        }

        private void Show()
        {
            if (!kbac.gameObject.activeSelf)
            {
                kbac.gameObject.SetActive(true);
            }
        }
    }
}
