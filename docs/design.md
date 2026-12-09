# MultiDockController v2 设计说明

这份文档说三件事：原版「远程控制器 ↔ 工作坞」是怎么配对、怎么派活的；v1.0.0 的 22 个 Harmony 补丁各自在挡什么、真正的病根在哪；v2 打算怎么用最少的补丁实现「作业坞大池子」：控制器不再配对，复制人坐到任何一个控制器前，都能去做本星球所有作业坞能做的活。

对照的代码：

- 原版：游戏 buildid 24423041 的 `Assembly-CSharp.dll`，用 ilspycmd 反编译了 `RemoteWorkTerminal`、`RemoteWorkTerminalSM`、`RemoteChore`、`RemoteWorkerDock`、`RemoteWorkerSM`、`RemoteWorker`、`RemoteWorkTerminalSidescreen`、`RemoteWorkTerminalConfig` 等。反编译结果放在仓库外（`D:\Projects\_vanilla_decomp`），不进仓库。
- 旧版：v1.0.0 反编译源码，原来放在仓库 `legacy/v1.0.0`，3.5.1 起删了（Git 历史里还有：`git show ee6f45e:legacy/...`）。

下文的「控制器」指远程工作终端（RemoteWorkTerminal），「工作坞」指远程工作者坞（RemoteWorkerDock），「机器人」指坞里的远程工作者（RemoteWorker / RemoteWorkerSM），「复制人」指坐在控制器前操作的小人。

---

## 1. 原版是怎么工作的

### 1.1 配对关系：只有两根指针

| 位置 | 字段 | 存档 | 含义 |
|---|---|---|---|
| `RemoteWorkTerminal` | `[Serialize] Ref<RemoteWorkerDock> dock` | 存 | 控制器认的那一个坞。属性 `CurrentDock` 读写它 |
| `RemoteWorkerDock` | `RemoteWorkTerminal terminal` | **不存** | 坞「此刻正被哪个控制器占用」，会话期间才有值 |
| `RemoteWorkerSM` | `[Serialize] Ref<RemoteWorkerDock> homeDepot` | 存 | 机器人的家，跟控制器无关 |

关键细节：

- `CurrentDock` 的 setter 会先对旧坞调 `StopWorking(this)`，再换成新坞。侧边栏点选、旧版延迟切换，最后都走这个 setter。`FutureDock` 只是 `CurrentDock` 的别名（`future_dock` 字段在原版里从来没被赋过值）。
- 坞的 `terminal` 是一把「锁」：
  - `SetNextChore` 和 `StartWorking` 在它为空时占上。
  - `StopWorking(t)` 只在 `t` 就是占用者时才释放。
  - `AvailableForWorkBy(t)` 的判断是「没人占，或者占的人就是 t」。
- 机器人干活用的属性（技能、经验）来自 `HomeDepot.GetActiveTerminalWorker()`，也就是「我家坞的占用控制器上，坐着的那个复制人」。坞的锁指错，机器人的属性也会跟着错。
- 一个坞能干的活来自 `providers`：同一世界里同一行、横向距离不超过 12 格的 `IRemoteDockWorkTarget`。这是坞 OnSpawn 时注册的回调，跟控制器无关。

### 1.2 一次远程作业的完整流程

1. **控制器上线**：`RemoteWorkTerminalSM` 在「`CurrentDock != null` 且通电可用」时进入 `online`，挂一个循环的 `RemoteChore`；条件不满足就回 `offline`（没坞时显示「没有坞」状态）。
2. **复制人找活**：`RemoteChore.CollectChores`
   - 先跑自己的前置条件：有坞、坞里有可用且不缺电的机器人（`HasWorker && Available && !RequiresMaintnence`）、`AvailableForWorkBy(terminal)`、坞可用、子任务前置条件。
   - 再调 `CurrentDock.CollectChores(...)`，用**机器人的** `ConsumerState` 收集坞周围 providers 的 `RemoteDockChore`。
   - 每个子任务包成一个 RemoteChore 上下文（`context.data = 子上下文`，优先级取子任务的），交给复制人比较。
3. **选中**：`RemoteChore.PrepareChore` 记下 `active_subchore`，然后 `CurrentDock.SetNextChore(terminal, 子上下文)`。坞的锁占上，机器人 `SetNextChore` 把子任务 `Reserve` 给自己的 `ChoreDriver`，存进 `nextChore`（排队，还没开始）。
4. **复制人到岗**：走到控制器、开始工作，触发 `RemoteWorkTerminal.OnStartWork` → `CurrentDock.StartWorking(this)` → `remoteWorker.ActivelyControlled = true`。
5. **机器人出动**：`RemoteWorkerSM` 由 `uncontrolled` 转到 `controlled`。在坞里就先播 `exit_dock`，再进 `working.find_work` → `StartNextChore()` → `driver.SetChore(nextChore)`，之后走路、干活都是普通的 chore 流程。
6. **作业期间每帧**：`RemoteWorkTerminal.OnWorkTick` → `CurrentDock.OnRemoteWorkTick`。机器人还在干（`ActivelyWorking`）就返回 false；不在干了，就看还有没有排队的活，没有才返回 true。
7. **结束**：
   - 机器人这件活干完 → `do_work` → `find_work` → `no_work`，`ActivelyWorking = false`。控制器下一帧收到 true，复制人收工。
   - 收工时 `OnStopWork` → `CurrentDock.StopWorking(this)`：坞的锁释放，`ActivelyControlled = false`。
   - 机器人回到 `uncontrolled` → `approach_dock` → 进坞 → 充电、排污、加油 → `idle`（`Available = true`）。
   - `RemoteChore.End` 里，如果子任务还没被机器人真正接手，就 `Reserve(null)` 解除预约，并让复制人 `StopWork(aborted)`。

要点：**原版在整个流程里，每次都现读 `terminal.CurrentDock`**（第 2、3、4、6、7 步各读一次）。从 PrepareChore 到 StopWorking 这段时间里，只要 `CurrentDock` 变了，就会出现「锁占在 A，查询却问 B」。

---

## 2. v1.0.0 的补丁逐个分析

v1 的思路是：`CurrentDock` 平时保持原样，到 `CollectChores` 时**用反射偷偷把 `dock` 字段轮流换成每一个配对的坞**，收集完再换回去；到 `PrepareChore` 时，再按上下文记录的坞偷偷换一次。「偷偷」指的是直接写字段、绕过 setter，所以旧坞的 `StopWorking` 不会被调用。

下面这些补丁，大多是在给这个做法引出的后果打补丁。

