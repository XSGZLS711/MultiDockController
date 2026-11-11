# legacy/v1.0.0

从创意工坊版 v1.0.0 的 `MultiDockController.dll` 用 ILSpy 反编译还原的源码，仅供重写时对照，**不参与编译**（根目录 csproj 已排除 `legacy/**`）。

- 原 staticID：`Lucian.MultiDockController`
- 存档字段（重写需保持兼容）：`MultiDockControllerComponent.oneToManyMode`、`pairedDockCells`、`roundRobinIndex`
