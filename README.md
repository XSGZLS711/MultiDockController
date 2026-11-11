# 远程控制器 Plus / Remote Controller Plus

《缺氧》（Oxygen Not Included，仿生升级包）mod。远程控制器不再配对：本星球所有远程作业坞的任务放进一个池子，复制人坐到任意控制器前，就按优先级自动操作最该干活的作业坞。也可以在右下角按钮切到「指定」，只用勾选的作业坞。另外带一个模组设置界面（主菜单 → 模组 → 选项），可以调整作业坞的油耗、科技、数据磁盘等。

这个仓库原来叫 MultiDockController（v1 / v2），现在作为新的创意工坊条目发布：
- staticID 是 `Lucian.RemoteControllerPlus`，和旧版 `Lucian.MultiDockController` 是两个 mod，不要同时启用。
- 组件类型名（`MultiDockController.Components.MultiDockControllerComponent`）和 dll 名保持不变，旧存档照样能读。

## 需要什么

- .NET SDK（本机是 10.0.101，编 `net48`；游戏自带的 0Harmony 2.4.2 是 net48 的，所以不能用 net471）
- 游戏装在 `E:\steam\steamapps\common\OxygenNotIncluded`（别处的话见下）
- 第一次编译要联网，从 NuGet 下载 PLib 和 ILRepack

## 编译

```powershell
dotnet build -c Release
```

Release 编译时会用 ILRepack 把 PLib 合并进 `MultiDockController.dll`（见 `ILRepack.targets`），然后把 dll、`mod.yaml`、`mod_info.yaml` 拷到

```
G:\Documents\Klei\OxygenNotIncluded\mods\Dev\RemoteControllerPlus_dev
```

进游戏后在「模组」里启用 **远程控制器 Plus / Remote Controller Plus (dev)**。启用前先关掉旧的 MultiDockController 和 MultiDockController (v2 dev)。

## 改路径

```powershell
dotnet build -c Release -p:GameManagedDir="X:\...\OxygenNotIncluded_Data\Managed" -p:ModDeployDir="X:\...\mods\Dev\RemoteControllerPlus_dev"
```

## 目录

- `src/Mod.cs`：入口（`UserMod2`），注册 PLib 设置界面
- `src/PlusOptions.cs`：模组设置项
- `src/DockPool.cs`、`src/Components/`：作业坞大池子调度
- `src/SideScreenView.cs`：控制器侧边栏
- `docs/design.md`：设计说明
- 游戏程序集引用都设了 `Private=false`，不会被拷进输出

## 开发流程

代码用 GitHub 管理，`main` 分支始终是"能编译、能进游戏"的状态。

1. **先建 issue**：每个 bug 或新功能先在 [Issues](https://github.com/XSGZLS711/MultiDockController/issues) 里建一条（有现成模板）。
2. **开分支**：从最新的 `main` 拉一个分支，命名用 `feat/…`（新功能）、`fix/…`（修 bug）、`chore/…`（杂项）。
3. **提交 PR**：改完推分支、开 Pull Request，描述里写 `Closes #编号`，按模板勾完检查项。
4. **合并**：进游戏测过没问题再合并到 `main`，对应的 issue 会自动关闭。
5. **发版**：要更新创意工坊时，把 `CHANGELOG.md` 里 `[Unreleased]` 改成版本号，打 tag（如 `v2.0.0`），在 GitHub 上发一个 Release，附上编译好的 mod 压缩包，再上传到创意工坊。正式版的 `mod.yaml` 要把 `staticID` 改回 `Lucian.MultiDockController`。
