using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed class DuelMonsterInteractionTests
{
	private static string Kojo(string file) =>
		Path.GetFullPath(Path.Combine(EraGameContentRegistry.ProbeDefaultDataDirectory()!, "..", "scripts", "kojo", file));

	[Fact]
	public void MonsterVisibility_RejectsHiddenPositionsAndInvalidZones()
	{
		var card = new AgentCardView(0, 90000101, null, "MonsterZone", 0, "FaceUpAttack",
			false, 1000, 900, 2, 0, null);
		Assert.True(DuelBackendService.CanTalkToMonster(card));
		Assert.True(DuelBackendService.CanTalkToMonster(card with { Index = 6, Position = "FaceUpDefence" }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { Index = 7 }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { Position = "FaceDownDefence" }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { Position = "Unknown" }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { Location = "Hand" }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { IsHidden = true }));
		Assert.False(DuelBackendService.CanTalkToMonster(card with { Code = 0 }));
	}

	[Fact]
	public void MonsterReplies_RespectProfilesBoardContextAndPerDuelReset()
	{
		var content = EraGameContentRegistry.GetOrLoadDefault();
		Assert.Equal(["call", "listen", "encourage"],
			content.UiEntries.Where(e => e.Kind == "duel_spirit_action").OrderBy(e => e.SortOrder).Select(e => e.Action));
		var service = new EraDuelBridgeService(new EraMonsterGenderRegistry(), content);
		using var rules = service.RulesEngine;
		Assert.Equal("", rules.LastError);
		var target = new DuelMonsterTarget("self:M1", 90000103, "星光见习生", 1500, false);
		string? Ask(string action, DuelMonsterTarget? who = null, DuelEraContext? ctx = null) =>
			service.MonsterReply(who ?? target, action, "山岚", ctx ?? new());
		string? first = Ask("call");
		Assert.Contains("山岚", first);
		Assert.Contains("举这么高", first);
		Assert.NotEqual(first, Ask("call"));
		Assert.Equal(first, Ask("call", target with { Zone = "self:M2" }));
		service.ResetDuelContext();
		Assert.Equal(first, Ask("call"));
		Assert.Contains("星海", Ask("call", target with { Code = 90000208 }));
		Assert.Contains("盾面", Ask("listen", target with { Code = 90000102, Defending = true }));
		Assert.Contains("替你挡", Ask("listen", target with { Defending = true }));
		Assert.Contains("落后", Ask("encourage", ctx: new(SelfLp: 3000)));
		Assert.Contains("山岚", Ask("encourage", target with { Code = 90999999 }));
		Assert.Null(Ask("missing"));
		Assert.Equal("", rules.LastError);
	}

	[Fact]
	public void MonsterReplies_ReloadOverridesByCardBeforePersonality()
	{
		var service = new EraDuelBridgeService(new EraMonsterGenderRegistry());
		using var rules = service.RulesEngine;
		var target = new DuelMonsterTarget("self:M3", 90000103, "新星", 1200, false);
		var temp = Directory.CreateTempSubdirectory("egopro-duel-spirit-");
		try
		{
			string mod = Path.Combine(temp.FullName, "spirit.erk");
			string original = Kojo("duel_spirit_talk.erk");
			File.WriteAllText(mod, """
				@EVENT("duel_interact_call_card_90000103", PRIORITY: 250)
				@KOJO test_mod_spirit
				    spirit_amber.happy: 试音一号，{player}，听见了吗？
				    @RETURN true
				""");
			string? Call() => service.MonsterReply(target, "call", "松风", new());
			Assert.True(service.ReloadScripts([original, mod]).Success, rules.LastError);
			Assert.Contains("试音一号，松风", Call());
			File.WriteAllText(mod, File.ReadAllText(mod).Replace("一号", "二号"));
			Assert.True(service.ReloadScripts([original, mod]).Success, rules.LastError);
			Assert.Contains("试音二号，松风", Call());
			Assert.True(service.ReloadScripts([original]).Success, rules.LastError);
			Assert.DoesNotContain("试音", Call());
		}
		finally
		{
			temp.Delete(recursive: true);
		}
	}

	[Fact]
	public async Task PartnerDialogue_StillReturnsFromBothChoiceBranches()
	{
		using var vn = new EraDuelCutinEngine(Kojo("duel_partner.erk"));
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
		string choice = "steady";
		var events = new List<string>();
		var lines = new List<string>();
		vn.VnEventEmitted += (kind, data) =>
		{
			events.Add(kind);
			if (kind == "era_vn_choice") vn.SubmitVnChoice(choice);
			if (kind != "era_vn_line") return;
			lines.Add((string)data["text"]!);
			vn.AdvanceVn();
		};
		foreach (string id in new[] { "steady", "listen" })
		{
			events.Clear();
			choice = id;
			Assert.True(await vn.RunInteractiveVnEventAsync("duel_talk", new(SelfLp: 1600), timeout.Token));
			Assert.Equal(["era_vn_open", "era_vn_line", "era_vn_choice", "era_vn_line", "era_vn_close"], events);
		}
		Assert.NotEqual(lines[1], lines[3]);
	}
}