| # | 补丁（文件） | 挂在哪 | 挡的现象 | 真正原因（推断） |
|---|---|---|---|---|
| 1 | `RemoteChore_MultiDock_SelectDock_Patch` | `RemoteChore.CollectChores` 前缀（整段替换）、`PrepareChore` 前缀、`End` 前后缀 | 本体：把所有配对坞的活都摆给复制人挑，挑中哪个就绑哪个；End 时推进轮转下标，清掉没会话的坞 | 方法本身就是病根：①收集时改写共享字段，`CollectChores` 可能被多个复制人连续调用、跟别的读者交错，期间 `CurrentDock` 是一个临时值；②`SetDockSilently` 绕过 setter，旧坞的锁和 `ActivelyControlled` 都没释放；③靠 `ConditionalWeakTable` 以「装箱后的子上下文」为键做映射，而上下文是结构体，复制、重新装箱后就对不上，绑定可能丢 |
| 2 | `RemoteWorkTerminalSM_HasAssignedDock_Patch` | `States.HasAssignedDock` 前缀 | 一对多模式下 `CurrentDock` 可能为空，控制器掉线、不派活 | 配对表跟原版的 `dock` 是两套数据。只要 `CurrentDock` 始终是一个真实的坞，这个补丁就不需要 |
| 3 | `RemoteWorkTerminal_SetCurrentDock_DeferWhileWorking_Patch` + `TerminalDeferredDockSwitch` 组件 | `CurrentDock` setter 前缀 | 作业期间换坞，机器人干到一半被收回、活被丢下 | 换坞时机不对。原版 setter 本身没问题，问题在于 v1 和玩家会在会话中途改它。只要换坞只发生在「控制器没人坐、旧坞机器人没排队、没受控」的时刻，就不用延迟队列 |
| 4 | `RemoteWorkTerminal_OnStopWork_ApplyDeferredDockSwitch_Patch` | `OnStopWork` 后缀 | 配合 #3：收工后执行延迟的换坞 | 同 #3 |
| 5 | `RemoteWorkerDock_StopWorking_EnsureReturnHome_Patch` | `StopWorking` 后缀 | 机器人收工后不回家，停在外面 | 旧坞的 `ActivelyControlled` 没被清，因为 #1 绕过了 setter，`StopWorking` 没跑到。这个补丁还会手动把 `Docked = false` |
| 6 | `RemoteWorkerDock_StopWorking_Advance_Patch` | `StopWorking` 后缀 | 收工后子任务仍预约在机器人身上，别人领不了 | 坞的锁跟真实会话错位，`RemoteChore.End` 里「`active_subchore.driver` 没在干就解除预约」这条原版清理没对上号 |
| 7 | `RemoteWorkerDock_StartWorking_ReleaseOrphans_Patch` | `StartWorking` 后缀 | 其它坞被同一个控制器占着（成了孤儿），机器人一直处于受控状态，不回家 | 同 #1、#5：偷换字段留下了没释放的锁。它在每次开工时用 `FindObjectsOfType` 扫全图，开销也大 |
| 8 | `RemoteWorkTerminal_OnWorkTick_DockSanitySweep_Patch` | `OnWorkTick` 后缀 | 同 #7，作业期间每帧扫一遍配对坞，释放孤儿 | 同 #7 |
| 9 | `RemoteWorkerDock_OnRemoteWorkTick_StrictBusy_Patch` | `OnRemoteWorkTick` 后缀 | 机器人还在干，控制器却提前收工 | Tick 问的坞跟机器人实际干活的坞不是同一个（`CurrentDock` 被临时改过、或者被改回旧值），原版逻辑就在问一个闲着的坞 |
| 10 | `RemoteWorkerDock_SetNextChore_SafeGuard_Patch` | `SetNextChore` 前缀 | 原版 `Debug.Assert(this.terminal == null \|\| this.terminal == terminal)` 失败；子任务已经被别的 driver 预约 | 坞的锁不对：上一个会话没释放；或者把活派给了正在忙的机器人。根子还是 #1 |
| 11 | `StandardChoreBase_Begin_ClearDriverResidue_Patch` | **所有** `StandardChoreBase.Begin` 前缀（优先级 800） | chore 开始时 `driver` 字段还残留着旧值 | 预约没被正确解除（见 #6）。这个补丁对**全游戏所有 chore** 生效，用反射清字段，风险最大 |
| 12 | `StandardWorker_StartWork_StateGuard_Patch` | 机器人的 `StandardWorker.StartWork*` 前缀 | 机器人在非空闲状态下被要求开工 → 报错 | 机器人被同时塞了两份活：nextChore 排着，又被切到另一个控制器或另一个坞的会话 |
| 13 | `StandardWorker_StartWork_ArrivalGate_Patch` | `StandardWorker.StartWork` 前缀 | 机器人还没走到工位就开工（瞬移干活） | 很可能是 #5、#7、#8 手动改 `Docked` 和 `ActivelyControlled`，打断了 `exit_dock` / MoveTo 状态，状态机从错误的分支进了 `do_work`。原版流程里不会出现 |
| 14 | `RemoteWorkerDock_StartWorking_Trace_Patch` | `StartWorking` 前后缀 | 只打日志 | 诊断用，v2 不需要 |
| 15 | `RemoteWorkTerminal_OnStartWork_Patch` | `OnStartWork` 前缀 | 空函数，什么都不做 | 遗留代码，删掉 |
| 16 | `RemoteWorkerDock_DockRegistry_Patch` | 坞的 `OnSpawn` / `OnCleanUp` | 自己维护一张全局坞表 | 原版已经有 `Components.RemoteWorkerDocks`（按世界分），直接用 |
| 17 | `RemoteWorkTerminal_AddComponent_Patch` | `RemoteWorkTerminal.OnPrefabInit` 后缀 | 给控制器挂 `MultiDockControllerComponent` | 需要保留，但更规范的做法是挂在 `RemoteWorkTerminalConfig.DoPostConfigureComplete` 后缀上 |
| 18 | `DetailsScreen_AddSideScreen_Patch` | `DetailsScreen.OnPrefabInit` 后缀 | 克隆原版侧边栏 prefab、替换掉原版的 | 不需要克隆，直接在原版侧边栏上加按钮、改行为就行 |
| 19 | `RemoteWorkTerminalSidescreen_AddModeButtons` | 侧边栏 `OnShow`、`SetTarget` 后缀 | 加「一对一 / 一对多」两个按钮 | UI 需求，保留思路 |
| 20 | `RemoteWorkTerminalSidescreen_MultiSelect` | 侧边栏 `SetRow` 后缀 | 一对多模式下行可以多选，并保证一个坞只属于一个控制器 | UI 需求，保留思路；选完用 setter 同步 `CurrentDock` |
| 21 | `RemoteWorkTerminalSidescreen_SetRow_Finalizer` | `SetRow` Finalizer | 吞掉 `SetRow` 的所有异常 | #18 克隆出来的 prefab 加上 #20 改行为，`SetRow` 会抛异常（比如 `GetComponentsInChildren<ToolTip>().First()`）。根子是克隆 prefab，不该靠吞异常来掩盖 |
| 22 | `RemoteWorkTerminalSidescreen_GetTitle_Patch` | `GetTitle` 前缀 | 改侧边栏标题 | 可有可无 |

> 任务说明里写的是 21 个补丁，实际数下来是 22 个补丁类（#14、#15 是空的或只打日志的）。另外 `TraceLog`（376 行）和 `RemoteWorkerCompleteStateUtil`（577 行）是诊断工具，不是补丁。

**结论**：真正的病根只有一个——**会话进行中，「控制器认的坞」不是一个稳定、真实的值**（被反射临时改写，又不走 setter）。#3–#13 都是在下游一个个补症状。v2 只要守住「换坞只在空闲时、只走原版 setter」，这一整串补丁都不需要。

> 2026-11-11 方案调整：Lucian把需求从「一个控制器配多个坞」改成「所有坞放进一个大池子，控制器只是通道」。下面第 3 节起按新方案写。

---


## 3. v2 设计：作业坞大池子

### 3.1 需求

- 本星球所有作业坞能做的远程任务，放在一个统一的池子里。控制器只是给复制人提供一个通道。
- 一个坞可以被多个控制器使用，只是不能同时用；一个控制器也可以使用多个坞。
- 默认不用配对：造好控制器，复制人坐上去，就能做所有坞的活。
- 可以选择「仅限选中的作业坞」，把某个控制器限定在几个坞上。
- 按任务优先级先做高的，再做低的；优先级一样时，几个坞轮流做。
- 不打断正在进行的任务。优先级最高的那个坞要是机器人在充电，先去做次一级的。

### 3.2 核心思路

**不碰原版的派活逻辑，只在安全的时候，用原版 setter 把 `CurrentDock` 换成「池子里最该做的那个坞」。**

原版坞身上的锁（`terminal` 字段 + `AvailableForWorkBy`）本来就保证同一时刻一个坞只被一个控制器操作，所以多个控制器共用多个坞，不需要我们自己做互斥。N 个控制器、M 个坞，最多同时有 min(N, M) 台机器人在干活。机器人用的是「这一单操作它的复制人」的属性，原版也已经处理好。

### 3.3 每秒一次的调度（`MultiDockControllerComponent.Sim1000ms`，主线程）

1. **会话中不动**：下面任何一条成立就跳过：
   - `terminal.worker != null`（有复制人在操作）；
   - 当前坞没被别的控制器锁住，且它的机器人 `ActivelyControlled` 或 `HasChoreQueued()`。后者表示复制人已经领了活、正往控制器走。
2. **列出候选坞**：`Components.RemoteWorkerDocks.GetItems(本星球)`；限定模式下只留勾选的。每个坞的状态：
   - 无机器人：`!HasWorker()`
   - 停用：`!IsOperational`
   - 被其他控制器占用：`!AvailableForWorkBy(terminal)`，或者已被别的控制器选为当前坞（认领表，见第 4 步）
   - 工作中：是本控制器的当前坞，且机器人在受控
   - 充电中：`!Available || RequiresMaintnence`（包括回坞、充电、排污、加油）
   - 空闲：以上都不是
3. **按优先级找活**：只看「空闲」的坞。以坞里机器人的身份调原版 `dock.CollectChores(robot.ConsumerState, ...)`，在主线程跑，所有前置条件都会完整执行。取成功列表里 `CompareTo` 最大的上下文，作为这个坞的「最好的活」。这个比较规则和复制人自己挑活用的是同一套：优先级类别 → 个人优先级 → 优先级数值 → 任务类型 → 路程。
   - **谁用到谁才问（#67）**：`DockPool.Evaluate` 只列坞、判状态，不找活。`Entry.HasTopTask / HasWork` 第一次被读到时才调 `DockPool.TopTask(dock)`。会读它的只有三处：选坞（控制器不在会话中时，只问「允许 + 空闲」的坞）、面板（开着的那台控制器把所有坞问全，列表要显示）、大肥鱼原地等下一单时（`HologramOperator.TryQueueNext`，看别的坞有没有同样或更高优先级的活）。所以控制器都在会话中、面板也没开时，一次都不扫。
   - **一轮只扫一次**：结果和是哪台控制器问的无关，放在 `DockPool.RoundCache` 里所有控制器、大肥鱼、面板共用。一轮 = 控制器的一次 `Sim1000ms` 到下一次为止（`DockPool.BeginRound`）。原版 `SimAndRenderScheduler` 按组件类型分桶（`KMonoBehaviour.simRenderLoadBalance` 默认 false 时一个类型一个桶），所以所有控制器的 `Sim1000ms` 在同一帧里跑，第一台开新一轮。面板上的点击（`ReevaluateNow`）不开新一轮，除非离这一轮开始已经超过 1 秒真实时间（暂停时）。
   - 大肥鱼开工、给原地等着的机器人排下一单时，对自己那个坞照旧现扫一次（`DockPool.TryFindBest`），因为马上要按结果派活。
