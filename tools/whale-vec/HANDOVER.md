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

## 常驻流程 v2（2026-11-13）
Lucian 对 v1 的意见：「左边的休眠鲸鱼四周的边框没有对齐控制器显示器的边框，然后吃东西的时候要面向左边(人物的右前方)，吃东西时的手部动画还要优化」。
- 显示器：不工作和工作时显示器的位置不一样（工作时会抬起来）。屏幕上的小鲸鱼只在不工作时画，四个角是从 `bld_back.png` 的暗屏幕上量的（`flow.js` 的 `MONQ`），画面裁在这四个角里面。
- 吃米团时脸朝左（`flip`），身体不镜像。
- 手：两只手的路线改成「关键位置 + 弹簧去追」（`buildFlow` 里的 `K` 和 `TR`），有缓起缓停和一点回弹。左手先伸出去，磁盘在手上方亮出来；两手捧到胸前一合变成米团；捧着（原版第 2 号手型，托在米团下面两侧，米团画在手前面）；每口先往下一沉再送到嘴边，咬完往回一拽；吃完拍两下手。米团的位置跟着两只手腕的中点走。
- 预览：`docs/art-preview/vec/whale-resident-flow-v2.mp4`、`whale-resident-flow-v2-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v2/`。

## 常驻流程 v3（2026-11-13）
Lucian 对 v2 的意见：「不行，这个吃东西的效果还要改，参考游戏中复制人吃东西的动画，但是稍微淑女一些」。
- 原版数据：从他 Windows 上的游戏文件里解出 `anim_eat_table`、`anim_eat_floor`，放在 `scratch/vanilla-motion-ref` 分支的 `scratch/vanilla-motion/eat.json`（只作参考，不合并）。`eat_convert.py` 把在餐桌吃的三段转成 `eat_skeleton.json`（放数据目录，不进仓库）。
- 原版怎么吃（30 帧每秒）：`working_pre` 43 帧，远侧那只手伸下去拿（14 到 18），举过头顶、头后仰、嘴张得比头大（19 到 31），送到嘴边一口按进去（32 到 40）；`working_loop` 28 帧，两手握拳在胸前，鼓着腮帮嚼；`working_pst` 27 帧，咽下去（头一仰），两臂张开舒一口气，回到放松站姿（和控制器 `working_pre` 第 0 帧是同一个姿势）。
- 她怎么吃（`flow.js` 第 5 段，178 帧）：帧的顺序是 pre 全段、loop、（pre 41 倒放到 36 再放到 42、loop）两遍、pst。身体和头的晃动、另一只手、整体节奏用原版的帧，左右镜像（`eatRaw`：位置按胯镜像，部件不翻面，手翻面），脸朝左，腿用放松站姿的腿，头的摆幅和缩放减半（`eatPose`）。
- 淑女的地方：不举过头顶，拿到面前看一眼（小圆嘴、睁大眼）；嘴只张一点（`head.js` 的 `ah` 嘴型）；一个米团分三小口，每口嚼一轮（闭眼笑、脸红）；咽的时候头只仰一半；吃完两臂只张开一半，不张嘴。
- 米团：磁盘在面前亮出来一闪变成米团浮着，她伸手拿走。米团的中心和倾斜用弹簧追关键位置（`K`），咬的时候目标跟着当前帧的嘴走，让米团剩下的最高点正好到嘴边（`TOP`）。拿米团的手是镜像后画面左边那条（原版的远侧手臂），手和小臂挪到最前面画，手腕在米团底下（`GRIP`），手肘永远朝下（`armPose` 的 `elbow: 'down'`，不然身体后仰时会选到手肘朝上、小臂吊下来的解）。
- 原版用到而没描的手型（3、44、49）换成最接近的（`EAT_HAND`）。
- 预览：`docs/art-preview/vec/whale-resident-flow-v3.mp4`、`whale-resident-flow-v3-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v3/`。

