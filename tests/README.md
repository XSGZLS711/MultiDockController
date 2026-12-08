# 自动测试

`RCPlus.Tests` 是远程控制器 Plus 的测试工程（NUnit，跑在 .NET 10 上；模组本身仍是 .NET Framework 4.8）。

- **只能在装了缺氧的 Windows 上跑**：测试要引用游戏自带的 `Assembly-CSharp.dll`、`0Harmony.dll`、Unity 的 DLL，这些不能放进仓库。
- 需要 .NET SDK 10（测试用 .NET 10 跑：游戏程序集用了「接口默认方法」和 netstandard 2.1，.NET Framework 4.8 加载不了）。
- 运行：在仓库根目录 `powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1`。会先按发布的方式编译模组（装到 `_testout`，不碰 Dev），再跑全部测试并出覆盖率（`_testout\<guid>\coverage.cobertura.xml`）。
- 游戏不在默认位置时加 `-GameManagedDir "<游戏目录>\OxygenNotIncluded_Data\Managed"`。

## 能测什么、不能测什么

测试不启动 Unity 引擎，只加载游戏的托管代码（UnityEngine.Object 的原生静态初始化在测试里被换成空的）：
- 作业坞、作业机这类游戏对象用「不跑构造函数」造出空对象（`Fakes.Alive / Destroyed`），按 Unity 6 自己的规则（看 `m_CachedPtr` 是不是 0）模拟「还在 / 已被拆掉」。
- 需要游戏世界的部分（找活、寻路、刷新面板）用 Harmony 临时换成替身（`Stubs`），每个测试结束就撤掉。
- 画面、动画、真实的多线程、读档和退出游戏时的清理顺序测不了，要进游戏验证。

## 测试分组

- `Fix93Tests`：上一轮体检修掉的问题，每条一组，编号对应体检报告。
- `RegressionTests`：全部 Harmony 补丁能否装到当前游戏版本上、按名字反射的私有成员是否都还在。**游戏更新后先跑这个。**
- `LintRules`：只看源码文字的规则（见 `REVIEW.md`）。

## 怎么证明「修复前失败、修复后通过」

同一份 `tests/` 拷到修复前的代码（3.4.0）上也能编译：修复后才有的函数一律用反射找，找不到时以「修复前没有这道保护」失败。
修复前的代码要先在 `MultiDockController.csproj` 里加一行 `<Compile Remove="tests/**" />`（3.4.1 起已经有了）。