4. **选坞**：
   - 在所有有活的坞里取「最好的活」最高的那个。
   - **优先级一样时**：从 `roundRobinIndex` 开始，按坞列表顺序轮流。每次会话结束（`Workable.WorkableEvent.WorkStopped`），把下标推到刚用过的坞的下一个。
   - **防抖**：当前坞本身还有活、并且不比别的差，就不换。会话刚结束时不防抖，好让同优先级的坞轮流做。
   - **认领**：一个控制器的 `CurrentDock` 就是它的认领。别的控制器把它当作「被占用」跳过，免得两个控制器同时盯上同一个坞、两个复制人白跑。认领不单独存数据，每次用的时候从所有控制器组件的 `CurrentDock` 现算，不会有残留。认领有 8 秒保护期：过了保护期还没有复制人来操作，别的控制器也可以选这个坞，由原版坞锁决定谁先用上。这样能避免一个没人去的控制器一直霸着坞（比如两个控制器、一个坞的时候）。
5. **没有可做的活**：不占任何坞，`CurrentDock = null`。控制器靠补丁 P4 保持在线、不报警。（11-11 第一次实测发现：旧做法是「没活也占一个坞保持在线」，多个空闲控制器会互相把对方挤掉，每几秒换一次，所有坞都显示被占用，被挤掉的控制器还亮红色感叹号。）
6. **执行**：目标和当前不同才用 `terminal.CurrentDock = 目标` 切换。setter 会调旧坞的 `StopWorking(this)`；这时会话已经不在进行，这个调用是无害的。

### 3.4 补丁清单（4 个）

| # | 补丁 | 作用 |
|---|---|---|
| P1 | `RemoteWorkTerminalConfig.DoPostConfigureComplete` 后缀 | 给控制器 `AddOrGet<MultiDockControllerComponent>()` |
| P2 | `RemoteWorkTerminalSidescreen.RefreshOptions` 前缀（返回 false） | 用新的侧边栏内容替换原版的「选一个坞」列表（见第 5 节） |
| P3 | `RemoteWorkTerminalSidescreen.GetTitle` 前缀 | 标题改成「远程控制器 · 作业坞」 |
| P4 | `RemoteWorkTerminalSM.States.HasAssignedDock` 后缀 | 本 mod 管的控制器一律算「有坞」：空闲时 `CurrentDock` 为 null 也保持在线，不出原版红色「没有作业坞」警告 |

「作业机像复制人一样走」（#20，开关关着时这些补丁都不改任何东西）另有 6 个：

| # | 补丁 | 作用 |
|---|---|---|
| P20a | `GameNavGrids` 构造函数后缀 | 从复制人的 `MinionNavGrid` 里筛出地面 / 梯子 / 滑竿之间的走法，另建一张 `RcPlusRemoteWorkerNavGrid` |
| P20b | `RemoteWorkerConfig.CreatePrefab` 后缀 | 作业机改用这张网格，探测窗口放大到 ±24，动画列表补上 `anim_loco_firepole_kanim` |
| P20c | `RemoteWorkerConfig.OnPrefabInit` 后缀 | 寻路能力换成 `WorkerClimbAbilities`：以坞为中心 25×25 的方框、滑竿只能往下、会开门（#40），锁住的门不过 |
| P20d | `RemoteWorkerConfig.OnSpawn` 后缀 | 加 `WorkerClimbLayer`：爬 / 跳额外扣电，梯子和滑竿上的速度按复制人的比例；#40 起再加原版的 `DoorTransitionLayer`（走到门前先开门） |
| P20e | `RemoteWorkerDockConfig.AddVisualizer` 后缀（私有方法，按名字找） | 范围显示改成 25×25 |
| P20f | `RemoteWorkerDockConfig.DockPathBlockingCB` 前缀 | 范围显示只亮作业机从坞出发真能走到的格子（#31，`ReachableRangeView`，和寻路共用 `WorkerClimbAbilities.CanStep`） |

「门的访问权限里加上远程作业机」（#35，照原版飞寻机 / 侦察者 / 生物机器人的做法）另有 3 个，P20c 里的 `WorkerClimbAbilities.TraversePath` 也多查一步门禁：

| # | 补丁 | 作用 |
|---|---|---|
| P35a | `GridRestrictionSerializer.OnPrefabInit` 后缀 | 门禁编号表（私有字段 `tagToId`）里给 `GameTags.Robots.Models.RemoteWorker` 登记编号 -711，并在这里调 `DoorPermission.PatchSideScreen()` 打 P35b（存档里存的就是这个数，不能改）；原版已登记过就不动 |
| P35b | `AccessControlSideScreen.PopulateRows` 后缀（私有方法）；**不用特性，进存档时手动 `harmony.Patch`，只打一次**（#40） | DLC3 开着时，「机器人」分组在原版三行后面多列一行作业机，调原版私有的 `ConfigureRow(object)` 生成，再把图标换成作业机的头（`head_swap_kanim` 的 `headshape_006`；作业机自己的动画里没有 `ui` 图）。不能在 mod 加载时打：这个类的静态字段 `categoryNames` 初始化时把分组名拷成字符串，打补丁会触发静态初始化，而那时语言还没加载（`Localization.Initialize` 比 `OnAllModsLoaded` 还晚），表头就成了英文 |
| P35c | `RemoteWorkerConfig.OnPrefabInit` 后缀（低优先级） | 没开「像复制人一样走」时，寻路能力从 `CreaturePathFinderAbilities` 换成原版机器人的 `RobotPathFinderAbilities`（会查门禁） |
| P78 | `RemoteWorker.InternalStopWork` 前缀（受保护方法，按名字找） | 作业机停手时，原版会把开始干活前记下的状态栏主栏那一行（`StandardWorker.previousStatusItem`）贴回去；那一行属于一件已经不归它管的活（活已被设备取消，`driver` 不再是它）时清掉不恢复。否则回坞后一直挂着「正在前去制造」（#78）。只改作业机 |
| P84 | `RemoteChore` 构造函数前缀（只在第一次跑） | 复制人「任务」页里远程作业做不了的原因：①模组没活时把 `CurrentDock` 设成空，原版四个查坞的前置条件一起失败，`StandardChoreBase.GetPreconditions` 用不稳定的 `List.Sort` 排序，显示出来的常是「作业机已忙」；改成没坞时只有「有坞」那条失败，说明换成「作业坞没有可完成的任务」。②这些前置条件是 `RemoteChore` 的静态字段，模组加载时打补丁会让它提前静态初始化，说明文字拷成了英文；这里按当前语言重新读。前置条件是结构体，造任务时按值拷，所以必须在第一个任务造出来前改（#84） |
| P89 | `Game.OnPrefabInit` 前缀（只跑一次）；`Mod.OnLoad` 一开始记下 `STRINGS.DUPLICANTS.CHORES` 下的英文原文 | 原版几十个前置条件放在静态字段里（`FetchChore.IsFetchTargetAvailable` 等），说明文字在静态初始化时拷成 string；有模组加载时触发了静态初始化就会拷成英文（任务页「No pending deliveries」）。进存档、还没造任何活时扫原版程序集所有静态 `Chore.Precondition` 字段（很多是 readonly，用 `AccessTools.StaticFieldRefAccess` 改），说明还是英文原文的换成当前语言。P84 另把远程作业五条前置条件的 sortOrder 定成 5～9（有坞、坞能运行、有作业机、没被占、子活），排在「未被允许」等原版通用条件（0～1）之后（#89） |
| P86 | `RemoteWorkerSM.OnSpawn` 前缀（受保护方法，按名字找） | 状态机启动前先探一次路（`Navigator.UpdateProbe(forceUpdate: true)`）。原版作业机只靠状态机 `root` 每 4 秒探一次，刚生成时 `PathGrid` 还是空的，`uncontrolled` 的进入动作里 `Not(CanReachDepot)` 第一下就成立，新作业机先进 `incapacitated.lost`（求救 + 警告），探过路才恢复、绕回 `new_worker` 播组装（#86）；读档时也会闪一下 |

其余功能都不靠补丁（右下角模式按钮也不靠补丁，是组件自己订阅 `RefreshUserMenu` 加的）：
- 调度用 `ISim1000ms`。
- 会话结束用 `OnWorkableEventCB`。
- 侧边栏实时刷新：选中控制器时，组件发现状态变了就 `Trigger(1980521255)`，这是原版侧边栏自己订阅的刷新事件。
- 坞上的状态条用 `KSelectable.AddStatusItem / RemoveStatusItem`。

反射只用两处：`RemoteWorkTerminalSidescreen.targetTerminal`（私有字段，只读）和补丁目标方法名。不写吞掉所有异常的 `try/catch`。

