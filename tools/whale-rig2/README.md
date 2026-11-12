# 啾啾套原版动作的离线预览工具（rig2）

做法：原版小人在远程控制器上的动画（`anim_interacts_remote_terminal`：working_pre / working_loop_1..5 / working_pst）每帧每个部件的变换，直接拿来摆啾啾自己的部件。动作因此和原版一模一样：转身走上台阶、回身、双手举起把头盔拉下来、左右探身操作、结束时把头盔推回去走下来。

- `vdata.py`：读 `motion.json`（在分支 `scratch/vanilla-motion-ref`，只作参考，不合并、不发布）。
- `build2.py`：从 `docs/art-preview/rig2/R1..R7` 切部件到 `p/`，每个部件带一个「图像像素 → 原版符号局部坐标」的仿射矩阵（`p/parts.json`）。`HEAD_K` 是头相对身体的放大倍数（1.6：头和原版小人差不多大，头盔才合适）。
- `play2.py`：逐帧渲染。部件对应关系：
  - `torso` → 身体（正面 `body_f`，背面帧 20/22 用 `body_b`）
  - `leg` → 腿（`LEG_EXT` 按原版腿的帧缩短，对应弯腿）
  - `snapto_headshape` → 头（帧 1 是背影；戴上头盔后用去掉呆毛和头饰顶部的 `head_f_worn`）
  - `arm_upper` / `arm_lower` → 肩到肘、肘到腕的胶囊形手臂；肩膀接在她自己的袖口（`SOCKET`），手腕保持原版位置
  - `hand_paint` → 手
  - `helmet_int` / `spring2` → 原版头盔和弹簧，戴好后整体下移 `HELMET_DROP`，让面罩盖住她的眼睛
  - 长发 `hairback_*` 是额外的一层，跟着头走，角度滞后
- `prep.py`：一键搭工作目录（见文件开头的说明）。

还没做的：把这些部件和逐帧变换导出成游戏用的 kanim（scml → kanimal-SE），以及游戏里头盔/弹簧用原版符号、隐藏控制器自己的头盔。

## rig3：换上 ChatGPT 出的正式图（2026-11-12）

- `build3.py`：从 `docs/art-preview/rig3/G3、G4`（先用 `key.py` 抠绿存到 `k3/`）切部件，部件名和 `build2.py` 一样，所以渲染脚本通用。
- `play3.py`：在 `play2.py` 基础上改了：身体整体放大 `BODY_K`（头身比更接近她自己的设定）、手臂加粗且肘部不留接缝、背面时头发盖在手臂上面、戴头盔时头盔下沿落在眼睛和嘴之间（`HELMET_DROP`）、头盔一开始往下拉就去掉呆毛。
- 这版预览用的参数：`HEAD_K=1.4 HAND_K=1.45 ARM_W=21 HELMET_DROP=34 HEAD_UP=8`（build3 和 play3 都读环境变量）。
- 成品：`docs/art-preview/rig3/preview/whale-vanilla-motion-v2.mp4` 和同名 `-stills.png`。
- v3（同日）：手臂按她自己的比例缩短（`ARM_L0`/`ARM_C`：超出自然臂长的伸展只算 28%，肘部按两节等长骨重新摆），够头盔时全身小跳一下（`HOP`）；两条腿都画在身体（含裙子）后面。成品 `whale-vanilla-motion-v3.mp4`。
- v4（同日）：手型。`docs/art-preview/rig3/G5-hands.png` 是 ChatGPT 出的 8 种手（手心、手背、侧面微屈、侧面伸直、正面拳、侧面拳、食指指点、抓握），`build3.py` 切成 `h_*` 部件。`play3.py` 的 `hand_variant()` 每帧选手型：走路握拳、抓头盔用抓握、原版用指点/握拳的帧照用、其余张开的手看前臂方向（下垂用侧面微屈，伸出或举起用手心），手沿前臂方向摆。参数多了 `ARM_W=20 HANDS_K=0.225`。成品 `whale-vanilla-motion-v4.mp4`。
