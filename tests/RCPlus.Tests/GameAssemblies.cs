using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace System.Runtime.CompilerServices
{
    // net48 没有这个特性；编译器认名字，自己声明一个就能用模块初始化器。
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute { }
}

namespace RCPlus.Tests
{
    /// <summary>
    /// 测试程序集一加载就挂上：游戏的 DLL 不拷进测试输出目录，用到时去游戏的 Managed 目录找。
    /// 只解析框架里没有的程序集（mscorlib / System.* 仍用 .NET Framework 自己的）。
    /// </summary>
    internal static class GameAssemblies
    {
        public static string ManagedDir { get; private set; }

        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Init()
        {
            ManagedDir = Environment.GetEnvironmentVariable("ONI_MANAGED_DIR");
            if (string.IsNullOrEmpty(ManagedDir))
            {
                ManagedDir = typeof(GameAssemblies).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == "GameManagedDir")?.Value;
            }
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string name = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(ManagedDir) || name == "mscorlib" || name.StartsWith("System", StringComparison.Ordinal))
            {
                return null;
            }
            string path = Path.Combine(ManagedDir, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }
    }
}
