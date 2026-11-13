> 这份是拼位图方案（到 v24）的旧交接，已停用。现在的做法和交接在 `tools/whale-vec/HANDOVER.md`。

# 交接：啾啾操作远程控制器的动画（#18 / PR #19），2026-11-12 晚（v24 更新）

## 现状
- 方案 A（Lucian 选的）：按原版复制人的拼法做，啾啾的部件一张对一张换进原版骨架，每帧用原版的元素列表和变换。动作他已认可。
- 最新预览是 **v24**：`whale-on-vanilla-rig-v24.mp4`、`whale-v24-arms-zoom.png`（Lucian 截的三个动作 v23/v24 + 8 只手 v22/v24 对比）。
  - 手臂描边颜色、粗细对齐手：`HAND_INK (12,13,26)`、`HAND_SKIN (252,221,199)`（从手图取样），线宽 `arm_line_px 4.5`（量的手的线宽），模糊 `arm_blur 0.5`。
  - 手画在小臂上面（`hand_top 1`）：用整只手（w_hando），只在小臂皮肤伸进去的地方把手的描边改成肤色（手腕开口），手图本身不改；小臂到手腕收细到 `arm_taper 0.78`。
  - 朝左那几帧近侧手臂被前栏杆挡住：头翻转的正面帧，手臂（含袖子、手）在栏杆之后再画一遍（`arms_over_rail 1`）。袖子缩小 `sleeve_wr 1.45`。
  - 粗细检查：因为小臂故意收细，loop_3 / 转身附近 10 帧比值 1.15~1.22（检查阈值没改）。
- 上一版 v23：`whale-on-vanilla-rig-v23.mp4`、`whale-v23-arms-zoom.png`（举手/戴摘头盔 + 朝左，v22 / v23）、`whale-v23-left-facing-zoom.png`。
  - 朝左时手和胳膊断开：原版元素列表里两条手臂的先后顺序在头翻转时不一致，按「第几个」配对会把左臂的上臂配到右臂的小臂。`arm_chains()` 改成按几何配对（肘挨着上臂末端、手挨着小臂末端），`chain_pair 1`；`shoulders()`、`snap_hands()`、`draw_union()` 都用它。
  - 举手时上臂比小臂细：原版举手用的 arm_upper 帧本身很细，变换又压扁。`_even()`：每段按自己的中心线（关节到末端）重画成等粗的圆头胶囊（`arm_r 12`，小臂到手腕收到 `arm_taper 0.95`），再合并、统一描边。泡泡袖改成用 G17 第 2 张，沿上臂方向旋转（`put_sleeve()`，`sleeve_wr 1.7`、`sleeve_top 0.45`），荷叶边始终和胳膊垂直。
  - `wristcheck.py` 现在还查：同一条手臂的三段是否被上身隔开（2 帧：pre 36，是转身那一帧）；上臂/小臂粗细比（0 帧超出 0.85~1.15）。