## 常驻流程 v4（2026-11-13）
Lucian 对 v3 的意见：「她现在吃东西，脚还没有转到她的右侧，然后吃的时候身体像波浪一样波动这一点真的好奇怪，而且拿米团的手势看起来也怪怪的，要让她的动作看起来正常一些」。
- 转身：吃的时候整个人左右翻面（`sk.xf` 的 `sx: -1`，以胯为轴），脚、身体、头一起朝左，不再只翻头。翻面是一帧切过去（原版小人也是这样），前后各有一个轻轻的蹲和跳。试过两帧「纸片翻面」，中间那一帧是一条细缝，不好看，没用。第 5 段里的坐标都是翻面之前的（脸朝右）。
- 身体：不再用原版吃东西的帧。原版嚼的时候整个身子一伸一缩，再加上她的腿是固定的，看起来就是波浪。现在是放松站姿加小动作（`body(i)`）：呼吸、看米团时头微微后仰、凑过去咬、嚼的时候 7 帧一下轻轻点头、咽的时候头一抬、最后肩膀起落一下。只沿用原版三段的长度和节拍（43、28、27 帧，第 18 帧拿到，第 36 帧咬）。
- 手：拿米团的是她朝向那一侧的手（翻面前画面右边那条，`front` 让它画在身前）。手掌在米团底下托着，画在米团后面（道具新加 `layer: 'hand'`，紧跟着指定的那只手画），大拇指单独画在米团前面压着菠菜叶（`thumb`）。v3 是拳头整个盖在米团上，看着像拳头顶着米团。另一只手垂在身侧不动。
- `eatRaw`、`eatPose`、`blendSk` 现在只有 `--flow eatdbg` 在用。
- 预览：`docs/art-preview/vec/whale-resident-flow-v4.mp4`、`whale-resident-flow-v4-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v4/`。

## 做进游戏（2026-11-13，同一讨论串）

Lucian 看过常驻流程 v4 说「这个动画基本上挺完善了」，让把剩下的做完，他进游戏看。

- 导出：`node render.mjs game <帧目录> --scale 1`（`flow.js` 的 `buildFlow(SEQ, 'game')`：每段带 `tag`，多出 loop_2 / loop_4、待机先空播一圈再切成 idle_a..d、退场切成 bye / exit / exit_orb、屏幕小鲸鱼 92 帧一圈的 mon_sleep）。每帧透明底裁到内容，戴头盔的帧分 below / above 两层，`frames.json` 记位置和头盔、弹簧的矩阵。
- 打包：`python3 pack_kanim.py <帧目录> ../../anim/assets`，直接写 kanim 二进制（格式和 kanimal 的输出逐字节核对过），7 个 kanim 各一张图集。
- 核对：`node render.mjs frames <预览目录> --flow --scale 1 --nobg` 再 `python3 check_kanim.py ../../anim/assets <预览目录> <原版数据目录> 对比图.png`。待机、吃、屏幕这些段逐像素一致；戴头盔的段差在头盔边缘的重新取样和头发摆动的起始状态。
- 游戏里：`src/WhaleGirlView.cs`（状态机、带着控制器播动画、头盔用 symbol 覆盖）和 `src/HologramOperator.cs`（`Tick`、吃米团时不接新活）。说明在 `docs/design.md` 7.5。
- 我替 Lucian 定的两处默认（他还没拍板）：退场 = 挥手后化成蓝光回屏幕；吃米团不额外扣磁盘。
- 还没验证的：游戏里的层级、头盔替换、和控制器动画的同步；换 controller 时会不会闪一帧。


