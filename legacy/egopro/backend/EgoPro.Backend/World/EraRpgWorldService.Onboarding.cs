using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	public const string FlagOnboardingStage = "tushan_onboarding_stage";
	public const string FlagStarterArchetype = "tushan_starter_archetype";
	public const string FlagLegacyShopAssigned = "tushan_legacy_shop_assigned";
	public const string FlagApartmentRoom = "tushan_apartment_room";
	public const string FlagStarterQuestsCreated = "tushan_starter_quests_created";
	private const string FlagStarterSource = "starter_deck_source";
	private bool _adoptingStarter;

	// 开局与剧情预览走同一路由，旧项目的引导场景仍由其脚本指定。
	public string GetOpeningSceneKey() => StorySceneKey("story.opening", "scene");
	public string GetMonthlySceneKey() => StorySceneKey("story.monthly", "monthly_scene");

	private string StorySceneKey(string route, string fallback)
	{
		lock (_sync)
		{
			if (_worldContent.DialogueScenes.ContainsKey(route)) return route;
			return IntroValue(fallback);
		}
	}

	private string IntroValue(string key) =>
		_worldScriptEngine is not null && _worldScriptEngine.TryInvokeString("world_intro_value", out var value, key)
			? value : "";

	private int IntroAmount(string key) =>
		_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("world_intro_amount", out int value, key)
			? Math.Max(0, value) : 0;

	private void RegisterIntroHome()
	{
		string home = IntroValue("home");
		_state.ScriptFlags[FlagApartmentRoom] = _roomsById.ContainsKey(home) ? home : ResidenceRoomId;
	}

	private void RecordIntroMilestone(string step)
	{
		string id = IntroValue(step);
		if (!string.IsNullOrWhiteSpace(id)) OnMissionProgressRecorded?.Invoke(id, 1);
	}

	public string GetTushanOnboardingStage()
	{
		lock (_sync)
		{
			// 自由模式始终保留建档时的卡组，包括旧版本误写 pending_intro 的存档。
			if (_state.GameMode == EraWorldGameMode.Free) return "completed";
			return _state.ScriptFlags.TryGetValue(FlagOnboardingStage, out string? stage) && !string.IsNullOrWhiteSpace(stage)
				? stage
				: "completed";
		}
	}

	/// <summary>
	/// 涂山三姐妹开局 Gal 建档完成：登记红帽特异点决斗者身份、移交上一任决斗者遗产卡店与涂山公寓 204 室、
	/// 亮明 2 亿 DP 债务与每月催债/利息滚动规则，并创建开局主线任务，转入开局危机选卡阶段。
	/// </summary>
	public bool CompleteTushanDuelistRegistration()
	{
		lock (_sync)
		{
			if (GetTushanOnboardingStage() != "pending_intro") return false;
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			RegisterIntroHome();
			_state.ScriptFlags[FlagStarterQuestsCreated] = "true";
			_state.ScriptFlags[FlagOnboardingStage] = "crisis_active";

			int gain = Math.Min(999, IntroAmount("guide_favor"));
			foreach (var guide in OpeningHosts())
			{
				RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, guide.Id, StringComparison.OrdinalIgnoreCase));
				if (npc is not null)
					npc.Favorability = Math.Min(999, npc.Favorability + gain);
			}

			AppendIncidentEntry(
				_worldContent.UiText("world.intro.registration_title"),
				_worldContent.UiText("world.intro.registration_log"),
				"#34D399");
			_lastStatusMessage = _worldContent.UiText("world.intro.registration_status");
			_snapshotRevision++;
			SaveStateSafe();
		}
		RecordIntroMilestone("registration");
		OnAutoSaveRequested?.Invoke(_worldContent.UiText("world.intro.registration_title"));
		return true;
	}

	/// <summary>
	/// 开局危机事件中完成卡组适配：发放并绑定完全原创多变形态本家三件套之一（星钢机神 / 星咏契约 / 宙隙时龙），
	/// 同步发放空白契约原胚、隔离复制进故事模式卡盒并标记开局引导完成。
	/// </summary>
	public string AdoptCrisisStarterDeck(string deckId)
	{
		EraRpgSaveData current;
		string resolvedId;
		bool reuseDeck;
		lock (_sync)
		{
			if (_adoptingStarter || GetTushanOnboardingStage() != "crisis_active") return "";
			current = _state;
			string? source = current.ScriptFlags.GetValueOrDefault(FlagStarterSource);
			string? starter = source ?? current.ScriptFlags.GetValueOrDefault(FlagStarterArchetype);
			bool keep = string.IsNullOrWhiteSpace(deckId);
			resolvedId = keep ? starter ?? "" : deckId.Trim();
			if (string.IsNullOrWhiteSpace(resolvedId)) return "";
			if (!keep && !_worldContent.StarterDecks.Any(d => d.Id.Equals(resolvedId, StringComparison.OrdinalIgnoreCase)))
				return "";
			reuseDeck = keep || resolvedId.Equals(source, StringComparison.OrdinalIgnoreCase);
			_adoptingStarter = true;
		}

		// 存档服务自身也会读取世界快照，调用它时不能占用世界锁。
		try
		{
			string? title = reuseDeck ? null : OnCrisisStarterDeckAdopted?.Invoke(resolvedId);
			if (!reuseDeck && OnCrisisStarterDeckAdopted is not null && string.IsNullOrWhiteSpace(title))
				return "";
			return FinishStarterDeck(current, resolvedId, title);
		}
		finally
		{
			lock (_sync) _adoptingStarter = false;
		}
	}

	private string FinishStarterDeck(EraRpgSaveData current, string resolvedId, string? title)
	{
		string displayTitle;
		lock (_sync)
		{
			if (!ReferenceEquals(current, _state) || GetTushanOnboardingStage() != "crisis_active") return "";
			var preset = _worldContent.StarterDecks.FirstOrDefault(d => d.Id.Equals(resolvedId, StringComparison.OrdinalIgnoreCase));
			displayTitle = title ?? _worldContent.UiText($"deck.{resolvedId}.title", FormatDeckDisplayName(resolvedId));
			_state.ScriptFlags[FlagStarterArchetype] = resolvedId;
			AssignOpeningRivalsLocked(preset?.Id ?? resolvedId);
			_state.ScriptFlags[FlagOnboardingStage] = "completed";
			_state.ScriptFlags[FlagStarterQuestsCreated] = "true";
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			RegisterIntroHome();

			// 让对应构筑的引导员在自动存档之前获得好感，重温原剧情不重复结算。
			var guide = OpeningHosts().FirstOrDefault(ch => ch.PreferredDeckId.Equals(resolvedId, StringComparison.OrdinalIgnoreCase));
			if (guide is not null && _state.Npcs.FirstOrDefault(n => n.Id == guide.Id) is { } mentor)
				mentor.Favorability = Math.Min(999, mentor.Favorability + Math.Min(999, IntroAmount("deck_favor")));

			int rewardDp = IntroAmount("reward_dp");
			int rewardRep = IntroAmount("reward_rep");
			int rewardCard = IntroAmount("reward_card");
			string rewardRarity = IntroValue("reward_rarity");
			if (rewardDp > 0 || rewardRep > 0 || rewardCard > 0)
				_cardShop.GrantStorytellerReward(rewardDp, rewardRep, rewardCard, ParseScriptCardRarity(rewardRarity),
					_worldContent.FormatText("world.intro.deck_reward", ("displayTitle", displayTitle)));
			AppendIncidentEntry(
				_worldContent.FormatText("world.intro.deck_title", ("displayTitle", displayTitle)),
				_worldContent.FormatText("world.intro.deck_log", ("rewardDp", rewardDp), ("rarity", rewardRarity)),
				preset?.AccentHex ?? "#38E1FF");
			_lastStatusMessage = _worldContent.FormatText("world.intro.deck_status", ("displayTitle", displayTitle));
			_snapshotRevision++;
			SaveStateSafe();
		}

		RecordIntroMilestone("deck");
		OnAutoSaveRequested?.Invoke(_worldContent.FormatText("world.intro.completed", ("displayTitle", displayTitle)));
		return displayTitle;
	}

	internal Func<bool>? MonthlyDebtBillPending { get; set; }
	public bool HasPendingMonthlyBill() => MonthlyDebtBillPending?.Invoke() == true;

	// 付款、经营及战斗等途径都使用账本的首次实付记录。延期本身不抵扣债务。
	internal void RecordFirstDebtPayment() => RecordIntroMilestone("debt");

	/// <summary>有待处理的月账才可结算。成功时返回账单摘要，失败时返回空串。</summary>
	public string ResolveMonthlyDebtBill(string reliefKey)
	{
		string summary = OnMonthlyDebtBillResolved?.Invoke(reliefKey) ?? "";
		if (!string.IsNullOrWhiteSpace(summary))
		{
			lock (_sync)
			{
				AppendIncidentEntry(_worldContent.UiText("world.intro.monthly_bill"), summary, "#FBBF24");
				_lastStatusMessage = summary;
				_snapshotRevision++;
				SaveStateSafe();
			}
		}
		return summary;
	}

	public void ResetForNewGame(WorldNewGameOptions options) => ResetForNewGame(options, null);

	internal void ResetForNewGame(WorldNewGameOptions options, string? materializedSource)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			_feedSeq = 0;
			_state = CreateFreshInitialState(options.GameMode, options.AutoGenericKojo, options.TargetSaveSlot);
			_cgGallery?.HideEventCg();
			RestoreBuildings();
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal();
			MergeMissingCharactersFromCatalogLocked();
			InitializeNpcStayTimersLocked();

			if (options.GameMode == EraWorldGameMode.Free)
			{
				foreach (RpgNpcState npc in _state.Npcs)
				{
					if (npc.IsCardSpirit)
					{
						npc.IsUnlocked = true;
						npc.ThoughtTag = _worldContent.UiText("world.session.unlocked");
					}
				}
			}

			string pName = string.IsNullOrWhiteSpace(options.PlayerName) ? EraGenderRules.DefaultPlayerName : options.PlayerName.Trim();
			string modeLabel = options.GameMode == EraWorldGameMode.Free ? _worldContent.UiText("world.session.free") : _worldContent.UiText("world.session.story");
			string deckLabel = FormatDeckDisplayName(materializedSource ?? options.StarterDeckId);

			_state.ScriptFlags[FlagOnboardingStage] = options.GameMode == EraWorldGameMode.Free ? "completed" : "pending_intro";
			_state.ScriptFlags[FlagStarterArchetype] = options.StarterDeckId ?? "";
			if (!string.IsNullOrWhiteSpace(materializedSource))
				_state.ScriptFlags[FlagStarterSource] = materializedSource;
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			RegisterIntroHome();
			_state.ScriptFlags[FlagStarterQuestsCreated] = "false";

			var guides = OpeningHosts().ToArray();
			foreach (var guide in guides)
			{
				var npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(guide.Id, StringComparison.OrdinalIgnoreCase));
				if (npc is null) continue;
				npc.CurrentRoomId = _state.CurrentRoomId;
				AnchorNpcInCurrentRoomLocked(npc.Id, 240);
			}

			EnsureValidTargetInCurrentRoom();
			string guideId = guides.FirstOrDefault()?.Id ?? _state.SelectedTargetNpcId;
			_worldScriptEngine?.TryInvokeKojoEvent(["world_new_game"], guideId, rt =>
			{
				rt.SetGlobal("player_name", pName);
				rt.SetGlobal("mode_label", modeLabel);
				rt.SetGlobal("starter_deck_label", deckLabel);
			});
			_lastStatusMessage = options.GameMode == EraWorldGameMode.Free
				? _worldContent.FormatText("world.intro.free_start", ("playerName", pName), ("deck", deckLabel))
				: _worldContent.FormatText("world.session.started", ("modeLabel", modeLabel), ("pName", pName));
			_snapshotRevision++;
			SaveStateSafe();
		}
	}
}