- 上一版 v22：`whale-on-vanilla-rig-v22.mp4`、`whale-v22-arms-zoom.png`。在 v21 上修：袖子缩小（`sleeve_k 0.78`、`sleeve_wk 1.05`、`sleeve_y -2`）；袖子图只留到白边为止（取最大的白色块当白边，每列切到它下沿，再开运算去细条），透明像素的颜色设成深蓝（否则缩放时会有一圈浅色细线）；袖子只画在肘部靠上臂那一侧（`ARM_SIDE`），被小臂压住时不会露出描边小块；上臂和小臂的合成轮廓按「离哪段近归哪段」分给两层（`arm_layers`）。`wristcheck.py` 全片 0 处缺口超过 3 单位。
- 上一版 v21：`whale-on-vanilla-rig-v21.mp4`、`whale-v21-arms-zoom.png`（三个被指出的动作 v19 / v21）。泡泡袖换成按原版 `arm_sleeve` 做法画的 5 张（`G17-arms.png`，ChatGPT 1 次；参考图 `rig4work/rig4/v14w/ref-arms.png` 含原版素材只放本机）：每张对应一个 arm_upper 帧，`sleeve_only()` 只留袖子（白边往下 `sleeve_cut` 像素以下切掉），颜色调成裙子的深蓝，按帧盒子贴（`drawn_sleeve 1`、`sleeve_k 0.95`、`sleeve_wk 1.25`、`sleeve_y -3`）。胳膊本身还是程序画的（ChatGPT 画的胳膊对不上关节，没用）。
- 上一版 v20：`whale-on-vanilla-rig-v20.mp4`、`whale-v20-arms-zoom.png`（三个被指出的动作 v19/v20 大图 + v19 里手腕缺口最大的 8 帧前后对比）。只调参数和装配，没出新图：
  - 手没接上：`snap_hands()` 每帧把手（两层）挪到小臂末端正中、压进 `wrist_in 3` 单位（`wrist_snap 1`）。`wristcheck.py [步长]` 量全片每帧两只手的缺口，v19 最大 9.7 单位，v20 全部 ≤3（每 2 帧量一次，350 次里 0 次 >3）。
  - 肩膀像「球旁边粘一根胳膊」：肩根更严格贴到裙子的肩角（`sh_tol 2`、`sh_y -74`、`sh_lx -30`、`sh_rx 30`），泡泡袖缩小（`sleeve_w 38`、`sleeve_up 0.3`），胳膊从袖口出来。
  - 根本限制：泡泡袖还是**一张图**贴在所有角度上，胳膊是程序画的。原版用 `arm_sleeve`（8 帧，跟 arm_upper 同帧号同变换）。如果还不行，下一步按原版做法让 ChatGPT 按 5 个用到的 arm_upper 帧画「带袖上臂」。
- 上一版 v19：`whale-on-vanilla-rig-v19.mp4`、`whale-v19-arms-compare.png`（原版 / v18 / v19，三组：原地跑 loop_3、按按钮/指 loop_1+loop_5、戴头盔朝左 loop_5 36~51）。Lucian 对 v18：按按钮时手臂、胳膊、手衔接不好；跑步时胳膊和肩膀没接上；戴头盔朝左那段问题也很严重。v19 找到的原因和改法：
  - **肩膀错位**：原版跑步/探身时把肩关节往它窄身子的中间挪（loop_3 里两肩都挪到 x≈0），她的裙子肩膀是固定的，于是手臂从胸口长出来。`shoulders()`：每帧把整条手臂（上臂、小臂、手）平移，让肩根落到她的肩膀附近（`sh_lx -24`、`sh_rx 27`、`sh_y -80`，允许偏 `sh_tol 8`）。`shoulder_fix 1`。
  - **肘部台阶/接缝**：上臂和小臂是两块各自描边的图。`arm_layers()`：每帧把两块的轮廓合成一个形状再统一描边，再按原来的前后顺序分回两层；泡泡袖 `w_sleeve` 单独画在上臂层上面，跟着上臂转。`arm_union 1`（渲染变慢，全片约 10 分钟）。
  - **朝左时身体朝错方向**：loop_5 36~51 原版把头水平翻转（行列式 <0），身体没翻，但原版身体是对称的看不出来；她的 3/4 上身朝右，肩膀就到了反方向。`mirror_torso 1`：头翻转的正面帧，上身和前侧领口也一起翻。
