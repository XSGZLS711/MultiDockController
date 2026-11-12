# 交接：啾啾操作远程控制器的动画（#18 / PR #19），2026-11-12 晚

## 现状
- 方案 A（Lucian 选的）：按原版复制人的拼法做，啾啾的部件一张对一张换进原版骨架，每帧用原版的元素列表和变换。动作他已认可。
- 最新预览是 **v13**：`docs/art-preview/rig3/preview/whale-on-vanilla-rig-v13.mp4`、`-stills.png`、`whale-v13-fullbody.png`、`whale-v13-feet-closeup.png`。
- Lucian 对 v13 的反馈：**「这个脖子非常的奇怪」**。鞋子（v13 改成整条腿一张图）他还没评价。
- 还没做：转成游戏用的 kanim、替换现有人偶、部署测试版、更新 PR #19。他没点头前不要装进游戏。

## 工作目录（Mac，本机，不在仓库里）
`~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work/`（被 desk-fish 的 .gitignore 忽略；desk-fish 仓库本身不要动）
- `rig4/rig4.py`：装配和渲染。`rig4/params.json`、`rig4/head.json`：对位参数。`rig4/headcomp.py`：背面/旧版头的合成。
- `work/rig2/k3、k4`：抠过绿的部件图（来源是仓库 `docs/art-preview/rig3/G*.png`，用 `work/rig2/key.py` 抠）。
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
| 头+头发（背面） | `G4-parts-back.png` 第 1 块 | 后脑勺连长发整块，画在最前（盖住手臂） |
| 长后发（正面） | `G13-body34.png` 第 5 块 | 3/4 视角，画在最后面 |
| 上身 | `G13-body34.png` 第 2~4 块（原版 torso 帧 0/1/2），`G8-body-arms.png` 第 4、5 块（帧 20/22 斜背面） | 裙子连着，原版的 belt/pelvis 隐藏 |
| 上臂、小臂 | 程序生成 | 用原版同帧轮廓填肤色描边（关节才对得上），肩头贴 `G8` 里的泡泡袖 |
| 手 | `G7-hands.png` 10 种 | 对应原版 hand_paint 帧 0/1/2/10/11/12/20/22/52/61；整手在小臂后 + 去描边的手在小臂前，腕部无缝 |
| 腿+袜+鞋 | `G15-legs-whole.png` 4 条 | 一条腿一整张；原版 leg 和 foot 每帧同矩阵，foot 槽留空 |
| 脖子 | 程序画的肤色圆柱 | 放在原版 neck 槽；**Lucian 说很奇怪，要改** |
| 头盔、弹簧 | 原版 | 戴好后下移 `helmet_drop` |
`G6-design-b.png` 是他选定的定妆图；`G13` 最左边那个完整人物是 3/4 站姿的整体参考，拼完要和它并排比。

## 脖子是怎么加的，可以怎么改
`rig4.py` 的 `neck_img()` 画了一截带描边的肤色圆柱，放进原版 `neck` 槽（在头后面、上身前面），同时把头上移 19 单位（`params.json`：`head_dy -19`、`helmet_drop 3`、`neck_w 26`、`neck_dy -10`、`neck_dx 4`）。问题：它是个生硬的直柱子，盖在白领口前面，头又被抬高，和 `G13` 参考图里「短脖子从领口里出来」的样子不像。
建议：让 ChatGPT 重出上身（`G13` 那 3 张）时把一小截脖子画在领口里（上身自带脖子），然后隐藏 neck 槽、把 `head_dy` 调回接近 -8；或者把脖子画在上身后面、只从领口露出。改完和 `G13` 的整体参考并排比。

## 已知瑕疵（v13）
- 脖子（见上）。
- 抬腿最高的几帧，鞋有一小部分伸进裙子后面的长发里。
- 戴头盔探身幅度大的几帧，长发和身体之间有空隙；头盔歪到一侧时顶部略离开头。
- 手相对身体偏大（原版比例）；侧脸鬓发比参考图短。
- 表情只有一种（微笑），因为头是整块的；戴头盔时用无眼版。

## ChatGPT 出图
- 用 Mac 上的 ChatGPT.app，对话叫 **Draw Chibi Whale Maid**（左上角模式要切到 ChatGPT，不是 Codex）。不用火山/Seedream。
- 操作脚本在 `tools/whale-rig4/chatgpt/`（工作目录里也有一份）：`front.sh` 切到前台，`gen.sh <参考图|-> <提示词.txt> <截图名> [等待秒]` 贴图贴词发送并截屏，`grab.sh x y out.png` 右键图片复制并存盘，`shot.sh` 截屏。坐标是屏幕点（1470 宽）。
- Mac 锁屏时截屏只有壁纸、切不到前台，要 Lucian 解锁。右键「复制图像」后要等 4 秒以上。有时给两张候选要选一张。桌面挂件（啾啾）会挡住窗口一角，点击避开。
- 用过的提示词：`docs/art-preview/rig3/prompt-G1..G15.txt`。好用的做法：把原版对应部件渲染成带编号的参考图一起贴进去，逐件描述；相邻部件能合成一张就合成一张出（腿+袜+鞋）；先让它画一个完整人物当参考再拆件。
- 这个讨论串的附件已满 24 个，所以开了新讨论串。

## 一路被否掉的做法（别再走）
动漫头贴原版身体；自建骨架、头盔自己飘下来；拿她自己比例的纸偶套原版变换（胳膊太长、手型靠猜）；把脸拆成空白脸+眼+嘴按原版五官位置贴（脸会散）；头侧了身子还正对屏幕；鞋和腿分两张图叠。
