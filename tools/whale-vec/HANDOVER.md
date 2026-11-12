# 交接：代码画的啾啾（#18 / PR #19），2026-11-13 凌晨

讨论串「继续重做啾啾操作动画」到 v2 为止，由「重画啾啾矢量动画」接手做 v3。

## 现状
- 做法：啾啾全部用代码画成矢量部件，接原版小人操作控制器的关节数据。文件和命令见同目录 `README.md`。
- 分支 `claude/project-thread-3omxck`（基于 `feat/whale-girl`），最新提交是 v2。
- v2 预览：`docs/art-preview/vec/whale-vector-v2.mp4`、`whale-vector-v2-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/v2/`。
- 数据（不进仓库）：`/mnt/project-files/multidock-controller/vec/data/`。

## Lucian 对 v2 的意见（原话，还没开始改）
「脸看起来还是奇怪脸要参考这个做，你这么厉害，一定可以完美的复刻，然后脖子不要太长，现在的胳膊有些太细了，整体稍微胖一点点，可爱一点」

他附的参考图是 `docs/art-preview/rig3/G13-body34.png` 左边那个小人的头（大约 x 85..470、y 80..450）。v2 的头是照 `G11-head34.png` 描的，所以要换成照 G13 描。

## v3 要做的
1. 脸照 G13 复刻。和 v2 的差别：两只眼睛都又大又圆，虹膜画法更简单（深色瞳孔、一颗白高光、下半浅蓝），上睫毛粗，外眼角三根小睫毛，上方有短眉毛；远侧眼睛下面有一颗小痣；腮红是平的椭圆；脸更圆、侧得没那么多；刘海从左上往右下扫，两眼之间落一撮；发箍更高；鲸鳍有白色和紫色两道波浪纹；头发是更深的藏青。
2. 脖子不要太长。脖子在 `rig.js` 的 `case 'neck'` 和 `art.js` 的 `drawNeck`。
3. 胳膊加粗：`art.js` 的 `ARM_W`（现在 14.5）。
4. 整体稍微胖一点、可爱一点。

## 做法上的经验
- 先把参考图放大加网格，量出像素坐标，再用 `head.js` 里的 `R(px,py)` 换算成头的局部坐标来描，比凭感觉画像得多。换参考图要改 `R` 的换算系数。
- 几块头发放进同一条路径一起填色时，绕向必须一致（`cw()`），否则重叠处被挖空。
- 调头用 `node render.mjs stills <目录> working_pre:2 --zoom --head --nobg --scale 12`。
- 发给他之前全片逐帧自己看一遍。没经他点头不要装进游戏。
- 旧讨论串的附件已到上限，新讨论串可以正常附文件。

## v3（2026-11-13，讨论串「重画啾啾矢量动画」，分支 `claude/project-thread-wxz7cp`）
- 头不再手描：`trace.py` 把 G13 的头按颜色分块、取轮廓，直接生成矢量多边形（`head_g13.js`），`head.js` 逐块填色。上面「用 `R(px,py)` 描」那条经验作废。
- 后面那团头发（`back`）画在身体后面，长发发束从它下面接出去；脸、耳朵、眼睛、前发（`front`）在身体前面；头饰（`band`、`finN`、`finF`、`ahoge`）单独成块，头盔罩下来就不画。
- 眨眼：全闭是一道弧，半闭是眼皮盖下来一截。背面的后脑勺仍是代码画的，鲸鳍和呆毛用描出来的那几块镜像。
- 身体：`ARM_W` 19、`LEG_W` 21.5，袖子、手、鞋同比放大（`SLEEVE_K`、`HAND_K`、`SHOE_K`），腰和裙摆加宽。
- 戴头盔时后发和发根往里收 20%（`TUCK`），不然新头的后发比头盔宽，会从头盔左边支出来一块。
- 预览：`docs/art-preview/vec/whale-vector-v3.mp4`、`whale-vector-v3-stills.png`、`whale-vector-v3-face-compare.png`；共享盘 `/mnt/project-files/multidock-controller/vec/v3/`。等 Lucian 看。
- 还没做：导出成游戏里的 kanim、吃数据磁盘那一段。

