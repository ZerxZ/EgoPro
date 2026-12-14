using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private string? CommandBlockReason(EraCommandDef cmd, RpgRoomDef room, bool hasTarget, int? coins = null)
	{
		if (cmd.RequireNpc && !hasTarget) return _worldContent.UiText("world.action.requires_character");
		if (cmd.RequireShop && !room.HasCardShopCounter) return _worldContent.UiText("world.action.requires_shop");
		if (cmd.RequireSleep && !room.CanSleepHere) return _worldContent.UiText("world.action.requires_bedroom");
		if (cmd.MinStamina > 0 && _state.Stamina < cmd.MinStamina)
			return _worldContent.FormatText("world.action.stamina", ("minStamina", cmd.MinStamina));
		if (cmd.MinDp > 0 && (coins ?? _cardShop.GetEconomySummary().Coins) < cmd.MinDp)
			return _worldContent.FormatText("world.action.dp", ("minDp", cmd.MinDp));
		return null;
	}

	private (List<CommandCategorySnapshot> Categories, List<CommandButtonSnapshot> CatAll, List<CommandButtonSnapshot> Radial)
		BuildDeclarativeCommandMatrixLocked(
			string curCityName,
			RpgDistrictDef curDist,
			RpgRoomDef curRoom,
			TargetNpcSnapshot? focusedSnap,
			TargetNpcSnapshot? leadSnap,
			int presentCount,
			int partyCount,
			int unlockedSpirits,
			int totalSpirits,
			int shopCustomerCount,
			int shopStaffCnt,
			int incidentCount,
			string stShort,
			int coins,
			bool hasTarget,
			bool hasRoomDuelInc,
			bool hasAnyInc,
			bool canTalk,
			bool can2v2,
			bool targetFollowing,
			bool hasRoomSpirit)
	{
		var categories = new List<CommandCategorySnapshot>(Math.Max(5, _eraCommandCategories.Count));
		foreach (EraCommandCategoryDef catDef in _eraCommandCategories.Values
			.OrderBy(static c => c.SortOrder)
			.ThenBy(static c => c.Id, StringComparer.Ordinal))
		{
			categories.Add(new CommandCategorySnapshot(
				Key: catDef.Id,
				Label: string.IsNullOrWhiteSpace(catDef.Label) ? catDef.Id : _worldContent.UiText($"command_category.{catDef.Id}.label", catDef.Label),
				IconKey: string.IsNullOrWhiteSpace(catDef.IconKey) ? "sparkles" : catDef.IconKey,
				AccentHex: string.IsNullOrWhiteSpace(catDef.AccentHex) ? "#38E1FF" : catDef.AccentHex,
				Commands: []));
		}

		if (categories.Count == 0)
		{
			categories.Add(new CommandCategorySnapshot("all", _worldContent.UiText("world.action.common"), "star", "#FBBF24", []));
		}

		var radial = new List<CommandButtonSnapshot>(8);

		void PlaceInCategory(string categoryKey, CommandButtonSnapshot btn)
		{
			if (string.IsNullOrWhiteSpace(categoryKey))
				return;
			int catIdx = categories.FindIndex(c => c.Key.Equals(categoryKey, StringComparison.OrdinalIgnoreCase));
			if (catIdx < 0)
			{
				categories.Add(new CommandCategorySnapshot(categoryKey, categoryKey, "sparkles", btn.AccentHex, []));
				catIdx = categories.Count - 1;
			}
			var list = categories[catIdx].Commands.ToList();
			int existingIdx = list.FindIndex(b => b.Code == btn.Code);
			if (existingIdx >= 0)
				list[existingIdx] = btn;
			else // 分页由前端按可用空间处理，不能截断后加载的 Mod 行动。
				list.Add(btn);
			categories[catIdx] = categories[catIdx] with { Commands = list };
		}

		foreach (EraCommandDef cmd in _eraCommands.Values
			.OrderBy(static c => c.SortOrder)
			.ThenBy(static c => c.Code))
		{
			string actionKey = !string.IsNullOrWhiteSpace(cmd.ActionKey) ? cmd.ActionKey : cmd.Id;
			string commandLabel = _worldContent.UiText($"command.{cmd.Id}.label", cmd.Label);
			string label = commandLabel;
			string sub = _worldContent.UiText($"command.{cmd.Id}.subtitle", cmd.Subtitle);
			string icon = string.IsNullOrWhiteSpace(cmd.IconKey) ? "sparkles" : cmd.IconKey;
			bool enabled = true;

			if (CommandBlockReason(cmd, curRoom, hasTarget, coins) is { } blocked)
			{
				enabled = false;
				sub = blocked;
			}

			switch (actionKey)
			{
				case "talk":
					label = _state.IsGroupInteractionMode ? _worldContent.UiText("world.action.chat") : commandLabel;
					sub = _state.IsGroupInteractionMode
						? _worldContent.FormatText("world.action.selected", ("presentCount", presentCount))
						: (hasTarget ? _worldContent.FormatText("world.action.with", ("shortName", focusedSnap!.ShortName)) : _worldContent.UiText("world.action.empty"));
					icon = _state.IsGroupInteractionMode ? "users" : icon;
					enabled = canTalk;
					break;
				case "duel_1v1":
					sub = hasTarget ? _worldContent.FormatText("world.action.challenge", ("shortName", focusedSnap!.ShortName)) : (hasRoomDuelInc ? _worldContent.UiText("world.action.incident") : _worldContent.UiText("world.action.no_rival"));
					enabled = hasTarget || hasRoomDuelInc;
					break;
				case "duel_2v2":
					sub = leadSnap is not null ? _worldContent.FormatText("world.action.partner", ("shortName", leadSnap.ShortName)) : (hasTarget ? _worldContent.FormatText("world.action.invite", ("shortName", focusedSnap!.ShortName)) : _worldContent.UiText("world.action.requires_partner"));
					enabled = can2v2;
					break;
				case "companion":
					label = targetFollowing ? _worldContent.UiText("world.action.leave") : commandLabel;
					sub = hasTarget ? _worldContent.FormatText("world.action.following", ("partyCount", partyCount)) : _worldContent.UiText("world.action.empty");
					enabled = hasTarget;
					break;
				case "gift":
					if (_state.IsGroupInteractionMode)
					{
						int cost = GiftCostLocked() * presentCount;
						label = _worldContent.UiText("world.action.give_all");
						sub = _worldContent.FormatText("world.action.gift_cost", ("presentCount", presentCount), ("cost", cost));
						enabled = presentCount >= 2 && coins >= cost;
					}
					else enabled = hasTarget;
					break;
				case "dismiss_party":
					sub = partyCount > 0 ? _worldContent.FormatText("world.action.dismiss", ("partyCount", partyCount)) : _worldContent.UiText("world.action.none");
					enabled = partyCount > 0;
					break;
				case "toggle_group":
					label = _state.IsGroupInteractionMode ? _worldContent.UiText("world.action.single") : commandLabel;
					break;
				case "tackle_incident":
					sub = hasAnyInc ? _worldContent.FormatText("world.action.resolve", ("incidentCount", incidentCount)) : _worldContent.UiText("world.action.no_incident");
					enabled = hasAnyInc;
					break;
				case "transit":
					sub = $"{curCityName} · {curDist.Name}";
					break;
				case "card_shop":
					sub = shopCustomerCount > 0 ? _worldContent.FormatText("world.action.customers", ("shopCustomerCount", shopCustomerCount)) : cmd.Subtitle;
					break;
				case "travel_district":
				{
					bool isHere = !string.IsNullOrWhiteSpace(cmd.TargetParam)
						&& string.Equals(curDist.Id, cmd.TargetParam, StringComparison.OrdinalIgnoreCase);
					sub = isHere ? _worldContent.UiText("world.action.location") : cmd.Subtitle;
					enabled = !isHere;
					break;
				}
				case "character_info":
					sub = _worldContent.FormatText("world.action.roster", ("partyCount", partyCount));
					break;
				case "spirit_chamber":
					sub = _worldContent.FormatText("world.action.spirits", ("unlockedSpirits", unlockedSpirits), ("totalSpirits", totalSpirits));
					break;
				case "batch_spirits":
					sub = _worldContent.FormatText("world.action.summon", ("unlockedSpirits", unlockedSpirits));
					enabled = unlockedSpirits > 0;
					break;
				case "toggle_staff":
					label = focusedSnap is { AssignedToShop: true } ? _worldContent.UiText("world.action.withdraw") : commandLabel;
					sub = hasTarget ? _worldContent.FormatText("world.action.staff", ("shopStaffCnt", shopStaffCnt)) : _worldContent.UiText("world.action.requires_selection");
					enabled = hasTarget;
					break;
				case "dismiss_spirits":
					sub = hasRoomSpirit ? cmd.Subtitle : _worldContent.UiText("world.action.no_spirits");
					enabled = hasRoomSpirit;
					break;
				case "inspect_shop":
					sub = _worldContent.FormatText("world.action.staff_income", ("shopStaffCnt", 55 + shopStaffCnt * 35));
					break;
				case "cycle_storyteller":
					sub = stShort;
					break;
			}

			var btn = new CommandButtonSnapshot(
				Code: cmd.Code,
				CodeText: cmd.Code.ToString(),
				ActionId: actionKey,
				Label: label,
				SubLabel: sub,
				IconKey: icon,
				Enabled: enabled,
				IsDuelPrimary: cmd.IsHighlight,
				AccentHex: cmd.AccentHex,
				ShowInRadial: cmd.ShowInRadial);

			PlaceInCategory(cmd.CategoryId, btn);
			foreach (string extraCat in cmd.ResolvedExtraCategories)
				PlaceInCategory(extraCat, btn);

			if (cmd.ShowInRadial && radial.Count < 8 && radial.All(r => r.Code != btn.Code))
				radial.Add(btn);
		}

		int allIdx = categories.FindIndex(static c => c.Key.Equals("all", StringComparison.OrdinalIgnoreCase));
		List<CommandButtonSnapshot> catAll = allIdx >= 0 ? categories[allIdx].Commands.ToList() : categories[0].Commands.ToList();
		return (categories, catAll, radial);
	}

	private bool TryPrepareEraScriptCommandLocked(int commandCode, out EraCommandDef? cmd, out string roomId, out string targetId)
	{
		if (_eraCommands.TryGetValue(commandCode, out cmd))
		{
			roomId = GetCurrentRoomInternal().Id;
			targetId = ResolveTargetInternal(null)?.Id ?? "";
			return true;
		}
		cmd = null;
		roomId = "";
		targetId = "";
		return false;
	}

	private ExplorationActionOutcome ExecutePreparedEraScriptCommand(EraCommandDef cmd, string roomId, string targetId)
	{
		if (cmd.ActionKey is "commissions" or "partner_activity")
		{
			lock (_sync)
			{
				if (CommandBlockReason(cmd, GetCurrentRoomInternal(), !string.IsNullOrEmpty(targetId)) is { } reason)
					return FailCommand(reason);
				return new ExplorationActionOutcome(true, "", BuildExplorationSnapshotInternal(), OpenPanelKey: cmd.ActionKey);
			}
		}

		if (string.Equals(cmd.ActionKey, "travel_district", StringComparison.OrdinalIgnoreCase)
			&& !string.IsNullOrWhiteSpace(cmd.TargetParam))
		{
			return TravelToDistrictTyped(cmd.TargetParam);
		}

		if (string.Equals(cmd.ScriptHook, "on_cmd_vn_theater", StringComparison.OrdinalIgnoreCase) || cmd.Code == 605)
		{
			lock (_sync)
			{
				_lastStatusMessage = _worldContent.UiText("world.command.vn");
				_snapshotRevision++;
				return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "vn_theater");
			}
		}

		if (!string.IsNullOrWhiteSpace(targetId))
		{
			lock (_sync)
				AnchorRoomNpcsLocked(roomId, 180);
		}

		bool hookInvoked = !string.IsNullOrWhiteSpace(cmd.ScriptHook) &&
						   _worldScriptEngine is not null &&
						   _worldScriptEngine.TryInvokeHook(cmd.ScriptHook, cmd.Code, roomId, targetId);

		lock (_sync)
		{
			if (!hookInvoked)
			{
				AppendNarrationEntry(_worldContent.FormatText("world.command.missing_hook", ("label", cmd.Label), ("scriptHook", cmd.ScriptHook)), $"✦ {cmd.Label}");
				_lastStatusMessage = _worldContent.FormatText("world.command.script", ("label", cmd.Label));
			}
			PendingExplorationDuelLaunch? duel = _queuedScriptDuel;
			_queuedScriptDuel = null;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, string.IsNullOrWhiteSpace(_lastStatusMessage) ? _worldContent.FormatText("world.command.completed", ("label", cmd.Label)) : _lastStatusMessage, BuildExplorationSnapshotInternal(), duel);
		}
	}
}
