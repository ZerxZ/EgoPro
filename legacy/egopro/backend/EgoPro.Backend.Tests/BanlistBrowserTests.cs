using Xunit;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class BanlistBrowserTests
{
	private static DeckEditSession Open(bool mounted = true)
	{
		NamedCard[] cards =
		[
			new(90078001, 1, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, "Glass 湖", "湖光"),
			new(90078002, 1, 90078001, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, "Glass 湖 · 月", "月光"),
			new(90078003, 1, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, "风帽", "微风"),
		];
		var catalog = mounted ? BanlistCatalog.FromText("""
			!试验甲
			90078001 1
			90078002 2
			90078003 2
			90078003 2
			90078999 0
			!试验乙
			$whitelist
			90078001 2
			90078003 3
			""") : new BanlistCatalog();
		return new("test", "样本", "", "local", true, null, catalog.DefaultBanlistId, [90078003], [], [], null,
			new InMemoryNamedCardRepository(cards), new InMemoryCardRepository(cards), catalog);
	}

	[Fact]
	public void ReadBanlistGroupsEffectiveLimitsWithoutDroppingUnavailableCards()
	{
		var session = Open();
		var index = session.ReadBanlist();
		Assert.Equal([90078999, 90078001, 90078002, 90078003], index.Cards.Select(c => c.Code));
		Assert.Equal([1, 2, 1], index.Search().Counts);
		Assert.All(index.Cards, c => Assert.Equal(session.GetCardLimit(c.Code), c.Limit));
		Assert.Null(Assert.Single(index.Search("8999", 0).Rows).Name);
		Assert.Equal("风帽", Assert.Single(index.Search(limit: 2).Rows).Name);
		var match = index.Search("  gLaSS ", 1);
		Assert.Equal([0, 2, 0], match.Counts);
		Assert.Equal(2, match.Rows.Count);
		Assert.Empty(index.Search("湖", 0).Rows);
		Assert.Empty(index.Search("无此卡").Rows);
	}

	[Fact]
	public void InDeckFilterIncludesAllThreeZonesAndCountsAliasesOncePerCopy()
	{
		var session = Open();
		session.Main.Add(90078001);
		session.Extra.Add(90078002);
		session.Side.Add(90078003);
		var counts = session.SnapshotCopyCounts();
		Assert.Equal(2, counts.Count);
		foreach (int code in session.Main.Concat(session.Extra).Concat(session.Side))
			Assert.Equal(session.CountEquivalentCopies(code), counts[session.GetCanonicalRuleCode(code)]);
		var index = session.ReadBanlist();
		var filtered = index.Search(inDeckOnly: true);
		Assert.Equal([0, 2, 1], filtered.Counts);
		Assert.DoesNotContain(filtered.Rows, c => c.Code == 90078999);
		Assert.All(filtered.Rows, c => Assert.Equal(2, c.Copies));
		Assert.True(Assert.Single(index.Search("月", 1, true).Rows).ExceedsLimit);
		Assert.False(Assert.Single(index.Search("风帽", 2, true).Rows).ExceedsLimit);
		session.Extra.Clear();
		Assert.Equal(2, counts[90078001]);
		Assert.Equal(1, session.SnapshotCopyCounts()[90078001]);
		Assert.False(Assert.Single(session.ReadBanlist().Search("月", 1, true).Rows).ExceedsLimit);
	}

	[Fact]
	public void SwitchingTableDoesNotMutateDeckOrInflateWhitelist()
	{
		var session = Open();
		session.ActiveBanlistId = "试验乙";
		var index = session.ReadBanlist();
		Assert.True(index.Table.IsWhitelist);
		Assert.Equal(90078001, Assert.Single(index.Search().Rows).Code);
		session.ActiveBanlistId = BanlistCatalog.UnrestrictedId;
		Assert.Empty(session.ReadBanlist().Cards);
		Assert.Equal([90078003], session.Main);
		var missing = Open(mounted: false).ReadBanlist();
		Assert.True(missing.Table.IsUnrestricted);
		Assert.Empty(missing.Search().Rows);
	}
}
