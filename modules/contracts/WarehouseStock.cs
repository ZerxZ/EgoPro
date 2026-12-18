using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>地下室按货号堆叠。批发预组不进入收藏，单独记录个人寄存的盒数。</summary>
public sealed record WarehouseStock(int Rows, ImmutableArray<WarehousePack> Packs,
    ImmutableArray<WarehouseBox> Boxes, ImmutableArray<WarehouseSingle> Singles)
{
    public const int InitialRows = 2, MaxRows = 20, PerRow = 6, ExpandCost = 1_000;
    public const int PackStack = 20, BoxStack = 5, SingleStack = 30;
    public static WarehouseStock Empty { get; } = new(InitialRows, [], [], []);

    public int PackCount(string id) => Packs.FirstOrDefault(p => p.Id == id)?.Count ?? 0;
    public WarehouseBox? Box(string id) => Boxes.FirstOrDefault(p => p.Id == id);
    public int SingleCount(int code) => Singles.FirstOrDefault(p => p.Code == code)?.Count ?? 0;

    public int UsedSlots() => Packs.Sum(p => Slots(p.Count, PackStack))
        + Boxes.Sum(b => Slots(b.Count, BoxStack)) + Singles.Sum(s => Slots(s.Count, SingleStack));

    public static int Slots(int count, int stack) => count == 0 ? 0 : (count - 1) / stack + 1;
}

public sealed record WarehousePack(string Id, int Count);
public sealed record WarehouseBox(string Id, int Count, int Personal, RetailProduct Batch);
public sealed record WarehouseSingle(int Code, int Count);
