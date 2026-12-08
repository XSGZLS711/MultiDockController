using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 测试用的替身和工具。
    ///
    /// 游戏对象（作业坞、作业机、控制器……）都是 Unity 的 MonoBehaviour，平时只能由引擎创建。
    /// 这里不启动引擎，用「不跑构造函数」的方式造出空对象，再按 Unity 自己的托管代码设两个内部字段：
    /// - m_CachedPtr 非 0：Unity 认为它「还活着」（obj == null 为 false）；
    /// - m_CachedPtr 为 0：Unity 认为它「已销毁」（obj == null 为 true），正好模拟「坞被拆掉了」。
    /// 游戏用的 Unity 6 里，两个都活着的对象按引用比较（UnityEngine.Object.CompareBaseObjects 最后一步是 ceq），不用设别的。
    /// </summary>
    internal static class Fakes
    {
        private static int nextId = 100000;

        public static T Alive<T>() where T : UnityEngine.Object
        {
            T o = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
            int id = Interlocked.Increment(ref nextId);
            Refl.SetField(typeof(UnityEngine.Object), o, "m_CachedPtr", new IntPtr(id));
            return o;
        }

        public static T Destroyed<T>() where T : UnityEngine.Object
        {
            return (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        }

        public static T Plain<T>()
        {
            return (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        }

        /// <summary>一件「活」（收获），driver = 正在做 / 预约了它的人；null 表示没人接。</summary>
        public static Chore Chore(ChoreDriver driver)
        {
            Chore chore = Plain<WorkChore<Harvestable>>();
            PropertyInfo p = typeof(StandardChoreBase).GetProperty("driver", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            p.GetSetMethod(true).Invoke(chore, new object[] { driver });
            return chore;
        }

        /// <summary>前置条件全部通过的一条候选（原版 Context.IsSuccess() 看 failedPreconditionId == -1）。</summary>
        public static Chore.Precondition.Context SucceededContext(Chore chore)
        {
            object boxed = new Chore.Precondition.Context();
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "chore", chore);
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "failedPreconditionId", -1);
            Refl.SetField(typeof(Chore.Precondition.Context), boxed, "skippedPreconditions", false);
            return (Chore.Precondition.Context)boxed;
        }
    }

    internal static class Refl
    {
        public const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static Assembly Mod => typeof(MultiDockController.DockPool).Assembly;

        public static void SetField(Type type, object target, string name, object value)
        {
            FieldInfo f = type.GetField(name, All);
            Assert.That(f, Is.Not.Null, $"{type.Name}.{name} 不存在（游戏或模组改了名？）");
            f.SetValue(target, value);
        }

        public static object GetField(Type type, object target, string name)
        {
            FieldInfo f = type.GetField(name, All);
            Assert.That(f, Is.Not.Null, $"{type.Name}.{name} 不存在");
            return f.GetValue(target);
        }

        public static void SetProperty(Type type, object target, string name, object value)
        {
            PropertyInfo p = type.GetProperty(name, All);
            Assert.That(p, Is.Not.Null, $"{type.Name}.{name} 不存在");
            p.GetSetMethod(true).Invoke(target, new[] { value });
        }

        /// <summary>模组里的类型。修复前的代码里没有时，测试以「修复前没有这道保护」失败。</summary>
        public static Type ModType(string fullName, string missingMeans)
        {
            Type t = Mod.GetType(fullName);
            if (t == null)
            {
                Assert.Fail($"模组里没有 {fullName}：{missingMeans}");
            }
            return t;
        }

        public static MethodInfo ModMethod(Type type, string name, string missingMeans)
        {
            MethodInfo m = type.GetMethod(name, All);
            if (m == null)
            {
                Assert.Fail($"{type.Name}.{name} 不存在：{missingMeans}");
            }
            return m;
        }

        public static object Invoke(MethodInfo m, object target, params object[] args)
        {
            try
            {
                return m.Invoke(target, args);
            }
            catch (TargetInvocationException e)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }
    }

    /// <summary>
    /// 把游戏的日志函数换成「记下来、不往引擎里写」（不启动引擎时调 Unity 的日志会崩）。
    /// 测试可以检查模组有没有写某条警告。
    /// </summary>
    internal static class LogCapture
    {
        public static readonly List<string> Lines = new List<string>();
        private static Harmony harmony;

        /// <summary>游戏的 Debug 在引擎外直接写控制台：把控制台也接一份进来。</summary>
        private sealed class Tee : TextWriter
        {
            private readonly TextWriter inner;
            public Tee(TextWriter inner) { this.inner = inner; }
            public override System.Text.Encoding Encoding => inner.Encoding;
            public override void Write(char value) => inner.Write(value);
            public override void Write(string value) { inner.Write(value); Add(value); }
            public override void WriteLine(string value) { inner.WriteLine(value); Add(value); }
            private static void Add(string value)
            {
                if (string.IsNullOrEmpty(value)) return;
                lock (Lines) { Lines.Add("console: " + value); }
            }
        }

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }
            Console.SetOut(new Tee(Console.Out));
            harmony = new Harmony("rcplus.tests.log");
            MethodInfo prefix = typeof(LogCapture).GetMethod(nameof(Capture), BindingFlags.Static | BindingFlags.NonPublic);
            foreach (Type t in new[] { AccessTools.TypeByName("Debug"), typeof(UnityEngine.Debug) })
            {
                if (t == null)
                {
                    continue;
                }
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public))
                {
                    if (m.IsGenericMethodDefinition
                        || !(m.Name.StartsWith("Log", StringComparison.Ordinal) || m.Name.StartsWith("Assert", StringComparison.Ordinal)))
                    {
                        continue;
                    }
                    try
                    {
                        // 个别重载用到 .NET Framework 没有的类型（ReadOnlySpan 等），装不上就跳过，不影响别的。
                        if (m.GetMethodBody() != null)
                        {
                            harmony.Patch(m, prefix: new HarmonyMethod(prefix));
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static bool Capture(MethodBase __originalMethod, object[] __args)
        {
            string text = string.Join(" ", (__args ?? new object[0]).Select(a => a?.ToString() ?? "null"));
            lock (Lines)
            {
                Lines.Add(__originalMethod.Name + ": " + text);
            }
            return false;
        }

        public static void Clear()
        {
            lock (Lines)
            {
                Lines.Clear();
            }
        }

        public static string[] Snapshot()
        {
            lock (Lines)
            {
                return Lines.ToArray();
            }
        }
    }

    /// <summary>每个测试用一个独立的 Harmony，测完全部撤掉，互不影响。</summary>
    internal sealed class Stubs : IDisposable
    {
        private readonly Harmony harmony = new Harmony("rcplus.tests.stub." + Guid.NewGuid().ToString("N"));

        public void Prefix(MethodBase target, string prefixName)
        {
            Assert.That(target, Is.Not.Null, "要替换的方法不存在：" + prefixName);
            MethodInfo prefix = typeof(StubBodies).GetMethod(prefixName, BindingFlags.Static | BindingFlags.Public);
            Assert.That(prefix, Is.Not.Null, prefixName);
            harmony.Patch(target, prefix: new HarmonyMethod(prefix));
        }

        public void Skip(MethodBase target) => Prefix(target, nameof(StubBodies.Skip));

        public void Dispose()
        {
            harmony.UnpatchAll(harmony.Id);
            StubBodies.Reset();
        }
    }

    /// <summary>替身方法体（Harmony 前缀）。返回 false = 不再执行原方法。</summary>
    public static class StubBodies
    {
        public static List<object> Calls = new List<object>();
        public static object EvaluateResult;
        public static RemoteWorkerDock CurrentDock;
        public static bool Connected = true;
        public static List<Chore.Precondition.Context> CollectResult = new List<Chore.Precondition.Context>();

        public static void Reset()
        {
            Calls = new List<object>();
            EvaluateResult = null;
            CurrentDock = null;
            Connected = true;
            CollectResult = new List<Chore.Precondition.Context>();
        }

        public static bool Skip() => false;

        public static bool Record(MethodBase __originalMethod)
        {
            Calls.Add(__originalMethod.Name);
            return false;
        }

        public static bool RecordArg(MethodBase __originalMethod, object[] __args)
        {
            Calls.Add(__originalMethod.Name + "(" + (__args.Length > 0 ? DescribeArg(__args[0]) : "") + ")");
            return false;
        }

        private static string DescribeArg(object a)
        {
            if (a is UnityEngine.Object u)
            {
                return u == null ? "null" : "dock";
            }
            return a == null ? "null" : a.ToString();
        }

        public static bool Evaluate(ref MultiDockController.DockPool.Snapshot __result)
        {
            __result = (MultiDockController.DockPool.Snapshot)EvaluateResult;
            Calls.Add("Evaluate");
            return false;
        }

        public static bool ReturnNullDock(ref RemoteWorkerDock __result)
        {
            __result = null;
            return false;
        }

        public static bool GetCurrentDock(ref RemoteWorkerDock __result)
        {
            __result = CurrentDock;
            return false;
        }

        public static bool GetConnected(ref bool __result)
        {
            __result = Connected;
            return false;
        }

        public static bool ReturnTrue(ref bool __result)
        {
            __result = true;
            return false;
        }

        public static bool Collect(List<Chore.Precondition.Context> succeeded_contexts)
        {
            succeeded_contexts.AddRange(CollectResult);
            return false;
        }
    }

    /// <summary>仓库里的文件（mod_info.yaml、源码……）。从测试程序往上找到仓库根目录。</summary>
    internal static class Repo
    {
        public static string Root
        {
            get
            {
                string dir = TestContext.CurrentContext.TestDirectory;
                while (dir != null && !File.Exists(Path.Combine(dir, "mod_info.yaml")))
                {
                    dir = Path.GetDirectoryName(dir);
                }
                Assert.That(dir, Is.Not.Null, "找不到仓库根目录（mod_info.yaml）");
                return dir;
            }
        }

        public static string Read(string relative) => File.ReadAllText(Path.Combine(Root, relative));
    }

    /// <summary>
    /// UnityEngine.Object 的静态构造函数要问引擎一个原生数值（引擎没启动时直接抛 SecurityException）。
    /// 测试里用不到它，在第一次碰 Unity 对象之前把它换成空的。
    /// </summary>
    internal static class UnityShim
    {
        private static Harmony harmony;

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }
            harmony = new Harmony("rcplus.tests.unity");
            ConstructorInfo cctor = typeof(UnityEngine.Object).TypeInitializer;
            if (cctor != null)
            {
                harmony.Patch(cctor, prefix: new HarmonyMethod(typeof(UnityShim).GetMethod(nameof(SkipNative), BindingFlags.Static | BindingFlags.NonPublic)));
            }
        }

        private static bool SkipNative() => false;
    }

    [SetUpFixture]
    public sealed class GlobalSetup
    {
        [OneTimeSetUp]
        public void Setup()
        {
            UnityShim.Install();
            LogCapture.Install();
        }
    }
}
