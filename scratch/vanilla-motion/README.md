# 原版复制人操作远程控制器的动作数据（只作参考，不合并）

- `motion.json`：从游戏文件解出来的数字（没有贴图）。复制人的 `anim_interacts_remote_terminal`（working_pre / working_loop_1..5 / working_pst）每帧每个元素的符号、符号帧号、2×3 变换和透明度；控制器自己的 `remote_work_terminal`（off / working_pre / loops / working_pst）同样；以及三套符号表（复制人身体、复制人头上的头盔、控制器）的帧尺寸和枢轴。单位、坐标、绘制顺序见文件开头的 `conventions`。
- `working_pre-sheet.png` / `working_loop_5-sheet.png` / `working_pst-sheet.png`：桌面 whale-ref 里三段参考视频（绿底、只有小人、没有头盔）每 3 帧一格，格子左上角是帧号。
- `ingame-with-building-sheet.png`：原版小人在控制器里的样子（离线渲染），pre 每 6 帧、loop_5 每 10 帧、pst 每 6 帧。
