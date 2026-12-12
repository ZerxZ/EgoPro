using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	/// <summary>Executes an exploration action command and appends structured narrative entries.</summary>
	public IReadOnlyDictionary<string, object?> ExecuteAction(string actionId, string? targetNpcId = null)
	{
		lock (_sync)
		{
			string act = (actionId ?? "").Trim().ToLowerInvariant();
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(targetNpcId);

			switch (act)
			{
				case "talk":
					return ExecuteTalkInternal(room, target);

				case "group_chat":
					return ExecuteGroupChatInternal(room);

				case "gift":
					return ExecuteGiftInternal(room, target);

				case "explore":
					return ExecuteExploreInternal(room);

				case "rest":
					return ExecuteRestInternal(room);

				case "sleep":
					return ExecuteSleepInternal(room);

				case "train_deck":
					return ExecuteTrainDeckInternal(room);

				case "wait":
					AppendSystemEntry(_worldContent.FormatText("world.map.wait", ("room", room.Name)));
					AdvanceTimeInternal(20);
					EnsureValidTargetInCurrentRoom();
					_snapshotRevision++;
					SaveStateSafe();
					return BuildResult(true, _worldContent.UiText("world.map.waited"));

				default:
					return BuildResult(false, _worldContent.FormatText("world.map.unknown_action", ("actionId", actionId)));
			}
		}
	}

	// -------------------------------------------------------------------------
	// Action Implementations (Stationery Dialogue Beats!)
	// -------------------------------------------------------------------------

	private IReadOnlyList<string> CharacterKojoEvents(string action, RpgNpcState target)
	{
		// 角色专属事件不受“口上自动补全”影响。匹配的是事件 ID，Mod 不必在角色表重复登记脚本路径。
		string personal = $"{action}_{target.Id}";
		if (!_state.AutoGenericKojo) return [personal];
		string arch = (target.PersonalityArchetype ?? "").Trim().ToLowerInvariant();
		return string.IsNullOrEmpty(arch)
			? [personal, $"{action}_default"]
			: [personal, $"{action}_arch_{arch}", $"{action}_default"];
	}

	private Dictionary<string, object?> ExecuteTalkInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, _worldContent.FormatText("world.talk.empty", ("room", room.Name)));

		if (_state.Spirit < 5)
			return BuildResult(false, _worldContent.UiText("world.talk.energy"));

		// Anchor target and roommates BEFORE executing kojo / World.advance_time so nobody walks out mid-conversation!
		AnchorRoomNpcsLocked(room.Id, 180);
		AnchorNpcInCurrentRoomLocked(target.Id, 180);

		int favGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("on_action_talk_stats", out int scriptedFav, target.Id))
			? scriptedFav
			: 14;
		int stageForBeat = target.TalkStage;
		target.TalkStage++;

		bool kojoPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(
				CharacterKojoEvents("world_talk", target),
				target.Id,
				rt => rt.SetGlobal("talk_stage", stageForBeat));
		if (!kojoPlayed)
			AppendNarrationEntry(_worldContent.FormatText("world.talk.narration", ("room", room.Name), ("target", CharacterName(target))));

		if (_worldScriptEngine is null || !_worldScriptEngine.TryInvokeBoolRule("on_action_talk_complete", target.Id, favGain))
		{
			AppendSystemEntry(_worldContent.FormatText("world.talk.result", ("target", CharacterName(target)), ("favGain", favGain), ("favorability", target.Favorability)));
			AdvanceTimeInternal(15);
			_lastStatusMessage = _worldContent.FormatText("world.talk.status", ("target", CharacterName(target)), ("favGain", favGain));
		}

		AdvanceCommissions("talk", [target.Id]);
		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteGroupChatInternal(RpgRoomDef room)
	{
		string[] participants = InteractionIdsLocked();
		if (participants.Length < 2)
			return BuildResult(false, _worldContent.UiText("world.talk.group_size"));

		if (_state.Spirit < 8)
			return BuildResult(false, _worldContent.UiText("world.talk.group_energy"));

		AnchorRoomNpcsLocked(room.Id, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_group_chat", room.Id);
		if (!handled)
			return BuildResult(false, _worldContent.UiText("world.talk.group_failure"));

		AdvanceCommissions("talk", participants);
		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteGroupGiftInternal(RpgRoomDef room)
	{
		int inRoomCount = InteractionIdsLocked().Length;
		if (inRoomCount < 2)
			return BuildResult(false, _worldContent.UiText("world.gift.group_left"));

		int unitCost = GiftCostLocked();
		int totalCost = unitCost * inRoomCount;
		(int coins, _, _) = _cardShop.GetEconomySummary();
		if (coins < totalCost)
			return BuildResult(false, _worldContent.FormatText("world.gift.insufficient_group", ("totalCost", totalCost)));

		AnchorRoomNpcsLocked(room.Id, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_group_gift", room.Id);
		if (!handled)
			return BuildResult(false, _worldContent.FormatText("world.gift.insufficient_group", ("totalCost", totalCost)));

		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteGiftInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, _worldContent.FormatText("world.gift.no_target", ("room", room.Name)));

		(int coins, _, _) = _cardShop.GetEconomySummary();
		int giftCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_cost", out int gc)) ? gc : 60;
		if (coins < giftCost)
			return BuildResult(false, _worldContent.FormatText("world.gift.insufficient", ("giftCost", giftCost), ("coins", coins)));

		bool paid = _cardShop.TrySpendCoins(giftCost, _worldContent.FormatText("world.gift.reason", ("target", CharacterName(target))));
		if (!paid)
			return BuildResult(false, _worldContent.FormatText("world.gift.insufficient_cost", ("giftCost", giftCost)));

		int favGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_favor_gain", out int fg)) ? fg : 34;
		target.Favorability = Math.Clamp(target.Favorability + favGain, 0, 999);
		target.Mood = MathF.Min(100f, target.Mood + 16f);
		_state.Mood = Math.Min(100, _state.Mood + 8);

		bool kojoPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(
				CharacterKojoEvents("world_gift", target),
				target.Id,
				rt => rt.SetGlobal("gift_cost", giftCost));
		if (!kojoPlayed)
			AppendNarrationEntry(_worldContent.FormatText("world.gift.narration", ("target", CharacterName(target))));

		AppendSystemEntry(_worldContent.FormatText("world.gift.result", ("target", CharacterName(target)), ("favGain", favGain), ("favorability", target.Favorability)));
		AnchorRoomNpcsLocked(room.Id, 180);
		AnchorNpcInCurrentRoomLocked(target.Id, 180);
		AdvanceTimeInternal(10);
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _worldContent.FormatText("world.gift.status", ("target", CharacterName(target)), ("favGain", favGain)));
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteExploreInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 12)
			return BuildResult(false, _worldContent.UiText("world.clock.explore_cost"));

		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_explore", room.Id);
		if (!handled)
			return BuildResult(false, _worldContent.UiText("world.clock.explore_failed"));

		EnsureValidTargetInCurrentRoom();
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		res["storyteller_snapshot"] = _storyteller.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteRestInternal(RpgRoomDef room)
	{
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_rest", room.Id);
		if (!handled)
		{
			_state.Stamina = Math.Min(_state.MaxStamina, _state.Stamina + 20);
			_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 20);
			_lastStatusMessage = _worldContent.FormatText("world.clock.rest", ("room", room.Name));
		}

		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteTrainDeckInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 8)
			return BuildResult(false, _worldContent.UiText("world.clock.train_cost"));

		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_train_deck", room.Id);
		if (!handled)
			return BuildResult(false, _worldContent.UiText("world.clock.train_failed"));

		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteSleepInternal(RpgRoomDef room)
	{
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_sleep", room.Id);
		if (!handled)
		{
			((IEraWorldScriptHost)this).EnsureSleepBedroom();
			((IEraWorldScriptHost)this).AdvanceNextMorning(18, 65, 6);
			_lastStatusMessage = _worldContent.FormatText("world.clock.next_day", ("day", _state.Day));
		}

		_snapshotRevision++;
		SaveStateSafe();
		OnAutoSaveRequested?.Invoke(_worldContent.FormatText("world.clock.morning", ("day", _state.Day)));
		var outRes = BuildResult(true, _lastStatusMessage);
		outRes["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return outRes;
	}
}
