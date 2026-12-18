# 居民模拟

这个 .NET 10 模块只读取调用者提供的居民、租约与日程。使用业务 ID 重建，预览不改变正式世界、存档或游戏时间。它不依赖 Godot、Arch 或原工程后端。

正式世界通过 [DistrictVisits](../world/Progression/DistrictVisits.cs) 把[街区行程](../../content/projects/starcity/data/schedules/)转换为每日或每周安排。以角色档的日期和分钟调用 `District.At`，以当时的公开行程为准。按角色档的有效租约重建各住户的基础地点和实体房号。公开行程优先，已实际到岗的店员只在卡店出现，其他住户空闲时回到涂山公寓。租金和退房由[经济模块](../economy/ApartmentRent.cs)换日结算，投影不修改账目。201 店长住家不占租约。世界层将室友的空闲时段投影到公共房间。[公开活动](../world/Progression/OutingCalendar.cs)在玩家预约和排班之外安排。`OnDay` 可接收当日时段可用性检查，首选和备用时间都查。到场旁听、跨日转述与改约由世界和剧情处理，独立日历不写玩家档案。地点预览与到场使用同一份计算结果，详见 [P3](../../docs/P3.md)。

[空闲时钟](IdleClock.cs)只决定闲逛是否到重算时间，固定班次和预约不受节流。1–3 级按分钟、5 分钟、15 分钟，4–6 级按半小时、小时、3 小时，7–9 级按时段、跨日、事件唤醒。正式世界仅在推进到可玩时段时读取结果。

## 调用方式

下面用两名居民的周五约练演示一次改约。第 5 天 18 点，一人仍在值班。19 点 30 分，两人一起到场。

```csharp
using EgoPro.Simulation;

var plan = new DistrictPlan(Seed: 17,
    Residents: [new("a", "home"), new("b", "flat")],
    Leases: [new("b", "north", 201)],
    Schedules: [
        new("work", new(Period.Daily), "store", ["a"], 1050, 60, Shift: true),
        new("practice", new(Period.Weekly, Weekday: 5), "club", ["a", "b"],
            1080, 60, Seat: "window", Alternatives: [1170, 1260])
    ]);
IDistrictProjection district = new District(plan);
var schedule = district.Calendar.OnDay(5);
var positions = district.At(new WorldMoment(5, 1170)).Positions;
var completed = district.Calendar.EndedBetween(new(5, 0), new(6, 0)).ToArray();
```

## 约定

- 第 1 天是周一。每月 30 天，每年 12 个月，跨月和跨年保持周序。日内分钟为 0 至 1439。时间段含开始、不含结束。
- 一位居民限一份租约，同一栋楼的同一户只能租给一名居民。租约与当前所在房间独立。空闲时投影返回居民的基础房间。
- 固定班次优先，可跨至次日，最长 24 小时。重叠班次或受保护的成员无法到岗时，查询当日计划会报告冲突。其他活动按优先级降序、同级按 ID 排序。有人同行、受保护不能离开原房间、同一居民或房间内同名桌位冲突时，整组尝试当日备用时间，仍无空档则列入 `Declined`。
- 可选安排的概率由种子、世界日和规则 ID 决定。同一日重建不会重新抽取。未命中概率的规则当天不排队。
- `EndedBetween` 使用前开后闭的推进窗口。连续分段调用只在结束点返回一次约定。跨午夜的班次在两个日期都可预览，完成记录只出现一次。此方法只返回日历推算结果，实际发薪或剧情结算仍由接入方校验并保存。

从仓库根执行 `dotnet build modules/simulation/EgoPro.Simulation.csproj`。独立的 [Arch 对照实验](../../labs/arch/README.md) 验证地理位置和租约重建。