### 3.5 已知的效果和限制

- 不打断正在进行的任务。高优先级的活要等当前这一单结束。
- 只要高优先级的活源源不断，低优先级的就一直等，和复制人自己挑活一样。
- 控制器比坞多时，多出来的控制器没有坞，会显示原版的「没有作业坞」。
- 只在同一个星球内调度。每个坞仍然只能做自己同一行、左右 12 格以内的活（打开 #20 的开关后是以坞为中心 25×25 的方框内、机器人走得到的活）。
- 第 3 步是每秒一次的选择，复制人去领活的那一刻，池子可能已经有变化。最坏的结果是这次领的不是全局最高的那件，或者这一秒没派出活，下一秒会自己纠正。

---

## 4. 存档兼容

- `MultiDockController.Components.MultiDockControllerComponent` 的类型全名和三个旧字段（`oneToManyMode`、`pairedDockCells`、`roundRobinIndex`）原样保留。新增 `restrictToSelected`、`schemaVersion` 两个字段。
- **迁移**：读到 `schemaVersion < 2` 的数据（v1 存档，或者新造的控制器），如果 `pairedDockCells` 非空，就设成「仅限选中的作业坞」，列表照用；空的就是「自动」。然后把 `schemaVersion` 记为 2。`oneToManyMode` 以后不再读。
- v1 存档里的 `TerminalDeferredDockSwitch` 组件，v2 **不需要空壳**。原版 `SaveLoadRoot` 遇到 prefab 上没有的组件类型，会直接跳过那段数据（`reader.SkipBytes`），不报错。
- 原版 `RemoteWorkTerminal.dock` 照常存读；加载后第一次调度会按第 3 节纠正。
- **正式发布时 `mod.yaml` 的 `staticID` 必须改回 `Lucian.MultiDockController`**（现在开发版是 `Lucian.MultiDockController.Dev`），这样升级后会被认作同一个 mod。

---

## 5. 侧边栏 UI（方案 B「作业坞总览」，issue #1）

样式稿：https://claude.ai/artifact/VFcbWdNMU11PWckwiHRmnv（OptionB）。

选中控制器，右侧「远程控制器 · 作业坞」面板从上到下：

1. **状态区**（不可点）：
   - 左边图标：正在用的那个坞的图标；没在用坞时是控制器图标。
   - 第一行（粗体）：「正在使用：炼钢1」/「待命：炼钢1」/「待命」/「空闲」/「没有可用的作业坞」/「还没有勾选作业坞」。
   - 第二行：「挖掘 · 优先级 7」，或者在等的原因（作业坞都在被其他控制器使用、没有可执行的任务……）。
   - 指定模式多一行灰色小字「已勾选 X / Y」。
   - 文字自动换行，状态区按文字高度撑开；名字超过 16 字截断加「…」，完整文字在悬停提示里。
2. **进度条**：状态区下面一条 4 像素的细条，显示机器人正在做的这件活的进度（`Workable.GetPercentComplete`）。没在干活、或者活没有进度时隐藏。
3. **分区标题**：自动模式「本星球的作业坞（Y）」，指定模式「本星球的作业坞（勾选要使用的）」。这一行用的是原版说明文字的位置。
4. **作业坞列表**（两种模式都有，每秒刷新）：
   - 每行：坞图标 + （指定模式下的 `[√]` / `[  ]`）+ 坞名 + 灰色小字的「这个坞附近优先级最高的活」（比如「挖掘 7」，没有就是「无任务」）。
   - 第二行是浅色底、深色字的状态标签：空闲（绿）、工作中（蓝）、充电中（黄）、其他控制器在用（橙）、无机器人 / 停用（灰）。
   - 本控制器正在用的那一行高亮（用原版行的选中底色）。
   - 指定模式下没勾选的行，名字变灰。
   - 每个坞的「最高优先级的活」跟调度用的是同一次扫描（`DockPool.TopTaskCached`），按帧缓存，同一帧里所有控制器共用，不会多扫一遍。
5. **操作**：
   - 指定模式：单击勾选 / 取消。
   - 自动模式：单击把镜头移过去。
   - 任何模式下双击都把镜头移过去。
6. **模式切换**：详情面板右下角的「作业坞：自动 / 指定」按钮，在「停用自动维修」旁边，原有按钮都保留。
7. **控制器自己的状态栏**：一行中性信息（正在使用 / 待命 / 没有可用的作业坞），空闲时不显示。
8. **作业坞上的状态条**：控制器正在操作它时是「正被操控：<控制器名>」，只是被选中、还没开始操作时是「已被选用：<控制器名>」（原来是「远程控制器：<控制器名>」，控制器没改名时会显示成「远程控制器：远程控制器」，2026-11-13 改）。

文字都放在 `MultiDockController.MdcStrings` 里（`LocString`，默认英文）。游戏语言是中文时，用内置的中文覆盖；其它语言的翻译包也可以按同样的 key 翻译。

---

## 6. 测试计划

见交付时的游戏内测试清单。重点：
- 自动模式下多个控制器、多个坞并行；
- 优先级顺序；
- 充电时回退到次一级的活；
- 限定模式；
- 复制人在路上时不换坞；
- 拆坞、机器人被毁；
- 用 v1 存档加载；
- 多个星球。

---

## 7. 远程控制器 Plus（#4 起）

- **身份**：新的创意工坊条目。
  - staticID `Lucian.RemoteControllerPlus`，开发版部署在 `Dev\RemoteControllerPlus_dev`。
  - 组件类型名、命名空间、dll 名不变，旧存档（v1 / v2）照样读得出来。
  - 和旧版 MultiDockController 不能同时启用。
- **设置界面**：PLib（Peter Han）`POptions`。
  - 设置类是 `PlusOptions`（`[RestartRequired]`），游戏启动时读一次（`PlusOptions.Instance`）。
  - #92 起存在 PLib 的共享位置 `mods\config\MultiDockController\config.json`（`[ConfigFile(SharedConfigLocation: true)]`）：原版 `KMod.Mod.Install` 装新版本前会删掉整个安装文件夹，存在 mod 目录里的设置每次更新都会丢。启动时 `PlusOptions.MigrateLegacyFile` 把 mod 目录里还在的旧 config.json 拷过去。
  - 标题和提示用 `STRINGS.RCPLUS.MdcStrings.OPTIONS.*` 这组 key，中文由 `MdcStrings.EnsureLanguage` 在 `OnAllModsLoaded` 时覆盖。
  - PLib 通过 NuGet 引用；Release 编译时由 `ILRepack.targets` 里的 `MergePLib` 合并进主 dll。游戏程序集只做引用解析，不合并。
- **开关**（默认都等于原版）：

  | 开关 | issue | 默认 |
  |---|---|---|
  | 作业坞不再需要润滑油，也不排放粘渣油 | #5、#29 | 关（原版） |
  | 大肥鱼每顿吃几张数据磁盘（滑条 1–10） | #90 | 4 |
  | 科技提前（不勾 = 控制器、作业坞、信号中转站留在原版科技） | #90 | 勾上（#26 的「远程控制」） |
  | 作业机额外能做的活：研究、任务控制站、地热调谐器、做微芯片、做农用工具、香料研磨机、唱摇篮曲、照顾病人、布置陷阱、收获作物（各一个开关） | #90 | 都开 |

- #90 是 #29 之后又放出来的两组，默认值等于 #29–#89 的固定行为（大肥鱼在、25×25），老玩家不受影响。
  `HologramOperator.DisksPerMeal` 在启动时从设置读一次（大肥鱼开关、作业范围 #102 起见下面）。
  作业范围同时管：坞收哪些设备的活（`RemoteWorkerDock.canWork` 补丁，`InDockRange`）、作业机寻路（`WorkerClimbAbilities` 的方框）、
  寻路探测窗口（范围的两倍，至少 1）、放置作业坞时的范围显示（`RangeVisualizer` 方框 + `ReachableRangeView`）。
  额外的活：`MoreDevicesOption.Devices` 每台设备带一个开关，`AddToPrefabs` 只给开着的挂 `RemoteOperableDevice`；收获看 `JobHarvest`（`HarvestOption.AddToPrefabs`）。该组件不存档，关掉后读旧档不受影响。