- 上一版 v18：`whale-on-vanilla-rig-v18.mp4`、`whale-v18-neck-collar-closeup.png`（v17 / v18 并排）。Lucian 说 v17 脖子长度可以，但脖子盖住了上身领口 → v18 把上身图（torso 帧 0/1/2）里**前侧领口**切出来单独成一层 `w_tcollar`（`front_collar()`：找到领口内侧灰色区，取它前沿以下 `fc_band` 像素、领口那几列，用和上身完全一样的变换），叠放顺序：上身 → 脖子 → 前侧领口 → 头（`front_collar 1`）。脖子因此要露出来就得把头抬高：`head_dy -30`（原 -18）、`helmet_drop -9`（原 3，保证面罩还在眼睛上）、`neck_ext 80`、`neck_only_rows 30`。斜背面 torso 帧 20/22 不受影响。
- 上一版 v17：`whale-on-vanilla-rig-v17.mp4`、`whale-v17-neck-nobow-closeup.png`（V16 / N1~N4 并排）。Lucian 说上身图本来就有蝴蝶结，不要另加的 → v17 用 N4：领口件只留皮肤脖子（`neck_only 1`，`drop_bow()` 抠掉蓝色蝴蝶结；`neck_only_rows` 以下的白领也切掉），画在上身前面（`neck_front 1`），转 9°；露出的是上身图自己的领口和蝴蝶结。N3（脖子放上身后面）会被上身领口整个盖住，看不到脖子。
- 上一版 v16：`whale-on-vanilla-rig-v16.mp4`、`whale-v16-neck-rotate-options.png`（领口转 0/3/6/9/12°，推荐 9°）、`whale-v16-neck-rotate-closeup.png`。v15 的反馈：脖子「已经不错」，领带和脖子再逆时针转几度更好 → v16 `collar_rot0 9`（只转正面领口件；原版这一帧本来顺时针歪约 18°，转 9° 后蝴蝶结更平、脖子更直）。
- **下一步（背面头发，Lucian 还没开工的要求）**：长发图层要画在头和肩膀后面；头发形状要改。v16 背面和 v15 一样没动。
- 上一版 v15：`whale-on-vanilla-rig-v15.mp4`、`-stills.png`、`whale-v15-neck-options.png`（脖子方案 A~E 并排 + G13）、`whale-v15-back-compare.png`（原版 / v14 / v15）。
- v14 的反馈：「正面脖子太靠右，头和身子不像连在一起」；「背面头发应该往左倾，太窄，要往左顺、再宽一点」。v15：正面头右移 12（方案 E，`head34_dx 12`，只动正面头）；背面长发加宽（`lb_w 0.9`）、左移（`lb_dx -26`）、整体往左倾 8°（`lb_tilt`），下段摆动加大（`lb_k 0.7`，限 ±10°）。都用 G16 原图拉宽，没再出图。脖子方案是让 Lucian 挑的，他没选之前 v15 用 E。
- 上一版 v14：`docs/art-preview/rig3/preview/whale-on-vanilla-rig-v14.mp4`、`-stills.png`、`whale-v14-neck-closeup.png`（v13 / v14 / G13 参考并排）、`whale-v14-back-compare.png`（原版 / v13 / v14，pre 18~36）、`whale-v14-fullbody.png`。
- v14 改了两件事：①脖子按原版的做法改成「领口件」（见下）；②背面换成斜后方的头 + 单独两段会晃的长发（Lucian 选的方案 A）。他还没看 v14。
- v13 的反馈是 **「这个脖子非常的奇怪」**，并要求 **「确保要漏出来一点点脖子」**。鞋子（v13 起整条腿一张图）他还没评价。
- 还没做：转成游戏用的 kanim、替换现有人偶、部署测试版、更新 PR #19。他没点头前不要装进游戏。

## 工作目录（Mac，本机，不在仓库里）
`~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work/`（被 desk-fish 的 .gitignore 忽略；desk-fish 仓库本身不要动）
- `rig4/rig4.py`：装配和渲染。`rig4/params.json`、`rig4/head.json`：对位参数。`rig4/headcomp.py`：背面/旧版头的合成。
- `work/rig2/k3、k4`（G16 也在 k4：`venv/bin/python work/rig2/key.py 原图 work/rig2/k4/G16-collar-backhead.png`）：抠过绿的部件图（来源是仓库 `docs/art-preview/rig3/G*.png`，用 `work/rig2/key.py` 抠）。
- `work/vm`：原版动作数据和控制器图层（来自分支 `scratch/vanilla-motion-ref`，只参考不合并）。
- `explain/`：原版小人说明图脚本（`vr.py` 渲染原版小人，`explain.py`/`make.py`/`plan.py`），给 ChatGPT 当参考的图 `ref-*.png`、`dupe_big.png`、`ref-legfoot.png`。
- `venv/`：numpy、pillow、scipy。
- 原版游戏素材在 `../vanilla/`，**只放本机，不进仓库**。

