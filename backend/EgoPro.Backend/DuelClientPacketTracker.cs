using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend;

/// <summary>
/// 客户端有序 <c>StocMessage.GameMsg</c> 协议流解析器与战术状态追踪器（严格遵守战争迷雾，零改动上游 <c>YGOProSharp</c>）。
/// <para>
/// 借鉴 YGOPro2 <c>Ocgcore.logicalizeMessage / practicalizeMessage</c> 思想：直接按客户端收包顺序解析
/// <c>MSG_MOVE</c>、<c>MSG_POS_CHANGE</c>、<c>MSG_ATTACK</c>、<c>MSG_CHAINING/SOLVING/SOLVED/NEGATED/END</c>、
/// <c>MSG_BECOME_TARGET</c>、<c>MSG_EQUIP/CARD_TARGET/UNEQUIP/CANCEL_TARGET</c>、<c>MSG_CONFIRM_*</c>、
/// <c>MSG_TOSS_COIN/DICE</c> 以及 <c>MSG_SELECT_SUM / SORT_CARD / SELECT_COUNTER / ANNOUNCE_CARD</c> 完整元信息。
/// </para>
/// </summary>
public sealed class DuelClientPacketTracker
{
	private readonly object _sync = new();
	private bool _isFirst = true;

	private readonly List<TrackedChainLink> _chain = [];
	private readonly List<TrackedCardLink> _links = [];

	private SelectSumMeta? _latestSelectSum;
	private SortCardMeta? _latestSortCard;
	private SelectCounterMeta? _latestSelectCounter;
	private AnnounceCardMeta? _latestAnnounceCard;

	public int LastChainCount;
	public int LastChainSpeCount;
	public int LastChainPacketSeq;
	public int LastWinReason = -1;
	public int RetryCount;
	public int TotalChains;
	public int TotalAttacks;

	public sealed record TrackedChainLink(
		int ChainIndex,
		string Side,
		int CardCode,
		int Location,
		int Sequence,
		string ZoneKey,
		int EffectDescription,
		bool Negated,
		bool Solved);

	public sealed record TrackedCardLink(
		string Kind,
		string SourceZone,
		string TargetZone,
		string SourceSide,
		string TargetSide);

	public sealed record SumCardMeta(
		int Code,
		string Side,
		int Location,
		int Sequence,
		string ZoneKey,
		string ZoneText,
		int Val1,
		int Val2);

	public sealed record SelectSumMeta(
		bool Exact,
		int TargetSum,
		int MinSelect,
		int MaxSelect,
		IReadOnlyList<SumCardMeta> MustCards,
		IReadOnlyList<SumCardMeta> SelectableCards);

	public sealed record SortCardEntry(
		int Index,
		int Code,
		string Side,
		int Location,
		int Sequence,
		string ZoneKey,
		string ZoneText);

	public sealed record SortCardMeta(
		bool IsChainSort,
		IReadOnlyList<SortCardEntry> Cards);

	public sealed record CounterCardMeta(
		int Index,
		int Code,
		string Side,
		int Location,
		int Sequence,
		string ZoneKey,
		string ZoneText,
		int MaxCounters);

	public sealed record SelectCounterMeta(
		int CounterType,
		int RequiredQuantity,
		IReadOnlyList<CounterCardMeta> Cards);

	public sealed record AnnounceCardMeta(
		IReadOnlyList<int> Opcodes);

	/// <summary>
	/// 原子演化事件（严格按客户端收包顺序产出，供 <see cref="DuelBackendService"/> 推送给前端演出）。
	/// </summary>
	public sealed record EmittedAtomicEvent(string StepKind, Dictionary<string, object?> Payload);

	public IReadOnlyList<TrackedChainLink> GetChainSnapshot()
	{
		lock (_sync)
		{
			return _chain.ToArray();
		}
	}

	public IReadOnlyList<TrackedCardLink> GetLinksSnapshot()
	{
		lock (_sync)
		{
			return _links.ToArray();
		}
	}

	public SelectSumMeta? GetLatestSelectSum() { lock (_sync) { return _latestSelectSum; } }
	public SortCardMeta? GetLatestSortCard() { lock (_sync) { return _latestSortCard; } }
	public SelectCounterMeta? GetLatestSelectCounter() { lock (_sync) { return _latestSelectCounter; } }
	public AnnounceCardMeta? GetLatestAnnounceCard() { lock (_sync) { return _latestAnnounceCard; } }

