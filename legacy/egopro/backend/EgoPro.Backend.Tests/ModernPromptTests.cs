using EgoPro.Backend.Duel.Modern;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Tests;

public sealed class ModernPromptTests
{
    private const uint Card = 90000001;
    private const ulong Description = ((ulong)Card << 20) | 3;
    private const uint OldDescription = (Card << 4) | 3;
    private readonly ModernPrompts _prompts = new();

    private static byte[] Packet(GameMessage kind, Action<BinaryWriter> payload)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write((byte)kind);
        payload(writer);
        return buffer.ToArray();
    }

    private static void ModernCard(BinaryWriter writer, byte sequence = 2)
    {
        writer.Write(Card);
        writer.Write((byte)1);
        writer.Write((byte)4);
        writer.Write((uint)sequence);
    }

    private static void ClassicCard(BinaryWriter writer, byte sequence = 2)
    {
        writer.Write(Card);
        writer.Write(new byte[] { 1, 4, sequence });
    }

    private void Check(GameMessage kind, Action<BinaryWriter> modern, Action<BinaryWriter> classic)
    {
        Assert.True(_prompts.TryTranslate(Packet(kind, modern), out var result));
        Assert.Equal(Packet(kind, classic), result);
    }

    [Fact]
    public void RepositionUsesByteSequenceBeforeNonEmptySetList()
    {
        Check(GameMessage.SelectIdleCmd, w =>
        {
            w.Write((byte)0);
            w.Write(0);
            w.Write(0);
            w.Write(1);
            ClassicCard(w);
            w.Write(3);
            for (byte i = 0; i < 3; i++) ModernCard(w, i);
            w.Write(0);
            w.Write(0);
            w.Write(new byte[] { 1, 1, 0 });
        }, w =>
        {
            w.Write(new byte[] { 0, 0, 0, 1 });
            ClassicCard(w);
            w.Write((byte)3);
            for (byte i = 0; i < 3; i++) ClassicCard(w, i);
            w.Write(new byte[] { 0, 0, 1, 1, 0 });
        });
    }

    [Fact]
    public void CommandsPreservePhaseFlagsAndByteSizedAttackSequence()
    {
        Check(GameMessage.SelectIdleCmd, w =>
        {
            w.Write((byte)0);
            w.Write(1);
            ModernCard(w);
            for (int i = 0; i < 4; i++) w.Write(0);
            w.Write(1);
            ModernCard(w);
            w.Write(Description);
            w.Write(new byte[] { 1, 1, 0, 1 });
        }, w =>
        {
            w.Write(new byte[] { 0, 1 });
            ClassicCard(w);
            w.Write(new byte[] { 0, 0, 0, 0, 1 });
            w.Write(Card | 0x80000000u);
            w.Write(new byte[] { 1, 4, 2 });
            w.Write(OldDescription);
            w.Write(new byte[] { 1, 0, 1 });
        });
        Check(GameMessage.SelectBattleCmd, w =>
        {
            w.Write((byte)1);
            w.Write(1);
            ModernCard(w);
            w.Write(Description);
            w.Write((byte)0);
            w.Write(1);
            ClassicCard(w, 6);
            w.Write(new byte[] { 1, 1, 0 });
        }, w =>
        {
            w.Write(new byte[] { 1, 1 });
            ClassicCard(w);
            w.Write(OldDescription);
            w.Write((byte)1);
            ClassicCard(w, 6);
            w.Write(new byte[] { 1, 1, 0 });
        });
        Assert.Equal(new byte[] { 1, 0, 2, 0 }, _prompts.Reply([1, 0, 2, 0]));
    }

    [Fact]
    public void ForcedChainMovesSharedFlagIntoEachCandidate()
    {
        Check(GameMessage.SelectChain, w =>
        {
            w.Write(new byte[] { 1, 2, 1 });
            w.Write(0x1234);
            w.Write(0x5678);
            w.Write(2);
            for (byte i = 0; i < 2; i++)
            {
                ModernCard(w, i);
                w.Write(8);
                w.Write(Description);
                w.Write(i);
            }
        }, w =>
        {
            w.Write(new byte[] { 1, 2, 2 });
            w.Write(0x1234);
            w.Write(0x5678);
            for (byte i = 0; i < 2; i++)
            {
                w.Write(i);
                w.Write((byte)1);
                ClassicCard(w, i);
                w.Write((byte)8);
                w.Write(OldDescription);
            }
        });
    }

    [Theory]
    [InlineData(GameMessage.SelectCard)]
    [InlineData(GameMessage.SelectTribute)]
    [InlineData(GameMessage.SelectUnselect)]
    public void SelectionListKeepsIndicesAcrossBothGroupsAndRetries(GameMessage kind)
    {
        bool toggle = kind == GameMessage.SelectUnselect;
        Check(kind, w =>
        {
            w.Write((byte)1);
            if (toggle) w.Write((byte)0);
            w.Write((byte)1);
            w.Write(1);
            w.Write(2);
            w.Write(toggle ? 1 : 2);
            for (byte i = 0; i < 2; i++)
            {
                if (toggle && i == 1) w.Write(1);
                ModernCard(w, i);
                if (kind == GameMessage.SelectTribute) w.Write((byte)2);
                else w.Write(2);
            }
        }, w =>
        {
            w.Write((byte)1);
            if (toggle) w.Write((byte)0);
            w.Write(new byte[] { 1, 1, 2, (byte)(toggle ? 1 : 2) });
            for (byte i = 0; i < 2; i++)
            {
                if (toggle && i == 1) w.Write((byte)1);
                ClassicCard(w, i);
                w.Write((byte)2);
            }
        });

        Assert.Equal(BitConverter.GetBytes(-1), _prompts.Reply(BitConverter.GetBytes(-1)));
        Assert.False(_prompts.TryTranslate([(byte)GameMessage.Retry], out _));
        Assert.Throws<InvalidDataException>(() => _prompts.Reply([1, 2]));
        Assert.Throws<InvalidDataException>(() => _prompts.Reply([2, 0]));
        Assert.Equal(toggle ? new byte[] { 1, 0, 0, 0, 1, 0, 0, 0 }
            : new byte[] { 2, 0, 0, 0, 1, 0, 0, 0, 1 }, _prompts.Reply([1, 1]));
        var padded = new byte[64];
        padded[0] = 1;
        Assert.Equal(_prompts.Reply([1, 0]), _prompts.Reply(padded));
        padded[63] = 5;
        Assert.Throws<InvalidDataException>(() => _prompts.Reply(padded));
    }

    [Fact]
    public void SumUsesModeBeforePlayerAndRemovesMandatoryPaddingOnlyFromReply()
    {
        Check(GameMessage.SelectSum, w =>
        {
            w.Write(new byte[] { 1, 0 });
            w.Write(8);
            w.Write(1);
            w.Write(1);
            for (byte i = 0; i < 2; i++)
            {
                w.Write(1);
                ModernCard(w, i);
                w.Write(4);
                w.Write(0x20004);
            }
        }, w =>
        {
            w.Write(new byte[] { 0, 1 });
            w.Write(8);
            w.Write(new byte[] { 1, 1 });
            for (byte i = 0; i < 2; i++)
            {
                w.Write((byte)1);
                ClassicCard(w, i);
                w.Write(0x20004);
            }
        });
        Assert.Equal(new byte[] { 2, 0, 0, 0, 1, 0, 0, 0, 0 }, _prompts.Reply([2, 0, 0]));
        Assert.Throws<InvalidDataException>(() => _prompts.TryTranslate([(byte)GameMessage.SelectOption, 1, 2], out _));
        Assert.Equal(new byte[] { 2, 0, 0, 0, 1, 0, 0, 0, 0 }, _prompts.Reply([2, 0, 0]));
    }

    [Fact]
    public void CounterAndSortKeepTheirResponseWidths()
    {
        Check(GameMessage.SelectCounter, w =>
        {
            w.Write(new byte[] { 0, 1, 0, 1, 1 });
            w.Write(1);
            ClassicCard(w);
            w.Write((ushort)257);
        }, w =>
        {
            w.Write(new byte[] { 0, 1, 0, 1, 1, 1 });
            ClassicCard(w);
            w.Write((ushort)257);
        });
        Assert.Equal(new byte[] { 1, 1 }, _prompts.Reply([1, 1]));
        foreach (var kind in new[] { GameMessage.SortChain, GameMessage.SortCard })
        {
            Check(kind, w =>
            {
                w.Write((byte)0);
                w.Write(2);
                for (int i = 0; i < 2; i++)
                {
                    w.Write(Card);
                    w.Write((byte)1);
                    w.Write(4);
                    w.Write(i);
                }
            }, w =>
            {
                w.Write(new byte[] { 0, 2 });
                ClassicCard(w, 0);
                ClassicCard(w, 1);
            });
            Assert.Equal(new byte[] { 1, 0 }, _prompts.Reply([1, 0]));
        }
    }

    [Fact]
    public void PositionAcceptsEdoAndKcgButRejectsTruncationOrUnknownExtensions()
    {
        byte[] basic = [(byte)GameMessage.SelectPosition, 0, .. BitConverter.GetBytes(Card), 5];
        Assert.True(_prompts.TryTranslate(basic, out var edo));
        Assert.Equal(basic, edo);
        Assert.True(_prompts.TryTranslate([.. basic, .. new byte[10]], out var kcg));
        Assert.Equal(basic, kcg);
        Assert.Throws<InvalidDataException>(() => _prompts.TryTranslate(basic.AsSpan(0, 6), out _));
        Assert.Throws<InvalidDataException>(() => _prompts.TryTranslate([.. basic, 1], out _));
        Assert.Throws<InvalidDataException>(() => _prompts.TryTranslate([(byte)GameMessage.SortCard, 0, 0, 1, 0, 0], out _));
        Assert.False(_prompts.TryTranslate([], out _));
        Assert.False(_prompts.TryTranslate([(byte)GameMessage.Move], out _));
    }

    [Fact]
    public void EffectsAreRekeyedButAnnounceLiteralsAreNot()
    {
        Check(GameMessage.SelectEffectYn, w =>
        {
            w.Write((byte)0);
            ModernCard(w);
            w.Write(1);
            w.Write(Description);
        }, w =>
        {
            w.Write((byte)0);
            ClassicCard(w);
            w.Write((byte)1);
            w.Write(OldDescription);
        });
        Check(GameMessage.SelectYesNo, w => { w.Write((byte)1); w.Write(30L); },
            w => { w.Write((byte)1); w.Write(30); });
        Check(GameMessage.SelectOption, w => { w.Write(new byte[] { 0, 1 }); w.Write(Description); },
            w => { w.Write(new byte[] { 0, 1 }); w.Write(OldDescription); });
        Check(GameMessage.AnnounceNumber, w => { w.Write(new byte[] { 0, 1 }); w.Write((ulong)Card); },
            w => { w.Write(new byte[] { 0, 1 }); w.Write(Card); });
        foreach (var kind in new[] { GameMessage.AnnounceCard, GameMessage.AnnounceCardFilter })
        {
            Check(kind, w => { w.Write(new byte[] { 1, 2 }); w.Write((ulong)Card); w.Write(0x4000010000000000UL); },
                w => { w.Write(new byte[] { 1, 2 }); w.Write(Card); w.Write(0x40000100); });
        }
    }

    [Fact]
    public void RaceMaskZeroExtendsAndSimplePromptsClearTheOldLayout()
    {
        Check(GameMessage.AnnounceRace, w => { w.Write(new byte[] { 0, 1 }); w.Write(0x80000001UL); },
            w => { w.Write(new byte[] { 0, 1 }); w.Write(0x80000001U); });
        Assert.Equal(BitConverter.GetBytes(0x80000000UL), _prompts.Reply([0, 0, 0, 128]));
        foreach (var kind in new[] { GameMessage.SelectPlace, GameMessage.SelectDisfield, GameMessage.AnnounceAttrib })
        {
            byte[] request = [(byte)kind, 1, 1, 1, 0, 0, 0];
            Assert.True(_prompts.TryTranslate(request, out var actual));
            Assert.Equal(request, actual);
        }
        Assert.True(_prompts.TryTranslate([(byte)GameMessage.RockPaperScissors, 0], out var rps));
        Assert.Equal(new byte[] { (byte)GameMessage.RockPaperScissors, 0 }, rps);
        Assert.Equal(BitConverter.GetBytes(2), _prompts.Reply([2, 0, 0, 0]));
    }
}
