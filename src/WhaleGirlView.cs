using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 控制器里的啾啾：控制 WhaleGirlPuppetConfig 那个人偶在控制器上演什么。
    /// - 开工：先播原版「蹲着吃」（anim_eat_floor，手里的食物换成数据磁盘），再接原版操作动画
    ///   working_pre → 随机 working_loop_N 循环；收工：working_pst。
    /// - 待命（有磁盘、没人操作）：直接循环操作动画。
    /// - 没磁盘或复制人在操作：隐藏。
    /// 人偶站在控制器的操作格（和复制人操作时同一个位置、同一层）。不存档，每次按全息的状态现算。
    /// </summary>
    internal sealed class WhaleGirlView
    {
        private const string EatAnimFile = "anim_eat_floor_kanim";
        /// <summary>吃饭动画里手上食物的符号名。</summary>
        private const string HeldSymbol = "object";

        private enum Phase { Hidden, Eating, Starting, Looping, Ending }

        private readonly RemoteWorkTerminal terminal;
        private KBatchedAnimController kbac;
        private KAnimFile eatFile;
        private Phase phase = Phase.Hidden;
        private bool stopAfterLoop;
        private int loopCount = -1;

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
            GameObject prefab = Assets.GetPrefab(new Tag(WhaleGirlPuppetConfig.ID));
            if (prefab == null)
            {
                return false;
            }
            int cell = Grid.PosToCell(terminal);
            Vector3 pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.BuildingUse);
            GameObject go = GameUtil.KInstantiate(prefab, pos, Grid.SceneLayer.BuildingUse);
            go.SetActive(true);
            kbac = go.GetComponent<KBatchedAnimController>();
            kbac.onAnimComplete += OnAnimComplete;
            eatFile = Assets.GetAnim(EatAnimFile);
            HoldDataDisk(go);
            CountLoops();
            go.SetActive(false);
            return true;
        }

        /// <summary>吃饭动画里手上的食物换成数据磁盘（占位；以后换成「磁盘 → 三角饭团」）。</summary>
        private static void HoldDataDisk(GameObject go)
        {
            GameObject disk = Assets.GetPrefab(DatabankHelper.TAG);
            KBatchedAnimController diskAnim = disk != null ? disk.GetComponent<KBatchedAnimController>() : null;
            KAnimFile file = diskAnim != null && diskAnim.AnimFiles != null && diskAnim.AnimFiles.Length > 0 ? diskAnim.AnimFiles[0] : null;
            KAnim.Build build = file != null ? file.GetData().build : null;
            if (build == null || build.symbols == null || build.symbols.Length == 0)
            {
                return;
            }
            KAnim.Build.Symbol symbol = build.GetSymbol("object") ?? build.symbols[0];
            go.GetComponent<SymbolOverrideController>().AddSymbolOverride(HeldSymbol, symbol, 0);
        }

        private void CountLoops()
        {
            KAnimFile interacts = Assets.GetAnim("anim_interacts_remote_terminal_kanim");
            KAnimFileData data = interacts != null ? interacts.GetData() : null;
            loopCount = 0;
            while (data != null && data.GetAnim("working_loop_" + (loopCount + 1)) != null)
            {
                loopCount++;
            }
        }

        private void PlayRandomLoop()
        {
            int n = loopCount > 0 ? Random.Range(1, loopCount + 1) : 1;
            kbac.Play("working_loop_" + n, KAnim.PlayMode.Once);
        }

        /// <summary>全息开工：先吃磁盘，再上岗。</summary>
        public void StartSession()
        {
            if (!Ensure())
            {
                return;
            }
            Show();
            stopAfterLoop = false;
            if (eatFile != null)
            {
                phase = Phase.Eating;
                kbac.AddAnimOverrides(eatFile, 10f);
                kbac.Play("working_pre", KAnim.PlayMode.Once);
                kbac.Queue("working_loop", KAnim.PlayMode.Once);
                kbac.Queue("working_pst", KAnim.PlayMode.Once);
            }
            else
            {
                phase = Phase.Starting;
                kbac.Play("working_pre", KAnim.PlayMode.Once);
            }
        }

        /// <summary>待命或正在干：保持在岗（已经在演就不打断）。</summary>
        public void ShowStandby()
        {
            if (!Ensure())
            {
                return;
            }
            stopAfterLoop = false;
            if (phase == Phase.Hidden || phase == Phase.Ending)
            {
                Show();
                phase = Phase.Starting;
                kbac.Play("working_pre", KAnim.PlayMode.Once);
            }
        }

        public void Hide()
        {
            if (kbac == null || phase == Phase.Hidden)
            {
                return;
            }
            if (eatFile != null)
            {
                kbac.RemoveAnimOverrides(eatFile);
            }
            phase = Phase.Hidden;
            kbac.gameObject.SetActive(false);
        }

        public void Destroy()
        {
            if (kbac != null)
            {
                kbac.onAnimComplete -= OnAnimComplete;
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

        private void OnAnimComplete(HashedString anim)
        {
            switch (phase)
            {
                case Phase.Eating:
                    if (anim == (HashedString)"working_pst")
                    {
                        kbac.RemoveAnimOverrides(eatFile);
                        phase = Phase.Starting;
                        kbac.Play("working_pre", KAnim.PlayMode.Once);
                    }
                    break;
                case Phase.Starting:
                    phase = Phase.Looping;
                    PlayRandomLoop();
                    break;
                case Phase.Looping:
                    if (stopAfterLoop)
                    {
                        phase = Phase.Ending;
                        kbac.Play("working_pst", KAnim.PlayMode.Once);
                    }
                    else
                    {
                        PlayRandomLoop();
                    }
                    break;
            }
        }
    }
}
