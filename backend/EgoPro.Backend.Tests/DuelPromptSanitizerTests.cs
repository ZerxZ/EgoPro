using EgoPro.Backend;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class DuelPromptSanitizerTests
{
	[Fact]
	public void SelectChain_StripsVerboseChainTopDumpAndRawZoneTokens()
	{
		const string raw =
			"连锁响应询问：当前待组 Chain 2（上一环 Chain 1 为我方发动「星光咏叹」@MonsterZone " +
			"[「星光咏叹」效果 #1 (这个卡名的②③的效果1回合各能使用1次。 ①：只要自己场上有「星光」怪兽存在，对方不能选择这张卡作为攻击对象...)]）";

		string cleaned = DuelBackendService.SanitizePlayerHint("select_chain", raw);

		Assert.Equal("响应 Chain 1 我方「星光咏叹」发动 · 是否连锁？", cleaned);
		Assert.DoesNotContain("@MonsterZone", cleaned);
		Assert.DoesNotContain("效果 #1", cleaned);
	}

	[Fact]
	public void SelectChain_FormatsOpponentChainTopAndFreeTimingConcisely()
	{
		string oppChain = DuelBackendService.SanitizePlayerHint(
			"select_chain",
			"连锁响应询问：当前待组 Chain 4 (上一环 Chain 3 为对方发动「深渊织梦者」@Grave [「深渊织梦者」：从墓地特殊召唤])");
		Assert.Equal("响应 Chain 3 对方「深渊织梦者」发动 · 是否连锁？", oppChain);

		string freeTiming = DuelBackendService.SanitizePlayerHint(
			"select_chain",
			"自由时点/诱发询问（当前无连锁，Turn 2 Main1；最近场面事件：进入阶段：Main1）");
		Assert.Equal("可发动连锁效果 · 进入主要阶段1", freeTiming);
	}

	[Fact]
	public void ChoiceEffectTag_NeverLeaksCardDescriptionAndKeepsDistinctScriptStrings()
	{
		const string cardName = "星光使者";
		const string cardDesc = "这个卡名的①②的效果1回合各能使用1次。①：从卡组把1只星光怪兽加入手卡。②：墓地的这张卡除外才能发动。";

		// Non-chain card selection must never dump short_effect onto card tiles
		Assert.Equal("", DuelBackendService.SanitizeChoiceEffectTag("select_card", 1001, "「星光使者」：检索", cardName, cardDesc));

		// Chain with explicit str1 text strips redundant card name prefix
		Assert.Equal(
			"从卡组把1只星光怪兽加入手卡",
			DuelBackendService.SanitizeChoiceEffectTag("select_chain", (90000101 << 4) + 0, "「星光使者」：从卡组把1只星光怪兽加入手卡", cardName, cardDesc));

		// Fallback without str1: empty on single-effect card, crisp "效果 #2" only when same card has multiple effects
		const string fallbackRaw = "「星光使者」效果#2（这个卡名的①②的效果1回合各能使用1次。①：从卡组把1只星光怪兽加入手卡...）";
		Assert.Equal("", DuelBackendService.SanitizeChoiceEffectTag("select_chain", 12345, fallbackRaw, cardName, cardDesc, multiEffectSameCard: false));
		Assert.Equal("效果 #2", DuelBackendService.SanitizeChoiceEffectTag("select_chain", 12345, fallbackRaw, cardName, cardDesc, multiEffectSameCard: true));

		// Raw card description fallback must return empty to avoid duplicating inspector text
		Assert.Equal("", DuelBackendService.SanitizeChoiceEffectTag("select_chain", 99, cardDesc[..40] + "...", cardName, cardDesc));
		Assert.Equal("", DuelBackendService.SanitizeEffectDetailText(99, cardDesc[..40] + "...", cardName, cardDesc));
	}

	[Fact]
	public void BareRawZoneTokens_AreLocalizedToChinese()
	{
		string cleaned = DuelBackendService.SanitizePlayerHint(
			"select_card",
			"请选择位于 @MonsterZone 或 @Grave 的目标卡片（可传 actionIndex）");

		Assert.Equal("请选择位于 （怪兽区） 或 （墓地） 的目标卡片", cleaned);
		Assert.DoesNotContain("@MonsterZone", cleaned);
		Assert.DoesNotContain("actionIndex", cleaned);
	}
}
