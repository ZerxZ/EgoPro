# Arch 居民模拟对照

在仓库根运行以下命令。

```powershell
dotnet test labs/arch/EgoPro.WorldLab.csproj -m:1
```

实验项目单独引用 Arch 3.2.0，包缓存位于 `.external/worldlab/nuget`。依赖方向为实验项目引用[纯模拟模块](../../modules/simulation/README.md)。游戏无需加载实验程序集。

- [ArchDistrict](ArchDistrict.cs) 用实体组件构造居民、当前出席和租约，按稳定居民 ID 输出。与普通 C# 投影共用日历规则，各自建立位置与占用索引。
- [位置与租约对照](ProjectionTests.cs) 序列化四栋楼各 250 户的合成街区，倒序重建实体，逐人核对跨月夜班、换班、整组改约和回到原房间。还检查重复租约、无效住户、同行和临时停留保护。
- [日历验证](CalendarTests.cs) 直接检查月末与年末替换、缺失的第五周、同桌争用、固定班次冲突、稳定随机结果和一次快进与分段推进的等价性。

测试覆盖静态规则快照。未接管正式存档，也不模拟通勤、动态取消、经济、决斗结果或 NPC 自主邀请。
## 同规模查询成本

单独运行 [ProjectionCostTests](ProjectionCostTests.cs) 可比较两种实现。两边均用 6 栋楼、1,200 户和 120 条固定班次，查询第 346 至 375 天每天的三个时段。先逐次核对居民位置、租约并预热，再交替测量七轮，各取单次查询均值的中位数。测量包含从输入时刻到返回排序结果的过程，排除建模、断言和日志。

```powershell
dotnet test labs/arch/EgoPro.WorldLab.csproj -m:1 -c Release --filter "FullyQualifiedName~ProjectionCostTests" --logger "console;verbosity=detailed"
```

2026-12-18 本机 .NET 10.0.7 Release 记录如下。分配量只统计当前线程的托管分配，不代表驻留内存或游戏帧耗时。测试只断言结果一致，性能数字不作通过门槛。

| 投影 | 每次耗时 | 每次分配 |
|---|---:|---:|
| District | 0.513 ms | 280,355 字节 |
| ArchDistrict | 1.107 ms | 448,072 字节 |

本次继续使用普通 C# 投影。Arch 版本每次还需要从实体读取并排序租约，普通版本能复用初始化时排好的租约。结果只适用于当前实现和这份工作负载。
