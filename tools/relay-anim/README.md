# relay-anim：信号中转站（信标塔）的建筑动画

霓虹炭黑信标塔的全部画面和动画，用代码画。和原版建筑动画一个做法：把建筑拆成部件（symbol），
每帧只做「移动、旋转、缩放、换帧、透明度」，所以预览里看到的就是导进游戏后的样子。

- `art.mjs`：21 个部件的 SVG 画法（底座、线缆、信号格、塔身、灯带、灯球、套筒、两个光环的前后两半、电波、火花……）。
  坐标 1 格 = 100，建筑占 2×3 格，地面 y = 300。
- `rig.mjs`：11 段动画（30 帧/秒）。`pose(clip, f)` 给出一帧的参数，`elements()` 把参数变成一串
  「部件 + 第几帧 + 仿射矩阵 + 透明度」。循环段首尾相接，过渡段的首尾正好是相邻循环段的第 0 帧。
- `build.mjs`：用无头 Chromium 把每个部件帧画成透明 PNG（自动裁边），写 `symbols.json`。
- `bg.mjs`、`page.src.html`、`mkpage.mjs`：拼出单文件的互动预览页（星空和地砖只是布景）。
- `video.mjs`：用预览页一帧一帧出预览视频的画面。
- `sheet.mjs`：把指定的帧排成一张对比图，自查用。`check.mjs`：检查各段接缝处有没有跳。
- `export.mjs`、`pack_relay.py`：导出成游戏用的 kanim（`anim/assets/rcplus_signal_relay/`，一张图集 + build + anim）。
  游戏里 1 格 = 200 个动画单位，原点在建筑底边正中；建造菜单图标取 build 里名叫 `ui` 的部件，所以把那一帧整个画成一张图。
- `check_kanim.py`：把写出的 kanim 读回来画一遍，和 `sheet.mjs` 的同一批帧对着看。

```
node build.mjs /tmp/relay/sym --scale 3
node mkpage.mjs /tmp/relay/sym /tmp/relay/page.html
node check.mjs
node sheet.mjs /tmp/relay/sym /tmp/relay/pre.png on_pre:/2 --px 1.5 --cols 9
node video.mjs /tmp/relay/page.html /tmp/relay/vf --width 992
ffmpeg -framerate 30 -i /tmp/relay/vf/f%04d.png -c:v libx264 -pix_fmt yuv420p -crf 16 out.mp4

# 导出给游戏（改了画法或动画都要重跑）
node build.mjs /tmp/relay/sym2 --scale 2
node build.mjs /tmp/relay/symbp --scale 2 --blueprint     # 蓝图形态（黑底白线），给 place 用
node export.mjs /tmp/relay/anims.json
python3 pack_relay.py /tmp/relay/sym2 /tmp/relay/anims.json ../../anim/assets /tmp/relay/symbp
python3 check_kanim.py ../../anim/assets /tmp/relay/kcheck.png off:0,on:30,working_loop:3,nosky:32,ui:0
```

## 动画段

| 名字 | 帧数 | 画面 |
| --- | --- | --- |
| `off` | 1 | 断电：光环躺在底座上，灯球缩在塔尖里 |
| `on_pre` | 50 | 启动：信号格跳亮，灯带一节节充上去，光环浮起回弹，灯球弹出点亮，第一圈电波 |
| `on` | 60 循环 | 待命：光环慢转浮动；每 2 秒一格亮光爬到塔尖，灯球一闪放一圈电波 |
| `on_pst` | 42 | 关机：灯闪两下灭，灯带退下去，灯球缩回，光环掉回底座弹两下 |
| `working_pre` | 18 | 开始中转：光环一缩一弹，转速拉起来 |
| `working_loop` | 48 循环 | 中转中：光环高速对转、像陀螺一样晃，电波一圈接一圈，塔身一抻一抻 |
| `working_pst` | 26 | 中转结束：慢下来回到待命 |
| `nosky_pre` | 16 | 被挡住：灯球转红，光环黯淡垂下 |
| `nosky` | 60 循环 | 看不见太空：电波撞到头顶，断成几截掉下来 |
| `nosky_pst` | 14 | 重新看见太空：回到待命 |
| `nosky_off` | 36 | 看不见太空时断电：红灯闪两下灭，灯球缩回，垂着的光环掉回底座 |
| `place` | 1 | 放置预览 / 等待建造：蓝图形态，姿势和图标一样（光环浮着、灯球伸出来），造好以后才按实际状态播；和原版一样是白色线稿（只有线，面是透明的）。`art.mjs` 的 `blueprint()` 把画好的部件换成黑底白线，`pack_relay.py` 叠好后把黑算成透明 |
| `ui` | 1 | 建造菜单图标（`ui` 部件的外框缩到 380 个单位高：游戏按外框的宽高除以 4 来摆图标，和贴图像素无关，太大会撑出格子） |

状态怎么接：`off ─on_pre→ on ─on_pst→ off`，`on ─working_pre→ working_loop ─working_pst→ on`，
`on ─nosky_pre→ nosky ─nosky_pst→ on`。别的切换都经过 `on`。
只有断电不等：不管正播到哪，立刻切到 `on_pst`（正处在看不见太空的样子就用 `nosky_off`）。

游戏里怎么播见 `src/CrossWorld.cs` 的 `RemoteSignalRelay`：每段播完再决定下一段，断电立刻关机，和预览页的状态机是同一套规矩。
