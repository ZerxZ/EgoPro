using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	/// <summary>
	/// Dispatches Era-numbered commands (<c>[100]</c>–<c>[400]</c>) and returns an immutable <see cref="ExplorationActionOutcome"/>
	/// with optional <see cref="PendingExplorationDuelLaunch"/> or modal panel trigger.
	/// </summary>
	public ExplorationActionOutcome ExecuteCommandByCode(int commandCode)
	{
		(EraCommandDef Cmd, string RoomId, string TargetId)? pendingEraCmd = null;
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(null);
			var party = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();

			switch (commandCode)
			{
				case 100: // 日常对话 / 全员畅谈
				{
					string act = _state.IsGroupInteractionMode ? "group_chat" : "talk";
					var res = ExecuteAction(act, target?.Id);
					return WrapLegacyOutcome(res);
				}
				case 101: // 1v1 决斗
				{
					var roomIncs = GetMappedIncidentsForRoomInternal(room.Id);
					var duelInc = roomIncs.FirstOrDefault(static i => i.RequiresDuel);
					if (duelInc is not null && target is null)
					{
						var launch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: duelInc.OpponentName,
							BotDeckId: duelInc.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: duelInc.IncidentId,
							ShopCustomerId: "");
						string msg = _worldContent.FormatText("world.command.challenge", ("opponentName", duelInc.OpponentName));
						_lastStatusMessage = msg;
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal(), DuelLaunch: launch);
					}

					if (target is null)
					{
						string emptyMsg = _worldContent.UiText("world.command.no_rival");
						_lastStatusMessage = emptyMsg;
						return new ExplorationActionOutcome(false, emptyMsg, BuildExplorationSnapshotInternal());
					}

					var duel1v1 = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: CharacterName(target),
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "");
					string okMsg = _worldContent.FormatText("world.command.duel", ("target", CharacterName(target)));
					_lastStatusMessage = okMsg;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, okMsg, BuildExplorationSnapshotInternal(), DuelLaunch: duel1v1);
				}
				case 102: // 2v2 双打
				{
					RpgNpcState? partner = party.Count > 0 ? party[0] : target;
					if (partner is null)
					{
						string needPartner = _worldContent.UiText("world.command.no_partner");
						_lastStatusMessage = needPartner;
						return new ExplorationActionOutcome(false, needPartner, BuildExplorationSnapshotInternal());
					}

					// Choose primary rival: non-partner NPC in room, or room incident challenger, or district sparring rival
					RpgNpcState? rival1 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));
					RpgNpcState? rival2 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						(rival1 is null || n.Id != rival1.Id) &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));

					string oppName = rival1 is null ? _worldContent.UiText("world.command.rivals") : CharacterName(rival1);
					string opp1Deck = rival1?.PreferredDeckId ?? DefaultWorldDeck;
					string opp2Deck = rival2?.PreferredDeckId ?? DefaultWorldDeck;
					var launch2v2 = new PendingExplorationDuelLaunch(
						ModeKey: "tag_2v2",
						OpponentName: oppName,
						BotDeckId: opp1Deck,
						PartnerName: CharacterName(partner),
						PartnerDeckId: partner.PreferredDeckId,
						Opp2DeckId: opp2Deck,
						NpcId: rival1?.Id ?? "",
						PartnerNpcId: partner.Id,
						IncidentId: "",
						ShopCustomerId: "");
					string msg2v2 = _worldContent.FormatText("world.command.tag", ("partner", CharacterName(partner)));
					_lastStatusMessage = msg2v2;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, msg2v2, BuildExplorationSnapshotInternal(), DuelLaunch: launch2v2);
				}
				case 103: // 邀请同行 / 暂别同行
				{
					if (target is null)
					{
						string noTgt = _worldContent.UiText("world.command.no_invitee");
						_lastStatusMessage = noTgt;
						return new ExplorationActionOutcome(false, noTgt, BuildExplorationSnapshotInternal());
					}
					return ToggleCompanionTyped(target.Id);
				}
				case 104: // 赠送卡包
				{
					if (_state.IsGroupInteractionMode)
						return WrapLegacyOutcome(ExecuteGroupGiftInternal(room));
					return WrapLegacyOutcome(ExecuteAction("gift", target?.Id));
				}
				case 105: // 咖啡闲聊
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.coffee_missing"));
					return RunScriptedExplorationCommand("on_cmd_cafe_chat", room.Id, target.Id, _worldContent.FormatText("world.command.coffee", ("target", CharacterName(target))));
				}
				case 106: // 交换卡谱
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.trade_missing"));
					if (_state.Stamina < 6)
						return FailCommand(_worldContent.UiText("world.command.trade_cost"));
					return RunScriptedExplorationCommand("on_cmd_exchange_notes", room.Id, target.Id, _worldContent.FormatText("world.command.trade", ("target", CharacterName(target))));
				}
				case 107: // 构筑探讨
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.discuss_missing"));
					return RunScriptedExplorationCommand("on_cmd_deck_talk", room.Id, target.Id, _worldContent.FormatText("world.command.discuss", ("target", CharacterName(target))));
				}
				case 108: // 赠送星辉礼盒
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.gift_missing"));
					(int curDp, _, _) = _cardShop.GetEconomySummary();
					if (curDp < 180)
						return FailCommand(_worldContent.FormatText("world.command.gift_cost", ("curDp", curDp)));
					return RunScriptedExplorationCommand("on_cmd_luxury_gift", room.Id, target.Id, _worldContent.FormatText("world.command.gift", ("target", CharacterName(target))));
				}
				case 109: // 切换同室目标服装差分
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.outfit_missing"));
					_lastStatusMessage = _worldContent.FormatText("world.command.outfit", ("target", CharacterName(target)));
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "cycle_outfit");
				}
				case 110: // 设为主搭档
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.lead_missing"));
					if (!target.IsFollowingPlayer)
						ToggleCompanionTyped(target.Id);
					return SetLeadCompanionTyped(target.Id);
				}
				case 111: // 解散同行队伍
				{
					if (party.Count == 0)
						return FailCommand(_worldContent.UiText("world.command.no_party"));
					return WrapLegacyOutcome(DismissCompanion("all"));
				}
				case 112: // 全员互动开关
					return ToggleGroupInteractionMode();
				case 120: // 零风险切磋战 (直接带 friendly 赌约)
				case 121: // 筹码赌斗 (dp_double)
				case 122: // 卡牌赌约战 (card_ante)
				case 123: // 荣耀赌斗 (reputation_clash)
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.wager_missing"));
					string wKey = commandCode switch
					{
						121 => "dp_double",
						122 => "card_ante",
						123 => "reputation_clash",
						_ => "friendly",
					};
					DuelWagerDefinition wDef = EraDuelBridgeService.GetWagerDefinition(wKey);
					var wLaunch = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: CharacterName(target),
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "",
						WagerKind: wKey);
					_lastStatusMessage = _worldContent.FormatText("world.command.wager", ("target", CharacterName(target)), ("label", wDef.Label));
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: wLaunch, OpenPanelKey: "direct_wager_duel");
				}
				case 124: // 牌技单人特训
				{
					if (_state.Stamina < 14)
						return FailCommand(_worldContent.UiText("world.command.drill_cost"));
					return RunScriptedExplorationCommand("on_cmd_solo_drill", room.Id, "", _worldContent.UiText("world.command.drill"));
				}
				case 125: // 观摩街头牌局
					return RunScriptedExplorationCommand("on_cmd_watch_duel", room.Id, "", _worldContent.UiText("world.command.observe"));
				case 126: // 整理卡盒调手感
					return RunScriptedExplorationCommand("on_cmd_tune_hand", room.Id, "", _worldContent.UiText("world.command.tidy"));
				case 127: // 迎战最新决斗电报
				{
					var allIncs = BuildMappedIncidentsInternal(room.Id);
					ExplorationIncidentSnapshot? best = allIncs.FirstOrDefault(static i => i.IsInCurrentRoom && i.RequiresDuel)
						?? allIncs.FirstOrDefault(static i => i.RequiresDuel)
						?? allIncs.FirstOrDefault();
					if (best is null)
						return FailCommand(_worldContent.UiText("world.command.no_incident"));
					if (!best.IsInCurrentRoom)
					{
						MoveToRoom(best.RoomId);
					}
					if (best.RequiresDuel)
					{
						var incLaunch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: string.IsNullOrWhiteSpace(best.OpponentName) ? best.Title : best.OpponentName,
							BotDeckId: best.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: best.IncidentId,
							ShopCustomerId: "");
						_lastStatusMessage = _worldContent.FormatText("world.command.incident_duel", ("roomName", best.RoomName), ("bestTitle", best.Title));
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: incLaunch, OpenPanelKey: "direct_wager_duel");
					}
					_storyteller.ResolveIncident(best.IncidentId, true);
					return CommitCommand(_worldContent.FormatText("world.command.incident_resolved", ("roomName", best.RoomName), ("bestTitle", best.Title)));
				}
				case 200: // 开放世界节点大地图区域移动
				{
					_lastStatusMessage = _worldContent.UiText("world.command.map");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "transit_map");
				}
				case 201: // 探索搜寻
					return WrapLegacyOutcome(ExecuteAction("explore"));
				case 202: // 休整调牌
					return WrapLegacyOutcome(ExecuteAction("rest"));
				case 203: // 经营卡店
				{
					_lastStatusMessage = _worldContent.UiText("world.command.store");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "card_shop");
				}
				case 204: // 就寝至次日
					return WrapLegacyOutcome(ExecuteAction("sleep"));
				case 210: return TravelToDistrictTyped("dist_starlight_city");
				case 211: return TravelToDistrictTyped("dist_home_shop");
				case 212: return TravelToDistrictTyped("dist_academy");
				case 213: return TravelToDistrictTyped("dist_commercial");
				case 214: return TravelToDistrictTyped("dist_waterfront");
				case 215: return TravelToDistrictTyped("dist_amphitheater");
				case 216: // 搜寻隐藏卡包
				{
					if (_state.Stamina < 16)
						return FailCommand(_worldContent.UiText("world.command.supplies_cost"));
					return RunScriptedExplorationCommand("on_cmd_hunt_pack", room.Id, "", _worldContent.UiText("world.command.supplies"));
				}
				case 217: // 街头打听情报
					return RunScriptedExplorationCommand("on_cmd_gather_intel", room.Id, "", _worldContent.UiText("world.command.intel"));
				case 300: // 卡组构筑
				{
					SaveStateSafe();
					_lastStatusMessage = _worldContent.UiText("world.command.builder");
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "deck_editor");
				}
				case 400: // 角色情报
				{
					_lastStatusMessage = _worldContent.UiText("world.command.roster");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "character_info");
				}
				case 450: // 卡灵召唤室（灵感源自 eraOCG2 COMF450）
				{
					_lastStatusMessage = _worldContent.UiText("world.command.spirits");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "spirit_chamber");
				}
				case 451: // 一键召唤收藏卡灵
					return BatchSummonFavoritesTyped();
				case 452: // 派驻/撤回当前目标为卡店店员
				{
					if (target is null)
						return FailCommand(_worldContent.UiText("world.command.staff_missing"));
					return ToggleShopStaffTyped(target.Id);
				}
				case 453: // 收回同室所有卡灵回卡中
				{
					var roomSpirits = _state.Npcs.Where(n => n.IsCardSpirit && string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal)).ToList();
					if (roomSpirits.Count == 0)
						return FailCommand(_worldContent.UiText("world.command.no_spirits"));
					foreach (var sp in roomSpirits)
					{
						sp.CurrentRoomId = "";
						sp.IsFollowingPlayer = false;
						sp.CompanionOrder = 0;
						sp.ThoughtTag = _worldContent.UiText("world.command.withdraw_tag");
					}
					EnsureValidTargetInCurrentRoom();
					AppendSystemEntry(_worldContent.FormatText("world.command.withdraw_log", ("roomSpiritsCount", roomSpirits.Count)));
					return CommitCommand(_worldContent.FormatText("world.command.withdraw", ("roomSpiritsCount", roomSpirits.Count)));
				}
				case 454: // 店铺货架巡检
					return RunScriptedExplorationCommand("on_cmd_inspect_shop", room.Id, "", _worldContent.UiText("world.command.inspect"));
				case 455: // 街头宣传卡店
				{
					if (_state.Stamina < 12)
						return FailCommand(_worldContent.UiText("world.command.publicity_cost"));
					return RunScriptedExplorationCommand("on_cmd_promote_shop", room.Id, "", _worldContent.UiText("world.command.publicity"));
				}
				case 456: // 珍稀闪卡布展
					return RunScriptedExplorationCommand("on_cmd_foil_showcase", room.Id, "", _worldContent.UiText("world.command.exhibit"));
				case 457: // 切换叙事司书（动态遍历 EraScript data/storytellers/*.erc 注册的全部司书！）
				{
					IReadOnlyList<EgoStorytellerProfile> allProfiles = _storyteller.Profiles;
					int curIdx = -1;
					for (int i = 0; i < allProfiles.Count; i++)
					{
						if (allProfiles[i].Id.Equals(_storyteller.ActiveStorytellerId, StringComparison.OrdinalIgnoreCase))
						{ curIdx = i; break; }
					}
					string nextSt = allProfiles.Count > 0
						? allProfiles[(curIdx + 1 + allProfiles.Count) % allProfiles.Count].Id
						: "order_cass";
					_storyteller.SetStoryteller(nextSt);
					var snapSt = _storyteller.GetSnapshot();
					string stLabel = snapSt.TryGetValue("storyteller_name", out var nm) ? nm?.ToString() ?? nextSt : nextSt;
					return CommitCommand(_worldContent.FormatText("world.command.storyteller", ("storyteller", stLabel)));
				}
				case 458: // 立即接收新街区电报
				{
					_storyteller.TriggerNow(room.DistrictId, null);
					return CommitCommand(_worldContent.UiText("world.command.dispatch"));
				}
				case 459: // 打开世界多槽位存档窗
				{
					_lastStatusMessage = _worldContent.UiText("world.command.saves");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "save_load_modal");
				}
				case 500: // 星轨分支迷宫塔
				{
					_lastStatusMessage = _worldContent.UiText("world.command.dungeon");
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "dungeon_tower");
				}
				default:
					if (TryPrepareEraScriptCommandLocked(commandCode, out EraCommandDef? eraCmd, out string eraRoomId, out string eraTargetId) && eraCmd is not null)
					{
						// Break out of lock to invoke EraScript command hook safely!
						pendingEraCmd = (eraCmd, eraRoomId, eraTargetId);
						break;
					}
					return new ExplorationActionOutcome(false, _worldContent.FormatText("world.command.unknown", ("commandCode", commandCode)), BuildExplorationSnapshotInternal());
			}
		}

		if (pendingEraCmd is { } exec)
			return ExecutePreparedEraScriptCommand(exec.Cmd, exec.RoomId, exec.TargetId);
		return new ExplorationActionOutcome(false, _worldContent.FormatText("world.command.unknown", ("commandCode", commandCode)), GetExplorationSnapshot());
	}

	private ExplorationActionOutcome FailCommand(string message)
	{
		_lastStatusMessage = message;
		return new ExplorationActionOutcome(false, message, BuildExplorationSnapshotInternal());
	}

	private ExplorationActionOutcome CommitCommand(string message)
	{
		_lastStatusMessage = message;
		_snapshotRevision++;
		SaveStateSafe();
		return new ExplorationActionOutcome(true, message, BuildExplorationSnapshotInternal());
	}

	private ExplorationActionOutcome RunScriptedExplorationCommand(string ruleFunctionName, string roomId, string targetId, string fallbackStatus)
	{
		if (!string.IsNullOrWhiteSpace(targetId))
			AnchorRoomNpcsLocked(roomId, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule(ruleFunctionName, roomId, targetId);
		if (!handled)
			return FailCommand(_worldContent.FormatText("world.command.script_error", ("ruleFunctionName", ruleFunctionName)));

		string msg = string.IsNullOrWhiteSpace(_lastStatusMessage) ? fallbackStatus : _lastStatusMessage;
		return CommitCommand(msg);
	}
}
