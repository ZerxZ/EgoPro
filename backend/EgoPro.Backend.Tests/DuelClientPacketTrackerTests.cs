using System.Buffers.Binary;
using EgoPro.Backend;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend.Tests;

public sealed class DuelClientPacketTrackerTests
{
	private static byte[] MakeGameMsg(GameMessage gm, Action<BinaryWriter> writeBody)
	{
		using var ms = new MemoryStream();
		using var bw = new BinaryWriter(ms);
		bw.Write((byte)StocMessage.GameMsg);
		bw.Write((byte)gm);
		writeBody(bw);
		bw.Flush();
		return ms.ToArray();
	}

	private static Dictionary<string, object?> DummyCard(int code) => new()
	{
		["code"] = code,
		["name"] = $"Starlight #{code}",
	};

	[Fact]
	public void Attack_ResolvesExactDefenderZone_NotHardcodedSlot0()
	{
		var tracker = new DuelClientPacketTracker();
		// Player goes second (type = 1 => _isFirst = false => raw 1 is self, raw 0 is oppo)
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)1)), DummyCard, (_, _) => "");

		// Self (raw=1) M3 (seq=2) attacks Oppo (raw=0) M4 (seq=3)
		byte[] atkPkt = MakeGameMsg(GameMessage.Attack, w =>
		{
			w.Write((byte)1); // ca (self)
			w.Write((byte)CardLocation.MonsterZone);
			w.Write((byte)2); // sa = M3
			w.Write((byte)0);
			w.Write((byte)0); // cd (oppo)
			w.Write((byte)CardLocation.MonsterZone);
			w.Write((byte)3); // sd = M4 (NOT M1!)
			w.Write((byte)0);
		});

		var evs = tracker.ProcessPacket(
			atkPkt,
			DummyCard,
			(_, _) => "",
			lookupFieldMonster: (_, _) => (90000001, 2600),
			lookupSideLp: _ => 8000);

		Assert.Single(evs);
		Assert.Equal("attack", evs[0].StepKind);
		Assert.Equal("self", evs[0].Payload["side"]);
		Assert.Equal("self:M3", evs[0].Payload["attacker_zone"]);
		Assert.Equal("oppo:M4", evs[0].Payload["target_zone"]);
		Assert.Equal(false, evs[0].Payload["is_direct"]);
	}

	[Fact]
	public void ChainLifecycle_EmitsExactZoneKeys_RealTimeSolving_AndNegatedFlag()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// CL1: Self M2 activates
		var cl1 = tracker.ProcessPacket(MakeGameMsg(GameMessage.Chaining, w =>
		{
			w.Write(90000001);
			w.Write((byte)0); // pcc self
			w.Write((byte)CardLocation.MonsterZone);
			w.Write((sbyte)1); // M2
			w.Write((sbyte)0);
			w.Write((byte)0); // cc self
			w.Write((short)0);
			w.Write(0);
		}), DummyCard, (_, _) => "效果①");

		Assert.Single(cl1);
		Assert.Equal("chain_activate", cl1[0].StepKind);
		Assert.Equal(1, cl1[0].Payload["chain_index"]);
		Assert.Equal("self:M2", cl1[0].Payload["zone_key"]);

		// CL2: Oppo S4 negates CL1
		var cl2 = tracker.ProcessPacket(MakeGameMsg(GameMessage.Chaining, w =>
		{
			w.Write(90000002);
			w.Write((byte)1); // oppo
			w.Write((byte)CardLocation.SpellZone);
			w.Write((sbyte)3); // S4
			w.Write((sbyte)0);
			w.Write((byte)1);
			w.Write((short)0);
			w.Write(0);
		}), DummyCard, (_, _) => "");

		Assert.Equal(2, cl2[0].Payload["chain_index"]);
		Assert.Equal("oppo:S4", cl2[0].Payload["zone_key"]);

		// Solving CL2 -> Negating CL1 -> ChainEnd
		var solve2 = tracker.ProcessPacket(MakeGameMsg(GameMessage.ChainSolving, w => w.Write((byte)2)), DummyCard, (_, _) => "");
		Assert.Single(solve2);
		Assert.Equal("chain_solve", solve2[0].StepKind);
		Assert.Equal(2, solve2[0].Payload["chain_index"]);
		Assert.Equal("oppo:S4", solve2[0].Payload["zone_key"]);
		Assert.Equal(false, solve2[0].Payload["negated"]);

		var neg1 = tracker.ProcessPacket(MakeGameMsg(GameMessage.ChainNegated, w => w.Write((byte)1)), DummyCard, (_, _) => "");
		Assert.Single(neg1);
		Assert.Equal("chain_solve", neg1[0].StepKind);
		Assert.Equal(1, neg1[0].Payload["chain_index"]);
		Assert.Equal("self:M2", neg1[0].Payload["zone_key"]);
		Assert.Equal(true, neg1[0].Payload["negated"]);

		var endEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.ChainEnd, _ => { }), DummyCard, (_, _) => "");
		Assert.Single(endEv);
		Assert.Equal("chain_end", endEv[0].StepKind);
		Assert.Empty(tracker.GetChainSnapshot());
	}

	[Fact]
	public void MoveEquipAndPosChange_TrackFlightsAndCleanUpStaleLinks()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// Equip self:S1 -> self:M3
		var eqEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.Equip, w =>
		{
			w.Write((byte)0); w.Write((byte)CardLocation.SpellZone); w.Write((sbyte)0); w.Write((byte)0);
			w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((sbyte)2); w.Write((byte)0);
		}), DummyCard, (_, _) => "");
		Assert.Single(eqEv);
		Assert.Equal("target_select", eqEv[0].StepKind);
		Assert.Single(tracker.GetLinksSnapshot());
		Assert.Equal("self:S1", tracker.GetLinksSnapshot()[0].SourceZone);
		Assert.Equal("self:M3", tracker.GetLinksSnapshot()[0].TargetZone);

		// Move self:M3 -> self:GY should emit card_move and automatically drop the equip link
		var mvEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.Move, w =>
		{
			w.Write(90000001);
			w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((sbyte)2); w.Write((byte)1);
			w.Write((byte)0); w.Write((byte)CardLocation.Grave); w.Write((sbyte)0); w.Write((byte)1);
			w.Write(0);
		}), DummyCard, (_, _) => "");
		Assert.Single(mvEv);
		Assert.Equal("card_move", mvEv[0].StepKind);
		Assert.Equal("self:M3", mvEv[0].Payload["from_zone"]);
		Assert.Equal("self:GY", mvEv[0].Payload["to_zone"]);
		Assert.Empty(tracker.GetLinksSnapshot());

		// PosChange flips face-down defense to face-up attack
		var posEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.PosChange, w =>
		{
			w.Write(90000003);
			w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((sbyte)0);
			w.Write((sbyte)CardPosition.FaceDownDefence);
			w.Write((sbyte)CardPosition.FaceUpAttack);
		}), DummyCard, (_, _) => "");
		Assert.Single(posEv);
		Assert.Equal("pos_change", posEv[0].StepKind);
		Assert.Equal("self:M1", posEv[0].Payload["zone_key"]);
		Assert.Equal(true, posEv[0].Payload["flipped"]);
	}

	[Fact]
	public void ComplexPromptParsers_SelectSum_SortCard_SelectCounter_AndAnnounceOpcodes()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// 1. MSG_SELECT_SUM: exact=true, target=8, 1 must card (val=3), 2 selectable cards (val=5, val=2/5)
		tracker.ProcessPacket(MakeGameMsg(GameMessage.SelectSum, w =>
		{
			w.Write((byte)0); // exact
			w.Write((byte)0); // player
			w.Write(8);       // targetSum
			w.Write((byte)1); // min
			w.Write((byte)2); // max
			w.Write((byte)1); // mustCount
			w.Write(90000010); w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((byte)0); w.Write((uint)3);
			w.Write((byte)2); // optCount
			w.Write(90000011); w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((byte)1); w.Write((uint)5);
			w.Write(90000012); w.Write((byte)0); w.Write((byte)CardLocation.Hand); w.Write((byte)0); w.Write((uint)(2 | (5 << 16)));
		}), DummyCard, (_, _) => "");

		var sumMeta = tracker.GetLatestSelectSum();
		Assert.NotNull(sumMeta);
		Assert.True(sumMeta!.Exact);
		Assert.Equal(8, sumMeta.TargetSum);
		Assert.Single(sumMeta.MustCards);
		Assert.Equal(3, sumMeta.MustCards[0].Val1);
		Assert.Equal(2, sumMeta.SelectableCards.Count);
		Assert.Equal(2, sumMeta.SelectableCards[1].Val1);
		Assert.Equal(5, sumMeta.SelectableCards[1].Val2);
		Assert.True(DuelClientPacketTracker.CanMatchTargetSum([(3, 0), (2, 5)], 8, exact: true));
		Assert.False(DuelClientPacketTracker.CanMatchTargetSum([(3, 0), (2, 0)], 8, exact: true));

		// 2. MSG_SORT_CARD: 3 cards
		tracker.ProcessPacket(MakeGameMsg(GameMessage.SortCard, w =>
		{
			w.Write((byte)0);
			w.Write((byte)3);
			w.Write(90000021); w.Write((byte)0); w.Write((byte)CardLocation.Deck); w.Write((byte)0);
			w.Write(90000022); w.Write((byte)0); w.Write((byte)CardLocation.Deck); w.Write((byte)1);
			w.Write(90000023); w.Write((byte)0); w.Write((byte)CardLocation.Deck); w.Write((byte)2);
		}), DummyCard, (_, _) => "");

		var sortMeta = tracker.GetLatestSortCard();
		Assert.NotNull(sortMeta);
		Assert.False(sortMeta!.IsChainSort);
		Assert.Equal(3, sortMeta.Cards.Count);
		Assert.Equal(90000023, sortMeta.Cards[2].Code);

		// 3. MSG_SELECT_COUNTER
		tracker.ProcessPacket(MakeGameMsg(GameMessage.SelectCounter, w =>
		{
			w.Write((byte)0);
			w.Write((short)0x1001);
			w.Write((short)2);
			w.Write((byte)2);
			w.Write(90000031); w.Write((byte)0); w.Write((byte)CardLocation.SpellZone); w.Write((byte)0); w.Write((short)3);
			w.Write(90000032); w.Write((byte)0); w.Write((byte)CardLocation.MonsterZone); w.Write((byte)1); w.Write((short)1);
		}), DummyCard, (_, _) => "");

		var cntMeta = tracker.GetLatestSelectCounter();
		Assert.NotNull(cntMeta);
		Assert.Equal(2, cntMeta!.RequiredQuantity);
		Assert.Equal(3, cntMeta.Cards[0].MaxCounters);

		// 4. Localization helpers
		Assert.Contains("光属性", DuelClientPacketTracker.LocalizeAttributeLabel("Light"));
		Assert.Equal("魔法师族", DuelClientPacketTracker.LocalizeRaceLabel("SpellCaster"));
	}

	[Fact]
	public async Task SearchAnnounceableCards_FindsOriginalCardsByNameOrId()
	{
		string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "announce-search-test");
		Directory.CreateDirectory(isolatedDir);
		await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir);

		var all = service.SearchAnnounceableCards("", limit: 20);
		Assert.NotEmpty(all);

		var byCode = service.SearchAnnounceableCards(OriginalStarlightPack.AriaAceCode.ToString(), limit: 10);
		Assert.Single(byCode);
		var first = Assert.IsType<Dictionary<string, object?>>(byCode[0]);
		Assert.Equal(OriginalStarlightPack.AriaAceCode, first["card_code"]);
		Assert.Equal(OriginalStarlightPack.AriaAceCode, first["action_index"]);
	}
}
