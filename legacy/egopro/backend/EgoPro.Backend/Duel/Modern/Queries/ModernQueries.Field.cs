using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace EgoPro.Backend.Duel.Modern;

internal static partial class ModernQueries
{
    /// <summary>现代查询省略消息号。Server 发送 ReloadField 时会自行跳过旧格式的第一个字节。</summary>
    public static int Field(ReadOnlySpan<byte> modern, Span<byte> destination)
    {
        var input = new QueryInput(modern);
        var output = new ClassicBuffer(destination);
        output.Byte((byte)GameMessage.ReloadField);
        output.Byte((byte)EgoDuelRuleset.InferMasterRule((EgoDuelFlags)input.Word()));
        for (int team = 0; team < 2; team++)
        {
            output.Word(input.Word()); // LP
            for (int slot = 0; slot < EgoPlayerField.MonsterZoneCount + EgoPlayerField.SpellZoneCount; slot++)
            {
                byte present = input.Byte();
                if (present > 1) throw new InvalidDataException("Invalid OCG field slot marker.");
                output.Byte(present);
                if (present == 0) continue;
                output.Byte(input.Byte());
                uint materials = input.Word();
                // 现代核在怪兽区和魔陷区都输出素材数，旧格式仅前七个怪兽区带此字段。
                if (slot < EgoPlayerField.MonsterZoneCount) output.Byte(Narrow(materials));
            }
            for (int pile = 0; pile < 6; pile++) output.Byte(Narrow(input.Word()));
        }
        byte chains = Narrow(input.Word());
        output.Byte(chains);
        for (int i = 0; i < chains; i++)
        {
            output.Word(input.Word());
            output.Word(input.Location());
            output.Byte(input.Byte());
            output.Byte(input.Byte());
            output.Byte(Narrow(input.Word()));
            output.Word(ModernPrompts.Description(input.Long()));
        }
        input.RequireEnd();
        return output.Length;
    }
}
