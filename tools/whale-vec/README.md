# whale-vec：用代码画的啾啾

啾啾操作远程控制器的动画，全部部件由代码画成矢量图形（Canvas 2D），不再拼位图。

- `art.js`：身体的画法和通用工具。连衣裙和围裙、领结、手臂、手、腿、鞋、长发发束。所有描边同一个颜色和粗细（`C.ink`、`LW`）。
- `head.js`：头。正面是四分之三侧脸（按朝右画，朝左时镜像），形状的坐标取自设计稿 `docs/art-preview/rig3/G11-head34.png`；另有斜背面。眼睛、眉毛、嘴、刘海和鬓发、发箍、鲸鳍、呆毛都在这里。
- `rig.js`：把原版小人 `anim_interacts_remote_terminal` 每帧的关节位置接到这些部件上。肩、肘、腕、胯直接用原版的点，所以手臂永远接在肩上；叠放顺序照原版每帧的顺序。长发、鬓发、裙摆、呆毛是「追目标的弹簧」，发梢慢半拍。头盔和弹簧用原版位图，头盔罩下来后头在面罩中线以上的部分不画、头饰收起，眼睛在面罩里面。
- `render.mjs`：无头 Chromium 逐帧出 PNG。

```
node render.mjs frames <输出目录> --scale 3.2          # 整片 346 帧（pre、loop_1、loop_5、loop_3、pst）
node render.mjs stills <输出目录> working_pre:0,working_loop_5:40 --zoom --scale 4 [--nobg] [--head]   # --head 只放大看头
ffmpeg -framerate 30 -i <目录>/f%04d.png -vf crop=940:982:0:0 -c:v libx264 -pix_fmt yuv420p -crf 15 out.mp4
```

数据不进仓库（来自游戏文件，只作参考）：`WHALE_VEC_DATA` 指向的目录里要有 `skeleton.json`（从 `scratch/vanilla-motion-ref` 分支的 `motion.json` 里抽出来的关节数据）和 `symbols/` 下的控制器、头盔位图。项目共享盘上在 `multidock-controller/vec/data/`。

预览：`docs/art-preview/vec/`。
