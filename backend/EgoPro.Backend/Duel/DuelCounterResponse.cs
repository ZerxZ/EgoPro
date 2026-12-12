using System.Buffers.Binary;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend;

/// <summary>按询问的卡片顺序编码每张卡取除的数量，包含未选中的零项。</summary>
public static class DuelCounterResponse
{
    public static byte[]? Create(DuelClientPacketTracker.SelectCounterMeta? meta, int? start,
        IReadOnlyList<int>? amounts)
    {
        // 服务端只接受至多 64 字节的响应内容，每张卡固定占两个字节。
        if (meta is null || meta.Cards.Count is < 1 or > 32 ||
            meta.RequiredQuantity is < 1 or > ushort.MaxValue) return null;
        int count = meta.Cards.Count;
        if (amounts is null ? !start.HasValue || (uint)start.Value >= count : amounts.Count != count)
            return null;

        int remaining = meta.RequiredQuantity;
        byte[] response = new byte[1 + count * sizeof(ushort)];
        response[0] = (byte)CtosMessage.Response;
        for (int step = 0; step < count; step++)
        {
            // 兼容单击起点的自动凑齐。手动分配时下标始终是原卡片下标。
            int i = amounts is null ? (start.GetValueOrDefault() + step) % count : step;
            int limit = meta.Cards[i].MaxCounters;
            int take = amounts is null ? Math.Min(remaining, limit) : amounts[i];
            if ((uint)limit > ushort.MaxValue || (uint)take > limit || take > remaining) return null;
            BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(1 + i * sizeof(ushort)), (ushort)take);
            remaining -= take;
        }
        return remaining == 0 ? response : null;
    }
}
