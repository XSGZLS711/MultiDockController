using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 原版的优先级图标（优先级视图里画在建筑上的那套数字 1–9 和紧急的「!」）。
    /// 原版 PrioritizableRenderer 用贴图 priority_overlay_atlas：横着 10 格，第 1–9 格是数字，第 10 格是「!」
    /// （它算格子的办法：普通优先级取 数值 - 1，「高」及以上再加 9）。这里按同样的格子切成界面能用的 Sprite。
    /// 拿不到贴图时返回 null，调用的地方退回写字。
    /// </summary>
    internal static class PriorityArt
    {
        private const string AtlasName = "priority_overlay_atlas";
        private const int Cells = 10;

        private static Sprite[] sprites;
        private static bool missing;

        public static Sprite For(PrioritySetting priority)
        {
            int index = priority.priority_class >= PriorityScreen.PriorityClass.high
                ? Cells - 1
                : priority.priority_value - 1;
            if (index < 0 || index >= Cells || !Ensure())
            {
                return null;
            }
            return sprites[index];
        }

        private static bool Ensure()
        {
            if (missing)
            {
                return false;
            }
            // 换存档后 Unity 可能把这些 Sprite 回收掉，回收了就重新切。
            if (sprites != null && sprites[0] != null)
            {
                return true;
            }
            Texture2D atlas = Assets.GetTexture(AtlasName);
            if (atlas == null)
            {
                missing = true;
                Debug.LogWarning("[MultiDockController] texture " + AtlasName + " not found, priority shown as text");
                return false;
            }
            float cell = atlas.width / (float)Cells;
            sprites = new Sprite[Cells];
            for (int i = 0; i < Cells; i++)
            {
                sprites[i] = Sprite.Create(atlas, new Rect(i * cell, 0f, cell, atlas.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sprites[i].name = "mdc_priority_" + i;
            }
            Debug.Log("[MultiDockController] priority art: " + AtlasName + " " + atlas.width + "x" + atlas.height + ", cell " + cell + "x" + atlas.height);
            return true;
        }
    }
}
