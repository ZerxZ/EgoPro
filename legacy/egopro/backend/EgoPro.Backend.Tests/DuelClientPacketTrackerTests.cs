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
	public void SelectTribute_UsesPublicWeightsAndClearsTruncatedPrompts()
	{
		var tracker = new DuelClientPacketTracker();
		byte[] packet = MakeGameMsg(GameMessage.SelectTribute, w =>
		{
			w.Write(new byte[] { 0, 0, 2, 1, 2 });
			foreach (byte weight in new byte[] { 2, 0 })
			{
				w.Write(90000001);
				w.Write(new byte[] { 0, 4, 0, weight });
			}
		});
		tracker.ProcessPacket(packet, DummyCard, (_, _) => "");
		Assert.Equal(new[] { 2, 1 }, tracker.GetTributeWeights());
		tracker.ProcessPacket(packet[..^1], DummyCard, (_, _) => "");
		Assert.Empty(tracker.GetTributeWeights());
	}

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

	[Fact]
	public void UpdateDataAndUpdateCard_TrackDisabledCountersOverlaysDynamicStats_AndIsolateSharedEmz()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// 1. MSG_UPDATE_CARD on self EMZ_L (MonsterZone slot 5)
		byte[] queryBlockSelf;
		using (var qms = new MemoryStream())
		using (var qw = new BinaryWriter(qms))
		{
			int flag = (int)(Query.Type | Query.Level | Query.Attribute | Query.Race |
							 Query.OverlayCard | Query.Counters | Query.Status |
							 Query.LScale | Query.RScale | Query.Link);
			qw.Write(flag);
			qw.Write((int)(CardType.Monster | CardType.Link | CardType.Effect)); // Type
			qw.Write(6);             // Level
			qw.Write(0x20);          // Attribute = Dark
			qw.Write(0x2000);        // Race = Dragon
			qw.Write(2);             // Overlay count
			qw.Write(90000001);      // Overlay #1
			qw.Write(90000002);      // Overlay #2
			qw.Write(1);             // Counter count
			qw.Write(0x1001 | (3 << 16)); // Counter 0x1001 x3
			qw.Write(0x10000);       // STATUS_DISABLED
			qw.Write(2);             // LScale
			qw.Write(8);             // RScale
			qw.Write(3);             // Link rating
			qw.Write(0x007);         // Link markers (SW|S|SE)
			qw.Flush();
			queryBlockSelf = qms.ToArray();
		}

		tracker.ProcessPacket(MakeGameMsg(GameMessage.UpdateCard, w =>
		{
			w.Write((byte)0); // self
			w.Write((byte)CardLocation.MonsterZone);
			w.Write((byte)5); // EMZ_L for self
			w.Write(4 + queryBlockSelf.Length);
			w.Write(queryBlockSelf);
		}), DummyCard, (_, _) => "");

		var emzL = tracker.GetZoneRuntimeState("shared:EMZ_L");
		Assert.NotNull(emzL);
		Assert.Equal("self", emzL!.ControllerSide);
		Assert.True(emzL.IsDisabled);
		Assert.Equal(0x20, emzL.RuntimeAttribute);
		Assert.Equal(0x2000, emzL.RuntimeRace);
		Assert.Equal(3, emzL.RuntimeLevel);
		Assert.Equal(2, emzL.RuntimeLScale);
		Assert.Equal(8, emzL.RuntimeRScale);
		Assert.Equal(0x007, emzL.RuntimeLinkMarker);
		Assert.Equal([90000001, 90000002], emzL.OverlayCodes);
		Assert.Equal(3, emzL.Counters[0x1001]);
		Assert.Equal([90000001, 90000002], tracker.GetSelfOverlayCardCodes());

		// 2. MSG_UPDATE_DATA for opponent MonsterZone (7 slots):
		// slot 5 (shared:EMZ_R) has opponent Xyz with overlay [90000009], slot 6 (shared:EMZ_L) is empty (len=4).
		// Opponent's empty slot 6 MUST NOT wipe self's shared:EMZ_L, and opponent's overlay MUST NOT appear in GetSelfOverlayCardCodes!
		byte[] queryBlockOpp;
		using (var qms = new MemoryStream())
		using (var qw = new BinaryWriter(qms))
		{
			qw.Write((int)Query.OverlayCard);
			qw.Write(1);
			qw.Write(90000009);
			qw.Flush();
			queryBlockOpp = qms.ToArray();
		}

		tracker.ProcessPacket(MakeGameMsg(GameMessage.UpdateData, w =>
		{
			w.Write((byte)1); // opponent
			w.Write((byte)CardLocation.MonsterZone);
			for (int slot = 0; slot < 7; slot++)
			{
				if (slot == 5)
				{
					w.Write(4 + queryBlockOpp.Length);
					w.Write(queryBlockOpp);
				}
				else
				{
					w.Write(4); // empty slot
				}
			}
		}), DummyCard, (_, _) => "");

		var emzLStillIntact = tracker.GetZoneRuntimeState("shared:EMZ_L");
		Assert.NotNull(emzLStillIntact);
		Assert.Equal("self", emzLStillIntact!.ControllerSide);
		Assert.True(emzLStillIntact.IsDisabled);
		Assert.Equal([90000001, 90000002], emzLStillIntact.OverlayCodes);

		var emzR = tracker.GetZoneRuntimeState("shared:EMZ_R");
		Assert.NotNull(emzR);
		Assert.Equal("oppo", emzR!.ControllerSide);
		Assert.Equal([90000009], emzR.OverlayCodes);

		Assert.Equal([90000001, 90000002], tracker.GetSelfOverlayCardCodes());
	}

	[Fact]
	public void AddAndRemoveCounter_EmitEvents_UpdateZoneState_AndClearOnLeaveField()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		var addEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.AddCounter, w =>
		{
			w.Write((ushort)0x1001);
			w.Write((byte)0); // self
			w.Write((byte)CardLocation.SpellZone);
			w.Write((byte)0); // S1
			w.Write((ushort)2);
		}), DummyCard, (_, _) => "");

		Assert.Single(addEv);
		Assert.Equal("counter_change", addEv[0].StepKind);
		Assert.Equal("self:S1", addEv[0].Payload["zone_key"]);
		Assert.Equal(true, addEv[0].Payload["is_add"]);
		Assert.Equal(2, addEv[0].Payload["delta"]);
		Assert.Equal(2, addEv[0].Payload["total"]);
		Assert.Equal(2, tracker.GetZoneRuntimeState("self:S1")!.Counters[0x1001]);

		var remEv = tracker.ProcessPacket(MakeGameMsg(GameMessage.RemoveCounter, w =>
		{
			w.Write((ushort)0x1001);
			w.Write((byte)0);
			w.Write((byte)CardLocation.SpellZone);
			w.Write((byte)0);
			w.Write((ushort)2);
		}), DummyCard, (_, _) => "");

		Assert.Single(remEv);
		Assert.Equal(false, remEv[0].Payload["is_add"]);
		Assert.Equal(0, remEv[0].Payload["total"]);
		Assert.Empty(tracker.GetZoneRuntimeState("self:S1")!.Counters);

		// Add again and move card from self:S1 -> self:GY => stale runtime state cleared
		tracker.ProcessPacket(MakeGameMsg(GameMessage.AddCounter, w =>
		{
			w.Write((ushort)0x1001);
			w.Write((byte)0);
			w.Write((byte)CardLocation.SpellZone);
			w.Write((byte)0);
			w.Write((ushort)1);
		}), DummyCard, (_, _) => "");
		Assert.NotNull(tracker.GetZoneRuntimeState("self:S1"));

		tracker.ProcessPacket(MakeGameMsg(GameMessage.Move, w =>
		{
			w.Write(90000005);
			w.Write((byte)0); w.Write((byte)CardLocation.SpellZone); w.Write((sbyte)0); w.Write((byte)1);
			w.Write((byte)0); w.Write((byte)CardLocation.Grave); w.Write((sbyte)0); w.Write((byte)1);
			w.Write(0);
		}), DummyCard, (_, _) => "");
		Assert.Null(tracker.GetZoneRuntimeState("self:S1"));
	}

	[Fact]
	public void LauncherUserSettings_PersistsP1UxPreferencesWithSafeDefaults()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro", "p1-settings-test-" + Guid.NewGuid().ToString("N"));
		try
		{
			var defaults = LauncherUserSettings.Load(tempDir);
			Assert.Equal("ace", defaults.SummonCutinMode);
			Assert.True(defaults.SmartAutoSelect);
			Assert.False(defaults.AutoPlaceZone);

			defaults.SummonCutinMode = "off";
			defaults.SmartAutoSelect = false;
			defaults.AutoPlaceZone = true;
			defaults.Save(tempDir);

			var reloaded = LauncherUserSettings.Load(tempDir);
			Assert.Equal("off", reloaded.SummonCutinMode);
			Assert.False(reloaded.SmartAutoSelect);
			Assert.True(reloaded.AutoPlaceZone);
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void OpponentExposedTracking_RecordsConfirmAndPublicBounce_ConsumesOnPlay_AndRespectsWarFog()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// 1. Opponent ConfirmCards reveals 90000001
		tracker.ProcessPacket(MakeGameMsg(GameMessage.ConfirmCards, w =>
		{
			w.Write((byte)0); // viewer self
			w.Write((byte)0); // skip_panel
			w.Write((byte)1); // count
			w.Write(90000001);
			w.Write((byte)1); // owner = opponent
			w.Write((byte)CardLocation.Hand);
			w.Write((byte)0);
		}), DummyCard, (_, _) => "");

		// 2. Self ConfirmCards reveals 90000002 -> must NOT enter opponent exposed list
		tracker.ProcessPacket(MakeGameMsg(GameMessage.ConfirmCards, w =>
		{
			w.Write((byte)0);
			w.Write((byte)0);
			w.Write((byte)1);
			w.Write(90000002);
			w.Write((byte)0); // owner = self
			w.Write((byte)CardLocation.Hand);
			w.Write((byte)0);
		}), DummyCard, (_, _) => "");

		// 3. Opponent bounces 90000003 from Grave -> Hand
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Move, w =>
		{
			w.Write(90000003);
			w.Write((byte)1); w.Write((byte)CardLocation.Grave); w.Write((sbyte)0); w.Write((byte)1);
			w.Write((byte)1); w.Write((byte)CardLocation.Hand); w.Write((sbyte)0); w.Write((byte)0);
			w.Write(0);
		}), DummyCard, (_, _) => "");

		// 4. Opponent hidden draw (code = 0, Deck -> Hand) must NOT add anything
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Move, w =>
		{
			w.Write(0);
			w.Write((byte)1); w.Write((byte)CardLocation.Deck); w.Write((sbyte)0); w.Write((byte)0);
			w.Write((byte)1); w.Write((byte)CardLocation.Hand); w.Write((sbyte)1); w.Write((byte)0);
			w.Write(0);
		}), DummyCard, (_, _) => "");

		var exposedBeforePlay = tracker.GetOpponentExposedSnapshot();
		Assert.Equal(2, exposedBeforePlay.Count);
		Assert.Equal(90000001, exposedBeforePlay[0].Code);
		Assert.Equal(90000003, exposedBeforePlay[1].Code);
		Assert.Equal("墓地回手", exposedBeforePlay[1].SourceNote);

		// 5. Opponent plays 90000001 from Hand -> MonsterZone => automatically consumed
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Move, w =>
		{
			w.Write(90000001);
			w.Write((byte)1); w.Write((byte)CardLocation.Hand); w.Write((sbyte)0); w.Write((byte)0);
			w.Write((byte)1); w.Write((byte)CardLocation.MonsterZone); w.Write((sbyte)2); w.Write((byte)1);
			w.Write(0);
		}), DummyCard, (_, _) => "");

		var exposedAfterPlay = tracker.GetOpponentExposedSnapshot();
		Assert.Single(exposedAfterPlay);
		Assert.Equal(90000003, exposedAfterPlay[0].Code);
	}

	[Fact]
	public void LauncherUserSettings_PersistsP2UiFontScaleAndConfirmHoldPause()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro", "p2-settings-test-" + Guid.NewGuid().ToString("N"));
		try
		{
			var defaults = LauncherUserSettings.Load(tempDir);
			Assert.Equal(0f, defaults.UiFontScale);
			Assert.True(defaults.ConfirmHoldPause);

			defaults.UiFontScale = 1.42f;
			defaults.ConfirmHoldPause = false;
			defaults.Save(tempDir);

			var reloaded = LauncherUserSettings.Load(tempDir);
			Assert.Equal(1.42f, reloaded.UiFontScale, 3);
			Assert.False(reloaded.ConfirmHoldPause);
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void UpdateDataAndUpdateCard_TrackRuntimeAliasOnFieldAndGraveyard_WithoutOverwritingPrintedCode()
	{
		var tracker = new DuelClientPacketTracker();
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");

		// 1. Field MonsterZone[1]: printed code 90000081, treated-as alias 90000001 (EFFECT_CHANGE_CODE)
		byte[] fieldBlock;
		using (var ms = new MemoryStream())
		using (var qw = new BinaryWriter(ms))
		{
			qw.Write((int)(Query.Code | Query.Position | Query.Alias));
			qw.Write(90000081); // printed code
			qw.Write(0x01010400); // pos
			qw.Write(90000001); // treated-as alias
			qw.Flush();
			fieldBlock = ms.ToArray();
		}

		tracker.ProcessPacket(MakeGameMsg(GameMessage.UpdateCard, w =>
		{
			w.Write((byte)0); // self
			w.Write((byte)CardLocation.MonsterZone);
			w.Write((byte)1); // M2
			w.Write(4 + fieldBlock.Length);
			w.Write(fieldBlock);
		}), DummyCard, (_, _) => "");

		var m2 = tracker.GetZoneRuntimeState("self:M2");
		Assert.NotNull(m2);
		Assert.Equal(90000081, m2!.RuntimeCode);
		Assert.Equal(90000001, m2.RuntimeAlias);

		// 2. Graveyard MSG_UPDATE_DATA: [0] normal card (alias==code), [1] name-changed card (90000082 -> 90000002)
		byte[] gyBlock0;
		using (var ms = new MemoryStream())
		using (var qw = new BinaryWriter(ms))
		{
			qw.Write((int)(Query.Code | Query.Alias));
			qw.Write(90000010);
			qw.Write(90000010);
			qw.Flush();
			gyBlock0 = ms.ToArray();
		}

		byte[] gyBlock1;
		using (var ms = new MemoryStream())
		using (var qw = new BinaryWriter(ms))
		{
			qw.Write((int)(Query.Code | Query.Alias));
			qw.Write(90000082);
			qw.Write(90000002);
			qw.Flush();
			gyBlock1 = ms.ToArray();
		}

		tracker.ProcessPacket(MakeGameMsg(GameMessage.UpdateData, w =>
		{
			w.Write((byte)0); // self
			w.Write((byte)CardLocation.Grave);
			w.Write(4 + gyBlock0.Length);
			w.Write(gyBlock0);
			w.Write(4 + gyBlock1.Length);
			w.Write(gyBlock1);
		}), DummyCard, (_, _) => "");

		Assert.Equal(90000010, tracker.GetPileCardAlias("self", "Grave", 0));
		Assert.Equal(90000002, tracker.GetPileCardAlias("self", "Grave", 1));
		Assert.Equal(0, tracker.GetPileCardAlias("self", "Grave", 5));

		// 3. New duel clears cached pile aliases
		tracker.ProcessPacket(MakeGameMsg(GameMessage.Start, w => w.Write((byte)0)), DummyCard, (_, _) => "");
		Assert.Equal(0, tracker.GetPileCardAlias("self", "Grave", 1));
	}
}
