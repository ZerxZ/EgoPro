using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

internal sealed partial class ModernPrompts
{
    private readonly record struct ResponseLayout(GameMessage Kind, int Mandatory = 0, int Candidates = 0);

    public byte[] Reply(ReadOnlySpan<byte> classic)
    {
        // 部分经典适配器使用固定的 64 字节回包。只裁掉已知长度之后的零填充，
        // 不能直接 TrimEnd(0)，索引、指示物和区域数据的尾部 0 都可能有效。
        if (classic.Length == 64)
        {
            int width = _pending.Kind switch
            {
                GameMessage.SelectCard or GameMessage.SelectTribute or GameMessage.SelectSum
                    or GameMessage.SelectUnselect => BinaryPrimitives.ReadInt32LittleEndian(classic) == -1
                        ? 4 : 1 + classic[0],
                GameMessage.SortCard or GameMessage.SortChain or GameMessage.SelectPlace
                    or GameMessage.SelectDisfield or GameMessage.SelectCounter => 64,
                _ => 4
            };
            if (width < classic.Length && !classic[width..].ContainsAnyExcept((byte)0))
                classic = classic[..width];
        }
        switch (_pending.Kind)
        {
            case GameMessage.SelectCard:
            case GameMessage.SelectTribute:
            case GameMessage.SelectSum:
            case GameMessage.SelectUnselect:
                return EncodeSelection(classic);
            case GameMessage.AnnounceRace:
                if (classic.Length != sizeof(uint))
                    throw new InvalidDataException("Expected a classic 32-bit race mask.");
                // 经典掩码为无符号值，最高位不做符号扩展。
                var race = new byte[sizeof(ulong)];
                classic.CopyTo(race);
                return race;
            default:
                // 指令、索引、取消值为 int32。选择区域、指示物和排序沿用原字节数组。
                return classic.ToArray();
        }
    }

    private byte[] EncodeSelection(ReadOnlySpan<byte> classic)
    {
        if (classic.Length == 4 && BinaryPrimitives.ReadInt32LittleEndian(classic) == -1)
            return classic.ToArray();
        if (classic.IsEmpty || classic.Length != classic[0] + 1 || classic[0] < _pending.Mandatory)
            throw new InvalidDataException("Inconsistent classic card selection length.");

        // SELECT_SUM 的经典回复在可选卡之前附带必选卡占位。现代核心自行合并必选卡。
        var selected = classic[(1 + _pending.Mandatory)..];
        foreach (byte index in selected)
            if (index >= _pending.Candidates)
                throw new InvalidDataException("Selection index outside the prompt.");

        if (_pending.Kind == GameMessage.SelectUnselect)
        {
            if (selected.Length != 1)
                throw new InvalidDataException("SELECT_UNSELECT_CARD requires one card or cancellation.");
            // 这个询问使用两个 int32，第二个索引跨越已选与未选两个连续列表。
            var toggle = new byte[8];
            BinaryPrimitives.WriteInt32LittleEndian(toggle, 1);
            BinaryPrimitives.WriteInt32LittleEndian(toggle.AsSpan(4), selected[0]);
            return toggle;
        }

        // 现代 parse_response_cards 的 type=2 表示 int32 数量 + uint8 索引。
        var response = new byte[8 + selected.Length];
        BinaryPrimitives.WriteInt32LittleEndian(response, 2);
        BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(4), selected.Length);
        selected.CopyTo(response.AsSpan(8));
        return response;
    }
}
