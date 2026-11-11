using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 控制器里的啾啾操作时的样子：用原版复制人的身体骨架演的「人偶」，和控制器同步播原版的操作动画
    /// （working_pre / working_loop_N / working_pst），所以手按在控制台上、头盔照样落下，和复制人操作一样细。
    /// 照抄原版远程作业机器人（RemoteWorkerConfig）的做法：复制人的身体动画 + 符号替换 + Accessorizer 换发型 / 脸 / 衣服，
    /// 但没有复制人身份、大脑、导航，也不存档（去掉 SaveLoadRoot）。
    /// 外观都在 Look() 里。现在还是最接近的原版部件；啾啾自己的部件（缺氧平涂描边风，见 docs/art-preview/parts/）画好后换进来。
    /// </summary>
    public sealed class WhaleGirlPuppetConfig : IEntityConfig
    {
        public const string ID = "RCPlusWhaleGirlPuppet";

        /// <summary>复制人身体 + 待机 + 远程控制器的操作动画（working_pre / working_loop_N / working_pst）。</summary>
        public static readonly string[] AnimFiles =
        {
            "body_comp_default_kanim",
            "anim_idles_default_kanim",
            "anim_interacts_remote_terminal_kanim",
        };

        /// <summary>
        /// 【暂用原版部件】最接近她的：蓝色头发 hair_032；其余照原版机器人那一套。
        /// 以后换成她自己的部件（长卷发 + 呆毛 + 鲸鱼鳍、女仆裙 + 围裙）只改这里。
        /// </summary>
        public static KCompBuilder.BodyData Look()
        {
            KCompBuilder.BodyData body = RemoteWorkerConfig.CreateBodyData();
            body.hair = HashCache.Get().Add("hair_032");
            return body;
        }

        public string[] GetDlcIds() => null;

        public GameObject CreatePrefab()
        {
            GameObject go = EntityTemplates.CreateEntity(ID, "Whale Girl", false);
            SaveLoadRoot save = go.GetComponent<SaveLoadRoot>();
            if (save != null)
            {
                Object.DestroyImmediate(save);
            }
            go.AddComponent<Accessorizer>();
            go.AddOrGet<WearableAccessorizer>();
            KBatchedAnimController kbac = go.AddOrGet<KBatchedAnimController>();
            KAnimFile[] files = new KAnimFile[AnimFiles.Length];
            for (int i = 0; i < files.Length; i++)
            {
                files[i] = Assets.GetAnim(AnimFiles[i]);
            }
            kbac.AnimFiles = files;
            kbac.defaultAnim = "working_loop_1";
            kbac.initialAnim = "working_loop_1";
            kbac.initialMode = KAnim.PlayMode.Loop;
            kbac.isMovable = true;
            kbac.sceneLayer = Grid.SceneLayer.BuildingUse;
            go.AddOrGet<AnimEventHandler>();
            SymbolOverrideController soc = SymbolOverrideControllerUtil.AddToPrefab(go);
            soc.applySymbolOverridesEveryFrame = true;
            soc.AddSymbolOverride("snapto_cheek", Assets.GetAnim("head_swap_kanim").GetData().build.GetSymbol("cheek_007"), 1);
            BaseMinionConfig.ConfigureSymbols(go);
            Accessorizer accessorizer = go.GetComponent<Accessorizer>();
            accessorizer.ApplyBodyData(Look());
            accessorizer.ApplyAccessories();
            return go;
        }

        public void OnPrefabInit(GameObject inst)
        {
        }

        public void OnSpawn(GameObject inst)
        {
        }
    }
}
