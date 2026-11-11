# PNG → kanim

把一组 PNG 帧做成《缺氧》的动画（kanim），给 mod 用。转换用开源工具 [kanimal-SE](https://github.com/skairunner/kanimal-SE)（MIT）。工具装在仓库外面（本机是 `D:\Tools\kanimal-SE`），不提交进仓库。

## 流程

1. **准备帧**：一个目录里放透明底 PNG 和一个 `clips.json`（写清楚有哪些动画、每帧用哪张图、停多久、放在哪）。格式见 `make_scml.py` 开头的说明。
   - #18 的原型帧由 `prepare_prototype.py` 生成：
     ```
     python3 tools/build-kanim/prepare_prototype.py art/whale-girl/src build/whale-frames
     ```
     需要 Pillow。
2. **生成 scml**（只用 Python 标准库）：
   ```
   python3 tools/build-kanim/make_scml.py build/whale-frames build/whale-scml
   ```
3. **转 kanim**（Windows，PowerShell）：
   ```
   powershell -File tools\build-kanim\build.ps1 -Scml build\whale-scml\rcplus_whale.scml
   ```
   结果写到 `anim/assets/rcplus_whale/`，有三个文件：`rcplus_whale_anim.bytes`、`rcplus_whale_build.bytes`、`rcplus_whale_0.png`。这三个文件提交进仓库，编译时会拷进 mod 目录，游戏里就是 `rcplus_whale_kanim`。

## 坐标

- 1 格 = 100 像素，y 向上，原点是建筑的原点（远程控制器 3×3 格，原点在底边中间偏左）。
- 帧图的枢轴在底边中点，所以 `anchor` 就是她脚下的位置。
- 远程控制器上她站在圆台中间、头盔下面：`anchor = [36, 31]`，人物高约 175 像素。对位图见 `docs/art-preview/alignment.png`。
