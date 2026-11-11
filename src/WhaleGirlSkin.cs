using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #18 给复制人骨架人偶换上啾啾自己的部件（mod 自带的 rcplus_whale_parts_kanim，由 tools/build-kanim/skin 生成）。
    ///
    /// - 符号替换：原版符号 X 换成 rcw_X，帧号和原版一样，原版操作动画引用哪一帧就画她对应的那一帧。
    /// - 头：snapto_headshape 换成她的整颗头（脸、眼睛、嘴、前发、头饰、呆毛、鳍画在一起），
    ///   所以原版的前发、眼睛、嘴巴等槽全部藏起来，不叠两层。
    /// - 长发：借原版的绘制顺序。正面时挂在衬裙（pelvis，身体最后面一层），背影时挂在腰带（belt，盖在背上）；
    ///   背影的后脑也画在 belt 那张里，头部符号背面那帧留空。所以长发跟着腰走，不跟着头。
    /// - 头盔：控制器把头盔拉下来时（按原版动画逐帧算好的表），头换成去掉上半截的那颗（头饰、呆毛、刘海不画），
    ///   脸从头盔下面露出来。HelmetDown = false 时改成不画头盔（她一直露着整颗头；控制器自己的头盔在操作那几段本来就不画）。
    /// </summary>
    internal sealed class WhaleGirlSkin : MonoBehaviour
    {
        public const string PartsAnim = "rcplus_whale_parts_kanim";
        private const string Prefix = "rcw_";
        private const int Priority = 10;

        /// <summary>true：头盔照原版落下，脸露在头盔下面（Lucian 2026-11-11 定的默认）；false：不画头盔。</summary>
        public static bool HelmetDown = true;

        private static readonly string[] Swapped =
        {
            "snapto_headshape", "neck", "torso", "pelvis", "skirt", "belt",
            "arm_upper", "arm_sleeve", "arm_lower", "hand_paint", "leg", "foot",
        };

        private static readonly string[] Hidden =
        {
            "snapto_hair", "snapto_hair_always", "snapto_hat_hair", "snapto_eyes", "snapto_mouth", "snapto_cheek",
            "cuff", "arm_lower_sleeve", "leg_skin", "necklace",
        };

        private KBatchedAnimController kbac;
        private SymbolOverrideController soc;
        private KAnim.Build.Symbol head;
        private KAnim.Build.Symbol helmetHead;
        private bool helmetHeadOn;

        /// <summary>在人偶实例上装好她的部件。找不到部件 kanim 时什么都不做（人偶保持原版样子）。</summary>
        public static bool Apply(GameObject puppet)
        {
            KAnimFile file = Assets.GetAnim(PartsAnim);
            KAnim.Build build = file != null && file.GetData() != null ? file.GetData().build : null;
            if (build == null)
            {
                Debug.LogWarning("[RemoteControllerPlus] whale girl parts kanim missing: " + PartsAnim);
                return false;
            }
            WhaleGirlSkin skin = puppet.AddOrGet<WhaleGirlSkin>();
            skin.kbac = puppet.GetComponent<KBatchedAnimController>();
            skin.soc = puppet.GetComponent<SymbolOverrideController>();
            if (skin.kbac == null || skin.soc == null)
            {
                return false;
            }
            foreach (string target in Swapped)
            {
                KAnim.Build.Symbol symbol = build.GetSymbol(Prefix + target);
                if (symbol != null)
                {
                    skin.soc.AddSymbolOverride(target, symbol, Priority);
                }
                else
                {
                    Debug.LogWarning("[RemoteControllerPlus] whale girl part missing: " + Prefix + target);
                }
            }
            foreach (string target in Hidden)
            {
                skin.kbac.SetSymbolVisiblity(target, false);
            }
            if (!HelmetDown)
            {
                skin.kbac.SetSymbolVisiblity("helmet_int", false);
                skin.kbac.SetSymbolVisiblity("spring2", false);
            }
            skin.head = build.GetSymbol(Prefix + "snapto_headshape");
            skin.helmetHead = build.GetSymbol(Prefix + "headhelmet");
            return true;
        }

        private void LateUpdate()
        {
            if (!HelmetDown || kbac == null || soc == null || head == null || helmetHead == null)
            {
                return;
            }
            bool on = HelmetOnHead(kbac);
            if (on == helmetHeadOn)
            {
                return;
            }
            helmetHeadOn = on;
            soc.RemoveSymbolOverride("snapto_headshape", Priority);
            soc.AddSymbolOverride("snapto_headshape", on ? helmetHead : head, Priority);
        }

        /// <summary>
        /// 原版操作动画里头盔扣在头上的帧（helmet_int 那个符号可见的帧，从动画文件里统计的）：
        /// working_pre 第 55 帧起、working_loop_N 全部、working_pst 第 17 帧前。每秒 30 帧。
        /// </summary>
        private static bool HelmetOnHead(KBatchedAnimController kbac)
        {
            KAnim.Anim anim = kbac.CurrentAnim;
            if (anim == null)
            {
                return false;
            }
            string name = anim.name;
            int frame = Mathf.FloorToInt(kbac.GetElapsedTime() * 30f);
            if (name.StartsWith("working_loop_"))
            {
                return true;
            }
            if (name == "working_pre")
            {
                return frame >= 55;
            }
            if (name == "working_pst")
            {
                return frame < 17;
            }
            return false;
        }
    }
}