- #102：大肥鱼开关和作业范围挪进游戏里的建筑面板，每台建筑各管各的，模组设置里不再显示（老键 `AgentEnabled` / `WorkRangeX` / `WorkRangeY` 照旧读写，属性改名 `LegacyAgentEnabled` / `LegacyRangeX` / `LegacyRangeY`，只用来给老存档里已有的建筑定初值）。
  - 作业范围：作业坞上挂 `DockRange`（存档：`rangeX` / `rangeY`，-1 = 老存档没有 → 按老设置），实现原版 `IMultiSliderControl`，配置页出原版多滑条卡片（左右、上下各 0–20）。新造的坞在原版 `BuildingDef.Build` 发的 `NewBuilding` 事件里设成原版范围（左右 12、上下 0）；读档出来的不发这个事件。改了以后：重新筛坞的设备单（原版 `providers` 只在设备登记时用 `canWork` 判一次）、改坞身上 `RangeVisualizer` 的方框；寻路在 `WorkerClimbAbilities.Refresh`（主线程）里读坞的范围。prefab 和建造预览上是原版范围。`CopySettings` 复制范围。
  - 大肥鱼开关：`HologramOperator.agentMode`（存档；-1 = 老存档 → 按老设置，新造的在 `NewBuilding` 里设成开）。关着时走和「控制器不能运行」同一条路（她退场、屏幕熄掉、放开坞），送磁盘 `ManualDeliveryKG.Pause`（打开时照玩家自己的「禁止送货」）。界面是「多端控制器」侧边栏里状态区上面的一行（`SideScreenView.RenderAgentCard`），头像图编进 dll（`assets/agent_*.png`，`tools/whale-vec/avatar.mjs` 画，`AgentArt` 读）。原版一个配置页只有一条紫色标题（取排在最上面那张侧边栏的 `GetTitle`），所以不另开侧边栏。
  - 复制人操作一律不耗磁盘：`DataDiskOption.StripFromPrefab` 不再看大肥鱼开关，总是去掉原版的元素转换器和「有磁盘才运行」条件（3.4.0 的「大肥鱼关 = 回原版耗磁盘」作废）。
  - 控制器左边面板顶端对齐右边详情面板（`SideScreenView.AlignPanelTop`）：量两个面板顶边在屏幕上的差，把列表区域（滚动框外面那层定高的 `LayoutElement`）加高 / 减矮；调了顶端没动就关掉并恢复原高度。

- #29 精简设置：原来的「需要润滑油」「排放粘渣油」合成上面一条（老 config.json 里任一条关着，就迁移成勾上）；下面几样固定，不再是选项：
  - 控制器本身不吃数据磁盘（#7 的「关」）——磁盘只给全息投影当饭。
  - 全息投影代替复制人操作（#9）固定开（#90 起又是设置，默认开）。
  - 作业机能操作更多设备（#22）、作业机戴技能帽（#24）、作业机继承操作者属性（#8）、作业机像复制人一样走（#20）固定开。
  - 代码里对应的 `Enabled` / `Disabled` 写死成常量，下文说「开关关着时」的分支已经走不到，保留没删。
- #6「研究提前一级」开关已删掉，由 #26 的新科技「远程控制」取代（见 7.6）；#90 起「远程控制」本身可以在设置里关掉（「科技提前」）。

### 7.1 #5 润滑油 / 粘渣油

- **原版**：
  - 机器人被操作期间，每秒耗 1/30 kg 润滑油（`GameTags.LubricatingOil`），等量变成粘渣油（`LiquidGunk`）存在身上。
  - 回坞后的保养顺序：充电 → 排粘渣 → 加油。
  - 坞有一进一出两个液体接口：`ConduitConsumer` 进润滑油，`ConduitDispenser` 出粘渣油。
- **开关**：#29 起只剩一条「不再需要润滑油，也不排放粘渣油」，勾上就两样都去掉（粘渣油本来就只能由消耗的润滑油变来）。「耗油但不产渣」这种组合不再提供。
- **新增补丁**（P6–P10）：
  - P6 `RemoteWorkerDockConfig.CreateBuildingDef` 后缀：去掉接口。
  - P7 `DoPostConfigureComplete` 后缀：去掉 consumer / dispenser，挂 `LubricantCleanup`：旧存档里坞的存储（生成时）和坞里机器人身上的存储（每秒检查，每台机器人一次）中用不上的油 / 渣装瓶掉出来，钢不动。
  - P8 `RemoteWorkerSM.TickResources` 前缀：只耗电，或者耗电 + 耗油但不产渣。
  - P9 `RemoteWorkerSM.States.InitializeStates` 后缀：在 `drain_gunk` / `fill_oil` 两个状态的 Enter 最前面插一个 `GoTo`，原版的 `ToggleWork`（连动画）不会开始。
  - P10 `RemoteWorkerOilMonitor.Oil` getter 后缀：不需要油时，当成油是满的，不出缺油提示。
- 两个开关都打开时，以上补丁都直接放行，行为和原版完全一致。

### 7.2 #8 继承操作者属性

- **原版已经继承的**：
  - `RemoteWorker.GetAttributes` / `GetAttributeConverter` 返回「家坞的占用控制器上，坐着的复制人」的属性表，所以工作速度、各种工作属性换算都取自操作者。
  - 收集任务时，`consumerState.resume` 用的是操作者的履历，所以技能许可也取自操作者。
- **机器人自己的**：移动速度。`Navigator.defaultSpeed` 固定为 1，没有运动属性加成。
- **做法**：
  - `Workable.WorkableEvent.WorkStarted` 时，把当前坞机器人的 `defaultSpeed` 设成 `BipedTransitionLayer.GetMovementSpeedMultiplier(操作者的 MovementSpeed 换算)`，也就是 max(0.1, 1 + 运动 × 0.1)；
  - 收工（`WorkStopped`）后机器人仍按操作者的速度走回坞，组件每秒检查，机器人进坞且没人操作时才恢复为 1。坞的格子和速度记在控制器组件的存档字段里（`speedBoostedDockCell` / `speedBoost`），回坞路上存读档后第一次每秒检查时重新设回去。
  - 换人 = 先 Stopped 再 Started。不需要补丁。
- 已知限制：走路动画的播放速度没有跟着变，机器人快的时候脚步会显得有点滑。

### 7.3 #22 作业机能操作更多设备

- **原版**：作业坞只收集 `Components.RemoteDockWorkTargets` 里登记的设备（实现 `IRemoteDockWorkTarget`）交出来的那一件活，并且只看坞那一行左右 12 格。登记过的只有：需要人操作的 `ComplexFabricator`、堆肥、海水淡化器清盐、冰冷风扇、烟熏炉清理、原油精炼器、油井泄压、人力发电机、牧场站一族、收蜂巢、基因 / 遗物分析站。
- **做法**：给更多设备挂 `RemoteOperableDevice : RemoteDockWorkTargetComponent`（`[SkipSaveFileSerialization]`，不进存档）。设备每新建一件指定类型的活就记下来，作业坞来要时交出一件还活着（`provider != null` 且没完成）的。领活、走路、干活、技能（`consumerState.resume` 取操作者）、属性（`RemoteWorker.GetAttributes` 取操作者）全是原版流程。
- **名单**（设备 → 活的类型）：研究站 / 超级计算机 / 两种虚拟天象仪 / 材料研究终端 / 两种任务控制站 / 地热调谐器 → `Research`；电力控制站 → `PowerFabricate`；农业站 → `FarmingFabricate`；香料研磨器 → `Cook`；孵化器 → `EggSing`；医务站 / 病诊站 / 分诊床 → `Doctor`（病人的 `GetDoctored` / `Heal` 等不算）；三种小动物陷阱 → `ArmTrap`。DLC 没装的设备不在 `Assets.BuildingDefs` 里，自动跳过；已经有 `IRemoteDockWorkTarget` 的不重复挂。
- **不加望远镜**：`Telescope` / `ClusterTelescope` 开工时 `worker.GetComponent<CreatureSimTemperatureTransfer>().enabled = false`，作业机没有这个组件，会空引用。
- **新增补丁**：
  - P22a `GeneratedBuildings.LoadGeneratedBuildings` 后缀：给名单里的设备 prefab 挂组件（开关关着不挂）。
  - P22b `StandardChoreBase` 所有构造函数后缀：活建好后按类型和所在物体找组件记下来。开关关着时第一行就返回。

### 7.3.1 #57 作业机收获农作物

- **原版**：`Harvestable` 成熟后（或玩家标记收获）建 `WorkChore<Harvestable>(ChoreTypes.Harvest)`，无技能要求、10 秒；`OnCompleteWork` 记 `completed_by` 后触发 1272413801，`Crop` 在植物位置生成收获物（掉地上，由搬运工搬走，复制人也一样）。
- **做法**：沿用 7.3：`EntityConfigManager.LoadGeneratedEntities` 之后给所有带 `Harvestable` 的 prefab 挂 `RemoteOperableDevice`（活类型 `Harvest`）。植物还有 `Uprootable` 等别的 Workable，所以 `RemoteOperableDevice.Approachable` 有 `Harvestable` 时用它。
- **原版空引用**（收获者是作业机时）：`PlantFiberProducer.OnHarvest` 取 `completed_by.GetComponent<MinionResume>()`；`SeedProducer.CropPickedInternal` 取 `worker.GetComponent<AttributeConverters>()`。作业机两个都没有。
- **新增补丁**：
  - P57a `EntityConfigManager.LoadGeneratedEntities` 后缀：给能收获的植物挂组件。
  - P57b `PlantFiberProducer.OnHarvest` 前缀：收获者是作业机时，技能按大肥鱼（`HologramAbility.HasPerk`）或控制器上的复制人（`HomeDepot.GetActiveTerminalWorker()` 的 `MinionResume`）判断。
  - P57c `SeedProducer.CropPickedInternal(WorkerBase, bool)` 前缀：收获者是作业机时，照原版逻辑重算，属性用 `RemoteWorker.GetAttributeConverter`（已按大肥鱼 / 操作者给），`canMutate` 原样传给 `ProduceSeed`。U60-763796 起原版有两个同名重载，单参数的只是转调，所以补丁要写明参数类型（#80：只写名字时 Harmony 报 Ambiguous match，整个模组加载失败）。