## v4（2026-11-13，同一讨论串）
Lucian 对 v3 的意见：「手势也要完美复刻原版复制人的手势，然后再就是跑起步的时候脖子会拉的非常长，这太诡异了这里的肩膀和胸完全重叠在一起了」。
- 原因：原版小人没有肩宽，跑步（`working_loop_3`）和前倾的帧里两个肩关节滑到躯干中线或胸口（躯干坐标约 (0,-64)，平时是 (-24,-80) 和 (27,-85)），头也压低。v3 的裙子上沿和袖子跟着肩关节走，于是袖子叠在胸上，头和领口之间露出一长截脖子。
- 肩膀：`rig.js` 的 `SHOULDER`（躯干坐标）是她自己的肩，原版肩关节离它超过 `SH_TOL` 就把整条胳膊（肩、肘、腕、手）平移回来。哪条胳膊是左肩由 `leftIsFront` 按相邻帧判断。
- 脖子：躯干是正面帧时，头在躯干坐标里不低于 `HEAD_MIN`（-100），再低就抬回来，头盔和发根一起跟着。前倾那几帧（躯干第 2 帧，`working_loop_5` 6 到 12）保持原版的姿势。
- 手：不再是一种手加拇指方向，改成原版的 10 种手型（`hands_g7.js`），用原版每帧 `hand_paint` 的矩阵摆放，所以张手、握拳、伸食指都和原版同一帧一致。手整体缩到 0.72（`HAND_KS`，绕手腕缩）。小臂末端接在各手型的手腕点上（`art.js` 的 `WRIST`）。手和小臂分三遍画：整只手、小臂、只画手的肤色，这样手腕处没有横线。
- 第 20、22 号手型只在 `working_loop_2` 里出现，预览片没有这一段。
- 预览：`docs/art-preview/vec/whale-vector-v4.mp4`、`whale-vector-v4-stills.png`、`whale-vector-v4-run-compare.png`（同一帧 v3 和 v4）、`whale-vector-v4-hands.png`；共享盘 `/mnt/project-files/multidock-controller/vec/v4/`。等 Lucian 看。
- 还没做：导出成游戏里的 kanim、吃数据磁盘那一段。

## 常驻流程 v1（2026-11-13，同一讨论串，已改名「让啾啾常驻远程控制器」）
Lucian 认可了 v4（「好的非常好」），接着要啾啾常驻在控制器上：没磁盘丝滑退场；有磁盘没活就摘了头盔待着，有活再戴上；大约每半个周期吃一个三角形的菠菜包米团，吃完再开工。让我构思。
- 我提的构思（已发给他，等他定）：她是控制器用数据磁盘投影出来的。登场是蓝光从左边屏幕飞到台子上展开；待机不扣磁盘；一件活做完先戴着头盔等 6 秒左右再摘；米团按游戏时钟每周期开头和正中各一次（不往存档里存东西，多台错开几秒），不打断手上的活，吃的 4 秒里新活等着，只是画面不额外扣磁盘；退场是挥手后化成蓝光回屏幕，屏幕上留一只睡着的小鲸鱼。另给了一个备选退场（变成小鲸鱼扎进台面）。
- 预览：`docs/art-preview/vec/whale-resident-flow-v1.mp4`（857 帧，带每段的说明文字）和 `whale-resident-flow-v1-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v1/`。
- 代码：`flow.js`（`buildFlow` 排整段流程；`pose` 摆姿势；`armPose` 手臂够点；`drawRiceBall`、`drawDisk`、`drawMonitor`、`drawCharFx` 全息效果）。`rig.js` 拆出 `skeletonRaw`，序列里的帧可以是原版帧也可以是自己摆的（`frameSk`）；脸转向另一边的那一帧头发直接落到新位置（原来会被弹簧甩过去）。
- 台子上的站姿：原版 `working_pre` 45 到 47 帧和 `working_pst` 24 到 26 帧是同一个姿势（手臂张开），所以原地摘戴头盔直接用 pre 47 到 72、pst 0 到 26；放松站姿是 `working_pre` 第 0 帧平移到台子上。
- 数据磁盘是示意画法，进游戏可以换成游戏里的磁盘图。待机时停在上面的头盔和她的头顶有重叠（原版位置如此），没动。
- 游戏里要做的（都还没做）：导出各段 kanim；`HologramOperator` 加待机、吃米团、登场退场几个状态和时钟；屏幕上的小鲸鱼图标要叠在建筑动画上。
