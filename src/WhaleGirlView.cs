using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 控制器里的啾啾。动画是 mod 自带的 rcplus_whale_kanim（anim/assets/rcplus_whale/，由 tools/build-kanim 生成）：
    /// - eat：拿出一张数据磁盘，磁盘发光变成三角饭团，吃掉（约 4.5 秒，播一次）；
    /// - work：站在圆台上操作的循环（约 5 秒一圈）。
    /// 什么时候演：
    /// - 全息开工时她刚出现（或出现后还没吃过）：先 eat，再一直 work；
    /// - 连着接下一件活：不再吃，继续 work；
    /// - 待命（有磁盘、没人操作）：work；
    /// - 没磁盘或复制人在操作：隐藏，下次出现时重新吃。
    /// 她的位置已经烘进动画里（站在圆台中间、头盔下面），所以特效物体放在控制器的原点，层级和复制人操作时一样（BuildingUse）。
    /// 不存档：每次根据全息的状态现算。
    /// </summary>
    internal sealed class WhaleGirlView
    {
        public const string AnimName = "rcplus_whale_kanim";
        private const string EatAnim = "eat";
        private const string WorkAnim = "work";

        private readonly RemoteWorkTerminal terminal;
        private KBatchedAnimController kbac;
        /// <summary>这次出现以后吃过没有。</summary>
        private bool fed;

        public WhaleGirlView(RemoteWorkTerminal terminal)
        {
            this.terminal = terminal;
        }

        private bool Ensure()
        {
            if (kbac != null)
            {
                return true;
            }
            if (terminal == null || Assets.GetAnim(AnimName) == null)
            {
                return false;
            }
            Vector3 pos = terminal.transform.GetPosition();
            pos.z = Grid.GetLayerZ(Grid.SceneLayer.BuildingUse);
            kbac = FXHelpers.CreateEffect(AnimName, pos, null, false, Grid.SceneLayer.BuildingUse, true);
            kbac.destroyOnAnimComplete = false;
            kbac.gameObject.SetActive(false);
            return true;
        }

        private bool Visible => kbac != null && kbac.gameObject.activeSelf;

        /// <summary>全息开工：这次出现后还没吃过就先吃一口，然后一直工作。</summary>
        public void StartSession()
        {
            if (!Ensure())
            {
                return;
            }
            if (fed && Visible)
            {
                return;
            }
            Show();
            fed = true;
            kbac.Play(EatAnim, KAnim.PlayMode.Once);
            kbac.Queue(WorkAnim, KAnim.PlayMode.Loop);
        }

        /// <summary>待命或正在干：保持在岗（已经在演就不打断）。</summary>
        public void ShowStandby()
        {
            if (!Ensure() || Visible)
            {
                return;
            }
            Show();
            kbac.Play(WorkAnim, KAnim.PlayMode.Loop);
        }

        public void Hide()
        {
            if (Visible)
            {
                kbac.gameObject.SetActive(false);
            }
            fed = false;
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