	/// <summary>
	/// 消费一条来自客户端网络层的原始 <c>STOC</c> 数据包，更新追踪状态并返回需推送给前端的原子演出事件列表。
	/// </summary>
	public IReadOnlyList<EmittedAtomicEvent> ProcessPacket(
		ReadOnlySpan<byte> packet,
		Func<int, Dictionary<string, object?>> lookupCard,
		Func<int, int, string> lookupEffectHint,
		Func<string, int, (int Code, int Atk)>? lookupFieldMonster = null,
		Func<string, int>? lookupSideLp = null)
	{
		if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg)
			return [];

		GameMessage gm = (GameMessage)packet[1];
		ReadOnlySpan<byte> body = packet[2..];
		var events = new List<EmittedAtomicEvent>(2);

		lock (_sync)
		{
			switch (gm)
			{
				case GameMessage.Start:
				{
					if (body.Length >= 1)
					{
						int type = body[0];
						_isFirst = (type & 0xF) == 0;
						_chain.Clear();
						_links.Clear();
						_latestSelectSum = null;
						_latestSortCard = null;
						_latestSelectCounter = null;
						_latestAnnounceCard = null;
					}
					break;
				}

				case GameMessage.Win:
				{
					if (body.Length >= 2)
						Volatile.Write(ref LastWinReason, body[1]);
					break;
				}

				case GameMessage.Retry:
				{
					Interlocked.Increment(ref RetryCount);
					break;
				}

				case GameMessage.SelectChain:
				{
					if (body.Length >= 3)
					{
						Volatile.Write(ref LastChainCount, body[1]);
						Volatile.Write(ref LastChainSpeCount, body[2]);
						Interlocked.Increment(ref LastChainPacketSeq);
					}
					break;
				}

				case GameMessage.Move:
				{
					if (body.Length < 16) break;
					int code = BinaryPrimitives.ReadInt32LittleEndian(body[0..4]);
					int pc = ToLocalPlayer(body[4]);
					int pl = body[5];
					int ps = unchecked((sbyte)body[6]);
					// byte pp = body[7];
					int cc = ToLocalPlayer(body[8]);
					int cl = body[9];
					int cs = unchecked((sbyte)body[10]);
					int cp = body[11];

					string fromSide = pc == 0 ? "self" : "oppo";
					string toSide = cc == 0 ? "self" : "oppo";
					string fromZone = ResolveFullZoneKey(fromSide, pl, ps);
					string toZone = ResolveFullZoneKey(toSide, cl, cs);

					int fromLocBase = pl & 0x7F;
					int toLocBase = cl & 0x7F;

					// 离场卡片自动清理失效的装备/永续对象连线
					if (!string.IsNullOrEmpty(fromZone) &&
						(fromLocBase is 0x04 or 0x08) &&
						!string.Equals(fromZone, toZone, StringComparison.Ordinal))
					{
						RemoveLinksInvolvingZoneLocked(fromZone);
					}

					// 过滤无视觉价值的同区纯卡组重排
					bool sameDeck = fromLocBase == 0x01 && toLocBase == 0x01 && fromSide == toSide;
					if (!sameDeck && (!string.IsNullOrEmpty(fromZone) || !string.IsNullOrEmpty(toZone)))
					{
						bool isFaceDown = (cp & (int)CardPosition.FaceDown) != 0;
						bool isDefense = (toLocBase == 0x04) && (cp & (int)CardPosition.Defence) != 0;
						bool isToBoard = toLocBase is 0x04 or 0x08;
						bool isOverlay = (cl & 0x80) != 0 || (pl & 0x80) != 0;

						// 参考 YGOPro2：飞行视觉时长约 200-280ms，节拍只占半时长 (~110-135ms) 实现多卡波浪接力飞入！
						int stepMs = isToBoard ? 135 : 110;
						events.Add(new EmittedAtomicEvent("card_move", new Dictionary<string, object?>
						{
							["step_kind"] = "card_move",
							["side"] = toSide,
							["from_side"] = fromSide,
							["to_side"] = toSide,
							["from_zone"] = fromZone,
							["to_zone"] = toZone,
							["from_loc"] = fromLocBase,
							["to_loc"] = toLocBase,
							["is_face_down"] = isFaceDown,
							["is_defense"] = isDefense,
							["is_to_center"] = isToBoard,
							["is_overlay"] = isOverlay,
							["card"] = code > 0 ? lookupCard(code) : new Dictionary<string, object?> { ["code"] = 0, ["is_hidden"] = true },
							["duration_ms"] = stepMs,
						}));
					}
					break;
				}

				case GameMessage.PosChange:
				{
					if (body.Length < 9) break;
					int code = BinaryPrimitives.ReadInt32LittleEndian(body[0..4]);
					int pc = ToLocalPlayer(body[4]);
					int pl = body[5];
					int ps = unchecked((sbyte)body[6]);
					int prevPos = unchecked((sbyte)body[7]);
					int curPos = unchecked((sbyte)body[8]);

					string side = pc == 0 ? "self" : "oppo";
					string zk = ResolveFullZoneKey(side, pl, ps);
					if (!string.IsNullOrEmpty(zk))
					{
						bool wasFaceDown = (prevPos & (int)CardPosition.FaceDown) != 0;
						bool nowFaceDown = (curPos & (int)CardPosition.FaceDown) != 0;
						bool nowDefense = (pl & 0x7F) == 0x04 && (curPos & (int)CardPosition.Defence) != 0;
						events.Add(new EmittedAtomicEvent("pos_change", new Dictionary<string, object?>
						{
							["step_kind"] = "pos_change",
							["side"] = side,
							["zone_key"] = zk,
							["prev_pos"] = prevPos,
							["cur_pos"] = curPos,
							["flipped"] = wasFaceDown != nowFaceDown,
							["is_face_down"] = nowFaceDown,
							["is_defense"] = nowDefense,
							["card"] = code > 0 ? lookupCard(code) : new Dictionary<string, object?> { ["code"] = 0, ["is_hidden"] = nowFaceDown },
							["duration_ms"] = 140,
						}));
					}
					break;
				}

				case GameMessage.Chaining:
				{
					if (body.Length < 15) break;
					int code = BinaryPrimitives.ReadInt32LittleEndian(body[0..4]);
					int pcc = ToLocalPlayer(body[4]);
					int pcl = body[5];
					int pcs = unchecked((sbyte)body[6]);
					// sbyte subs = (sbyte)body[7];
					int cc = ToLocalPlayer(body[8]);
					// short trigger = BinaryPrimitives.ReadInt16LittleEndian(body[9..11]);
					int desc = BinaryPrimitives.ReadInt32LittleEndian(body[11..15]);

					string cardSide = pcc == 0 ? "self" : "oppo";
					string actorSide = cc == 0 ? "self" : "oppo";
					string zk = ResolveFullZoneKey(cardSide, pcl, pcs);
					int chainIdx = _chain.Count + 1;
					Interlocked.Increment(ref TotalChains);

					var link = new TrackedChainLink(
						ChainIndex: chainIdx,
						Side: actorSide,
						CardCode: code,
						Location: pcl & 0x7F,
						Sequence: pcs,
						ZoneKey: zk,
						EffectDescription: desc,
						Negated: false,
						Solved: false);
					_chain.Add(link);

					string effHint = lookupEffectHint(code, desc);
					events.Add(new EmittedAtomicEvent("chain_activate", new Dictionary<string, object?>
					{
						["step_kind"] = "chain_activate",
						["chain_index"] = chainIdx,
						["side"] = actorSide,
						["location"] = pcl & 0x7F,
						["sequence"] = pcs,
						["zone_key"] = zk,
						["effect_hint"] = effHint,
						["card"] = lookupCard(code),
						["duration_ms"] = 620,
					}));
					break;
				}

				case GameMessage.ChainSolving:
				{
					if (body.Length < 1) break;
					int idx1 = body[0];
					TrackedChainLink? link = FindChainLinkLocked(idx1);
					if (link is not null)
					{
						events.Add(new EmittedAtomicEvent("chain_solve", new Dictionary<string, object?>
						{
							["step_kind"] = "chain_solve",
							["chain_index"] = link.ChainIndex,
							["side"] = link.Side,
							["zone_key"] = link.ZoneKey,
							["negated"] = link.Negated,
							["solving"] = true,
							["card"] = lookupCard(link.CardCode),
							["duration_ms"] = 420,
						}));
					}
					break;
				}

				case GameMessage.ChainNegated:
				case GameMessage.ChainDisabled:
				{
					if (body.Length < 1) break;
					int idx1 = body[0];
					int listIdx = FindChainListIndexLocked(idx1);
					if (listIdx >= 0)
					{
						TrackedChainLink old = _chain[listIdx];
						TrackedChainLink updated = old with { Negated = true };
						_chain[listIdx] = updated;
						events.Add(new EmittedAtomicEvent("chain_solve", new Dictionary<string, object?>
						{
							["step_kind"] = "chain_solve",
							["chain_index"] = updated.ChainIndex,
							["side"] = updated.Side,
							["zone_key"] = updated.ZoneKey,
							["negated"] = true,
							["solving"] = false,
							["card"] = lookupCard(updated.CardCode),
							["duration_ms"] = 540,
						}));
					}
					break;
				}

				case GameMessage.ChainSolved:
				{
					if (body.Length < 1) break;
					int idx1 = body[0];
					int listIdx = FindChainListIndexLocked(idx1);
					if (listIdx >= 0)
						_chain[listIdx] = _chain[listIdx] with { Solved = true };
					break;
				}

				case GameMessage.ChainEnd:
				{
					_chain.Clear();
					events.Add(new EmittedAtomicEvent("chain_end", new Dictionary<string, object?>
					{
						["step_kind"] = "chain_end",
						["side"] = "self",
						["duration_ms"] = 120,
					}));
					break;
				}

				case GameMessage.Attack:
				{
					if (body.Length < 8) break;
					int ca = ToLocalPlayer(body[0]);
					// byte la = body[1];
					int sa = body[2];
					// byte pa = body[3];
					int cd = ToLocalPlayer(body[4]);
					int ld = body[5];
					int sd = body[6];
					// byte pd = body[7];

					Interlocked.Increment(ref TotalAttacks);
					string atkSide = ca == 0 ? "self" : "oppo";
					string defSide = cd == 0 ? "self" : "oppo";
					bool isDirect = ld == 0;
					string atkZone = ResolveMonsterZoneKey(atkSide, sa);
					string targetZone = isDirect ? "" : ResolveMonsterZoneKey(defSide, sd);

					int attackerCode = 0;
					int attackerAtk = 0;
					if (lookupFieldMonster is not null)
						(attackerCode, attackerAtk) = lookupFieldMonster(atkSide, sa);

					int defLp = lookupSideLp?.Invoke(defSide) ?? 0;
					bool isFinalBlow = isDirect && attackerAtk > 0 && defLp > 0 && attackerAtk >= defLp;

					events.Add(new EmittedAtomicEvent("attack", new Dictionary<string, object?>
					{
						["step_kind"] = "attack",
						["side"] = atkSide,
						["attacker_zone"] = atkZone,
						["target_zone"] = targetZone,
						["attacker_atk"] = attackerAtk,
						["is_direct"] = isDirect,
						["is_final_blow"] = isFinalBlow,
						["card"] = attackerCode > 0 ? lookupCard(attackerCode) : new Dictionary<string, object?>(),
						["duration_ms"] = isFinalBlow ? 900 : (isDirect ? 640 : 540),
					}));
					break;
				}

				case GameMessage.BecomeTarget:
				{
					if (body.Length < 1) break;
					int count = body[0];
					if (body.Length < 1 + count * 4) break;

					var targetZones = new List<object?>(count);
					int offset = 1;
					for (int i = 0; i < count; i++)
					{
						int c = ToLocalPlayer(body[offset]);
						int l = body[offset + 1];
						int s = unchecked((sbyte)body[offset + 2]);
						offset += 4;
						string z = ResolveFullZoneKey(c == 0 ? "self" : "oppo", l, s);
						if (!string.IsNullOrEmpty(z))
							targetZones.Add(z);
					}

					if (targetZones.Count > 0)
					{
						TrackedChainLink? topChain = _chain.Count > 0 ? _chain[^1] : null;
						events.Add(new EmittedAtomicEvent("target_select", new Dictionary<string, object?>
						{
							["step_kind"] = "target_select",
							["side"] = topChain?.Side ?? "self",
							["source_zone"] = topChain?.ZoneKey ?? "",
							["target_zones"] = targetZones,
							["duration_ms"] = 360,
						}));
					}
					break;
				}

				case GameMessage.Equip:
				case GameMessage.CardTarget:
				{
					if (body.Length < 8) break;
					string srcSide = ToLocalPlayer(body[0]) == 0 ? "self" : "oppo";
					string srcZone = ResolveFullZoneKey(srcSide, body[1], unchecked((sbyte)body[2]));
					string dstSide = ToLocalPlayer(body[4]) == 0 ? "self" : "oppo";
					string dstZone = ResolveFullZoneKey(dstSide, body[5], unchecked((sbyte)body[6]));
					if (!string.IsNullOrEmpty(srcZone) && !string.IsNullOrEmpty(dstZone))
					{
						string kind = gm == GameMessage.Equip ? "equip" : "target";
						if (gm == GameMessage.Equip)
							_links.RemoveAll(l => l.Kind == "equip" && string.Equals(l.SourceZone, srcZone, StringComparison.Ordinal));
						if (!_links.Any(l => l.Kind == kind && l.SourceZone == srcZone && l.TargetZone == dstZone))
							_links.Add(new TrackedCardLink(kind, srcZone, dstZone, srcSide, dstSide));

						events.Add(new EmittedAtomicEvent("target_select", new Dictionary<string, object?>
						{
							["step_kind"] = "target_select",
							["side"] = srcSide,
							["source_zone"] = srcZone,
							["target_zones"] = new List<object?> { dstZone },
							["link_kind"] = kind,
							["duration_ms"] = 260,
						}));
					}
					break;
				}

				case GameMessage.Unequip:
				{
					if (body.Length < 4) break;
					string srcSide = ToLocalPlayer(body[0]) == 0 ? "self" : "oppo";
					string srcZone = ResolveFullZoneKey(srcSide, body[1], unchecked((sbyte)body[2]));
					if (!string.IsNullOrEmpty(srcZone))
						_links.RemoveAll(l => l.Kind == "equip" && string.Equals(l.SourceZone, srcZone, StringComparison.Ordinal));
					break;
				}

				case GameMessage.CancelTarget:
				{
					if (body.Length < 8) break;
					string srcSide = ToLocalPlayer(body[0]) == 0 ? "self" : "oppo";
					string srcZone = ResolveFullZoneKey(srcSide, body[1], unchecked((sbyte)body[2]));
					string dstSide = ToLocalPlayer(body[4]) == 0 ? "self" : "oppo";
					string dstZone = ResolveFullZoneKey(dstSide, body[5], unchecked((sbyte)body[6]));
					_links.RemoveAll(l => string.Equals(l.SourceZone, srcZone, StringComparison.Ordinal) &&
										  string.Equals(l.TargetZone, dstZone, StringComparison.Ordinal));
					break;
				}

				case GameMessage.ConfirmDecktop:
				case GameMessage.ConfirmExtratop:
				{
					if (body.Length < 2) break;
					int p = ToLocalPlayer(body[0]);
					int count = body[1];
					if (body.Length < 2 + count * 7) break;
					var cards = new List<object?>(count);
					int off = 2;
					for (int i = 0; i < count; i++)
					{
						int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
						off += 7;
						if (code > 0) cards.Add(lookupCard(code));
					}
					if (cards.Count > 0)
					{
						string ownerLabel = p == 0 ? "我方" : "对手";
						string pileLabel = gm == GameMessage.ConfirmExtratop ? "额外卡组上方" : "卡组上方";
						events.Add(new EmittedAtomicEvent("confirm_cards", new Dictionary<string, object?>
						{
							["step_kind"] = "confirm_cards",
							["side"] = p == 0 ? "self" : "oppo",
							["title"] = $"翻开{ownerLabel}{pileLabel} {cards.Count} 张卡片",
							["cards"] = cards,
							["duration_ms"] = Math.Clamp(600 + cards.Count * 140, 680, 1400),
						}));
					}
					break;
				}

				case GameMessage.ConfirmCards:
				{
					if (body.Length < 3) break;
					int p = ToLocalPlayer(body[0]);
					// byte skipPanel = body[1];
					int count = body[2];
					if (body.Length < 3 + count * 7) break;
					var cards = new List<object?>(count);
					int off = 3;
					string cardOwnerSide = p == 0 ? "self" : "oppo";
					for (int i = 0; i < count; i++)
					{
						int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
						int cOwner = ToLocalPlayer(body[off + 4]);
						if (i == 0) cardOwnerSide = cOwner == 0 ? "self" : "oppo";
						off += 7;
						if (code > 0) cards.Add(lookupCard(code));
					}
					if (cards.Count > 0)
					{
						events.Add(new EmittedAtomicEvent("confirm_cards", new Dictionary<string, object?>
						{
							["step_kind"] = "confirm_cards",
							["side"] = cardOwnerSide,
							["title"] = cardOwnerSide == "self" ? "我方公开确认卡片" : "对手公开卡片",
							["cards"] = cards,
							["duration_ms"] = Math.Clamp(640 + cards.Count * 120, 700, 1300),
						}));
					}
					break;
				}

				case GameMessage.TossCoin:
				case GameMessage.TossDice:
				{
					if (body.Length < 2) break;
					int p = ToLocalPlayer(body[0]);
					int count = body[1];
					if (body.Length < 2 + count) break;
					var results = new List<object?>(count);
					for (int i = 0; i < count; i++)
						results.Add((int)body[2 + i]);

					events.Add(new EmittedAtomicEvent("toss_rng", new Dictionary<string, object?>
					{
						["step_kind"] = "toss_rng",
						["side"] = p == 0 ? "self" : "oppo",
						["rng_kind"] = gm == GameMessage.TossCoin ? "coin" : "dice",
						["results"] = results,
						["duration_ms"] = 820,
					}));
					break;
				}

				case GameMessage.SelectSum:
				{
					ParseSelectSumMetaLocked(body);
					break;
				}

				case GameMessage.SortCard:
				case GameMessage.SortChain:
				{
					ParseSortCardMetaLocked(body, isChainSort: gm == GameMessage.SortChain);
					break;
				}

				case GameMessage.SelectCounter:
				{
					ParseSelectCounterMetaLocked(body);
					break;
				}

				case GameMessage.AnnounceCard:
				case GameMessage.AnnounceCardFilter:
				{
					ParseAnnounceCardMetaLocked(body);
					break;
				}
			}
		}