## 常驻流程 v5：全面加「活气」（2026-11-14，讨论串「继续优化啾啾动画」，分支 `claude/project-thread-3xp42m`）
Lucian：「目前啾啾的动画还是太简陋了，而且看起来很呆，一点都不灵动，而且很多地方都很别扭……给我全方位的优化一下」。
- 呆的原因：v4 自己摆的姿势只有「放松站姿 + 上下起伏 + 歪头」，身体是一整块，胯、膝盖、脚不动，全部用 smoothstep 线性过渡，没有预备动作、过冲和跟随；待机只有一段循环。
- 新的一层 `life.js`：关键帧曲线 `track`（缓动 io/o/i/back 过冲/el 弹簧落定）；`rigBody` 让上身绕胯转、伸缩、重心左右换，头在上身之外再动，腿用两段骨骼重新算膝盖（脚踩在原地，可以踮脚、点脚尖、往后翘），手臂可整条绕肩摆；`armToFront` 把一只手挪到最前面画；小道具（感叹号、汗滴、爱心、鼻涕泡、Z、闪光）。
- `head.js`：眼神（`gaze`，只挪虹膜那几层，裁在眼白和原来虹膜的范围里）、单眼眨（`wink`）、新嘴型 `tiny`、`yawn`、`cat`（ω）、`wavy`、`flat`。
- `acts.js`：每段都从放松站姿开始、回到放松站姿结束，游戏里能任意顺序接：待机 `idle_breathe`（90 帧）、`idle_look`、`idle_hum`、`idle_stretch`、`idle_wave`、`idle_doze`；接活前 `notice`；摘头盔后 `fluff`。
- `flow.js`：登场改成光点落到台面、光环、从脚往上扫描成形（`drawCharFx` 的 `reveal`、`scan`）、上色、睁眼「锵锵」；吃米团加左右晃、第一口托腮、第二口翘脚、咽下去冒爱心、转身时蹲一下再弹起；退场改成屈膝礼（手在栏杆后面看不到，主要是低头和屈膝）、挥手、从头往下化成光。操作时面罩下的嘴型按段落换（`rig.js` 的 `expression`）。
- 预览：`docs/art-preview/vec/whale-resident-flow-v5.mp4`、`whale-resident-flow-v5-stills.png`；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v5/`。等 Lucian 看。
- 进游戏还要做（他点头以后）：`pack_kanim.py` 的 `GROUPS` 加新段（待机六段可能要拆成两三个 kanim）；`WhaleGirlView` 待机改成「breathe 播一两遍再随机挑一段别的」、加 notice（控制器停在台子那一帧）、helmet_off 之后接 fluff；`Clips` 帧数全部按新导出的对一遍。

## 常驻流程 v6：修胳膊和手（2026-11-14，同一讨论串）
Lucian：「有很多地方有瑕疵，尤其是胳膊手臂……给我的一定是一张完美的满分的作品」。
- 根因：v5 的 `armPose` 把肘、腕的位置直线插值过去，中间帧上臂、小臂长度忽长忽短，手肘会突然翻面；手的角度按绝对角度插值，过渡时手腕能拧到背面去；`armToFront` 只把小臂和手挪到前面，上臂和泡泡袖还压在头发下面；抬手的权重用 `back`（out-back，起步速度是平均的 4 倍），一帧就弹开。
- 现在 `armPose`（`flow.js`）：上臂、小臂各按关节角度从放松姿势转到目标（长度跟着过渡，手腕走弧线）；手按「相对小臂弯多少」过渡，手跟着小臂一起转；`front` 时整条手臂画最前面；`curl`：小臂从身前翻上来、中途画短（握拳打气、托腮）；w 可以略大于 1（角度冲过头，长度和手型按 1）。新缓动 `sb`（`life.js`）：起步、落定速度都是 0，中途冲过头约 6%。
- 动作改动：伸懒腰双手 V 字举到头两侧外面（不再穿过脸）；「！」握拳改成拳头举到脸旁、手肘朝下；托腮的上臂画短（朝镜头、藏在袖子里）、手背贴脸；挥手、挠头、锵锵、再见挥手的抬手都放慢到 10–18 帧。
- 自动检查（我在 scratchpad 里用的脚本，思路记在这）：逐帧算每只手臂上臂、小臂、手的角度，标出手腕弯 > 80°、单帧转 > 26°/31°、手腕单帧移动 > 22、手肘翻面；现在只剩小臂从身前翻上来那几帧（设计如此，小臂朝镜头）和原版戴头盔段自己的跳动。
- 预览：`docs/art-preview/vec/whale-resident-flow-v6.mp4`、`whale-resident-flow-v6-stills.png`、`whale-resident-flow-v6-arms-compare.png`（同一帧 v5 / v6）；共享盘 `/mnt/project-files/multidock-controller/vec/flow-v6/`。等 Lucian 看。段落和帧数和 v5 一样，进游戏要做的事同上。
- 吃饭时的手（Lucian 看 v6：「43 秒吃饭时手很怪」）：原来拿米团是原版拳头手型（帧 10）顶在米团底下，手腕在米团中心下面 45，小臂平伸、手腕折成直角，大拇指单独画在叶子上。现在用专门画的托米团的手 `drawGrip`（`flow.js`，米团自己的坐标）：手掌在米团底下（画在米团后面）、四指从后面绕上去在边沿露出指尖、大拇指压在叶子前面；`art.js` 的 `drawHand` 遇到 `arm.custom` 就调它（同样分「先整只手、再小臂、再只填肤色」三步，手腕是连着的）。手腕挪到 `GRIP_L`（手掌左下），比原来高 16，小臂从身侧斜着往上。对比图 `whale-resident-flow-v6-eat-hand.png`。
