using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class OpeningRivalsTests : IDisposable
{
	private const string First = "rival_hayate";
	private const string Second = "rival_shiori";
	private const string Mecha = "builtin:astral_mecha";
	private const string Magica = "builtin:lyra_magica";
	private const string Dragon = "builtin:chrono_dragon";
	private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-opening-rivals-");
	private readonly DuelBackendService _service;
	private EraRpgWorldService World => _service.RpgWorld;
	private IEraWorldScriptHost Host => World;
	private EraVnTheaterEngine Vn => _service.VnTheater;
	private static string EntryScript => EraScriptFileLocator.DiscoverScriptFiles()
		.First(path => path.EndsWith("tushan_onboarding.erk", StringComparison.OrdinalIgnoreCase));

	public OpeningRivalsTests()
	{
		var workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(_temp.FullName);
		_service = new DuelBackendService(workspace: workspace, allowAutoDetectExternal: false);
	}

	private void Register(string initial)
	{
		Assert.True(_service.WorldSaves.StartNewGame(new(StarterDeckId: initial, CreateNewCharacter: true)).Success);
		Assert.True(World.CompleteTushanDuelistRegistration());
	}

	private void AssertDuel(string id, string deckId)
	{
		var snapshot = World.SelectTargetNpcTyped(id).Snapshot;
		var npc = Assert.Single(snapshot.PresentNpcs, n => n.Id == id);
		Assert.Equal("city_hall", npc.RoomId);
		Assert.Equal(deckId, npc.PreferredDeckId);
		var deck = _service.EraContent.StarterDecks.Single(d => d.Id == deckId);
		var definition = _service.EraContent.Characters.Single(c => c.Id == id);
		string expected = definition.PreferredDeckId == deckId && definition.PreferredDeckName.Length > 0
			? definition.PreferredDeckName : _service.EraContent.UiText($"deck.{deckId}.title", deck.Title);
		Assert.Equal(expected, npc.PreferredDeckName);
		Assert.Contains(_service.EraContent.SignatureCard(id, deckId), deck.ExtraCardCodes);
		var duel = World.ExecuteCommandByCode(101).DuelLaunch;
		Assert.NotNull(duel);
		Assert.Equal(id, duel.NpcId);
		Assert.Equal(deckId, duel.BotDeckId);
		var playable = _service.ResolveAnyDeckData(duel.BotDeckId, forBot: true);
		Assert.Equal(deck.MainCardCodes, playable.Main);
		Assert.Equal(deck.ExtraCardCodes, playable.Extra);
	}

	private async Task<string[]> UntilChoiceOrEnd(Task<EraVnLineState?> action)
	{
		var line = await action;
		for (int step = 0; line is { Choices.Count: 0 } && step < 50; step++)
			line = await Vn.AdvanceAsync();
		Assert.Empty(Vn.LastError);
		if (line is null) return [];
		Assert.NotEmpty(line.Choices);
		return line.Choices.Select(choice => choice.Id).ToArray();
	}

	[Theory]
	[InlineData("mecha", Magica, Dragon, "trial_hayate")]
	[InlineData("magica", Dragon, Mecha, "trial_shiori")]
	[InlineData("dragon", Mecha, Magica, "trial_later")]
	public async Task SelectionDistributesOtherTwoDecks_AndTheAutoSaveRestoresBoth(
		string choice, string first, string second, string challenge)
	{
		Register("builtin:ego_resonance");
		List<string> casts = [];
		Vn.StageCueEmitted += cue => { if (cue.Kind == "stage_cast") casts.Add(cue.Value); };
		Assert.Equal(["mecha", "magica", "dragon"],
			await UntilChoiceOrEnd(Vn.StartEventAsync(EntryScript, World.GetOpeningSceneKey())));
		Assert.Equal("starter_rivals", casts.Last());
		Assert.Equal(["trial_duel", "trial_rivals", "choose_companion", "free_explore"],
			await UntilChoiceOrEnd(Vn.SelectChoiceAsync(choice)));
		Assert.Equal("tushan_newgame_onboarding", casts.Last());
		Assert.Equal(["trial_hayate", "trial_shiori", "trial_later"],
			await UntilChoiceOrEnd(Vn.SelectChoiceAsync("trial_rivals")));
		Assert.Equal("starter_rivals", casts.Last());
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync(challenge)));
		var invitation = Vn.TakeCompletedDuel();
		if (challenge == "trial_later") Assert.Null(invitation);
		else
		{
			Assert.NotNull(invitation);
			Assert.Equal(challenge == "trial_hayate" ? First : Second, invitation.NpcId);
			Assert.Equal(challenge == "trial_hayate" ? first : second, invitation.BotDeckId);
		}
		AssertDuel(First, first);
		AssertDuel(Second, second);
		var auto = _service.WorldSaves.GetCurrentSlot()!;
		Assert.True(auto.IsAutoSlot);
		Assert.True(_service.WorldSaves.LoadAutoSlot(auto.CharacterId, auto.SlotId).Success);
		AssertDuel(First, first);
		AssertDuel(Second, second);
	}

	[Theory]
	[InlineData(Mecha, Magica, Dragon)]
	[InlineData(Magica, Dragon, Mecha)]
	[InlineData(Dragon, Mecha, Magica)]
	[InlineData("builtin:ego_resonance", Mecha, Magica)]
	public async Task QuickRouteUsesSourceIdInsteadOfStoryCopy(string initial, string first, string second)
	{
		Assert.True(_service.WorldSaves.StartNewGame(new(StarterDeckId: initial, CreateNewCharacter: true)).Success);
		string copy = _service.ActiveStoryDeckId;
		Assert.NotEqual(initial, copy);
		Assert.Contains("keep_starter", await UntilChoiceOrEnd(Vn.StartEventAsync(EntryScript, World.GetOpeningSceneKey())));
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync("keep_starter")));
		Assert.Equal(copy, _service.ActiveStoryDeckId);
		AssertDuel(First, first);
		AssertDuel(Second, second);
	}

	[Fact]
	public async Task ModCanChooseDifferentRivals_AndTheatreChallengesUseTheirActualDecks()
	{
		Register(Mecha);
		var (ok, error) = World.WorldScriptEngine!.ExecuteSource("""
			export function world_intro_rival(key: string) {
			    if (key == "first") { return "aria" }
			    if (key == "second") { return "challenger_leo" }
			    return "city_hall"
			}
			""", "custom_rivals.ers");
		Assert.True(ok, error);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		AssertDuel("aria", Magica);
		AssertDuel("challenger_leo", Dragon);
		string path = Path.Combine(_temp.FullName, "challenge.erk");
		File.WriteAllText(path, """
			@EVENT("test_rival", PRIORITY: 100)
			@KOJO test_rival_match
			    @DO Story.trigger_duel("aria", "", "friendly")
			    @RETURN true
			""");
		using var vn = new EraVnTheaterEngine(World, World.GetExplorationSnapshot);
		Assert.Null(await vn.StartEventAsync(path, "test_rival"));
		Assert.Empty(vn.LastError);
		Assert.Equal(Magica, vn.TakeCompletedDuel()?.BotDeckId);
		World.RecordDuelOutcomeTyped(true, false, 3, "aria");
		Assert.Equal("win", Host.GetFlag("aria.result"));
		World.RecordDuelOutcomeTyped(false, false, 4, First);
		Assert.Empty(Host.GetFlag($"{First}.matches"));
	}

	[Fact]
	public async Task RivalInvitationFinishesInTheDuelEngineAndUsesTheDuelistsResult()
	{
		Register(Dragon);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		Assert.True(World.SelectTargetNpcTyped(First).Success);
		var invitation = World.ExecuteCommandByCode(101).DuelLaunch!;
		Assert.Equal(Mecha, invitation.BotDeckId);
		string ticket = _service.WorldDuels.Prepare(new(invitation.NpcId));
		_service.SetDeveloperMode(true);
		_service.SetOcgEngine("ego_ocg");
		await _service.StartDuelAsync(new(WorldDuelTicket: ticket, BotDeckId: invitation.BotDeckId,
			OpponentName: invitation.OpponentName, OcgEngine: "ego_ocg", NoShuffleDeck: true));

		BackendOutboundEvent? end = null;
		var timeout = System.Diagnostics.Stopwatch.StartNew();
		while (end is null && timeout.Elapsed < TimeSpan.FromSeconds(45))
		{
			while (_service.TryDequeueEvent(out var e))
			{
				if (e?.EventType is "duel_start_failed" or "duel_runtime_error")
					Assert.Fail(e.Payload.GetValueOrDefault("message")?.ToString() ?? e.EventType);
				if (e?.EventType == "duel_ended") end = e;
			}
			if (end is not null) break;
			if (_service.GetCurrentObservation() is { HasPendingAction: true })
				await _service.AutoStepCurrentPromptAsync();
			await Task.Delay(20);
		}
		Assert.NotNull(end);
		var result = _service.WorldDuels.Take(ticket);
		Assert.NotNull(result);
		Assert.True(result.Turns > 0);
		Assert.Equal(First, result.Context.NpcId);
		Assert.True(World.RecordDuelOutcomeTyped(result.Won, result.Draw, result.Turns, result.Context.NpcId).Success);
		string expected = end.Payload["raw_result"] switch
		{
			"Victory" => "win", "Defeat" => "lose", "Draw" => "draw", _ => "invalid",
		};
		Assert.Equal(expected, Host.GetFlag($"{First}.result"));
		Assert.Equal("1", Host.GetFlag($"{First}.matches"));
		Assert.Empty(Host.GetFlag($"{Second}.matches"));
	}

	[Fact]
	public void CompletedResultsBelongToTheOpponentAndSurviveReload()
	{
		Register(Mecha);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		void Finish(string id, bool won, bool draw)
		{
			var tracker = _service.WorldDuels;
			string token = tracker.Prepare(new(id));
			Assert.True(tracker.Attach(token, "finished"));
			tracker.Complete("finished", won, draw, 5, 800);
			var completed = tracker.Take(token);
			Assert.NotNull(completed);
			World.RecordDuelOutcomeTyped(completed.Won, completed.Draw, completed.Turns, completed.Context.NpcId);
			Assert.Null(tracker.Take(token));
		}

		Assert.Empty(Host.GetFlag($"{First}.matches"));
		Finish(First, true, false);
		Assert.Equal("win", Host.GetFlag($"{First}.result"));
		Assert.Equal("1", Host.GetFlag($"{First}.matches"));
		Finish(First, false, false);
		Assert.Equal("lose", Host.GetFlag($"{First}.result"));
		Assert.Equal("2", Host.GetFlag($"{First}.matches"));
		Finish(Second, true, true);
		Assert.Equal("draw", Host.GetFlag($"{Second}.result"));
		Assert.Equal("1", Host.GetFlag($"{Second}.matches"));
		string owner = _service.WorldSaves.SaveManualSlot(2).AppliedCharacterId;
		Assert.True(_service.WorldSaves.StartNewGame(new(CreateNewCharacter: true)).Success);
		Assert.Empty(Host.GetFlag($"{First}.result"));
		Assert.Empty(Host.GetFlag($"{Second}.matches"));
		Assert.True(_service.WorldSaves.LoadManualSlot(owner, 2).Success);
		Assert.Equal("lose", Host.GetFlag($"{First}.result"));
		Assert.Equal("2", Host.GetFlag($"{First}.matches"));
		Assert.Equal("draw", Host.GetFlag($"{Second}.result"));
		Assert.Equal("1", Host.GetFlag($"{Second}.matches"));
	}

	[Fact]
	public async Task WatchingTestingAbortingAndJoiningAsPartnerNeverCountAsRivalMatches()
	{
		Register(Magica);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		foreach (bool observing in new[] { true, false })
		{
			var ticket = _service.WorldDuels.Prepare(new(First, Wager: "dp_high_stakes"));
			await _service.StartDuelAsync(new(WorldDuelTicket: ticket, AiVsAiSpectate: observing, SolitaireHandTest: !observing));
			Assert.False(_service.WorldDuels.IsPending(ticket));
			Assert.Null(_service.WorldDuels.Take(ticket));
			Assert.Null(_service.GetCurrentObservation());
		}
		var aborted = _service.WorldDuels.Prepare(new(First));
		Assert.True(_service.WorldDuels.Attach(aborted, "interrupted"));
		_service.WorldDuels.Abort("interrupted");
		Assert.Null(_service.WorldDuels.Take(aborted));
		World.RecordDuelOutcomeTyped(false, false, 0, First, wagerKind: "dp_high_stakes");
		World.RecordDuelOutcomeTyped(true, false, 3, "aria", Second, isTagDuel: true);
		Assert.Empty(Host.GetFlag($"{First}.matches"));
		Assert.Empty(Host.GetFlag($"{Second}.matches"));
		Assert.Empty(Host.GetFlag("aria.matches"));
	}

	[Fact]
	public void LaterDeckEditsSurviveReloadAndRepeatedIntroduction()
	{
		Register(Mecha);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		Assert.True(_service.AssignNpcDeck(First, Dragon).Success);
		var saved = _service.WorldSaves.SaveManualSlot(2);
		Assert.True(saved.Success);
		Assert.True(_service.WorldSaves.LoadManualSlot(saved.AppliedCharacterId, 2).Success);
		World.AttachWorldScripts([]);
		Assert.Empty(World.AdoptCrisisStarterDeck(Mecha));
		Assert.True(World.SelectTargetNpcTyped(First).Success);
		Assert.Equal(Dragon, World.ExecuteCommandByCode(101).DuelLaunch!.BotDeckId);
		Assert.Equal(Dragon, World.GetExplorationSnapshot().FocusedTarget!.PreferredDeckId);
	}

	[Theory]
	[InlineData("missing_npc", Dragon)]
	[InlineData(Second, "missing_deck")]
	[InlineData(Second, Mecha)]
	[InlineData(Second, Magica)]
	public void InvalidModDoesNotChangeOneRivalOrBlockTheIntroduction(string second, string secondDeck)
	{
		Register(Mecha);
		var before = World.ExportSaveDataCopy().Npcs.Select(n => (n.Id, n.PreferredDeckId, n.CurrentRoomId)).ToArray();
		var (ok, error) = World.WorldScriptEngine!.ExecuteSource($$"""
			export function world_intro_rival(key: string) {
			    if (key == "first") { return "{{First}}" }
			    if (key == "second") { return "{{second}}" }
			    return "city_hall"
			}
			export function world_intro_rival_deck(selected: string, seat: string) {
			    return seat == "first" ? "{{Magica}}" : "{{secondDeck}}"
			}
			""", "test_rivals.ers");
		Assert.True(ok, error);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		Assert.Equal(before, World.ExportSaveDataCopy().Npcs.Select(n => (n.Id, n.PreferredDeckId, n.CurrentRoomId)));
	}

	public void Dispose()
	{
		_service.Dispose();
		_temp.Delete(recursive: true);
	}
}
