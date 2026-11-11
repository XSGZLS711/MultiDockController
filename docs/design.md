# MultiDockController v2 设计说明

这份文档说三件事：原版「远程控制器 ↔ 工作坞」是怎么配对、怎么派活的；v1.0.0 的 22 个 Harmony 补丁各自在挡什么、真正的病根在哪；v2 打算怎么用最少的补丁实现「一个控制器带多个工作坞」。

对照的代码：

- 原版：游戏 buildid 24423041 的 `Assembly-CSharp.dll`，用 ilspycmd 反编译了 `RemoteWorkTerminal`、`RemoteWorkTerminalSM`、`RemoteChore`、`RemoteWorkerDock`、`RemoteWorkerSM`、`RemoteWorker`、`RemoteWorkTerminalSidescreen`、`RemoteWorkTerminalConfig` 等。反编译结果放在仓库外（`D:\Projects\_vanilla_decomp`），不进仓库。
- 旧版：仓库里的 `legacy/v1.0.0`。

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

---

## 3. v2 的一对多设计

### 3.1 核心思路

**不碰原版派活逻辑，只在安全的时刻，用原版 setter 把 `CurrentDock` 换成另一个配对坞。**

- 在任何时刻，`CurrentDock` 都是配对表里某个真实存在的坞。原版的前置条件、收集、预约、Tick、结束全都照常跑，读到的始终是同一个坞。
- 「一对多」的效果来自换坞：当前坞没活、或者机器人不可用时，换到下一个有活、机器人可用的坞。另外每完成一次会话，轮转下标往后推一位，让各个坞轮流干（v1 也是这个行为）。

### 3.2 什么时候算「安全，可以换」

以下全部满足才换：

1. `terminal.worker == null`：没有复制人正坐在控制器前作业（也排除了开工前那一帧）。
2. 旧坞（如果有）的机器人：`!ActivelyControlled && !HasChoreQueued()`。没受控，也没有通过 `SetNextChore` 排着队的活。复制人已经领了 RemoteChore、正在往控制器走的时候，`HasChoreQueued()` 为真，**这时候不换**，否则原版自己就会留下一个没解除的预约。原版里玩家手动换坞也有同样的窗口期问题，v2 顺带把它挡住了。
3. 控制器处于一对多模式，并且配对表里至少有两个能解析出来的坞。

### 3.3 换到哪个坞

从 `roundRobinIndex` 开始，按配对表顺序找第一个满足下面条件的坞：

- 坞存在，并且跟控制器在同一个世界：用 `Components.RemoteWorkerDocks.GetItems(worldId)` 按格子号匹配。
- `IsOperational`。
- 机器人可用：`HasWorker() && RemoteWorker.Available && !RemoteWorker.RequiresMaintnence`，跟原版前置条件一致。
- `AvailableForWorkBy(terminal)`，也就是没被别的控制器占着。
- 坞的范围里至少有一个没被预约的远程活：遍历 `Components.RemoteDockWorkTargets.GetItems(worldId)`，按原版 `canWork` 的规则（同一行、横向距离不超过 12 格）过滤，再看 `RemoteDockChore != null && RemoteDockChore.driver == null`。这只是粗筛，最终能不能做，仍由原版 `CollectChores` 用机器人的 `ConsumerState` 判断。粗筛错了，最坏的结果是这一轮没派出活，下次检查再换。

找到了就 `terminal.CurrentDock = 新坞`。当前坞本身就满足条件的话，不换（避免来回抖）。

### 3.4 放在哪里执行（不靠补丁）

在 `MultiDockControllerComponent` 上实现 `ISim1000ms`（Sim 回调在主线程，不会遇到 `CollectChores` 那样的并发问题），每秒检查一次 3.2 和 3.3 的条件。

轮转推进：在组件 `OnSpawn` 时订阅 `terminal.OnWorkableEventCB`，收到 `WorkableEvent.WorkStopped` 就把 `roundRobinIndex` 往后推一位。这也不需要补丁。

### 3.5 补丁清单（目标 3 个，上限 5 个）

