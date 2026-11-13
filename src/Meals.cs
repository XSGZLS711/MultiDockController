using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #46 大肥鱼的一日三餐：按游戏时钟算第几顿。一个周期 600 秒，早饭第 0 秒、午饭第 225 秒、晚饭第 450 秒（入夜前），
    /// 每台控制器按位置错开 0–36 秒，免得几台一起停工。
    /// 顿的编号 = 周期 × 3 + 这一天的第几顿，一直往上加；「这一顿」= 最近已经到点的那一顿。
    /// </summary>
    internal static class Meals
    {
        public const float CycleSeconds = 600f;

        /// <summary>每顿饭在一个周期里的开饭时间（秒），从小到大。</summary>
        public static readonly float[] Times = { 0f, 225f, 450f };

        public static int PerCycle => Times.Length;

        public static float Offset(KMonoBehaviour terminal)
        {
            return terminal != null ? Mathf.Abs(Grid.PosToCell(terminal.transform.GetPosition())) % 37 : 0f;
        }

        public static int Slot(float now, float offset)
        {
            float t = now - offset;
            int cycle = Mathf.FloorToInt(t / CycleSeconds);
            float inCycle = t - cycle * CycleSeconds;
            int index = 0;
            for (int i = Times.Length - 1; i >= 0; i--)
            {
                if (inCycle >= Times[i])
                {
                    index = i;
                    break;
                }
            }
            return cycle * Times.Length + index;
        }

        public static float Now()
        {
            return GameClock.Instance != null ? GameClock.Instance.GetTime() : Time.time;
        }
    }
}
