using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

public sealed class LocalHandsTests
{
    private const byte Game = (byte)StocMessage.GameMsg;
    private const byte Hand = (byte)CardLocation.Hand;
    private const byte Deck = (byte)CardLocation.Deck;
    private static byte[] Start(byte side) =>
        [Game, (byte)GameMessage.Start, side, 5, .. new byte[8], 40, 0, 3, 0, 42, 0, 6, 0];

    [Fact]
    public void SingleUsesThePrivateSideAndUpdatesDuplicateCardsBySlot()
    {
        var hands = new LocalHands(2, false);
        hands.Observe(0, Start(1));
        hands.Observe(1, Start(0));
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 1, 3, 7, 0, 0, 128, 9, 0, 0, 0, 7, 0, 0, 0]);
        var before = hands.Snapshot();
        Assert.Equal([7, 9, 7], before[0].Hand.ToArray());
        Assert.Equal(39, before[0].Remaining);
        Assert.Equal(40, before[1].Remaining);
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 0, 1, 55, 0, 0, 0]);
        hands.Observe(0, [Game, (byte)GameMessage.Move, 7, 0, 0, 0, 1, Hand, 2, 0, 1, Deck, 4, 0, .. new byte[4]]);
        hands.Observe(0, [Game, (byte)GameMessage.Move, 8, 0, 0, 0, 1, Deck, 4, 0, 1, Hand, 2, 0, .. new byte[4]]);
        Assert.Equal([7, 9, 8], hands.Snapshot()[0].Hand.ToArray());
        Assert.Equal(39, hands.Snapshot()[0].Remaining);
        Assert.Equal([7, 9, 7], before[0].Hand.ToArray());
    }

    [Theory]
    [InlineData(0, 0, 3)]
    [InlineData(1, 1, 2)]
    public void TagHandoffUsesOnlyTheIncomingHandAndFreezesTheOutgoingSeat(byte side, int holderA, int holderB)
    {
        var hands = new LocalHands(4, false);
        for (int seat = 0; seat < 4; seat++)
        {
            byte own = seat < 2 ? side : (byte)(1 - side);
            hands.Observe(seat, Start(own));
            hands.Observe(seat, [Game, (byte)GameMessage.Draw, own, 1, 11, 0, 0, 0]);
        }
        var opening = hands.Snapshot();
        Assert.Equal([holderA, holderB], opening.Where(c => c.Active).Select(c => c.Seat).ToArray());
        Assert.Empty(opening[holderA ^ 1].Hand);
        Assert.Equal(-1, opening[holderA ^ 1].Remaining);
        for (int seat = 0; seat < 4; seat++)
            hands.Observe(seat, [Game, (byte)GameMessage.TagSwap, side, 35, 1, 0, 2,
                99, 0, 0, 0, 12, 0, 0, 0, 13, 0, 0, 128, 88, 0, 0, 0]);
        hands.Observe(holderA, [Game, (byte)GameMessage.ShuffleHand, side, 1, 42, 0, 0, 0]);
        var swapped = hands.Snapshot();
        Assert.False(opening[holderA ^ 1].Seen);
        Assert.True(swapped[holderA].Seen);
        Assert.True(swapped[holderA ^ 1].Seen);
        Assert.Equal(opening[holderA] with { Active = false }, swapped[holderA]);
        Assert.Equal(opening[holderB], swapped[holderB]);
        Assert.True(swapped[holderA ^ 1].Active);
        Assert.Equal([12, 13], swapped[holderA ^ 1].Hand.ToArray());
        Assert.Equal(35, swapped[holderA ^ 1].Remaining);

        for (int seat = 0; seat < 4; seat++)
            hands.Observe(seat, [Game, (byte)GameMessage.TagSwap, side, 32, 0, 0, 1, 99, 0, 0, 0, 0, 0, 0, 0]);
        var returned = hands.Snapshot();
        Assert.True(returned[holderA].Active);
        Assert.Equal([0], returned[holderA].Hand.ToArray());
        Assert.Equal(swapped[holderA ^ 1] with { Active = false }, returned[holderA ^ 1]);
        Assert.Equal([11], opening[holderA].Hand.ToArray());
    }

    [Fact]
    public void TransferUsesTheReceivingConnectionsCodeEvenWhenBothHandsAreVisible()
    {
        var hands = new LocalHands(2, false);
        hands.Observe(0, Start(0));
        hands.Observe(1, Start(1));
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 0, 2, 11, 0, 0, 0, 22, 0, 0, 0]);
        byte[] move = [0, Hand, 0, 0, 1, Hand, 0, 0, .. new byte[4]];
        hands.Observe(0, [Game, (byte)GameMessage.Move, 0, 0, 0, 0, .. move]);
        hands.Observe(1, [Game, (byte)GameMessage.Move, 11, 0, 0, 0, .. move]);
        var first = hands.Snapshot();
        Assert.Equal([22], first[0].Hand.ToArray());
        Assert.Equal([11], first[1].Hand.ToArray());
        move[6] = 1;
        foreach (int seat in new[] { 0, 1 })
            hands.Observe(seat, [Game, (byte)GameMessage.Move, 0, 0, 0, 0, .. move]);
        Assert.Empty(hands.Snapshot()[0].Hand);
        Assert.Equal([11, 0], hands.Snapshot()[1].Hand.ToArray());
    }

    [Fact]
    public void BrokenHandoffCannotAssignTheNextPlayersHandToTheOutgoingPartner()
    {
        var hands = new LocalHands(4, true);
        hands.Observe(1, Start(1));
        hands.Observe(1, [Game, (byte)GameMessage.Draw, 1, 1, 11, 0, 0, 0]);
        hands.Observe(1, [Game, (byte)GameMessage.TagSwap, 1, 35, 0, 0, 2, .. new byte[8]]);
        hands.Observe(1, [Game, (byte)GameMessage.ShuffleHand, 1, 1, 22, 0, 0, 0]);
        hands.Observe(1, [Game, (byte)GameMessage.TagSwap, 1, 31, 0, 0, 1, .. new byte[4], 33, 0, 0, 0]);
        var lost = Assert.Single(hands.Snapshot());
        Assert.False(lost.Seen);
        Assert.False(lost.Active);
        Assert.Empty(lost.Hand);
        hands.Observe(1, Start(1));
        Assert.True(hands.Snapshot()[0].Active);
        Assert.Empty(hands.Snapshot()[0].Hand);
    }

    [Fact]
    public void ShuffleAndResizedQueriesNeverCarryOverOldSlotIdentities()
    {
        var hands = new LocalHands(2, false);
        hands.Observe(0, Start(0));
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 0, 2, 11, 0, 0, 0, 22, 0, 0, 0]);
        var opening = hands.Snapshot();
        hands.Observe(0, [Game, (byte)GameMessage.ShuffleHand, 0, 2, 22, 0, 0, 0, 0, 0, 0, 0]);
        Assert.Equal([22, 0], hands.Snapshot()[0].Hand.ToArray());
        hands.Observe(0, [Game, (byte)GameMessage.UpdateData, 0, Hand, 8, 0, 0, 0, 0, 0, 0, 0]);
        Assert.Equal([0], hands.Snapshot()[0].Hand.ToArray());
        byte[] query = [16, 0, 0, 0, (byte)(Query.Code | Query.Position), 0, 0, 0, 33, 0, 0, 0];
        hands.Observe(0, [Game, (byte)GameMessage.UpdateCard, 0, Hand, 0, .. query, 1, Hand, 0, 0]);
        hands.Observe(0, [Game, (byte)GameMessage.UpdateData, 0, Hand, .. query, 0, Deck, 0, 0]);
        Assert.Equal([0], hands.Snapshot()[0].Hand.ToArray());
        hands.Observe(0, [Game, (byte)GameMessage.UpdateData, 0, Hand, .. query, 0, Hand, 0, 0]);
        Assert.Equal([33], hands.Snapshot()[0].Hand.ToArray());
        hands.Observe(0, [Game, (byte)GameMessage.ShuffleHand, 0, 1, 55]);
        Assert.Equal([0], hands.Snapshot()[0].Hand.ToArray());
        Assert.Equal([11, 22], opening[0].Hand.ToArray());
    }

    [Fact]
    public void DeckOrderIsIgnoredAndReloadRestoresOnlyOwnCountsUntilACompleteHandArrives()
    {
        var hands = new LocalHands(2, false);
        hands.Observe(0, Start(1));
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 1, 1, 11, 0, 0, 0]);
        var before = hands.Snapshot();
        hands.Observe(0, [Game, (byte)GameMessage.DeckTop, 1, 0, 99, 0, 0, 128]);
        hands.Observe(0, [Game, (byte)GameMessage.Move, 99, 0, 0, 0, 1, Deck, 0, 0, 1, Deck, 3, 0, .. new byte[4]]);
        hands.Observe(0, [Game, (byte)GameMessage.ShuffleDeck, 1]);
        hands.Observe(0, [Game, (byte)GameMessage.ReverseDeck]);
        Assert.True(before == hands.Snapshot());
        hands.Observe(0, [Game, (byte)GameMessage.SwapGraveDeck, 1]);
        Assert.Equal(-1, hands.Snapshot()[0].Remaining);
        hands.Observe(0, [Game, (byte)GameMessage.ReloadField, 5,
            .. new byte[4], 1, 4, 2, .. new byte[14], 27, 4, 0, 0, 1, 0,
            .. new byte[18], 1, 1, 17, 1, 0, 0, 3, 0, 1, .. new byte[15]]);
        Assert.Equal(17, hands.Snapshot()[0].Remaining);
        Assert.Equal([0], hands.Snapshot()[0].Hand.ToArray());
        hands.Observe(0, [Game, (byte)GameMessage.Move, 44, 0, 0, 0, 1, Hand, 3, 0, 0, Hand, 0, 0, .. new byte[4]]);
        hands.Observe(0, [Game, (byte)GameMessage.Draw, 1, 1, 77, 0, 0, 0]);
        Assert.False(hands.Snapshot()[0].Seen);
        Assert.Empty(hands.Snapshot()[0].Hand);
        hands.Observe(0, [Game, (byte)GameMessage.ShuffleHand, 1, 1, 88, 0, 0, 0]);
        Assert.True(hands.Snapshot()[0].Seen);
        Assert.Equal([88], hands.Snapshot()[0].Hand.ToArray());
    }

    [Fact]
    public void PartnerViewRejectsOtherSeatsDeckQueriesAndPartialRefreshes()
    {
        Assert.Empty(new LocalHands(2, true).Snapshot());
        var hands = new LocalHands(4, true);
        hands.Observe(1, Start(1));
        hands.Observe(1, [Game, (byte)GameMessage.ShuffleHand, 1, 2, 10, 0, 0, 0, 11, 0, 0, 0]);
        byte[] query = [12, 0, 0, 0, (byte)Query.Code, 0, 0, 0, 33, 0, 0, 0];
        var before = hands.Snapshot();
        foreach (int seat in new[] { 0, 2, 3 })
        {
            hands.Observe(seat, Start(1));
            hands.Observe(seat, [Game, (byte)GameMessage.Draw, 1, 1, 77, 0, 0, 0]);
        }
        hands.Observe(1, [Game, (byte)GameMessage.UpdateData, 0, Hand, .. query]);
        hands.Observe(1, [Game, (byte)GameMessage.UpdateData, 1, Deck, .. query]);
        hands.Observe(1, [Game, (byte)GameMessage.UpdateData, 1, Hand, .. query, 99, 0, 0, 0]);
        Assert.True(before == hands.Snapshot());
        hands.Observe(1, [Game, (byte)GameMessage.UpdateData, 1, Hand, .. query, 8, 0, 0, 0, 0, 0, 0, 0]);
        var partner = Assert.Single(hands.Snapshot());
        Assert.Equal(1, partner.Seat);
        Assert.Equal([33, 11], partner.Hand.ToArray());
        hands.Observe(1, [Game, (byte)GameMessage.UpdateCard, 1, Hand, 1, .. query]);
        Assert.Equal([33, 33], hands.Snapshot()[0].Hand.ToArray());
        Assert.Equal([10, 11], before[0].Hand.ToArray());
    }
}