		return events;
	}

	private void ParseSelectSumMetaLocked(ReadOnlySpan<byte> body)
	{
		if (body.Length < 10) return;
		bool exact = body[0] == 0;
		// byte player = body[1];
		int targetSum = BinaryPrimitives.ReadInt32LittleEndian(body[2..6]);
		int minSel = body[6];
		int maxSel = body[7];
		int mustCount = body[8];

		int off = 9;
		var mustCards = new List<SumCardMeta>(mustCount);
		for (int i = 0; i < mustCount; i++)
		{
			if (off + 11 > body.Length) return;
			int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			int con = ToLocalPlayer(body[off + 4]);
			int loc = body[off + 5];
			int seq = unchecked((sbyte)body[off + 6]);
			uint op = BinaryPrimitives.ReadUInt32LittleEndian(body[(off + 7)..(off + 11)]);
			off += 11;
			(int v1, int v2) = DecodeSumParam(op);
			string side = con == 0 ? "self" : "oppo";
			mustCards.Add(new SumCardMeta(code, side, loc & 0x7F, seq, ResolveFullZoneKey(side, loc, seq), FormatZoneText(side, loc, seq), v1, v2));
		}

		if (off >= body.Length) return;
		int optCount = body[off++];
		var optCards = new List<SumCardMeta>(optCount);
		for (int i = 0; i < optCount; i++)
		{
			if (off + 11 > body.Length) return;
			int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			int con = ToLocalPlayer(body[off + 4]);
			int loc = body[off + 5];
			int seq = unchecked((sbyte)body[off + 6]);
			uint op = BinaryPrimitives.ReadUInt32LittleEndian(body[(off + 7)..(off + 11)]);
			off += 11;
			(int v1, int v2) = DecodeSumParam(op);
			string side = con == 0 ? "self" : "oppo";
			optCards.Add(new SumCardMeta(code, side, loc & 0x7F, seq, ResolveFullZoneKey(side, loc, seq), FormatZoneText(side, loc, seq), v1, v2));
		}

		_latestSelectSum = new SelectSumMeta(exact, targetSum, minSel, maxSel, mustCards, optCards);
	}

	private void ParseSortCardMetaLocked(ReadOnlySpan<byte> body, bool isChainSort)
	{
		if (body.Length < 2) return;
		// byte player = body[0];
		int count = body[1];
		if (body.Length < 2 + count * 7) return;
		var cards = new List<SortCardEntry>(count);
		int off = 2;
		for (int i = 0; i < count; i++)
		{
			int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			int con = ToLocalPlayer(body[off + 4]);
			int loc = body[off + 5];
			int seq = unchecked((sbyte)body[off + 6]);
			off += 7;
			string side = con == 0 ? "self" : "oppo";
			cards.Add(new SortCardEntry(i, code, side, loc & 0x7F, seq, ResolveFullZoneKey(side, loc, seq), FormatZoneText(side, loc, seq)));
		}
		_latestSortCard = new SortCardMeta(isChainSort, cards);
	}

	private void ParseSelectCounterMetaLocked(ReadOnlySpan<byte> body)
	{
		if (body.Length < 6) return;
		// byte player = body[0];
		int counterType = BinaryPrimitives.ReadInt16LittleEndian(body[1..3]);
		int quantity = BinaryPrimitives.ReadInt16LittleEndian(body[3..5]);
		int count = body[5];
		if (body.Length < 6 + count * 9) return;
		var cards = new List<CounterCardMeta>(count);
		int off = 6;
		for (int i = 0; i < count; i++)
		{
			int code = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			int con = ToLocalPlayer(body[off + 4]);
			int loc = body[off + 5];
			int seq = unchecked((sbyte)body[off + 6]);
			int num = BinaryPrimitives.ReadInt16LittleEndian(body[(off + 7)..(off + 9)]);
			off += 9;
			string side = con == 0 ? "self" : "oppo";
			cards.Add(new CounterCardMeta(i, code, side, loc & 0x7F, seq, ResolveFullZoneKey(side, loc, seq), FormatZoneText(side, loc, seq), num));
		}
		_latestSelectCounter = new SelectCounterMeta(counterType, quantity, cards);
	}

	private void ParseAnnounceCardMetaLocked(ReadOnlySpan<byte> body)
	{
		if (body.Length < 2) return;
		// byte player = body[0];
		int count = body[1];
		if (body.Length < 2 + count * 4) return;
		var opcodes = new int[count];
		int off = 2;
		for (int i = 0; i < count; i++)
		{
			opcodes[i] = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			off += 4;
		}
		_latestAnnounceCard = new AnnounceCardMeta(opcodes);
	}

	private static (int Val1, int Val2) DecodeSumParam(uint op)
	{
		if ((op & 0x80000000u) != 0)
			return ((int)(op & 0x7FFFFFFFu), 0);
		return ((int)(op & 0xFFFFu), (int)((op >> 16) & 0xFFFFu));
	}

	private int ToLocalPlayer(int rawPlayer) => _isFirst ? rawPlayer : (1 - rawPlayer);

	private TrackedChainLink? FindChainLinkLocked(int chainIndex1Based)
	{
		for (int i = _chain.Count - 1; i >= 0; i--)
		{
			if (_chain[i].ChainIndex == chainIndex1Based)
				return _chain[i];
		}
		return null;
	}

	private int FindChainListIndexLocked(int chainIndex1Based)
	{
		for (int i = _chain.Count - 1; i >= 0; i--)
		{
			if (_chain[i].ChainIndex == chainIndex1Based)
				return i;
		}
		return -1;
	}

	private void RemoveLinksInvolvingZoneLocked(string zoneKey)
	{
		_links.RemoveAll(l =>
			string.Equals(l.SourceZone, zoneKey, StringComparison.Ordinal) ||
			string.Equals(l.TargetZone, zoneKey, StringComparison.Ordinal));
	}

	public static string ResolveMonsterZoneKey(string side, int seq)
	{
		if (seq is >= 0 and <= 4) return $"{side}:M{seq + 1}";
		if (side == "self") return seq == 5 ? "shared:EMZ_L" : "shared:EMZ_R";
		return seq == 5 ? "shared:EMZ_R" : "shared:EMZ_L";
	}

	public static string ResolveFullZoneKey(string side, int location, int seq)
	{
		int loc = location & 0x7F;
		return loc switch
		{
			0x01 => $"{side}:DECK",
			0x02 => $"{side}:HAND",
			0x04 => ResolveMonsterZoneKey(side, seq),
			0x08 => seq == 5 ? $"{side}:F" : $"{side}:S{Math.Clamp(seq + 1, 1, 5)}",
			0x10 => $"{side}:GY",
			0x20 => $"{side}:BAN",
			0x40 => $"{side}:EX",
			_ => "",
		};
	}

	public static string FormatZoneText(string side, int location, int seq)
	{
		string owner = side == "self" ? "我方" : "对方";
		int loc = location & 0x7F;
		return loc switch
		{
			0x01 => $"{owner}.Deck[{seq}]",
			0x02 => $"{owner}.Hand[{seq}]",
			0x04 => $"{owner}.MonsterZone[{seq}]",
			0x08 => $"{owner}.SpellZone[{seq}]",
			0x10 => $"{owner}.Grave[{seq}]",
			0x20 => $"{owner}.Removed[{seq}]",
			0x40 => $"{owner}.Extra[{seq}]",
			_ => owner,
		};
	}

	/// <summary>
	/// OCG <c>MSG_ANNOUNCE_CARD</c> 逆波兰过滤器（与 YGOProCore / YGOProSharp <c>MatchesAnnounceOpcodes</c> 完全同构）。
	/// </summary>
	public static bool MatchesAnnounceOpcodes(NamedCard card, IReadOnlyList<int> opcodes)
	{
		if (opcodes.Count == 0)
			return true;

		var stack = new Stack<int>(8);
		for (int i = 0; i < opcodes.Count; i++)
		{
			switch (opcodes[i])
			{
				case 0x40000000: // ADD
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(l + r); }
					break;
				case 0x40000001: // SUB
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(l - r); }
					break;
				case 0x40000002: // MUL
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(l * r); }
					break;
				case 0x40000003: // DIV
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(r != 0 ? l / r : 0); }
					break;
				case 0x40000004: // AND
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(r != 0 && l != 0 ? 1 : 0); }
					break;
				case 0x40000005: // OR
					if (stack.Count >= 2) { int r = stack.Pop(); int l = stack.Pop(); stack.Push(r != 0 || l != 0 ? 1 : 0); }
					break;
				case 0x40000006: // NEG
					if (stack.Count >= 1) { stack.Push(-stack.Pop()); }
					break;
				case 0x40000007: // NOT
					if (stack.Count >= 1) { stack.Push(stack.Pop() != 0 ? 0 : 1); }
					break;
				case 0x40000100: // ISCODE
					if (stack.Count >= 1) { stack.Push(stack.Pop() == card.Id ? 1 : 0); }
					break;
				case 0x40000101: // ISSETCARD
					if (stack.Count >= 1) { stack.Push(card.HasSetcode(stack.Pop()) ? 1 : 0); }
					break;
				case 0x40000102: // ISTYPE
					if (stack.Count >= 1) { stack.Push((stack.Pop() & card.Type) > 0 ? 1 : 0); }
					break;
				case 0x40000103: // ISRACE
					if (stack.Count >= 1) { stack.Push((stack.Pop() & card.Race) > 0 ? 1 : 0); }
					break;
				case 0x40000104: // ISATTRIBUTE
					if (stack.Count >= 1) { stack.Push((stack.Pop() & card.Attribute) > 0 ? 1 : 0); }
					break;
				default:
					stack.Push(opcodes[i]);
					break;
			}
		}

		return stack.Count == 1 && stack.Pop() != 0;
	}

	public static string LocalizeAttributeLabel(string raw) => raw.Trim() switch
	{
		"Earth" => "地属性 (EARTH)",
		"Water" => "水属性 (WATER)",
		"Fire" => "炎属性 (FIRE)",
		"Wind" => "风属性 (WIND)",
		"Light" => "光属性 (LIGHT)",
		"Dark" => "暗属性 (DARK)",
		"Divine" => "神属性 (DIVINE)",
		_ => raw,
	};

	public static string LocalizeRaceLabel(string raw) => raw.Trim() switch
	{
		"Warrior" => "战士族",
		"SpellCaster" or "Spellcaster" => "魔法师族",
		"Fairy" => "天使族",
		"Fiend" => "恶魔族",
		"Zombie" => "不死族",
		"Machine" => "机械族",
		"Aqua" => "水族",
		"Pyro" => "炎族",
		"Rock" => "岩石族",
		"WindBeast" or "WingedBeast" => "鸟兽族",
		"Plant" => "植物族",
		"Insect" => "昆虫族",
		"Thunder" => "雷族",
		"Dragon" => "龙族",
		"Beast" => "兽族",
		"BeastWarrior" => "兽战士族",
		"Dinosaur" => "恐龙族",
		"Fish" => "鱼族",
		"SeaSerpent" => "海龙族",
		"Reptile" => "爬虫类族",
		"Psycho" or "Psychic" => "念动力族",
		"DivineBeast" => "幻神兽族",
		"CreatorGod" => "创造神族",
		"Wyrm" => "幻龙族",
		"Cyberse" => "电子界族",
		"Illusion" => "幻想魔族",
		_ => raw,
	};

	/// <summary>
	/// 校验一组卡片的双数值（Val1 / Val2）组合能否凑出目标和（供 <c>SelectSum</c> 与单元测试共用）。
	/// </summary>
	public static bool CanMatchTargetSum(
		IReadOnlyList<(int Val1, int Val2)> items,
		int targetSum,
		bool exact)
	{
		var sums = new HashSet<int> { 0 };
		foreach ((int v1, int v2) in items)
		{
			var next = new HashSet<int>();
			foreach (int prev in sums)
			{
				next.Add(prev + v1);
				if (v2 > 0 && v2 != v1)
					next.Add(prev + v2);
			}
			sums = next;
		}
		return exact ? sums.Contains(targetSum) : sums.Any(s => s >= targetSum);
	}
}
