# Arch 居民模拟对照

[独立工程](../backend/EgoPro.WorldLab/)仅用于迁移验证。正式游戏仍使用 `EraRpgWorldService` 和 `NpcCalendar`，不会加载该工程。实验依赖锁定 [Arch 3.2.0](https://www.nuget.org/packages/Arch/3.2.0)，工程专用包目录在忽略的 `.external/worldlab/nuget`。

```powershell
dotnet test backend/EgoPro.WorldLab/EgoPro.WorldLab.csproj -m:1
```

[DistrictSimulation](../backend/EgoPro.WorldLab/DistrictSimulation.cs) 从角色存档副本构造居民、位置、值班和租约组件。成员全通过才整组移动。存档中不出现实体句柄。重复租约会中止构建并释放测试世界，源数据保持不动。

[对照测试](../backend/EgoPro.WorldLab/DistrictParityTests.cs)让同一快照分别进入现有世界和 Arch 实验。正常试牌、值班冲突、同行冲突分别比对是否出席。成功时同时比对两人位置。另用四栋各 250 户的合成街区打乱加载次序，检查位置、房间和租约，并主动制造重复租约。

这里验证的是已选时段的出席条件和重建一致性。跨日选场仍使用正式日历。没有替换寻路、模拟完整经济、比较性能或在存档中增加第二份权威状态。扩大范围前需用同一批日程和房屋跑跨月、读档、访客与排班回归。
