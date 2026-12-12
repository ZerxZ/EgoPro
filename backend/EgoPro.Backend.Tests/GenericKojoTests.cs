using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class GenericKojoTests : IDisposable
{
	private const string Id = "festival_visitor";
	private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-generic-kojo-");
	private readonly PlayerCardShopService _shop;
	private readonly EraRpgWorldService _world;

	public GenericKojoTests()
	{
		_shop = new PlayerCardShopService(Path.Combine(_temp.FullName, "shop.json"),
			OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 17);
		_world = new EraRpgWorldService(Path.Combine(_temp.FullName, "world.json"), _shop,
			new EgoDuelStorytellerService(_shop, seed: 17), () => new EraPlayerProfile("寻星", EraGender.Genderless), seed: 17);
		Prepare(true);
	}

	private void Prepare(bool enabled, string arch = "scholar", int favor = 20)
	{
		var data = _world.ExportSaveDataCopy();
		data.AutoGenericKojo = enabled;
		data.RecentFeed.Clear();
		data.Npcs.RemoveAll(n => n.Id == Id);
		data.Npcs.Add(new RpgNpcState
		{
			Id = Id, Name = "街区访客", CurrentRoomId = data.CurrentRoomId, PersonalityArchetype = arch,
			Favorability = favor, IsUnlocked = true
		});
		data.SelectedTargetNpcId = Id;
		_world.ImportSaveData(data);
	}

	private RpgFeedEntry[] Act(string action = "talk")
	{
		var before = _world.ExportSaveDataCopy();
		int seq = before.RecentFeed.LastOrDefault()?.Seq ?? 0;
		var result = _world.ExecuteAction(action, Id);
		Assert.True((bool)result["success"]!);
		Assert.Equal("", _world.WorldScriptEngine!.LastError);
		var after = _world.ExportSaveDataCopy();
		Assert.True(after.Npcs.Single(n => n.Id == Id).Favorability > before.Npcs.Single(n => n.Id == Id).Favorability);
		Assert.True(after.MinuteOfDay > before.MinuteOfDay);
		return after.RecentFeed.Where(entry => entry.Seq > seq).ToArray();
	}

	private static string Speech(RpgFeedEntry[] entries) =>
		Assert.Single(entries, e => e.Kind == "npc_speech" && e.SpeakerId == Id).Text;

	[Theory]
	[InlineData("scholar", "试牌")]
	[InlineData("knight", "复盘")]
	[InlineData("energetic", "委托栏")]
	[InlineData("elegant", "柜台")]
	[InlineData("cool", "安静")]
	[InlineData("sovereign", "纪念")]
	[InlineData("custom_arch", "橱窗")]
	public void Enabled_AutoFillsUnscriptedCharacterAndKeepsTheActualSpeaker(string archetype, string expected)
	{
		Prepare(true, archetype);
		Assert.Contains(expected, Speech(Act()));
	}

	[Fact]
	public void Enabled_ChangesWithStoryStageAndFavorAcrossSaveImport()
	{
		Assert.Contains("寻星", Speech(Act()));
		var saved = _world.ExportSaveDataCopy();
		_world.ImportSaveData(saved);
		Assert.Contains("换一张卡", Speech(Act()));
		saved.Npcs.Single(n => n.Id == Id).Favorability = 200;
		_world.ImportSaveData(saved);
		Assert.Contains("空白页", Speech(Act()));
		Assert.Contains("一起拆包", Speech(Act("gift")));
	}

	[Fact]
	public void Disabled_NeutralNarrationRetainsCostsAndPersonalScripts()
	{
		Prepare(false);
		var coins = _shop.GetEconomySummary().Coins;
		foreach (string action in new[] { "talk", "gift" })
		{
			var entries = Act(action);
			Assert.Contains(entries, e => e.Kind == "narration" && e.Text.Contains("街区访客"));
			Assert.DoesNotContain(entries, e => e.Kind is "npc_speech" or "thought" or "player_speech");
		}
		Assert.True(_shop.GetEconomySummary().Coins < coins);
		Assert.False(_world.ExportSaveDataCopy().AutoGenericKojo);
		var (ok, error) = _world.WorldScriptEngine!.ExecuteSource("""
			@EVENT("world_talk_festival_visitor")
			@KOJO visitor_arrives
			    target.smile: 我的摊位开张啦。
			    @RETURN true
			@EVENT("world_gift_festival_visitor")
			@KOJO visitor_gift
			    target.smile: 海报给你留好啦。
			    @RETURN true
			""", "festival_visitor.erk");
		Assert.True(ok, error);
		Assert.Contains("摊位", Speech(Act()));
		Assert.Contains("海报", Speech(Act("gift")));
	}

	[Fact]
	public void ModGenericEventReload_HonorsPersonalitySpecificAndDisabledPrecedence()
	{
		var path = Path.Combine(_temp.FullName, "festival.erk");
		File.WriteAllText(path, """
			@EVENT("world_talk_default", PRIORITY: 250)
			@KOJO custom_default
			    target.smile: 集市开张了，{player}！
			    @RETURN true
			""");
		_world.AttachWorldScripts([path]);
		Assert.Contains("试牌", Speech(Act()));
		Prepare(true, "new_personality");
		Assert.Contains("集市开张了，寻星", Speech(Act()));
		File.WriteAllText(path, File.ReadAllText(path).Replace("集市开张了", "集市打烊了"));
		_world.AttachWorldScripts([path]);
		Assert.Contains("集市打烊了，寻星", Speech(Act()));
		Prepare(false, "new_personality");
		Assert.DoesNotContain(Act(), e => e.Kind == "npc_speech");
	}

	public void Dispose()
	{
		_world.WorldScriptEngine?.Dispose();
		_temp.Delete(recursive: true);
	}
}