- 只做收获，不做照料作物（Lucian 选定）。
- **拿工具枪的活（#85）**：原版干活分两种。操作建筑的活 `Workable.GetAnim` 只给覆盖动画，原版作业机只做这种；`multitoolContext` 有值的活（收获、挖、建……）会新建 `MultitoolController`，一进来就 `root.ToggleSnapOn("dig")`，到干活的人身上找 `SnapOn` 把工具枪挂到右手，再播 `dig_*` 动作。作业机没有 `SnapOn`，原版 `Debug.LogError`（「RemoteWorker does not have component SnapOn」）后空引用，游戏崩溃——收获从 #57 起就会崩，当时没进游戏验证。`src/WorkerMultitool.cs`：
  - P85a `RemoteWorkerConfig.CreatePrefab` 后缀（3.5.1 起和 P20b 合在 `Patches.RemoteWorkerConfig_CreatePrefab_Patch`）：补 `anim_construction_default_kanim` / `anim_construction_firepole_kanim`（工具枪动作），挂 `SnapOn`，调原版 `BaseMinionConfig.SetupLaserEffects` 建光束。
  - P85b `EntityConfigManager.LoadGeneratedEntities` 后缀（3.5.1 起和 P57a 合在一个补丁类）：把复制人 prefab 上 `pointName == "dig"` 的挂点原样拷给作业机（这时复制人 prefab 一定建好了；不自己抄表）。
  - 以后再把别的拿工具枪的活交给作业机，不用再补这些。`ArmTrapWorkable` 只有 `CanBeArmedAtLongDistance` 时才用工具枪，原版没有陷阱开这个，所以 #22 的陷阱不受影响。

### 7.4 #24 作业机戴技能帽

- **要哪个技能**：先看 `Workable.requiredSkillPerk`，空的话再看作业机当前这件活的 `HasSkillPerk` 前置条件的参数（电控站、农业站是这样加的）。
- **哪顶帽子**：`Db.Get().Skills` 里带这个技能许可、有 `hat` 的技能中 `tier` 最低的那个，和复制人学会这个技能时得到的帽子一样。
- **戴 / 摘**：`MinionResume.ApplyHat(hat, 动画控制器)`，原版复制人换帽子用的就是它；作业机本来就有复制人的身体和帽子槽（`Accessorizer`）。
- **新增补丁**：
  - 戴摘时机（#55）：出坞就戴，换活才换，回坞才摘；收工不摘。
  - P24a `Workable.StartWork` 后缀：出坞（`RemoteWorkerDock.ExitableDock`）时按排着的第一件活（`RemoteWorkerSM.nextChore`）戴帽子；坞里的其它动作不动帽子；真正开工时按这件活兜底更新。
  - P24b `RemoteWorkerSM.StartNextChore` 前缀：接到新活时按新活换帽子（一样不动，不需要技能就摘）。原来 #24 的 `Workable.StopWork` 后缀（收工就摘）已删掉。
  - P24d `RemoteWorkerDock.EnterableDock.OnCompleteWork` 后缀：进坞完成（`Docked = true`）后摘帽子。
  - P24c `RemoteWorkerConfig.OnSpawn` 后缀（3.5.1 起和 P20d 合在 `Patches.RemoteWorkerConfig_OnSpawn_Patch`）：作业机生成 / 读档时摘帽子，免得存档时戴着。
- 开关关着时三个补丁第一行就返回。
### 7.6 #26 新科技「远程控制」

- **要什么**：远程控制器和远程作业坞不再由原版「数据科学」（眼冒金星 DLC 第 7 级）解锁，改由新科技「远程控制」解锁；新科技摆在「信息处理」正下方，研究点数和信息处理一样。
- **做法**（`RemoteControlTech`，参考 Sgt_Imalas 的 UtilLibs/TechUtils 和 Robo Rockets 加科技的写法）：
  - `ResourceTreeLoader<ResourceTreeNode>` 构造函数后缀：在科技树图里加节点 `RCPlusRemoteControl`，x 和信息处理（`DupeTrafficControl`）一样，y 在它下面。图里的 `height` 比研究界面画出来的卡片矮很多（卡片按建筑行数撑高），所以间距不按 `height` 算，而是用原版科技树同一列上下相邻节点的最小间距（保底 2.6 倍 `height`），和同一列别的节点挨得太近就再往下挪一格（第一版按 `height` 隔开，和信息处理叠在一起了）。所有指向信息处理的节点（原版是高级自动化）也指向新节点，所以前置一样、层级一样；原版按层级算研究点数（`TECH_TIERS`），点数自然一样。
  - `Techs.Init`：前缀登记科技名字（`STRINGS.RESEARCH.TECHS.RCPLUSREMOTECONTROL.NAME/DESC`，`Tech` 构造时就读名字）；后缀把两个建筑从所有科技的 `unlockedItemIDs` 里拿掉，建新 `Tech`。没开仿生增强包时原版没有这两个建筑，就不建科技（`Techs.Load` 会跳过没有科技的节点）。
  - `Research.OnDeserialized` 后缀：原来解锁它们的科技（数据科学 / 本体的 DataScienceBaseGame）已经研究完的存档，新科技直接 `Purchased()`，已经能造的不会变成不能造。
- 研究界面的连线是按 `requiredTech` 画的，新节点不需要 edges。
### 7.4 #9 全息投影（机制）

- **代价**：数据磁盘，用的就是控制器原版的磁盘格和送磁盘任务。Lucian 定的，一开始做的食物 / 三角饭团方案已经放弃。
- **优先级**：控制器里有磁盘（≥ 1 张）时由全息操作，复制人不来。
  - 做法：组件每秒把「由全息接管的控制器」登记进 `HologramRegistry.SetControlled`；P15（#89 起）在 `RemoteChore` 构造函数后缀里给每件远程任务加一条前置条件「大肥鱼代理中」（sortOrder 2），这些控制器的任务复制人领不了，任务页里显示这个原因（以前是 `CollectChores` 前缀直接不给任务，复制人整行消失）。
  - 已经领了这单、正在走过来或已经坐下的复制人，做完这一单，然后全息接手（`DockPool.IsSessionActive` 为真时全息不开工）。
  - 没磁盘或开关关着时，复制人按原版操作。
- **组件 `HologramOperator`**（每个控制器都挂，开关关着时什么都不做）当操作者，每秒一次：
  - 有会话时：如果复制人坐下了，全息退出；否则（#46 起干活时不再按秒扣磁盘，磁盘按一日三餐扣，见下面啾啾一节）`dock.OnRemoteWorkTick` 返回 true（这单做完）后不马上收工（#44）：机器人留在原版 `controlled.no_work` 原地站着，最多等 `LingerSeconds`（5 秒，不扣磁盘），每秒 `TryFindBest` 找下一单，找到就 `dock.SetNextChore` 让它从原地接着做；电量低（`RequiresMaintnence`，原版 < 12 焦）、没磁盘、坞停用、调度器换坞、啾啾到点吃米团、或别的坞有同样或更高优先级的活时立刻 `StopWorking`；超时也 `StopWorking`。原版作业机没有空闲宽限期，电量到 0 只挂图标、不停机。
  - 没会话时：控制器前没人、也没人在来的路上，调度器选的 `CurrentDock` 机器人可用、有磁盘。满足就把机器人登记进 `HologramRegistry`，清掉它身上上一个复制人的履历，按全息的技能用 `DockPool.TryFindBest` 挑活，然后 `SetNextChore` + `StartWorking`。
  - 磁盘用完：不再开新会话，手上这件活照常做完。
- **和 #7「控制器消耗数据磁盘」的四种组合**：

  | #7 | 全息 | 结果 |
  |---|---|---|
  | 开 | 关 | 原版 |
  | 关 | 关 | #7 原样：去掉送磁盘、转换器和「有磁盘才运行」条件 |
  | 开 | 开 | 复制人操作时原版照常扣；全息操作期间用 `ElementConverter.SetAllConsumedActive(false)` 暂停原版转换器，由全息自己扣，收工恢复，不会重复扣 |
  | 关 | 开 | 去掉转换器和「有磁盘才运行」条件（复制人操作免费、不受磁盘限制），但保留磁盘格和送磁盘；只有全息操作才扣，旧存档的磁盘也不掉出来 |

