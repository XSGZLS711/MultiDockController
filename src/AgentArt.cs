using PeterHan.PLib.UI;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #102：控制器配置页上大肥鱼开关用的头像（开 = 微笑睁眼，关 = 灰色闭眼）。
    /// 两张图是用游戏里她的矢量画法直接画的（tools/whale-vec/avatar.mjs），作为资源编进 dll，用 PLib 的 LoadSprite 读。
    /// 读不到时返回 null（这一行就只剩文字，照样能点）。
    /// </summary>
    internal static class AgentArt
    {
        private const string OnPath = "MultiDockController.assets.agent_on.png";
        private const string OffPath = "MultiDockController.assets.agent_off.png";

        private static Sprite on;
        private static Sprite off;
        private static bool failed;

        public static Sprite Portrait(bool agentOn)
        {
            // 换存档后 Unity 可能把 Sprite 回收掉，回收了就重新读。
            if (!failed && (on == null || off == null))
            {
                on = PUIUtils.LoadSprite(OnPath, default, false);
                off = PUIUtils.LoadSprite(OffPath, default, false);
                if (on == null || off == null)
                {
                    failed = true;
                    SafeAccess.WarnOnce("agent art", "agent switch: portrait images not found in the dll, showing text only.");
                }
            }
            return agentOn ? on : off;
        }
    }
}
