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
	private readonly DuelTagRotation _tagRotation = new();

	private readonly List<TrackedChainLink> _chain = [];
	private readonly List<TrackedCardLink> _links = [];
	private readonly List<ExposedCardEntry> _oppoExposed = [];
	private readonly Dictionary<string, ZoneRuntimeState> _zoneStates = new(StringComparer.Ordinal);
	private readonly Dictionary<string, List<(int Code, int Alias)>> _pileAliases = new(StringComparer.Ordinal);
	private int _zoneStateVersion;

	private SelectSumMeta? _latestSelectSum;
	private IReadOnlyList<int> _tributeWeights = [];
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
	/// 严格遵守战争迷雾的「对手已暴露公开情报」记录（仅记录协议公开翻开、检索确认或从公开区回手/回卡组的对手卡片）。
	/// </summary>
	public sealed record ExposedCardEntry(
		int Code,
		string SourceNote,
		int Location);

	/// <summary>
	/// 每格场上卡片的运行时动态战术状态（通过客户端 <c>MSG_UPDATE_DATA / MSG_UPDATE_CARD / MSG_ADD_COUNTER / MSG_REMOVE_COUNTER</c> 实时提取）。
	/// </summary>
	public sealed class ZoneRuntimeState
	{
		public string ControllerSide { get; set; } = "";
		public bool IsDisabled { get; set; }
		public int? RuntimeCode { get; set; }
		public int? RuntimeAlias { get; set; }
		public int? RuntimeType { get; set; }
		public int? RuntimeAttribute { get; set; }
		public int? RuntimeRace { get; set; }
		public int? RuntimeLevel { get; set; }
		public int? RuntimeLScale { get; set; }
		public int? RuntimeRScale { get; set; }
		public int? RuntimeLinkMarker { get; set; }
		public List<int> OverlayCodes { get; } = [];
		public Dictionary<int, int> Counters { get; } = [];

		public ZoneRuntimeState Clone()
		{
			var copy = new ZoneRuntimeState
			{
				ControllerSide = ControllerSide,
				IsDisabled = IsDisabled,
				RuntimeCode = RuntimeCode,
				RuntimeAlias = RuntimeAlias,
				RuntimeType = RuntimeType,
				RuntimeAttribute = RuntimeAttribute,
				RuntimeRace = RuntimeRace,
				RuntimeLevel = RuntimeLevel,
				RuntimeLScale = RuntimeLScale,
				RuntimeRScale = RuntimeRScale,
				RuntimeLinkMarker = RuntimeLinkMarker,
			};
			copy.OverlayCodes.AddRange(OverlayCodes);
			foreach (var kv in Counters)
				copy.Counters[kv.Key] = kv.Value;
			return copy;
		}
	}

	/// <summary>
	/// 原子演化事件（严格按客户端收包顺序产出，供 <see cref="DuelBackendService"/> 推送给前端演出）。
	/// </summary>
	public sealed record EmittedAtomicEvent(string StepKind, Dictionary<string, object?> Payload);

	public ZoneRuntimeState? GetZoneRuntimeState(string zoneKey)
	{
		if (string.IsNullOrEmpty(zoneKey)) return null;
		lock (_sync)
		{
			return _zoneStates.TryGetValue(zoneKey, out ZoneRuntimeState? st) ? st.Clone() : null;
		}
	}

	/// <summary>
	/// 获取墓地 / 除外区指定索引卡片的运行时有效别名（<c>Query.Alias</c>，用于展示「卡名视为 XXX」而不篡改原卡图）。
	/// </summary>
	public int GetPileCardAlias(string side, string location, int sequence)
	{
		if (sequence < 0 || string.IsNullOrEmpty(side) || string.IsNullOrEmpty(location))
			return 0;

		string? suffix = location switch
		{
			"Grave" or "Graveyard" => "GY",
			"Removed" or "Banished" => "BAN",
			_ => null,
		};
		if (suffix is null)
			return 0;

		string pileKey = $"{side}:{suffix}";
		lock (_sync)
		{
			if (_pileAliases.TryGetValue(pileKey, out List<(int Code, int Alias)>? list) &&
				sequence < list.Count)
			{
				return list[sequence].Alias;
			}
			return 0;
		}
	}

	public int GetZoneStateVersion() => Volatile.Read(ref _zoneStateVersion);

	public IReadOnlyList<int> GetSelfOverlayCardCodes()
	{
		lock (_sync)
		{
			var list = new List<int>();
			foreach (KeyValuePair<string, ZoneRuntimeState> kv in _zoneStates)
			{
				if (string.Equals(kv.Value.ControllerSide, "self", StringComparison.Ordinal) ||
					(string.IsNullOrEmpty(kv.Value.ControllerSide) && kv.Key.StartsWith("self:", StringComparison.Ordinal)))
				{
					list.AddRange(kv.Value.OverlayCodes);
				}
			}
			return list;
		}
	}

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

	public IReadOnlyList<ExposedCardEntry> GetOpponentExposedSnapshot()
	{
		lock (_sync)
		{
			return _oppoExposed.ToArray();
		}
	}

	public IReadOnlyList<int> GetTributeWeights() { lock (_sync) { return _tributeWeights; } }
	public int GetTagSeat(int turn, bool self) { lock (_sync) { return _tagRotation.Seat(turn, self ? 0 : 1); } }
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
						_tagRotation.Reset(_isFirst);
						_chain.Clear();
						_links.Clear();
						_oppoExposed.Clear();
						_zoneStates.Clear();
						_pileAliases.Clear();
						Interlocked.Increment(ref _zoneStateVersion);
						_latestSelectSum = null;
						_tributeWeights = [];
						_latestSortCard = null;
						_latestSelectCounter = null;
						_latestAnnounceCard = null;
					}
					break;
				}

				case GameMessage.NewTurn:
					if (!body.IsEmpty && body[0] <= 1) _tagRotation.StartTurn(ToLocalPlayer(body[0]));
					break;

				case GameMessage.TagSwap:
					if (body.Length >= 9 && body[0] <= 1)
					{
						_tagRotation.Swap(ToLocalPlayer(body[0]));
						Interlocked.Increment(ref _zoneStateVersion);
					}
					break;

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

					// 离场卡片自动清理失效的装备/永续对象连线与动态战术状态（共享 EMZ 按控制者隔离，避免误清对方占用格）
					if (!string.IsNullOrEmpty(fromZone) &&
						(fromLocBase is 0x04 or 0x08) &&
						(pl & 0x80) == 0 &&
						!string.Equals(fromZone, toZone, StringComparison.Ordinal))
					{
						RemoveLinksInvolvingZoneLocked(fromZone);
						if (TryRemoveOwnedZoneStateLocked(fromZone, fromSide))
							Interlocked.Increment(ref _zoneStateVersion);
					}

					// P2 战争迷雾合规情报追踪：记录对手从公开区回手/回卡组的已知卡，并在对手将其打出/弃置回公开区时自动核销
					if (code > 0 && toSide == "oppo" && (toLocBase is 0x02 or 0x01) && (fromLocBase is 0x04 or 0x08 or 0x10 or 0x20 or 0x40))
					{
						string note = fromLocBase switch
						{
							0x10 => toLocBase == 0x02 ? "墓地回手" : "墓地回卡组",
							0x20 => toLocBase == 0x02 ? "除外回手" : "除外回卡组",
							0x04 or 0x08 => toLocBase == 0x02 ? "场上回手" : "场上回卡组",
							_ => toLocBase == 0x02 ? "公开入手" : "公开回卡组",
						};
						RecordOpponentExposedLocked(code, note, toLocBase);
					}
					else if (code > 0 && fromSide == "oppo" && (fromLocBase is 0x02 or 0x01) && (toLocBase is 0x04 or 0x08 or 0x10 or 0x20))
					{
						ConsumeOpponentExposedLocked(code);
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
						if (code > 0)
						{
							cards.Add(lookupCard(code));
							if (p != 0)
								RecordOpponentExposedLocked(code, gm == GameMessage.ConfirmExtratop ? "额外顶公开" : "卡组顶公开", gm == GameMessage.ConfirmExtratop ? 0x40 : 0x01);
						}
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
						int cLoc = body[off + 5] & 0x7F;
						if (i == 0) cardOwnerSide = cOwner == 0 ? "self" : "oppo";
						off += 7;
						if (code > 0)
						{
							cards.Add(lookupCard(code));
							if (cOwner != 0)
								RecordOpponentExposedLocked(code, "公开检索/确认", cLoc);
						}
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

				case GameMessage.UpdateData:
				{
					ParseUpdateDataLocked(body);
					break;
				}

				case GameMessage.UpdateCard:
				{
					ParseUpdateCardLocked(body);
					break;
				}

				case GameMessage.AddCounter:
				case GameMessage.RemoveCounter:
				{
					if (body.Length < 7) break;
					int ctype = BinaryPrimitives.ReadUInt16LittleEndian(body[0..2]);
					int con = ToLocalPlayer(body[2]);
					int loc = body[3];
					int seq = unchecked((sbyte)body[4]);
					int delta = BinaryPrimitives.ReadUInt16LittleEndian(body[5..7]);
					string side = con == 0 ? "self" : "oppo";
					string zk = ResolveFullZoneKey(side, loc, seq);
					if (!string.IsNullOrEmpty(zk))
					{
						bool isAdd = gm == GameMessage.AddCounter;
						ZoneRuntimeState st = GetOrCreateZoneStateLocked(zk, side);
						int cur = st.Counters.TryGetValue(ctype, out int existing) ? existing : 0;
						int next = isAdd ? cur + delta : Math.Max(0, cur - delta);
						if (next > 0) st.Counters[ctype] = next;
						else st.Counters.Remove(ctype);
						Interlocked.Increment(ref _zoneStateVersion);

						events.Add(new EmittedAtomicEvent("counter_change", new Dictionary<string, object?>
						{
							["step_kind"] = "counter_change",
							["side"] = side,
							["zone_key"] = zk,
							["counter_type"] = ctype,
							["delta"] = delta,
							["is_add"] = isAdd,
							["total"] = next,
							["duration_ms"] = 120,
						}));
					}
					break;
				}

				case GameMessage.SelectTribute:
				{
					// player / cancel / min / max / count，随后每张 8 字节的最后一字节为权重。
					_tributeWeights = [];
					if (body.Length < 5 || body.Length < 5 + body[4] * 8) break;
					int[] weights = new int[body[4]];
					for (int i = 0; i < weights.Length; ++i)
						weights[i] = Math.Max(1, (int)body[5 + i * 8 + 7]);
					_tributeWeights = Array.AsReadOnly(weights);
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

	private void RecordOpponentExposedLocked(int code, string sourceNote, int location)
	{
		if (code <= 0) return;
		_oppoExposed.Add(new ExposedCardEntry(code, sourceNote, location));
		if (_oppoExposed.Count > 40)
			_oppoExposed.RemoveAt(0);
		Interlocked.Increment(ref _zoneStateVersion);
	}

	private void ConsumeOpponentExposedLocked(int code)
	{
		for (int i = 0; i < _oppoExposed.Count; i++)
		{
			if (_oppoExposed[i].Code == code)
			{
				_oppoExposed.RemoveAt(i);
				Interlocked.Increment(ref _zoneStateVersion);
				return;
			}
		}
	}

	private ZoneRuntimeState GetOrCreateZoneStateLocked(string zoneKey, string controllerSide)
	{
		if (!_zoneStates.TryGetValue(zoneKey, out ZoneRuntimeState? st))
		{
			st = new ZoneRuntimeState { ControllerSide = controllerSide };
			_zoneStates[zoneKey] = st;
		}
		else if (!string.IsNullOrEmpty(controllerSide))
		{
			st.ControllerSide = controllerSide;
		}
		return st;
	}

	private bool TryRemoveOwnedZoneStateLocked(string zoneKey, string side)
	{
		if (!_zoneStates.TryGetValue(zoneKey, out ZoneRuntimeState? existing))
			return false;
		if (zoneKey.StartsWith("shared:", StringComparison.Ordinal) &&
			!string.IsNullOrEmpty(existing.ControllerSide) &&
			!string.Equals(existing.ControllerSide, side, StringComparison.Ordinal))
		{
			return false;
		}
		return _zoneStates.Remove(zoneKey);
	}

	private void ParseUpdateDataLocked(ReadOnlySpan<byte> body)
	{
		if (body.Length < 2) return;
		int p = ToLocalPlayer(body[0]);
		CardLocation loc = (CardLocation)body[1];
		string side = p == 0 ? "self" : "oppo";

		if (loc is CardLocation.Grave or CardLocation.Removed)
		{
			string pileKey = loc == CardLocation.Grave ? $"{side}:GY" : $"{side}:BAN";
			var entries = new List<(int Code, int Alias)>();
			int pOff = 2;
			while (pOff + 4 <= body.Length)
			{
				int len = BinaryPrimitives.ReadInt32LittleEndian(body[pOff..(pOff + 4)]);
				int payloadStart = pOff + 4;
				if (len > 8 && payloadStart + len - 4 <= body.Length)
				{
					entries.Add(ReadQueryCodeAndAlias(body[payloadStart..(payloadStart + len - 4)]));
				}
				else
				{
					entries.Add((0, 0));
				}
				int next = payloadStart + Math.Max(0, len - 4);
				if (next <= pOff || next > body.Length) break;
				pOff = next;
			}
			_pileAliases[pileKey] = entries;
			Interlocked.Increment(ref _zoneStateVersion);
			return;
		}

		if (loc is not (CardLocation.MonsterZone or CardLocation.SpellZone))
			return;

		int slotCount = loc == CardLocation.MonsterZone ? 7 : 8;
		int off = 2;
		bool changed = false;
		for (int slot = 0; slot < slotCount; slot++)
		{
			if (off + 4 > body.Length) break;
			int len = BinaryPrimitives.ReadInt32LittleEndian(body[off..(off + 4)]);
			int payloadStart = off + 4;
			string zk = ResolveFullZoneKey(side, (int)loc, slot);
			if (len > 8 && payloadStart + len - 4 <= body.Length)
			{
				if (!string.IsNullOrEmpty(zk))
				{
					ZoneRuntimeState st = GetOrCreateZoneStateLocked(zk, side);
					ReadQueryBlockIntoState(body[payloadStart..(payloadStart + len - 4)], st);
					changed = true;
				}
			}
			else if (!string.IsNullOrEmpty(zk) && TryRemoveOwnedZoneStateLocked(zk, side))
			{
				changed = true;
			}
			int next = payloadStart + len - 4;
			if (next < payloadStart || next > body.Length) break;
			off = next;
		}
		if (changed)
			Interlocked.Increment(ref _zoneStateVersion);
	}

	private void ParseUpdateCardLocked(ReadOnlySpan<byte> body)
	{
		if (body.Length < 7) return;
		int p = ToLocalPlayer(body[0]);
		CardLocation loc = (CardLocation)body[1];
		int seq = unchecked((sbyte)body[2]);
		int len = BinaryPrimitives.ReadInt32LittleEndian(body[3..7]);
		string side = p == 0 ? "self" : "oppo";

		if (loc is CardLocation.Grave or CardLocation.Removed)
		{
			if (seq >= 0 && len > 8 && 7 + len - 4 <= body.Length)
			{
				string pileKey = loc == CardLocation.Grave ? $"{side}:GY" : $"{side}:BAN";
				if (!_pileAliases.TryGetValue(pileKey, out List<(int Code, int Alias)>? list))
				{
					list = [];
					_pileAliases[pileKey] = list;
				}
				while (list.Count <= seq)
					list.Add((0, 0));
				list[seq] = ReadQueryCodeAndAlias(body[7..(7 + len - 4)]);
				Interlocked.Increment(ref _zoneStateVersion);
			}
			return;
		}

		if (loc is not (CardLocation.MonsterZone or CardLocation.SpellZone))
			return;

		string zk = ResolveFullZoneKey(side, (int)loc, seq);
		if (string.IsNullOrEmpty(zk)) return;

		if (len > 8 && 7 + len - 4 <= body.Length)
		{
			ZoneRuntimeState st = GetOrCreateZoneStateLocked(zk, side);
			ReadQueryBlockIntoState(body[7..(7 + len - 4)], st);
			Interlocked.Increment(ref _zoneStateVersion);
		}
		else if (TryRemoveOwnedZoneStateLocked(zk, side))
		{
			Interlocked.Increment(ref _zoneStateVersion);
		}
	}

	private static (int Code, int Alias) ReadQueryCodeAndAlias(ReadOnlySpan<byte> block)
	{
		if (block.Length < 4) return (0, 0);
		int off = 0;
		int flag = BinaryPrimitives.ReadInt32LittleEndian(block[0..4]);
		off += 4;
		int code = 0;
		int alias = 0;
		if ((flag & (int)Query.Code) != 0)
		{
			if (off + 4 > block.Length) return (code, alias);
			code = BinaryPrimitives.ReadInt32LittleEndian(block[off..(off + 4)]);
			off += 4;
		}
		if ((flag & (int)Query.Position) != 0)
		{
			if (off + 4 > block.Length) return (code, alias);
			off += 4;
		}
		if ((flag & (int)Query.Alias) != 0)
		{
			if (off + 4 > block.Length) return (code, alias);
			alias = BinaryPrimitives.ReadInt32LittleEndian(block[off..(off + 4)]);
		}
		return (code, alias);
	}

	private static void ReadQueryBlockIntoState(ReadOnlySpan<byte> block, ZoneRuntimeState st)
	{
		if (block.Length < 4) return;
		int off = 0;
		bool TryReadInt32(ReadOnlySpan<byte> b, ref int cursor, out int val)
		{
			if (cursor + 4 > b.Length) { val = 0; return false; }
			val = BinaryPrimitives.ReadInt32LittleEndian(b[cursor..(cursor + 4)]);
			cursor += 4;
			return true;
		}

		if (!TryReadInt32(block, ref off, out int flag)) return;
		if ((flag & (int)Query.Code) != 0)
		{
			if (!TryReadInt32(block, ref off, out int qCode)) return;
			st.RuntimeCode = qCode;
		}
		if ((flag & (int)Query.Position) != 0)
		{
			if (off + 4 > block.Length) return;
			off += 4;
		}
		if ((flag & (int)Query.Alias) != 0)
		{
			if (!TryReadInt32(block, ref off, out int qAlias)) return;
			st.RuntimeAlias = qAlias;
		}
		if ((flag & (int)Query.Type) != 0)
		{
			if (!TryReadInt32(block, ref off, out int t)) return;
			st.RuntimeType = t;
		}
		if ((flag & (int)Query.Level) != 0)
		{
			if (!TryReadInt32(block, ref off, out int lv)) return;
			int v = lv & 0xFF;
			if (v > 0) st.RuntimeLevel = v;
		}
		if ((flag & (int)Query.Rank) != 0)
		{
			if (!TryReadInt32(block, ref off, out int rk)) return;
			int v = rk & 0xFF;
			if (v > 0) st.RuntimeLevel = v;
		}
		if ((flag & (int)Query.Attribute) != 0)
		{
			if (!TryReadInt32(block, ref off, out int attr)) return;
			st.RuntimeAttribute = attr;
		}
		if ((flag & (int)Query.Race) != 0)
		{
			if (!TryReadInt32(block, ref off, out int race)) return;
			st.RuntimeRace = race;
		}
		if ((flag & (int)Query.Attack) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.Defence) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.BaseAttack) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.BaseDefence) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.Reason) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.ReasonCard) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.EquipCard) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.TargetCard) != 0)
		{
			if (!TryReadInt32(block, ref off, out int tc) || tc < 0 || off + tc * 4 > block.Length) return;
			off += tc * 4;
		}
		if ((flag & (int)Query.OverlayCard) != 0)
		{
			if (!TryReadInt32(block, ref off, out int oc) || oc < 0 || off + oc * 4 > block.Length) return;
			st.OverlayCodes.Clear();
			for (int i = 0; i < oc; i++)
			{
				TryReadInt32(block, ref off, out int ovCode);
				if (ovCode > 0) st.OverlayCodes.Add(ovCode);
			}
		}
		if ((flag & (int)Query.Counters) != 0)
		{
			if (!TryReadInt32(block, ref off, out int cc) || cc < 0 || off + cc * 4 > block.Length) return;
			st.Counters.Clear();
			for (int i = 0; i < cc; i++)
			{
				TryReadInt32(block, ref off, out int raw);
				int ctype = raw & 0xFFFF;
				int cnt = (raw >> 16) & 0xFFFF;
				if (cnt > 0) st.Counters[ctype] = cnt;
			}
		}
		if ((flag & (int)Query.Owner) != 0 && !TryReadInt32(block, ref off, out _)) return;
		if ((flag & (int)Query.Status) != 0)
		{
			if (!TryReadInt32(block, ref off, out int status)) return;
			// STATUS_DISABLED (0x10000) | STATUS_FORBIDDEN (0x20000)
			st.IsDisabled = (status & 0x30000) != 0;
		}
		if ((flag & (int)Query.LScale) != 0)
		{
			if (!TryReadInt32(block, ref off, out int ls)) return;
			st.RuntimeLScale = ls;
		}
		if ((flag & (int)Query.RScale) != 0)
		{
			if (!TryReadInt32(block, ref off, out int rs)) return;
			st.RuntimeRScale = rs;
		}
		if ((flag & (int)Query.Link) != 0)
		{
			if (!TryReadInt32(block, ref off, out int linkRating)) return;
			if (!TryReadInt32(block, ref off, out int linkMarker)) return;
			if (linkRating > 0) st.RuntimeLevel = linkRating;
			if (linkMarker != 0) st.RuntimeLinkMarker = linkMarker;
		}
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
		_latestSortCard = null;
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
		_latestSelectCounter = null;
		if (body.Length < 6) return;
		// byte player = body[0];
		int counterType = BinaryPrimitives.ReadUInt16LittleEndian(body[1..3]);
		int quantity = BinaryPrimitives.ReadUInt16LittleEndian(body[3..5]);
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
			int num = BinaryPrimitives.ReadUInt16LittleEndian(body[(off + 7)..(off + 9)]);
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
