using EgoPro.Backend.ShopReleases;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class ShopReleaseCatalogTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), $"release_{Guid.NewGuid():N}");
	private string Mounted => Path.Combine(_root, "mounted");

	private static INamedCardRepository Cards() => new InMemoryNamedCardRepository(
		[new NamedCard(90027011, 1, 0, 0, (int)CardType.Spell, 0, 0, 0, 0, 0, 0, 0, 0, "归航信标", "原创测试卡。")]);

	private string Put(string file, string body, bool mounted = false)
	{
		string path = Path.Combine(mounted ? Mounted : _root, "pack", file);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, body);
		return path;
	}

	private ShopReleaseCatalog Read() => ShopReleaseCatalog.Read(_root, [Mounted, Mounted], Cards());

	private static Dictionary<string, object?>[] Rows(IReadOnlyDictionary<string, object?> result, string field) =>
		(Dictionary<string, object?>[])result[field]!;

	public void Dispose()
	{
		if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
	}

	[Fact]
	public void DateAndAnnualFiles_PreserveSourceOrderCopiesAndUnknownCodes()
	{
		string original = Put("1999-02-04 Beacon.ydk", "#created by test\n90027011\n90027012\n90027011\n");
		Put("1999-02-04 Beacon.ydk", "90027013", mounted: true);
		Put("1999-misc.ydk", "90027011");
		Put("2000-02-29 Lantern-EN.YDK", "90027013");
		byte[] source = File.ReadAllBytes(original);
		var catalog = Read();
		var view = catalog.GetView(-1, "", "", 0, 0);
		Assert.Equal(1999, view["year"]);
		Assert.Equal(4, view["total"]);
		Assert.Equal(6, view["entries"]);
		Assert.Equal(3, view["unique"]);
		var rows = Rows(view, "products");
		Assert.Equal(3, rows.Length);
		Assert.NotEqual(rows[0]["id"], rows[1]["id"]);
		Assert.Equal(0, rows[0]["source"]);
		Assert.Equal(1, rows[1]["source"]);
		Assert.Equal("1999-02-04", rows[0]["date"]);
		Assert.Equal("1999", rows[2]["date"]);
		Assert.True((bool)rows[2]["annual"]!);
		var detail = Assert.IsType<Dictionary<string, object?>>(view["detail"]);
		var cards = Rows(detail, "cards");
		Assert.Equal([90027011, 90027012, 90027011], cards.Select(c => (int)c["code"]!).ToArray());
		Assert.Equal("归航信标", cards[0]["name"]);
		Assert.Equal("", cards[1]["name"]);
		Assert.Equal(2, catalog.GetView(0, "归航", "", 0, 0)["matches"]);
		Assert.Equal(2, catalog.GetView(0, "90027013", "", 0, 0)["matches"]);
		var english = Rows(catalog.GetView(0, "lantern", "", 0, 0), "products");
		Assert.True((bool)Assert.Single(english)["english_hint"]!);
		Assert.Equal(source, File.ReadAllBytes(original));
	}

	[Fact]
	public void MissingAndMalformedPacks_DoNotInventDataOrImportDuelDecks()
	{
		Assert.Equal("empty", Read().GetView(-1, "", "", 0, 0)["status"]);
		Put("1999-02-29 invalid.ydk", "90027011");
		Put("1999-02-04 deck.ydk", "#main\n90027011\n#extra\n!side");
		Put("1999-02-04 partial.ydk", "90027011\ninvalid");
		Put("1999-02-04 empty.ydk", "#created by test");
		Put("1999-02-04 oversized.ydk", new string('1', 262145));
		Put("not-a-date.ydk", "90027011");
		Put("nested/1999-02-04 ignored.ydk", "90027011");
		Put("1999-02-04 ignored.txt", "90027011");
		var view = Read().GetView(0, "", "", 0, 0);
		Assert.Equal("empty", view["status"]);
		Assert.Equal(6, view["skipped"]);
		Assert.Empty(Rows(view, "products"));
	}

	[Fact]
	public void Search_JumpsToMatchingCardPage_WithBoundedRowsAndStableSequence()
	{
		string body = string.Concat(Enumerable.Repeat("90027012\n", 42)) + "90027011";
		for (int i = 0; i < 30; i++) Put($"2002-03-01 Original {i:D2}.ydk", body);
		var catalog = Read();
		var view = catalog.GetView(0, "信标", "unknown", int.MaxValue, -1);
		Assert.Equal(1, view["page"]);
		Assert.Equal(6, Rows(view, "products").Length);
		var detail = Assert.IsType<Dictionary<string, object?>>(view["detail"]);
		Assert.Equal(1, detail["page"]);
		var cards = Rows(detail, "cards");
		Assert.Equal(3, cards.Length);
		Assert.Equal(43, cards[^1]["number"]);
		Assert.True((bool)cards[^1]["matched"]!);
		Assert.Equal(0, catalog.GetView(0, "absent", "", 0, 0)["matches"]);
	}
}
