# 远程控制器 Plus：审查规则

给人和 AI 审代码时用。改动先跑 `tests/run-tests.ps1`（编译 + 全部测试 + 覆盖率，只能在装了游戏的 Windows 上跑），再按下面看。

## 这里「坏了」长什么样

- 游戏跳到「哎呀，游戏出现错误」界面（创意工坊版会被游戏自动取消勾选，玩家下次进游戏模组就没了）。
- 游戏更新后模组整个加载失败，或者某个功能静默不灵。
- 读不了旧存档；卸载模组后存档坏掉。
- 作业机不干活、抢活、卡住；控制器面板显示的和实际不一致。

## 每次都要看（同一类问题已经出过两次以上）

### 1. 按名字找原版的私有成员（出过 7 次：12-08 体检严重 2 ×4、轻微 12 ×2，11-20 U60 种子补丁）

- 不在 `static readonly` 初始化里直接 `AccessTools.FieldRefAccess` / `StaticFieldRefAccess` / `MethodDelegate`：改名后这个类每次被用到都抛异常。用 `SafeAccess.Field` / `SafeAccess.Method`，用的地方判空。**lint：`LintRules.L1`**
- 不用 `Traverse.Create(x).Method("名字")`：找不到时什么都不做也不报错。**lint：`LintRules.L2`**
- 大肥鱼（WhaleGirlView）改控制器自己的动画只走 `PlayBuilding` / `QueueBuilding`：复制人操作时控制器动画归原版，直接改会让复制人定住。**lint：`LintRules.L3`**
- 新增按名字反射的成员，要登记进 `RegressionTests.NamedMembers`。**测试：`RegressionTests.R3` 会提醒**
- `[HarmonyPatch]` 只写方法名的，原版有重载时要写参数类型。游戏更新后先跑 `RegressionTests.R1`（全部补丁能装上）和 `R2`（反射目标都在）。

### 2. 拿着已经被销毁的游戏对象（出过 3 次：严重 B、中等 3、中等 4）

- 存起来的游戏对象（每秒的快照、面板行的点击闭包、列表、`Ref`）用之前先 `== null`（Unity 的 `==` 对已销毁的对象也成立）。
- 游戏暂停时 `Sim1000ms` 不跑，快照不会刷新：面板、点击处理不能假定快照是新的。
- 退出游戏 / 读档时（`App.IsExiting`、`KMonoBehaviour.isLoadingScene`）清理顺序不确定，不去叫别的对象做事。

### 3. 几台作业机 / 控制器抢同一样东西（出过 3 次：严重 A、一对多同时挂同一个坞、第二轮 R2-1）

- 原版 `RemoteWorkerSM.SetNextChore` 直接 `chore.Reserve`，不走复制人那套「抢活」逻辑：活的 `driver` 已经是别人时就报错（游戏跳到错误界面）。
- #98 起统一在原版前置条件 `IsPreemptable` 这一步挡（`WorkerNoPreempt`）：来挑活的是作业机时，别人接了的活不算「可以抢」。大肥鱼和复制人两条路都经过它。新加「作业机能做的活」时，如果原版那件活是 `is_preemptable: true`（收获就是），靠的就是这一条，别在别处另加拦截。
- 原版复制人操作那一路（`RemoteChore.PrepareChore` → `dock.SetNextChore`）也会派活，只在大肥鱼那一路拦不够（3.4.1 就漏了这一路）。
- 多台控制器共用的状态（认领、每轮缓存）要想清楚「同一秒里另一台先动了」会怎样。

## 其它约定

- 原版自带的按钮只加不换；原版自带的毛病不动。
- 存档里的东西（组件命名空间和字段名、门禁编号 -711、科技 ID）不能改名。
- 改版本号要三处一起改：`MultiDockController.csproj`、`mod_info.yaml`、`CHANGELOG.md`。**测试：`Fix93Tests.N1`**
- `mod_info.yaml` 只写游戏认识的字段。**测试：`Fix93Tests.N2`**
- 编译时一定带 `-p:ModDeployDir=...`，否则会直接装进 Dev 模组目录（`tests/run-tests.ps1` 已经带了）。

## 跳过

- `legacy/`（旧版反编译源码，只供对照）、`anim/`、`tools/`（美术工具）。

## 输出要求

- 每条问题写 文件:行号 和具体会怎样（玩家做了什么、看到什么）。
- 标 严重 / 中等 / 轻微 / 原有问题；小毛病最多 3 条。
- 开头先写数量；没有要修的就直说。