- **能力的接缝 `HologramAbility`**（#32，2026-11-13 Lucian 定的；之前是方案 B：固定 5 级 + 5 个一级技能）：
  - 技能：当前所有活着的复制人会的 perk 合集（逐个用原版 `MinionResume.HasPerk` 问，学过的技能和仿生人装着的技能包都算），每秒随 `Refresh()` 更新。不是一开始就全会。
  - 属性：所有带属性换算器的属性，每项取当前活着的复制人里这一项的最高值（逐项取最高）；没有复制人时是属性初始值。`Refresh()` 每秒由 `HologramOperator` 在主线程调一次，换掉机器人属性表上的修正。
  - 换方案只改这个类。
- **补丁**：
  - P12 / P13 `RemoteWorker.GetAttributes` / `GetAttributeConverter`：全息时取全息的属性。
  - P14 `ChorePreconditions` 构造函数：`HasSkillPerk` 认全息的技能。对象有两种：正在被全息操作的机器人（`HologramRegistry.Contains`），以及有磁盘的控制器所在星球上、没有复制人在操作的机器人（`HologramRegistry.IsHologramCandidate`，#32）。后一种是给调度器用的：它在会话开始前就替每个坞挑活，之前机器人还没登记，要技能的活在这一步就被筛掉了。
    #87：复制人操作（没有磁盘）的控制器也有同样的问题。`DockPool.TryFindBest` 扫描前把作业机的履历换成「正坐在用这个坞的控制器上的复制人」的；没人坐着就置空并标记 `DockPool.IsScanningForDuplicant`，这时 `HasSkillPerk` 按全体复制人技能合集（`HologramAbility.HasPerk`）、`IsNotARobot` 直接放行；扫完恢复原来的履历。原版里会这个技能的复制人才会来领，所以和原版派人的结果一致。
    #75 同一个补丁里把 `IsNotARobot` 也放宽给这两种机器人：原版这条只看 `consumerState.resume != null`，复制人操作时作业机借他的履历能过，大肥鱼操作时履历被清空过不了。原版登记成远程任务、又带这条的只有熏炉清空（`FoodSmoker`）。
  - P16（#98）`ChorePreconditions` 构造函数（`WorkerNoPreempt`，3.5.1 起和 P14 合在同一个补丁类）：把 `IsPreemptable` 包一层，来挑活的是作业机（`consumerState.worker is RemoteWorker`）、活已经有别人（`driver` 不是它自己）时不算可以抢。原版收获是可以抢的活（复制人抢时 `ChoreDriver.BeginChore` 先让对方 `Fail`），作业机接活却用 `RemoteWorkerSM.SetNextChore` → `Reserve`，不抢，`driver` 已有人就报错。大肥鱼（`DockPool.TryFindBest`）和复制人（原版 `RemoteChore` 收坞的活，开工前在主线程重跑子活前置条件）两条路都经过这一步。
  - P15 `RemoteChore` 构造函数后缀：加前置条件「大肥鱼代理中」，全息接管的控制器复制人领不了任务。
  - 注册表都是写时复制，后台线程读也安全。
- **状态栏**：「大肥鱼：操作中 / 待命 / 缺少大白饭」，都是中性信息（2026-11-13 Lucian 让把「全息投影」改成「大肥鱼」、去掉括号里的磁盘数；磁盘数挪到悬停提示里）。
- **存档**：没有新的存档字段（磁盘就在原版的格里）。读档时如果全息正在会话中，会话不会恢复（原版的坞锁本来就不存档），机器人回坞后重新开始。
- **移动速度**（#32）：全息开工时和复制人一样走 `MultiDockControllerComponent.BeginSpeedBoost`，倍率按全息的运动属性（即复制人里最高的）算，回坞后恢复。

### 7.5 #18 控制器里的啾啾（常驻）

- **样子和动作**：全部用代码画（`tools/whale-vec`，矢量、逐帧渲染），关节数据取原版复制人操作控制器的动画，所以她戴头盔、按控制台的每一帧都和控制器对得上。预览在 `docs/art-preview/vec/`。早先的两套做法（即梦视频逐帧的「吃」、原版骨架换部件的人偶）已经撤掉。
- **流程**（`WhaleGirlView`，`HologramOperator` 每秒调一次 `Tick(该不该在, 是不是在干活)`）：
  - 有数据磁盘、控制器能运行、没有复制人在操作：屏幕里的小鲸鱼醒来，一团蓝光从屏幕落到台子上，她从脚往上扫描成形、上色、睁眼打个招呼，然后摘着头盔待机：站着呼吸（重心在两只脚之间换、眨眼、偶尔看过来）播一两遍，再随机来一段小剧情（瞟一眼屏幕点点头、踩着拍子哼歌、伸懒腰打哈欠、发现你在看她就挥手、站着打瞌睡惊醒）。
  - 全息接到活：「！」一下精神起来、握拳打气，戴上头盔操作（原版五种操作动作随机），活干完再戴 6 秒，接连有活不用反复摘戴，然后摘头盔、甩甩头把头发抖开，回待机。
  - 一日三餐（#46）：每顿吃一个三角米团（约 9 秒：转过身张开手等磁盘变成米团，双手包着小口咬三口、鼓着腮帮子嚼，最后捂着脸颊、合十「谢谢款待」），开吃时 `HologramOperator.EatMeal` 从磁盘格扣 `DisksPerMeal`（4 张，不够就吃剩下的，一张没有就不吃）。饭点由 `Meals` 按游戏时钟算：周期第 0 / 225 / 450 秒，每台控制器按格子编号错开 0–36 秒；顿编号 = 周期 × 3 + 第几顿。吃到第几顿存在 `HologramOperator.lastMealSlot`（`[Serialize]`，新控制器和旧存档是 `int.MinValue` = 还没吃）。手上有活先做完；吃的时候不接新活（`HoldsNewJobs`，最多压 25 秒，超时就不再为这一顿压活，下次空下来再吃）；错过的顿不补，回来时这一顿没吃就先吃。
  - 能不能上岗 = `CanOperate`：有磁盘，或者这一顿吃过了（管到下一顿）。复制人让位、调度器按大肥鱼挑活、状态栏、她在不在台子上都看这个。她的动画素材缺失时由 `EatWithoutView` 直接按顿扣。
  - 磁盘用完或断电：做完手上这件，行个屈膝礼、挥挥手，从头往下化成蓝光飞回屏幕，屏幕上留一只睡着的小鲸鱼。
  - 复制人来接手：马上撤掉，控制器交还原版。
  - 不存档：读档后从「不在」开始，有磁盘就重新登场。
- **衔接**：每一段都播完才决定下一段，各段头尾都是同一个站姿，所以不会从半中间跳。唯一的例外是来活时待机那一段还剩一秒以上（小剧情最长 5 秒多）：不等它播完，直接切到「！」那一段。待机的每一段导出时前面都垫过一遍呼吸，头发的摆动接得上。
- **控制器自己的动画**由 `WhaleGirlView` 带着播：她在台子上不干活时停在 `working_pre` 第 46 帧（机器亮着、前栏杆在她身前、头盔挂着）；戴头盔 = `working_pre` 第 39 帧起；操作 = 同一个 `working_loop_N`；摘头盔 = `working_pst` 开头（第 18–35 帧和 `working_pre` 第 46 帧是同一个画面）；退场 = `working_pst` 第 36 帧起，再回 `off`。
- **文件**：`anim/assets/rcplus_jiujiu_*`，9 个 kanim（idle_a / idle_b / idle_c / eat / flow / work_a / work_b / work_c / mon），每个一张图集（mod 的多张图集按文件系统顺序对号，不同系统不保证；单张不超过 4096），合计约 4600 万像素。每帧是一整张画好的图，位置记在 symbol 帧的外框里，anim 里是单位矩阵。由 `tools/whale-vec/render.mjs game` + `pack_kanim.py` 生成（自己写 kanim 二进制，和 kanimal 的输出逐字节核对过），`check_kanim.py` 把 kanim 读回来和预览逐帧比较。
- **头盔**：原版美术不进仓库。戴头盔的帧分两层（头盔下面 `jj`、头盔上面拉头盔的手 `jj_top`），中间夹 `helmet_int` / `spring2` 两个占位 symbol（透明、帧数和原版一样）；运行时用 `SymbolOverrideController` 换成 `anim_interacts_remote_terminal_kanim` 里的那两个 symbol，变换用的是原版的矩阵加上她头的位置修正。换不上只是没有头盔，日志里有一条警告。
- **每个 kanim 一个特效 controller**（`FXHelpers.CreateEffect`，带头盔的用 `CreateEffectOverride`），层级 `BuildingUse`（和复制人操作时同一层：在控制器前面、前栏杆后面），`VisibilityType.OffscreenUpdate`（镜头不在也照常播完，流程靠「播完了」往下走；另有超时兜底。不能用 `Always`：它走不受暂停影响的时间，游戏暂停了她还在动）。换 controller 时旧的晚一帧再关，免得空一帧。

### 7.7 #65 跨星球作业坞（眼冒金星）和饱腹值