## 怎么出预览
```
cd ~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work/rig4
../venv/bin/python rig4.py video out working_pre,working_loop_1,working_loop_5,working_loop_3,working_pst
ffmpeg -y -framerate 30 -i out/f%04d.png -vf "crop=920:988:240:240" -c:v libx264 -crf 18 -pix_fmt yuv420p preview.mp4
../venv/bin/python dn.py neck.png     # 脖子/头部放大
../venv/bin/python df.py feet.png     # 脚部放大（8 个姿势）
../venv/bin/python dz.py body.png     # 6 个全身放大
```
发之前必须：全片抽帧（每 4~6 帧）+ 放大看正面、背面、戴头盔三种状态。Lucian 多次因为没自查就发而不满。

## 各部件现在用的图（都在 `docs/art-preview/rig3/`）
| 部件 | 图 | 说明 |
|---|---|---|
| 头（正面） | `G11-head34.png` 左 | 3/4 侧脸整块；右边是无眼版，戴头盔时用 |
| 头（背面） | `G16-collar-backhead.png` 第 3 块 | 斜后方的头，只到肩的头发 + 头箍 + 呆毛 + 鱼鳍耳；`headb 1.2`、`headb_dy -22`、`chinb_x/y` |
| 长发（背面） | `G16-collar-backhead.png` 第 4 块 | 单独的 `w_longb` 符号，切成上下两段（`lb_cut 0.42`，上段下沿羽化）；下段绕接缝转一个滞后角度：头部 x 的指数平均（`lb_ema`）和当前的差 × `lb_k`，加 ±2° 常驻摆动，限 ±16° |
| 长后发（正面） | `G13-body34.png` 第 5 块 | 3/4 视角，画在最后面 |
| 上身 | `G13-body34.png` 第 2~4 块（原版 torso 帧 0/1/2），`G8-body-arms.png` 第 4、5 块（帧 20/22 斜背面） | 裙子连着，原版的 belt/pelvis 隐藏 |
| 上臂、小臂 | 程序生成 | 用原版同帧轮廓填肤色描边（关节才对得上），肩头贴 `G8` 里的泡泡袖 |
| 手 | `G7-hands.png` 10 种 | 对应原版 hand_paint 帧 0/1/2/10/11/12/20/22/52/61；整手在小臂后 + 去描边的手在小臂前，腕部无缝 |
| 腿+袜+鞋 | `G15-legs-whole.png` 4 条 | 一条腿一整张；原版 leg 和 foot 每帧同矩阵，foot 槽留空 |
| 领口（neck 槽） | `G16-collar-backhead.png` 第 1 块（正面：白领 + 蓝蝴蝶结 + 一小截脖子）、第 2 块（背面领口） | 原版 neck 槽本来就是衣服的领圈；`open_neck()` 去掉脖子顶上的平切面，把脖子顺着往上延 `neck_ext` 像素并在顶端加暗、渐隐（藏在下巴后面） |
| 头盔、弹簧 | 原版 | 戴好后下移 `helmet_drop` |
`G6-design-b.png` 是他选定的定妆图；`G13` 最左边那个完整人物是 3/4 站姿的整体参考，拼完要和它并排比。

## 脖子（v14 起；v15 头右移 12；v16 领口逆时针转 9°；v17 只留皮肤脖子，用上身自己的领口和蝴蝶结）
原版的 `neck` 符号不是皮肤，是衣服的领圈（约 89×55，和上身一样宽），画在上身前、头后面；头压在上身上，下巴落在领圈上，歪头/探身时领圈挡住接缝。v14 照这个做：
- 删掉了 v13 的程序圆柱；neck 槽放她自己的领口件（帧 0 正面，帧 1 背面）。参数：`collar_w0 56`、`collar_dy0 12`（背面 `collar_w1/collar_dy1` 用默认）。
- 头放回去：`head_dy -18`（v13 是 -19 但那时脖子是圆柱；这里的 -18 是让下巴和领口之间露出一窄条脖子）。`helmet_drop 3` 不变，面罩仍盖住眼睛。
- 蝴蝶结在领口件上，正好盖住上身图上原来的蝴蝶结，没有出现两个。蝴蝶结比 `G13` 参考图里的大一点。
- 自查用 `nn.py out.png name:f,...`（以领口为中心放大）；`nopt.py out.png 标签 name:f,...` 以上身为基准裁切，做方案对比；`nw.py` 是 nn.py 的大视野版。

