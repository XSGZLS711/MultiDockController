using System.Collections.Generic;
using System.Diagnostics;

namespace MultiDockController
{
    /// <summary>
    /// #67：找活的开销统计，只在用 -p:RcpPerf=true 编译的测试版里有（定义了 RCP_PERF）。
    /// 正式版里这些方法的调用整个被编译器去掉（[Conditional]），不占任何开销。
    /// 每 30 秒（真实时间）往日志记一行：实际扫了几次坞、#67 之前的逻辑会扫几次、各花了多少毫秒。
    /// </summary>
    internal static class PollStats
    {
        private const float ReportSeconds = 30f;

        private static readonly Stopwatch ScanWatch = new Stopwatch();
        private static readonly Stopwatch TickWatch = new Stopwatch();
        private static readonly HashSet<int> OldFrameDocks = new HashSet<int>();
        private static int oldFrame = -1;
        private static int scans;
        private static int oldScans;
        private static int ticks;
        private static int controllers;
        private static int docks;
        private static float lastReport = -1f;

        [Conditional("RCP_PERF")]
        public static void ScanBegin()
        {
            ScanWatch.Start();
        }

        [Conditional("RCP_PERF")]
        public static void ScanEnd()
        {
            ScanWatch.Stop();
            scans++;
        }

        /// <summary>
        /// #67 之前：每台控制器每次计算都对每个坞要一次结果，同一帧里同一个坞只扫一次（按帧缓存），没有作业机的坞不扫。
        /// 这里照那个规则数一遍，好和实际次数比。
        /// </summary>
        [Conditional("RCP_PERF")]
        public static void OldLogicWouldScan(RemoteWorkerDock dock)
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame != oldFrame)
            {
                oldFrame = frame;
                if (OldFrameDocks.Count > docks)
                {
                    docks = OldFrameDocks.Count;
                }
                OldFrameDocks.Clear();
            }
            if (dock != null && dock.RemoteWorker != null && OldFrameDocks.Add(dock.GetInstanceID()))
            {
                oldScans++;
            }
        }

        [Conditional("RCP_PERF")]
        public static void TickBegin(int controllerCount)
        {
            controllers = controllerCount;
            ticks++;
            TickWatch.Start();
        }

        [Conditional("RCP_PERF")]
        public static void TickEnd()
        {
            TickWatch.Stop();
        }

        [Conditional("RCP_PERF")]
        public static void Flush(float now)
        {
            if (lastReport < 0f || now < lastReport)
            {
                lastReport = now;
                return;
            }
            float span = now - lastReport;
            if (span < ReportSeconds)
            {
                return;
            }
            double scanMs = ScanWatch.Elapsed.TotalMilliseconds;
            double perScan = scans > 0 ? scanMs / scans : 0.0;
            global::Debug.Log($"[RemoteControllerPlus] poll: {span:0}s real, {controllers} controllers, {docks} docks with worker | "
                + $"scans {scans} (old logic {oldScans}) | scan time {scanMs:0.00} ms ({perScan:0.000} ms each, old logic ~{perScan * oldScans:0.00} ms) | "
                + $"controller ticks {ticks}, {TickWatch.Elapsed.TotalMilliseconds:0.00} ms total");
            lastReport = now;
            scans = 0;
            oldScans = 0;
            ticks = 0;
            docks = 0;
            ScanWatch.Reset();
            TickWatch.Reset();
        }
    }
}
