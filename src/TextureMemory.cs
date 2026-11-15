using HarmonyLib;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 原版加载 mod 的 kanim 贴图（KMod.Mod.LoadAnimation）用 new Texture2D(2, 2) + LoadImage：
    /// 显卡里一份，内存里还留一份可读的副本，可是 kanim 只在显卡上画（KAnimBatch 用 MaterialPropertyBlock.SetTexture），
    /// 内存里那份从来不读。这里把本 mod 的贴图标成不可读，内存副本就释放了，画面不变。
    /// </summary>
    internal static class TextureMemory
    {
        private const string Prefix = "rcplus_";

        internal static void ReleaseCpuCopies()
        {
            int count = 0;
            long bytes = 0;
            foreach (KAnimFile kanim in Assets.ModLoadedKAnims)
            {
                if (kanim == null || kanim.mod == null || !kanim.name.StartsWith(Prefix))
                    continue;
                foreach (Texture2D tex in kanim.textureList)
                {
                    if (tex == null || !tex.isReadable)
                        continue;
                    long size = (long)tex.width * tex.height * 4;
                    if (tex.mipmapCount > 1)
                        size = size * 4 / 3;
                    // 不重新生成 mipmap（LoadImage 时已经生成并传到显卡了），只丢掉内存里的副本。
                    tex.Apply(false, true);
                    count++;
                    bytes += size;
                }
            }
            Debug.Log($"[RemoteControllerPlus] released CPU copies of {count} kanim textures (~{bytes / (1024 * 1024)} MB)");
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    internal static class Db_Initialize_ReleaseTextures_Patch
    {
        private static void Postfix()
        {
            TextureMemory.ReleaseCpuCopies();
        }
    }
}
