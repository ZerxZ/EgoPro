using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class DuelInvitationResumeTests : IDisposable
{
	private const string Focus = "aria";
	private const string Opponent = "rival_shiori";
	private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-invitation-");
	private readonly EraRpgWorldService _world;
	private readonly PlayerCardShopService _shop;

	public DuelInvitationResumeTests()
	{
		_shop = new PlayerCardShopService(Path.Combine(_temp.FullName, "shop.json"),
			OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 11);
		_world = new EraRpgWorldService(Path.Combine(_temp.FullName, "world.json"), _shop,
			new EgoDuelStorytellerService(_shop), static () => new EraPlayerProfile(), seed: 11);
		_world.ResetForNewGame(new(StarterDeckId: "builtin:astral_mecha"));
		Assert.True(_world.CompleteTushanDuelistRegistration());
		Assert.NotEmpty(_world.AdoptCrisisStarterDeck(""));
		Assert.True(_world.SelectTargetNpcTyped(Focus).Success);
	}

	private async Task<PendingExplorationDuelLaunch> Invite(string id, string deck = "")
	{
		using var vn = new EraVnTheaterEngine(_world, _world.GetExplorationSnapshot);
		Assert.Null(await vn.StartEventAsync($$"""
			@EVENT("invite", PRIORITY: 100)
			@KOJO invite_start
			    @DO Story.trigger_duel("{{id}}", "{{deck}}", "friendly")
			    @RETURN true
			""", "invite", isFilePath: false));
		Assert.Empty(vn.LastError);
		return Assert.IsType<PendingExplorationDuelLaunch>(vn.TakeCompletedDuel());
	}

	[Theory]
	[InlineData(Opponent, "")]
	[InlineData("rival_hayate", "")]
	[InlineData("tushan_feiying", "builtin:chrono_dragon")]
	public async Task NamedGuestIsIndependentOfFocusAndCanOnlyResumeOnce(string id, string deck)
	{
		var invitation = await Invite(id, deck);
		_world.SuspendNpcDuelInvitation(invitation);
		var resumed = _world.ResumeNpcDuelInvitation(id, "dp_high_stakes");
		Assert.Equal(invitation with { WagerKind = "dp_high_stakes" }, resumed);
		Assert.Equal(Focus, _world.GetExplorationSnapshot().FocusedTarget?.Id);
		Assert.Null(_world.ResumeNpcDuelInvitation(id, "friendly"));
	}

	[Fact]
	public void NormalCommandInvitationCanAlsoResume()
	{
		var launch = Assert.IsType<PendingExplorationDuelLaunch>(_world.ExecuteCommandByCode(101).DuelLaunch);
		_world.SuspendNpcDuelInvitation(launch);
		Assert.Equal(launch, _world.ResumeNpcDuelInvitation(Focus, "friendly"));
	}

	[Fact]
	public async Task RefusesOtherGuestsMovedGuestsAndAReplacementSaveWithIdenticalNpcIds()
	{
		var launch = await Invite(Opponent);
		_world.SuspendNpcDuelInvitation(launch);
		Assert.Null(_world.ResumeNpcDuelInvitation(Focus, "friendly"));
		_world.SuspendNpcDuelInvitation(launch);
		_world.ImportSaveData(_world.ExportSaveDataCopy());
		Assert.Null(_world.ResumeNpcDuelInvitation(Opponent, "friendly"));
		_world.SuspendNpcDuelInvitation(await Invite(Opponent));
		var host = (IEraWorldScriptHost)_world;
		string away = _world.Rooms.First(room => room.Id != host.CurrentRoomId).Id;
		Assert.True(host.MoveCharaToRoom(Opponent, away));
		Assert.Null(_world.ResumeNpcDuelInvitation(Opponent, "friendly"));
	}

	public void Dispose()
	{
		_world.WorldScriptEngine?.Dispose();
		_shop.RulesEngine.Dispose();
		_temp.Delete(recursive: true);
	}
}
