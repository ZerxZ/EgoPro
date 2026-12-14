# Arch 居民模拟对照

在仓库根运行以下命令。

```powershell
dotnet test labs/arch/EgoPro.WorldLab.csproj -m:1
```

实验项目单独引用 Arch 3.2.0，包缓存位于 `.external/worldlab/nuget`。依赖方向为实验项目引用[纯模拟模块](../../modules/simulation/README.md)。游戏无需加载实验程序集。

- [ArchDistrict](ArchDistrict.cs) 用实体组件构造居民、当前出席和租约，按稳定居民 ID 输出。与普通 C# 投影共用日历规则，各自建立位置与占用索引。
- [位置与租约对照](ProjectionTests.cs) 序列化四栋楼各 250 户的合成街区，倒序重建实体，逐人核对跨月夜班、换班、整组改约和回到原房间。还检查重复租约、无效住户、同行和临时停留保护。
- [日历验证](CalendarTests.cs) 直接检查月末与年末替换、缺失的第五周、同桌争用、固定班次冲突、稳定随机结果和一次快进与分段推进的等价性。

测试覆盖静态规则快照。未接管正式存档，也不模拟通勤、动态取消、经济、决斗结果或 NPC 自主邀请。千户案例只验证结果一致性，未做性能比较。
