using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// 大肥鱼吃饭用的游戏时钟。#46 的「按钟点一日三餐」在 #65 改成了饱腹值（见 HologramOperator.fedSeconds），
    /// 这里只剩取时间。
    /// </summary>
    internal static class Meals
    {
        public static float Now()
        {
            return GameClock.Instance != null ? GameClock.Instance.GetTime() : Time.time;
        }
    }
}
