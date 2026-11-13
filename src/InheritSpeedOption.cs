using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #8「作业机继承操作者属性」。
    ///
    /// 原版里机器人干活用的属性表（工作速度、技能许可）本来就取自正在操作的复制人
    /// （RemoteWorker.GetAttributes 返回操作者的属性），只有移动速度是机器人自己的：导航速度固定 1。
    /// 复制人的移动倍率是 max(0.1, 1 + 运动属性 × 0.1)（BipedTransitionLayer.GetMovementSpeedMultiplier）。
    /// 开关打开时：会话开始把机器人的导航速度设成操作者的这个倍率；收工后机器人仍按这个速度走回坞，进坞后才恢复原值。换人时新的操作者开工会直接覆盖。
    /// </summary>
    internal static class InheritSpeedOption
    {
        /// <summary>#29 起固定开着（不再是选项）。</summary>
        public static bool Enabled => true;

        /// <summary>机器人原版的导航速度（RemoteWorkerConfig 里写死的 1）。</summary>
        public const float VanillaSpeed = 1f;

        /// <summary>操作者的移动倍率，和复制人自己走路用的算法一样。</summary>
        public static float OperatorMultiplier(WorkerBase operatorWorker)
        {
            if (operatorWorker == null)
            {
                return VanillaSpeed;
            }
            Klei.AI.AttributeConverterInstance movement =
                Db.Get().AttributeConverters.MovementSpeed.Lookup(operatorWorker.gameObject);
            return BipedTransitionLayer.GetMovementSpeedMultiplier(movement);
        }

        public static void Apply(RemoteWorkerDock dock, WorkerBase operatorWorker)
        {
            Navigator nav = Robot(dock);
            if (nav != null)
            {
                nav.defaultSpeed = OperatorMultiplier(operatorWorker);
            }
        }

        public static void SetSpeed(RemoteWorkerDock dock, float speed)
        {
            Navigator nav = Robot(dock);
            if (nav != null)
            {
                nav.defaultSpeed = speed;
            }
        }

        public static void Restore(RemoteWorkerDock dock)
        {
            Navigator nav = Robot(dock);
            if (nav != null)
            {
                nav.defaultSpeed = VanillaSpeed;
            }
        }

        private static Navigator Robot(RemoteWorkerDock dock)
        {
            return dock != null && dock.RemoteWorker != null ? dock.RemoteWorker.GetComponent<Navigator>() : null;
        }
    }
}
