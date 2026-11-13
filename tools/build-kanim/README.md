# PNG → kanim

> 2026-11-13：#18 的画面改成全部用代码画（`tools/whale-vec`，自己写 kanim），这里的流程（视频逐帧 + kanimal、人偶换部件）已经不用了，`anim/assets/rcplus_whale*` 也删了。留着只为查旧做法；`skin/kanim_render.py` 还在给 `tools/whale-vec/check_kanim.py` 用。

把一组 PNG 帧做成《缺氧》的动画（kanim），给 mod 用。转换用开源工具 [kanimal-SE](https://github.com/skairunner/kanimal-SE)（MIT）。工具装在仓库外面（本机是 `D:\Tools\kanimal-SE`），不提交进仓库。

## 流程

1. **准备帧**：一个目录里放透明底 PNG 和一个 `clips.json`（写清楚有哪些动画、每帧用哪张图、停多久、放在哪）。格式见 `make_scml.py` 开头的说明。
   - #18 啾啾的帧由 `key_frames.py` 从即梦视频抠出来（纯色背景抠像、去溢色、统一颜色、脚底对齐），顺手写好 `clips.json`：
     ```
     # 工作目录里先放好 raw/eat1、raw/eat2、raw/work 三段 24 帧/秒的抽帧，见脚本开头
     python3 tools/build-kanim/key_frames.py
     ```
     需要 numpy、Pillow。输出在工作目录的 `frames/`。
2. **生成 scml**（只用 Python 标准库）：
   ```
   python3 tools/build-kanim/make_scml.py frames scml
   ```
3. **转 kanim**（Windows，PowerShell）：
   ```
   powershell -File tools\build-kanim\build.ps1 -Scml scml\rcplus_whale.scml
   ```
   结果写到 `anim/assets/rcplus_whale/`，有三个文件：`rcplus_whale_anim.bytes`、`rcplus_whale_build.bytes`、`rcplus_whale_0.png`。这三个文件提交进仓库，编译时会拷进 mod 目录，游戏里就是 `rcplus_whale_kanim`。

## 坐标

- 1 格 = 100 像素，y 向上，原点是建筑的原点（远程控制器 3×3 格，原点在底边中间偏左）。
- 帧图的枢轴在底边中点，所以 `anchor` 就是她脚下的位置。
- kanimal 转换时坐标和图都放大 2 倍：scml 里的 1 像素 = 游戏 kanim 的 2 个单位（1 格 = 200 单位），所以这里写的像素都按 1 格 = 100 算。
- 现在的吃动画站在台阶前的地上（原版复制人开始 `working_pre` 的位置）：`anchor = [-1, 0]`，人物高约 175 像素。帧图裁过透明边，每帧的枢轴（脚底）写在 `clips.json` 的 `pivot` 里。对位图见 `docs/art-preview/alignment.png`。

## 注意

- 从 Mac 打包 scml 目录传到 Windows 时用 `COPYFILE_DISABLE=1 tar …`，否则会夹带 `._xxx.png`，kanimal 读图时报 `Parameter is not valid`。
- 现在的图集：吃 143 帧（裁边后合计约 290 万像素），打包成一张 2048×2048（约 6 MB），已经快满了。

## 她的部件（rcplus_whale_parts）

操作那段用复制人骨架 + 她自己的部件（方案 C），吃那段才用上面这套视频逐帧。部件的流程在 `skin/`：

1. `skin/segment.py`：把 AI 出的部件拆分图（`docs/art-preview/parts/sheet-*.png`）切成块。
2. `skin/assemble.py` / `skin/preview.py`：挑块、修图、按原版每一帧对位，离线渲染预览（要本机的原版素材，`RCPLUS_VANILLA` 指过去，不进仓库）。
3. `skin/export_parts.py parts/scml`：导出 scml，符号名 `rcw_<原版符号>`、帧号和原版一样，图按 1 像素 = 1 单位。
4. Windows 上 `kanimal-cli kanim -o out parts/scml/rcplus_whale_parts.scml`，再 `python3 skin/patch_build.py out/rcplus_whale_parts_build.bytes`（尺寸减半），png 改名 `_0.png`，放进 `anim/assets/rcplus_whale_parts/`。
