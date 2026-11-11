using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 控制器里的啾啾，以及她操作时控制器自己的动画。
    ///
    /// 两段：
    /// - 吃（mod 自带的 rcplus_whale_kanim，"eat"）：她站在控制器台阶前的地上（原版复制人走上台阶前站的位置），
    ///   拿出数据磁盘 → 变成三角饭团 → 吃掉。逐帧动画，取自即梦视频。
    /// - 工作：换成 WhaleGirlPuppetConfig 那个复制人骨架人偶，身上换成她自己的部件（WhaleGirlSkin）。控制器播原版的 working_pre（她走上台阶、拉下头盔）
    ///   → 随机 working_loop_N → working_pst（摘头盔、走下来）→ off，人偶通过控制器的 KAnimSynchronizer 跟着同步，
    ///   和原版复制人操作完全一样（原版 RemoteWorkTerminal.synchronizeAnims）。
    ///
    /// 什么时候演（HologramOperator 每秒调一次 SetVisible）：
    /// - 全息在干活或马上要干（有磁盘、没有复制人在操作）：她出现 → 吃一次 → 上去工作，之后一直循环，连着接活不再吃；
    /// - 不需要她了（磁盘用完、开关关了）：播 working_pst，控制器回到 off；
    /// - 复制人来接手：马上把人偶撤掉，控制器交给复制人自己的动画（不播 pst，免得打断他）。
    ///
    /// 层级：人偶和吃的特效都在 BuildingUse，和复制人操作时同一层；控制器的 railing_fg 由原版的前景层画在她前面。
    /// 不存档：读档后控制器从 off 开始，下一秒按全息的状态重新来一遍（会重新吃一次）。
    /// </summary>
    internal sealed class WhaleGirlView
    {
        public const string EatAnimFile = "rcplus_whale_kanim";
        private const string EatAnim = "eat";
        private const string IdleAnim = "off";
        private const string PreAnim = "working_pre";
        private const string PstAnim = "working_pst";
        private const string LoopPrefix = "working_loop_";

        private enum Phase { Hidden, Eating, Starting, Working, Ending }

        private readonly RemoteWorkTerminal terminal;
        private readonly KBatchedAnimController building;
        private KBatchedAnimController eatFx;
        private KBatchedAnimController puppet;
        private Phase phase = Phase.Hidden;
        /// <summary>收工动画还没播完又要她出来：播完直接重新开始。</summary>
        private bool showAfterEnding;
        private bool puppetSynced;
        private int loopCount = -1;

        public WhaleGirlView(RemoteWorkTerminal terminal)
        {
            this.terminal = terminal;
            building = terminal != null ? terminal.GetComponent<KBatchedAnimController>() : null;
            if (building != null)
            {
                building.onAnimComplete += OnBuildingAnimComplete;
            }
        }

        /// <summary>每秒调一次：要不要她在控制器上。</summary>
        public void SetVisible(bool visible)
        {
            if (terminal == null || building == null)
            {
                return;
            }
            if (terminal.worker != null)
            {
                // 复制人在操作：控制器归他，人偶马上撤。
                ReleaseToDuplicant();
                return;
            }
            if (visible)
            {
                Show();
            }
            else
            {
                Stop();
            }
        }

        public void Destroy()
        {
            if (building != null)
            {
                building.onAnimComplete -= OnBuildingAnimComplete;
            }
            Unsync();
            if (eatFx != null)
            {
                eatFx.onAnimComplete -= OnEatComplete;
                Util.KDestroyGameObject(eatFx.gameObject);
                eatFx = null;
            }
            if (puppet != null)
            {
                Util.KDestroyGameObject(puppet.gameObject);
                puppet = null;
            }
        }

        // ---- 状态切换 ----

        private void Show()
        {
            switch (phase)
            {
                case Phase.Hidden:
                    StartEating();
                    break;
                case Phase.Ending:
                    showAfterEnding = true;
                    break;
            }
        }

        private void Stop()
        {
            showAfterEnding = false;
            switch (phase)
            {
                case Phase.Eating:
                    SetActive(eatFx, false);
                    phase = Phase.Hidden;
                    break;
                case Phase.Starting:
                case Phase.Working:
                    phase = Phase.Ending;
                    building.Play(PstAnim, KAnim.PlayMode.Once);
                    break;
            }
        }

        private void ReleaseToDuplicant()
        {
            showAfterEnding = false;
            SetActive(eatFx, false);
            Unsync();
            SetActive(puppet, false);
            phase = Phase.Hidden;
        }

        private void StartEating()
        {
            if (!EnsureEatFx())
            {
                // 没有吃的动画就直接上岗。
                StartWorking();
                return;
            }
            phase = Phase.Eating;
            SetActive(eatFx, true);
            eatFx.Play(EatAnim, KAnim.PlayMode.Once);
        }

        private void OnEatComplete(HashedString anim)
        {
            if (phase != Phase.Eating)
            {
                return;
            }
            SetActive(eatFx, false);
            StartWorking();
        }

        private void StartWorking()
        {
            if (!EnsurePuppet())
            {
                phase = Phase.Hidden;
                return;
            }
            SetActive(puppet, true);
            Sync();
            phase = Phase.Starting;
            building.Play(PreAnim, KAnim.PlayMode.Once);
        }

        private void OnBuildingAnimComplete(HashedString anim)
        {
            if (phase == Phase.Hidden || phase == Phase.Eating)
            {
                return;
            }
            if (terminal.worker != null)
            {
                // 复制人刚接手，这一下别再替他播动画。
                ReleaseToDuplicant();
                return;
            }
            switch (phase)
            {
                case Phase.Starting:
                case Phase.Working:
                    phase = Phase.Working;
                    building.Play(RandomLoop(), KAnim.PlayMode.Once);
                    break;
                case Phase.Ending:
                    Unsync();
                    SetActive(puppet, false);
                    phase = Phase.Hidden;
                    building.Play(IdleAnim, KAnim.PlayMode.Once);
                    if (showAfterEnding)
                    {
                        showAfterEnding = false;
                        StartEating();
                    }
                    break;
            }
        }

        // ---- 物体 ----

        private Vector3 StandPosition()
        {
            // 复制人操作时就站在控制器的原点（BuildingUse 层）；吃的帧和人偶的动画都以这里为原点。
            Vector3 pos = terminal.transform.GetPosition();
            pos.z = Grid.GetLayerZ(Grid.SceneLayer.BuildingUse);
            return pos;
        }

        private bool EnsureEatFx()
        {
            if (eatFx != null)
            {
                return true;
            }
            if (Assets.GetAnim(EatAnimFile) == null)
            {
                return false;
            }
            eatFx = FXHelpers.CreateEffect(EatAnimFile, StandPosition(), null, false, Grid.SceneLayer.BuildingUse, true);
            eatFx.destroyOnAnimComplete = false;
            eatFx.onAnimComplete += OnEatComplete;
            eatFx.gameObject.SetActive(false);
            return true;
        }

        private bool EnsurePuppet()
        {
            if (puppet != null)
            {
                return true;
            }
            GameObject prefab = Assets.GetPrefab(new Tag(WhaleGirlPuppetConfig.ID));
            if (prefab == null)
            {
                return false;
            }
            GameObject go = GameUtil.KInstantiate(prefab, StandPosition(), Grid.SceneLayer.BuildingUse);
            go.SetActive(true);
            puppet = go.GetComponent<KBatchedAnimController>();
            WhaleGirlSkin.Apply(go);
            go.SetActive(false);
            return true;
        }

        private void Sync()
        {
            if (puppetSynced || puppet == null)
            {
                return;
            }
            KAnimSynchronizer sync = building.GetSynchronizer();
            if (sync == null)
            {
                return;
            }
            sync.Add(puppet);
            puppetSynced = true;
        }

        private void Unsync()
        {
            if (!puppetSynced)
            {
                return;
            }
            puppetSynced = false;
            KAnimSynchronizer sync = building != null ? building.GetSynchronizer() : null;
            if (sync != null && puppet != null)
            {
                sync.RemoveWithoutIdleAnim(puppet);
            }
        }

        private static void SetActive(KBatchedAnimController kbac, bool active)
        {
            if (kbac != null && kbac.gameObject.activeSelf != active)
            {
                kbac.gameObject.SetActive(active);
            }
        }

        private string RandomLoop()
        {
            if (loopCount < 0)
            {
                loopCount = 0;
                KAnimFile file = Assets.GetAnim("anim_interacts_remote_terminal_kanim");
                KAnimFileData data = file != null ? file.GetData() : null;
                while (data != null && data.GetAnim(LoopPrefix + (loopCount + 1)) != null)
                {
                    loopCount++;
                }
            }
            return LoopPrefix + (loopCount > 0 ? Random.Range(1, loopCount + 1) : 1);
        }
    }
}
