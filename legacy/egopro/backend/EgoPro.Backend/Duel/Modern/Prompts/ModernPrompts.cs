using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>
/// 每场对局单独持有一个实例。仅在完整解析新询问后替换应答上下文。
/// 提示、刷新和 MSG_RETRY 都不会改变重试所需的索引映射。
/// </summary>
internal sealed partial class ModernPrompts
{
    private ResponseLayout _pending;

    public bool TryTranslate(ReadOnlySpan<byte> modern, out byte[] classic)
    {
        classic = [];
        if (modern.IsEmpty) return false;
        var kind = (GameMessage)modern[0];
        if (kind is not (>= GameMessage.SelectBattleCmd and <= GameMessage.SelectChain
            or >= GameMessage.SelectPlace and <= GameMessage.SelectUnselect
            or GameMessage.RockPaperScissors
            or >= GameMessage.AnnounceRace and <= GameMessage.AnnounceCardFilter))
            return false;

        var frame = new ProtocolCursor(modern);
        frame.Copy(1); // MSG
        byte player = frame.Byte();
        if (kind == GameMessage.SelectSum) frame.Copy(1); // 经典 SELECT_SUM 把 mode 放在 player 前。
        frame.Write(player);
        var layout = new ResponseLayout(kind);
        switch (kind)
        {
            case GameMessage.SelectIdleCmd:
                ReadCommands(ref frame, effects: false); // 通常召唤
                ReadCommands(ref frame, effects: false); // 特殊召唤
                // 改变表示形式的 sequence 在两套核心里仍是 byte，按 uint32 读取会吃掉下一组数量。
                int reposition = frame.Count();
                frame.Copy(reposition * 7);
                ReadCommands(ref frame, effects: false); // 盖放怪兽
                ReadCommands(ref frame, effects: false); // 盖放魔陷
                ReadCommands(ref frame, effects: true);
                frame.Copy(3);
                break;
            case GameMessage.SelectBattleCmd:
                ReadCommands(ref frame, effects: true);
                // 可攻击卡的 sequence 在两套协议里都是单字节。
                int attacks = frame.Count();
                frame.Copy(attacks * 8 + 2);
                break;
            case GameMessage.SelectChain:
                ReadChains(ref frame);
                break;
            case GameMessage.SelectEffectYn:
                frame.Copy(4);
                ReadLocation(ref frame);
                frame.WriteUInt32(Description(frame.UInt64()));
                break;
            case GameMessage.SelectYesNo:
                frame.WriteUInt32(Description(frame.UInt64()));
                break;
            case GameMessage.SelectOption:
            case GameMessage.AnnounceNumber:
            case GameMessage.AnnounceCard:
            case GameMessage.AnnounceCardFilter:
                ReadOptions(ref frame, kind);
                break;
            case GameMessage.SelectCard:
            case GameMessage.SelectTribute:
            case GameMessage.SelectUnselect:
            case GameMessage.SelectSum:
                layout = ReadSelection(ref frame, kind);
                break;
            case GameMessage.SelectPlace:
            case GameMessage.SelectDisfield:
            case GameMessage.AnnounceAttrib:
                frame.Copy(5);
                break;
            case GameMessage.SelectPosition:
                frame.Copy(5);
                // KCG 在表示形式掩码后附带 loc_info（1 + 1 + 4 + 4）；EDO 到掩码为止。
                if (frame.Remaining == 10) frame.Take(10);
                break;
            case GameMessage.SortCard:
            case GameMessage.SortChain:
                int count = frame.Count();
                for (int i = 0; i < count; i++)
                {
                    frame.Copy(5);
                    frame.Write(frame.Narrow()); // 排序中的 location 也是 uint32。
                    frame.Write(frame.Narrow());
                }
                break;
            case GameMessage.SelectCounter:
                frame.Copy(4);
                int counters = frame.Count();
                frame.Copy(counters * 9);
                break;
            case GameMessage.AnnounceRace:
                frame.Copy(1);
                frame.WriteUInt32((uint)frame.UInt64());
                break;
            case GameMessage.RockPaperScissors:
                break;
        }
        classic = frame.Finish();
        _pending = layout;
        return true;
    }

    // 系统字符串直接传值。卡片描述下标超过 15 时无经典键，使用未指定描述。
    internal static uint Description(ulong value)
    {
        if (value < 1UL << 20) return (uint)value;
        ulong code = value >> 20;
        uint index = (uint)(value & 0xFFFFF);
        return code <= (uint.MaxValue >> 4) && index < 16 ? ((uint)code << 4) | index : 0;
    }

    private static void ReadOptions(ref ProtocolCursor frame, GameMessage kind)
    {
        byte count = frame.Byte();
        frame.Write(count);
        for (int i = 0; i < count; i++)
        {
            ulong token = frame.UInt64();
            uint high = (uint)(token >> 32);
            // 宣言卡片的运算符移到高 32 位，卡号、属性等字面量仍位于低位。
            frame.WriteUInt32(kind switch
            {
                GameMessage.SelectOption => Description(token),
                GameMessage.AnnounceNumber => (uint)token,
                _ when high is >= 0x40000000 and < 0x40010000 && (uint)token == 0 => high,
                _ => (uint)token
            });
        }
    }
}
