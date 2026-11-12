# 原版复制人操作远程控制器的动作数据（只作参考，不合并）

- `motion.json`：从游戏文件解出来的数字（没有贴图）。复制人的 `anim_interacts_remote_terminal`（working_pre / working_loop_1..5 / working_pst）每帧每个元素的符号、符号帧号、2×3 变换和透明度；控制器自己的 `remote_work_terminal`（off / working_pre / loops / working_pst）同样；以及三套符号表（复制人身体、复制人头上的头盔、控制器）的帧尺寸和枢轴。单位、坐标、绘制顺序见文件开头的 `conventions`。
- `working_pre-sheet.png` / `working_loop_5-sheet.png` / `working_pst-sheet.png`：桌面 whale-ref 里三段参考视频（绿底、只有小人、没有头盔）每 3 帧一格，格子左上角是帧号。
- `ingame-with-building-sheet.png`：原版小人在控制器里的样子（离线渲染），pre 每 6 帧、loop_5 每 10 帧、pst 每 6 帧。

## 吃东西（eat.json）

- `eat.json`：复制人吃东西的数字，格式同 `motion.json` 的 `duplicant.anims`（每帧每个元素按绘制顺序：符号、符号帧号、2×3 变换、透明度），fps 30。`anims.anim_eat_floor`（在地上吃：working_pre 50 / working_loop 28 / working_pst 35，另有 hat_pre / hat_pst）和 `anims.anim_eat_table`（在餐桌吃：working_pre 43 / working_loop 28 / working_pst 27，另有 hat_*、salt_*（撒盐）、convo_loop_01..04（同桌聊天））。`symbols.anim_eat_table` 是盐瓶等新符号的帧尺寸和枢轴；身体、脸的符号沿用 `motion.json` 的符号表。食物不是动画里的符号（是单独的物体），哪只手拿、怎么送进嘴见 `conventions.food_hand`。
- `eat_floor-sheet.png` / `eat_table-sheet.png`：原版默认小人离线渲染，working_pre / loop / pst 每 3 帧一格，左上角帧号，没画食物和桌子。
