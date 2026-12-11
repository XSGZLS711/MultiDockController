# whale-vec：用代码画的啾啾

啾啾操作远程控制器的动画，全部部件由代码画成矢量图形（Canvas 2D），不再拼位图。

- `art.js`：身体的画法和通用工具。连衣裙和围裙、领结、手臂、手、腿、鞋、长发发束。所有描边同一个颜色和粗细（`C.ink`、`LW`）。
- 画法照原版复制人：近黑的墨线、最外面一圈加粗（`rig.js` 的 `drawOutline`）、平涂上压硬边的暗部（光从她的后上方来，`art.js` 的 `LIGHT`）、头发有里外两层和高光道道。这些都在 `SHADE` 开关后面，`render.mjs` 加 `--flat` 出不带暗部和粗轮廓的旧画法，做对比图用。细节见 `HANDOVER.md` 的 v10。
- `head.js`：头。正面是四分之三侧脸（按朝右画，朝左时镜像），形状是从设计稿 `src-art/G13-body34.png` 上逐块描出来的（`head_g13.js`）；眨眼、嘴型、背面的后脑勺仍是代码画的。
- `head_g13.js`：描出来的形状数据（脸、耳朵、眼睛、前发、后发、发箍、鲸鳍、呆毛，每块是几层填色的多边形）。由 `trace.py` 生成，不要手改。
- `hands_g7.js`：10 种手型（原版 `hand_paint` 的第 0、1、2、10、11、12、20、22、52、61 帧，一一对应），从 `src-art/G7-hands.png` 描出来，原点是手腕关节。也由 `trace.py` 生成。
- `trace.py`：描图工具。把设计稿按颜色分块、取轮廓、平滑化简成多边形（`python3 trace.py`，需要 opencv-python-headless、numpy、scipy）。
- `rig.js`：把原版小人 `anim_interacts_remote_terminal` 每帧的关节位置接到这些部件上。肘、腕、胯用原版的点；肩膀固定在她自己的肩上（`SHOULDER`），原版跑步和前倾时肩关节会滑到胸口，整条胳膊跟着平移回来；手用原版每帧的手型和朝向（`hand_paint` 的矩阵）；叠放顺序照原版每帧的顺序。长发、鬓发、裙摆、呆毛是「追目标的弹簧」，发梢慢半拍。头盔和弹簧用原版位图，头盔罩下来后头在面罩中线以上的部分不画、头饰收起，眼睛在面罩里面。
- `flow.js`：常驻流程的预览（加 `--flow`）。没磁盘时屏幕上一只睡着的小鲸鱼，磁盘送到蓝光从屏幕飞到台子上展开成她，待机（呼吸、眨眼、转头看屏幕、哼歌），戴头盔干活，吃菠菜叶包的三角米团，磁盘用完挥手化成蓝光回屏幕。摘戴头盔和干活用原版的帧，其余是在原版站姿上自己摆的姿势，手臂用两段骨骼去够目标点（`armPose`）。
- `eat.js`：常驻流程里吃米团那一段（`makeEat()`）：转身，张开双手等磁盘变成米团，两只手包住米团下半截（手指搭在正面），像小仓鼠一样小口咬、鼓着腮帮子嚼，第一口「好吃！」眼睛一亮，第二口边嚼边翘脚，最后一口塞进嘴里捂着脸颊冒爱心，合十鞠躬，转回来。
- `eat_convert.py`：把原版小人在餐桌吃东西的动画（`anim_eat_table` 的 `working_pre`、`working_loop`、`working_pst`）转成 `eat_skeleton.json`，只用来对照（`--flow eatdbg` 把原版动作直接套在她身上看）；正片里吃米团那一段是自己编排的，见 `eat.js`。
- `caption.py`：给整段流程的每一帧加底部说明条，出预览视频用。
- `render.mjs`：无头 Chromium 逐帧出 PNG。

```
node render.mjs frames <输出目录> --scale 3.2          # 整片 346 帧（pre、loop_1、loop_5、loop_3、pst）
node render.mjs stills <输出目录> working_pre:0,working_loop_5:40 --zoom --scale 4 [--nobg] [--head]   # --head 只放大看头
node render.mjs frames <输出目录> --flow --scale 3.2   # 常驻流程 894 帧，另存每帧的说明文字 caps.json
node render.mjs frames <输出目录> --flow eatdbg --scale 1.6   # 只看原版吃东西的动作直接套在她身上的样子
python3 caption.py <输出目录> <带说明条的目录>            # 再用下面的 ffmpeg 合成（带说明条的不用 crop）
python3 eat_convert.py <eat.json> <数据目录>/eat_skeleton.json
ffmpeg -framerate 30 -i <目录>/f%04d.png -vf crop=940:982:0:0 -c:v libx264 -pix_fmt yuv420p -crf 15 out.mp4
```

数据不进仓库（来自游戏文件，只作参考）：`WHALE_VEC_DATA` 指向的目录里要有 `skeleton.json`（从 `scratch/vanilla-motion-ref` 分支的 `motion.json` 里抽出来的关节数据）、`eat_skeleton.json`（同一分支 `scratch/vanilla-motion/eat.json` 经 `eat_convert.py` 转出来的）和 `symbols/` 下的控制器、头盔位图。项目共享盘上在 `multidock-controller/vec/data/`。

预览：以前放在 `docs/art-preview/vec/`，3.5.1 清理仓库时删了（Git 历史里有）。

## 导出给游戏

```
node render.mjs game /tmp/game --scale 1          # 逐帧透明图 + frames.json
python3 pack_kanim.py /tmp/game ../../anim/assets  # 拼图集、写 kanim（rcplus_jiujiu_*）
node render.mjs frames /tmp/pv --flow --scale 1 --nobg
python3 check_kanim.py ../../anim/assets /tmp/pv <原版数据目录> /tmp/check.png   # 读回来和预览逐帧比
```

慢动作（`pack_kanim.py` 的 `HALF_RATE`）隔一帧取一帧、按每秒 15 帧播，`WhaleGirlView.Clips` 里的帧数仍按 30 帧算时长。图集最后用 pngquant 压成调色板 PNG（`apt install pngquant`；没装就留无损的）。

各段叫什么、放在哪个 kanim 里见 `pack_kanim.py` 的 `GROUPS`，游戏里怎么接见 `src/WhaleGirlView.cs`。改了动作要三步都重跑，再把 `WhaleGirlView.Clips` 里的帧数对一下。

