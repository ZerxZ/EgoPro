using System.Buffers.Binary;
using EgoPro.Backend.Duel.Modern;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using Tag = YGOProSharp.EgoOcg.Protocol.EgoTlvQueryTag;

namespace EgoPro.Backend.Tests;

public sealed class ModernQueryTests
{
    // 同一场面分别由上游两个格式的序列化器输出。用全字段比较，避免只查到卡号就判定兼容。
    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void FullCardSlotZoneAndFieldMatchClassic(EgoApiProfile profile)
    {
        using var session = new EgoDuelSession(new EgoDuelOptions
        {
            Profile = profile,
            CardReader = id => id == 90001235 ? EgoCardData.CreateSimpleSpell(id)
                : EgoCardData.CreateSimpleMonster(id, 1350, 850, race: EgoRace.Warrior | EgoRace.Yokai)
        });
        EgoNewCardInfo[] cards =
        [
            new(0, 0, 90001234, 1, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack),
            new(0, 0, 90001235, 0, CardLocation.SpellZone, 2, CardPosition.FaceDownDefence),
            new(1, 0, 90001236, 1, CardLocation.Hand),
            new(0, 0, 90001237, 0, CardLocation.Grave, 0, CardPosition.FaceUp)
        ];
        foreach (var card in cards) Assert.NotNull(session.AddCard(card));

        var actual = new byte[2048];
        var expected = new byte[2048];
        const int flags = 0xEFFFFF; // 旧协议的全部有效字段，不含保留位
        foreach (var card in cards)
        {
            int side = card.Controller, zone = (int)card.Location, seq = (int)card.Sequence;
            var query = new EgoQueryInfo(Tag.All, card.Controller, card.Location, card.Sequence);
            int size = ModernQueries.Single(session.QueryCard(query), actual, side, zone, seq);
            Assert.Equal(expected[..session.QueryCard(side, zone, seq, expected, flags)], actual[..size]);
            size = ModernQueries.Zone(session.QueryLocation(query), actual, side, zone);
            Assert.Equal(expected[..session.QueryFieldCard(side, card.Location, expected, flags)], actual[..size]);
        }
        int fieldSize = ModernQueries.Field(session.QueryField(), actual);
        Assert.Equal(expected[..session.QueryFieldInfo(expected)], actual[..fieldSize]);
    }

    [Fact]
    public void EmptySlotAndZoneHaveDifferentWireSizes()
    {
        byte[] destination = new byte[8];
        Assert.Equal(4, ModernQueries.Single([], destination, 0, 4, 1));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(destination));
        Assert.Equal(0, ModernQueries.Zone([0, 0, 0, 0], destination, 0, 2));
        Assert.Equal(8, ModernQueries.Zone([4, 0, 0, 0, 0, 0, 0, 0], destination, 0, 4));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(destination.AsSpan(4)));
    }

    [Fact]
    public void HiddenCardOnlyExposesConcealedPositionToServer()
    {
        byte[] modern = Card((Tag.Code, BitConverter.GetBytes(90001234)), (Tag.Position, [1, 0, 0, 0]),
            (Tag.IsPublic, [1]), (Tag.OverlayCard, [1, 0, 0, 0, 7, 0, 0, 0]), (Tag.IsHidden, [1]));
        var result = new byte[12];
        Assert.Equal(12, ModernQueries.Single(modern, result, 1, 4, 5));
        Assert.Equal(new byte[] { 12, 0, 0, 0, 2, 0, 0, 0, 1, 4, 5, 8 }, result);
    }

    [Fact]
    public void ReferencesCountersAndLinkWordsFollowClassicOrder()
    {
        byte[] modern = Card(
            (Tag.Link, [2, 0, 0, 0, 0x41, 0, 0, 0]),
            (Tag.Counters, [1, 0, 0, 0, 0x12, 0, 3, 0]),
            (Tag.TargetCard, [1, 0, 0, 0, 1, 4, 3, 0, 0, 0, 1, 0, 0, 0]),
            (Tag.EquipCard, [0, 4, 2, 0, 0, 0, 4, 0, 0, 0]),
            ((Tag)0x40000000, [0xAA, 0xBB]));
        byte[] result = new byte[36];
        Assert.Equal(result.Length, ModernQueries.Single(modern, result, 0, 8, 2));
        Assert.Equal((uint)(Tag.Link | Tag.Counters | Tag.TargetCard | Tag.EquipCard),
            BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(4)));
        Assert.Equal(new byte[]
        {
            0, 4, 2, 4, 1, 0, 0, 0, 1, 4, 3, 1,
            1, 0, 0, 0, 0x12, 0, 3, 0, 2, 0, 0, 0, 0x41, 0, 0, 0
        }, result[8..]);
    }

    [Fact]
    public void FieldIncludesReloadIdAndNarrowedChain()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((uint)EgoDuelFlags.ModeMr5);
        for (int team = 0; team < 2; team++)
        {
            writer.Write(8000);
            writer.Write(new byte[15 + 6 * 4]);
        }
        writer.Write(1);
        writer.Write(90001234u);
        writer.Write(new byte[] { 1, 4, 3, 0, 0, 0, 1, 0, 0, 0, 0, 2, 4, 0, 0, 0 });
        writer.Write((90001234ul << 20) | 2);
        byte[] result = new byte[68];
        Assert.Equal(result.Length, ModernQueries.Field(stream.ToArray(), result));
        Assert.Equal((byte)GameMessage.ReloadField, result[0]);
        Assert.Equal(5, result[1]);
        Assert.Equal(1, result[52]);
        Assert.Equal(90001234u, BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(53)));
        Assert.Equal(new byte[] { 1, 4, 3, 1, 0, 2, 4 }, result[57..64]);
        Assert.Equal((90001234u << 4) | 2u, BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(64)));
    }

    [Fact]
    public void TruncationInvalidCountsAndUnrepresentableLocationsAreRejected()
    {
        var output = new byte[256];
        var position = Card((Tag.Position, [1, 0, 0, 0]));
        Assert.Throws<InvalidDataException>(() => ModernQueries.Single(position[..^1], output, 0, 4, 0));
        Assert.Throws<InvalidDataException>(() => ModernQueries.Single(position, output, 0, 4, 256));
        Assert.Throws<InvalidDataException>(() => ModernQueries.Single(Card((Tag.Counters, [2, 0, 0, 0])), output, 0, 4, 0));
        Assert.Throws<InvalidDataException>(() => ModernQueries.Zone([8, 0, 0, 0], output, 0, 4));
        Assert.Throws<InvalidDataException>(() => ModernQueries.Field(new byte[18], output));
        Assert.ThrowsAny<ArgumentException>(() => ModernQueries.Single(position, new byte[11], 0, 4, 0));
    }

    private static byte[] Card(params (Tag Tag, byte[] Data)[] fields)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var field in fields)
        {
            writer.Write((ushort)(4 + field.Data.Length));
            writer.Write((uint)field.Tag);
            writer.Write(field.Data);
        }
        writer.Write((ushort)4);
        writer.Write((uint)Tag.End);
        return stream.ToArray();
    }
}