## 背面（v14，方案 A）
- 原版背面（working_pre 17~37，pst 35~55 是倒放）是斜后方：头在最后面，领圈在上身后面，躯干四肢都看得见。
- 她的叠放顺序（前→后）：近侧手臂、头（只到肩）、长发上段、长发下段、上身（腿在上身后）、领口、远侧手臂。
- v15：长发比 v14 宽，整体往画面左边（她身后）倾，宽度接近正面长发，转身时轮廓跳得小一些；近侧手臂和右边的腿露出来，裙子侧面只在部分帧露出；背后的围裙蝴蝶结被头发盖住。
- 对比图：`vb.py`（原版小人画在同一张画布上）、`strip.py`（固定裁切的一排帧）、`vstrip.py`（原版那一排）。`zz.py out.png name:f,...` 按她的外框放大。
- ChatGPT 参考图用 `mkref.py` 生成（原版领圈两帧 + 原版正/背面小人 + G13 人物），里面有原版素材渲染，**只放本机**（`rig4work/rig4/v14w/ref-v14.png`），不进仓库。

## 已知瑕疵（v15）
- 背面长发是 G16 那张横向拉宽 1.45 倍用的，细看发丝偏粗；变宽后裙子侧面和远侧手臂在不少帧被盖住。
- 正面头右移后，下巴在蝴蝶结右边一点，不是正上方。
- 正面转背面（pre 16→17、37→38，pst 34→35、55→56）还是一帧切换：正面长发比背面长发宽，轮廓会跳一下。
- 背面的脸颊只露出很小一点，主要靠鱼鳍耳和身体朝向看出是斜后方。
- 探身最厉害的几帧（loop_5 前段）下巴压在蝴蝶结上，那几帧看不到脖子（没有缝，只是被挡住）。
- 背面长发很长，爬楼梯时会盖住小腿的一部分；摆动幅度不大（约 ±5°）。
- 下面是 v13 留下来、v14 没动的：
- 抬腿最高的几帧，鞋有一小部分伸进裙子后面的长发里。
- 戴头盔探身幅度大的几帧，长发和身体之间有空隙；头盔歪到一侧时顶部略离开头。
- 手相对身体偏大（原版比例）；侧脸鬓发比参考图短。
- 表情只有一种（微笑），因为头是整块的；戴头盔时用无眼版。

## ChatGPT 出图
- 用 Mac 上的 ChatGPT.app，对话叫 **Draw Chibi Whale Maid**（左上角模式要切到 ChatGPT，不是 Codex）。不用火山/Seedream。
- 操作脚本在 `tools/whale-rig4/chatgpt/`（工作目录里也有一份）：`front.sh` 切到前台，`gen.sh <参考图|-> <提示词.txt> <截图名> [最长等待秒]` 贴图贴词发送，之后每 10 秒截屏查一次（`waitimg.sh`），图一出好就截屏返回，不要固定长等，`grab.sh x y out.png` 右键图片复制并存盘，`shot.sh` 截屏。坐标是屏幕点（1470 宽）。
- Mac 锁屏时截屏只有壁纸、切不到前台，要 Lucian 解锁。右键「复制图像」后要等 4 秒以上。有时给两张候选要选一张。桌面挂件（啾啾）会挡住窗口一角，点击避开。
- 用过的提示词：`docs/art-preview/rig3/prompt-G1..G16.txt`。v14 只出了 1 张（G16，一次成功）。好用的做法：把原版对应部件渲染成带编号的参考图一起贴进去，逐件描述；相邻部件能合成一张就合成一张出（腿+袜+鞋）；先让它画一个完整人物当参考再拆件。
- 这个讨论串的附件已满 24 个，所以开了新讨论串。

## 一路被否掉的做法（别再走）
动漫头贴原版身体；自建骨架、头盔自己飘下来；拿她自己比例的纸偶套原版变换（胳膊太长、手型靠猜）；把脸拆成空白脸+眼+嘴按原版五官位置贴（脸会散）；头侧了身子还正对屏幕；鞋和腿分两张图叠。
