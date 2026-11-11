# MultiDockController v2

《缺氧》（Oxygen Not Included）mod：让远程控制器在「一对多」模式下配对多个工作坞。这是重新搭的工程，原来的编译产物在 `Dev\MultiDockController`，本工程不会碰它。

## 需要什么

- .NET SDK（本机是 10.0.101，可以编 `net48`；游戏自带的 0Harmony 2.4.2 是 net48 的，所以不能用 net471）
- 游戏装在 `E:\steam\steamapps\common\OxygenNotIncluded`（别处的话见下）

## 编译

```powershell
dotnet build -c Release
```

编完会自动把 `MultiDockController.dll`、`mod.yaml`、`mod_info.yaml` 拷到

```
G:\Documents\Klei\OxygenNotIncluded\mods\Dev\MultiDockController_v2
```

进游戏后在「模组」里启用 **MultiDockController (v2 dev)**。它的 staticID 是 `Lucian.MultiDockController.Dev`，跟原来的 mod 不冲突；两个同时开会重复打补丁，测试时只开一个。

## 改路径

```powershell
dotnet build -c Release -p:GameManagedDir="X:\...\OxygenNotIncluded_Data\Managed" -p:ModDeployDir="X:\...\mods\Dev\MultiDockController_v2"
```

## 目录

- `src/Mod.cs`：入口（`UserMod2`），加载时在 Player.log 里写一行 `MultiDockController v2 loaded`
- `mod.yaml`、`mod_info.yaml`：mod 元数据
- 游戏程序集引用都设了 `Private=false`，不会被拷进输出