| # | 补丁 | 作用 |
|---|---|---|
| P1 | `RemoteWorkTerminalConfig.DoPostConfigureComplete` 后缀 | `AddOrGet<MultiDockControllerComponent>()`（同时挂上兼容用的 `TerminalDeferredDockSwitch` 空壳，见第 4 节） |
| P2 | `RemoteWorkTerminalSidescreen.SetTarget` 后缀 | 在原版侧边栏上加「一对一 / 一对多」两个按钮（不克隆 prefab） |
| P3 | `RemoteWorkTerminalSidescreen.SetRow` 后缀 | 一对多模式下：行的选中状态显示成「在不在配对表里」，点击切换增删；改完立刻按 3.2 和 3.3 选一个坞，用 setter 同步 `CurrentDock`（不满足安全条件就等下一次 Sim1000ms 检查） |

不再需要：`HasAssignedDock`、延迟切换、孤儿清扫、StrictBusy、SetNextChore 防护、全局 `StandardChoreBase.Begin`、`StandardWorker.StartWork` 拦截、全局坞表、克隆侧边栏、吞异常的 Finalizer。

代码约束：

- 只对 `RemoteWorkTerminal.dock` 这一个私有字段用反射读写；能不用就不用，换坞一律走公开的 `CurrentDock` setter。
- 不写吞掉所有异常的 `try { } catch { }`。出了问题就让它在日志里报出来。
- 日志只在状态变化时打一行（换坞、模式切换）。

### 3.6 待确认的取舍

- **一个坞能不能同时配给多个控制器**：v1 强制一个坞只属于一个控制器（`EnsureDockUniqueAndSyncOthersSafe`）。原版本身允许多个控制器指向同一个坞，靠坞的锁互斥。v2 建议沿用 v1 的独占规则，UI 上更好理解，同时避免两个控制器抢一个坞。
- **策略**：默认「每次会话后轮转，跳过没活或机器人不可用的坞」。以后可以加一个「粘住当前坞，直到它没活」的选项。

---

## 4. 存档兼容

v1 存档里控制器身上有这两个组件，KSerialization 按**类型全名**匹配：

```
MultiDockController.Components.MultiDockControllerComponent
  [Serialize] bool       oneToManyMode
  [Serialize] List<int>  pairedDockCells
  [Serialize] int        roundRobinIndex   (private)

MultiDockController.Components.TerminalDeferredDockSwitch
  [Serialize] int  pendingDockCell
  [Serialize] bool hasPending
```

v2 的做法：

1. **`MultiDockControllerComponent` 原样保留**：命名空间、类名、三个字段的名字和类型都不变（`roundRobinIndex` 可以继续是 private），类上保留 `[SerializationConfig(MemberSerialization.OptIn)]`。新加的字段要能接受「读不到时用默认值」。
2. **`TerminalDeferredDockSwitch` 保留一个空壳**：两个字段照留，不做任何事，`OnSpawn` 时如果 `hasPending` 就清掉。这样 v1 存档读进来不会因为缺类型报错，也不会执行旧的延迟逻辑。以后确认没人用了再删。
3. 配对表继续存格子号。坞不会移动；拆掉后在同一格重建，会被自动重新认作同一个坞，这跟 v1 的行为一致，可以接受。
4. 原版 `RemoteWorkTerminal.dock` 照常存读。v2 第一次 Sim1000ms 时，如果 `CurrentDock` 不在配对表里，就按 3.3 换一个。
5. **正式发布时 mod.yaml 的 `staticID` 必须改回 `Lucian.MultiDockController`**（现在开发版是 `Lucian.MultiDockController.Dev`），这样已经订阅、启用了 v1 的玩家，升级后会被认作同一个 mod。

---

## 5. 测试计划（实现阶段再细化）

- 1 个控制器配 2–3 个坞，每个坞旁边都有活：观察会话之间是不是在轮转、机器人干完能不能回家充电。
- 一个坞没活或者机器人在充电：控制器能不能跳到下一个坞。
- 复制人领了活、正在往控制器走的时候改配对：不应该立刻换坞，等这次会话结束才换。
- 拆掉一个配对坞、坞的机器人被毁：不报错，自动跳过。
- 用 v1 的存档加载：配对表、模式都还在，日志里没有缺类型的错误。
- 多个世界（太空小行星）：只用同一世界的坞。