**原版事实**：控制器和坞之间没有按星球绑定。`RemoteWorkTerminal.CurrentDock` 只是一个 `Ref`；`RemoteChore` 的前置条件只看坞的状态；子活由 `dock.CollectChores` 用作业机自己的 `ConsumerState` 在坞那颗星球上收，作业机也在那边走。限制只在列表：`Components.RemoteWorkerDocks` 按 `WorldId` 分组。`pairedDockCells` 存的格子编号在眼冒金星里全局唯一，存档不用改。

**做法**（`src/CrossWorld.cs`）：
- `DockPool.WorldDocks` 改成 `CrossWorld.Docks`：本星球的坞在前，后面接上「有在线中继器」的外星的坞（按星球编号）。调度器、大肥鱼、速度恢复都走这一个入口。
- 新建筑 `RCPlusRemoteRelay`（`RemoteSignalRelayConfig` + `RemoteSignalRelay`），照原版 `LogicInterasteroidSenderConfig` / `LogicBroadcaster`：同一个 kanim、同样的看天规则（`Grid.ExposedToSunlight > 0`，火箭舱内永远算看得见，看不见时用原版 `NoSurfaceSight` 状态并置 `Operational` 标志）、同样的距离规则（`AxialUtil.GetDistance(两颗星球的星图位置) <= LogicBroadcaster.RANGE`）。多了 60 W 耗电。`GetRequiredDlcIds = EXPANSION1`。
- 接力（`CrossWorld.Links`）：从控制器所在的星球出发一圈圈往外扩，每一跳不超过 `LogicBroadcaster.RANGE`，落脚点必须是有中转站在运行的星球或火箭；扩不到的记「超出范围」。控制器自己的星球不需要中转站。
- #69 起它叫「信号中转站」，有自己的外观和动画（kanim `rcplus_signal_relay`，画法和动画在 `tools/relay-anim/`，`pack_relay.py` 直接写出 build / anim / 图集）：2×3 格、120 W、精炼金属 200 kg、自动化输入口（`LogicOperationalController`，端口在右下那格）。看天改成占的两列都要看得见。`RemoteSignalRelay` 里一个小状态机按「断电 off / 待命 on / 中转中 working_loop / 看不见太空 nosky」播：每段播完（`onAnimComplete`）再决定下一段，循环段也一圈一圈地播，别的切换都经过 on，所以首尾总能接上。「中转中」= 有别的星球上的控制器正在操作这颗星球的坞（`MultiDockControllerComponent.AnyRemoteSession`）；「看不见太空」= `Operational` 的其它条件都满足、只差 `SpaceVisible`。没有新增 Harmony 补丁。
- 科技：`Techs.Init` 后缀里加进本模组的「远程控制」（`RCPlusRemoteControl`，没有这项科技时退回原版 `AdvancedScanners`）。建造菜单：`GeneratedBuildings.LoadGeneratedBuildings` 前缀（和 P22a 同一个补丁类）登记名字并 `ModUtil.AddBuildingToPlanScreen("Equipment", …, "operations", RemoteWorkerDockConfig.ID)`，也就是「站台」里紧跟远程作业坞。`GetRequiredDlcIds` 返回 `{ EXPANSION1_ID, DLC3_ID }`：两个都要开；研究界面图标的角标颜色取数组最后一项（`ResearchEntry`），所以是仿生增强包的紫色。
- 断电立刻关机：`RemoteSignalRelay.CutPower`（`OperationalChanged` 和每 200 ms 各查一次）发现该是断电的样子，就不等当前这段播完，直接播 `on_pst`（正处在看不见太空的样子就播 `nosky_off`）。别的切换照旧等一段播完。
- 放置预览 / 等待建造用的 `place` 是蓝图形态，姿势和建造菜单图标一样（光环浮着、灯球伸出来），造好以后才按实际状态播。原版的画法（对着原版远程控制器的贴图看的）是白色线稿：只有手绘感的白线，面是透明的，外轮廓粗一点、细节线细一点，铆钉是小白点，前面的部件挡住后面的线，游戏再整体染色。`tools/relay-anim/art.mjs` 的 `blueprint()` 把部件换成黑底白线，`pack_relay.py` 叠好以后把黑算成透明；建造菜单图标是 build 里的 `ui` 部件；图标大小 = 这个部件外框的宽高（动画单位）除以 4，和贴图像素无关（`Def.GetSpriteFromKAnimFile` 按外框宽算 `pixelsPerUnit`，`PlanBuildingToggle` 再 `SetNativeSize` 后除以 4），所以把 `ui` 的外框缩到 380 个单位高（原版图标大多 230–300）。
- 音效（`RelaySounds`）：原版建筑音效是一张表（`GameAudioSheets.events`，键是「动画文件名.动画名」，`AnimEventManager.PlayAnim` 播动画时去查）。在 `LoadGeneratedBuildings` 前缀里（`Assets.OnPrefabInit` 里它排在 `GameAudioSheets.Initialize` 后面）给 `rcplus_signal_relay_kanim` 登记几行（反射调私有的 `AudioSheets.CreateSound`）：声音用原版太空扫描仪 `meteor_detector_kanim` 的（类型、最短间隔从它在表里的行读），放在第几帧按中转站自己的动作定（`Cues`）。没有整行照抄，因为两边的长短和节拍差太多（第一版照抄加帧号取余，待命一圈里挤了十几声）。听不听得见、暂停都走原版那套。启动时日志里有一行 `relay sounds: …` 列出登记了哪些、哪些在表里找不到。
- `DockPool.PickTarget`：优先级相同且一个在本星球、一个在外星时选本星球；防抖也不会把控制器留在外星的同级活上。
- 中继器断开：外星的坞从列表里消失，没有会话时调度器下一秒就换坞；大肥鱼正在操作的话 `HologramOperator.TickSession` 发现 `!CrossWorld.Connected` 立刻收工。复制人正在操作时让他把这一单做完。
- 面板：`Snapshot.Links` 非空时 `SideScreenView` 在每组坞前插一行标题（复用原版行 prefab，不可点）。

**饱腹值**（替代 7.5 里 #46 的按钟点三餐，`Meals` 已删）：`HologramOperator.fedSeconds`（`[Serialize]`）。`EatMeal` 加 `SecondsPerMeal × 吃的张数 / DisksPerMeal`（200 秒 / 4 张）；`TickSession` 里作业机有活在做（`!dock.OnRemoteWorkTick`）时每秒扣 1，坞在外星扣 `RemoteWorldBurnMultiplier`（2）。`Fed = fedSeconds > 0`；`CanOperate = HasDisks || Fed`。开工要 `Fed`；饿了且调度器挑到了活（`WorkWaiting = LastSnapshot.Pick != null`）时 `WhaleGirlView` 才去吃。手上的活不会因为饿而中断，欠的时间下一顿扣掉。旧字段 `lastMealSlot` 留着不用。

**技能提示**（新补丁 `MinionResume.AnyMinionHasPerk` 后缀）：原版设备的「这颗星球没有人掌握对应技能」只数本星球的复制人。`HologramCoverage` 每秒算一次大肥鱼照看得到的星球（她接管的控制器所在星球 + 在线中继器连着的星球），这些星球上大肥鱼会的技能算「有人会」；集合变了就发原版的技能变化事件（-1523247426）让设备重算提示。`worldId < 0`（研究用的全局检查）不动。

**磁盘容量**：`DataDiskOption.StripFromPrefab` 里把 `ManualDeliveryKG.capacity` 改成 20、`refillMass` 改成 10。

**日志**：外星的连接或坞的状态变了，`MultiDockControllerComponent.LogRemoteDocks` 记一行 `cross-world: …`。
**折叠**：星球分组默认都折叠；点开过的记在 `MultiDockControllerComponent.expandedWorlds`（`[Serialize]`），点分组标题切换。只有一颗星球时不分组，不受影响。
**分组标题**（方案 C，贴近原版树形列表）：一行，箭头在最左，星球图标 + 名字，右边一个靠右的小标签（`RowSpec.SideText`，`SetSideText` 照文字栏再做一个）写「有活的 / 一共」，连不上时写原因。折叠和展开内容一样，所以行高不变。外星的连接状态画成星球图标右下角的小圆点（`RowSpec.Dot`，`RowDecor.ApplyDot`）。分组里的作业坞行左边空 10（`RowSpec.Indent`）；作业坞行第二行是状态标签 + 活的名字，优先级用 `PriorityArt` 的图标画在行右边。悬停提示：状态一句 + 饿得更快一句。
**优先级图标**（`src/PriorityArt.cs`）：把原版 `PrioritizableRenderer` 用的贴图 `priority_overlay_atlas`（横 10 格：1–9 和「!」）切成 Sprite，状态区右边显示（`RowSpec.Badge`）；拿不到贴图时退回写「优先级 N」。
**面板装饰**（`src/RowDecor.cs`）：勾选框、折叠箭头是代码画的小贴图（原版界面的深蓝灰），分组标题加一层浅底色；星球图标用 `ClusterGridEntity.GetUISprite()`（原版 `WorldSelector` 的取法）。标题上的勾选框挂 `Button`，点它整颗星球勾选（`SetChecked`），不触发标题行的折叠。重画时保存并放回 `ScrollRect.content.anchoredPosition.y`。
