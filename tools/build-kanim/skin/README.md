# 把啾啾的部件套到原版复制人骨架上（离线预览）

#18 方案 C 的工具，只出预览，不进游戏。原版素材（复制人身体、远程控制器、操作动画的 build / anim / 图集）是从游戏文件里解出来的，只放在本机，不进仓库，用环境变量 `RCPLUS_VANILLA` 指过去（默认是当前目录下的 `vanilla/`）。

| 脚本 | 做什么 |
|---|---|
| `kanim_render.py` | 读 kanim 的 build / anim 二进制，把某一帧画出来；帧可以直接给图片，用来套自己的部件 |
| `segment.py` | 把 AI 出的部件拆分图（白底）切成一块一块（当前目录下 `parts/cut/`） |
| `assemble.py` | 挑块、修图（上身去袖子、头发压成纯色、背面上身），按原版每一帧部件的位置 / 角度 / 大小对位 |
| `preview.py` | 把她套在骨架上，放进远程控制器里渲染：`assembled-preview.png`，加 `--mp4` 出一段 `working_pre → loop → pst` |

头发不在原版的部件槽里：前发跟着头（用 `snapto_headshape` 的变换），长后发也跟着头，正面时画在身体后面，背影时盖在背上。游戏里打算用一个跟着头部符号走的单独特效（`KBatchedAnimTracker`）实现。
