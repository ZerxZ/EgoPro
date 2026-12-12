using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class DeckEditorBackendTests
{
	private static (INamedCardRepository Named, ICardRepository Base, SetcodeCatalog Setcodes, BanlistCatalog Banlists, EraMonsterGenderRegistry Genders) CreateSampleEnvironment()
	{
		// 100% 原创测试卡池（90010001+），零第三方版权素材
		var cards = new List<NamedCard>
		{
			new(90010001, ot: 1, alias: 0, setcode: 0x0000_0000_10AA_00BB, type: (int)(CardType.Monster | CardType.Effect), level: 4, lScale: 0, rScale: 0, race: (int)CardRace.SpellCaster, attribute: (int)CardAttribute.Light, attack: 1800, defense: 1200, linkMarker: 0, "星咏魔导士", "召唤成功时从卡组检索1张星咏魔法。"),
			new(90010002, ot: 1, alias: 90010001, setcode: 0x0000_0000_10AA_00BB, type: (int)(CardType.Monster | CardType.Effect), level: 4, lScale: 0, rScale: 0, race: (int)CardRace.SpellCaster, attribute: (int)CardAttribute.Light, attack: 1800, defense: 1200, linkMarker: 0, "星咏魔导士(异画)", "异画版本，卡名规则同名。"),
			new(90010003, ot: 2, alias: 0, setcode: 0x0000_0000_0000_00CC, type: (int)(CardType.Monster | CardType.Effect), level: 1, lScale: 0, rScale: 0, race: (int)CardRace.Fiend, attribute: (int)CardAttribute.Dark, attack: -2, defense: -2, linkMarker: 0, "虚空吞噬体", "原本攻守为问号，按除外数上升攻守。"),
			new(90010004, ot: 3, alias: 0, setcode: 0x0000_0000_0000_00AA, type: (int)(CardType.Monster | CardType.Link | CardType.Effect), level: 2, lScale: 0, rScale: 0, race: (int)CardRace.Cyberse, attribute: (int)CardAttribute.Wind, attack: 1600, defense: 0x0005, linkMarker: 0x0005, "星环连接者", "左下与右下连接箭头（0x0005）。"),
			new(90010005, ot: 3, alias: 0, setcode: 0x0000_0000_0000_00AA, type: (int)(CardType.Monster | CardType.Pendulum | CardType.Effect), level: 5, lScale: 7, rScale: 7, race: (int)CardRace.Dragon, attribute: (int)CardAttribute.Fire, attack: 2400, defense: 2000, linkMarker: 0, "炎翼灵摆龙", "刻度7，灵摆召唤时触发。"),
			new(90010006, ot: 1, alias: 0, setcode: 0x0000_0000_0000_00AA, type: (int)(CardType.Spell | CardType.QuickPlay), level: 0, lScale: 0, rScale: 0, race: 0, attribute: 0, attack: 0, defense: 0, linkMarker: 0, "星咏速攻", "速攻魔法：抽1张卡。"),
			new(90010007, ot: 1, alias: 0, setcode: 0x0000_0000_0000_00CC, type: (int)(CardType.Trap | CardType.Counter), level: 0, lScale: 0, rScale: 0, race: 0, attribute: 0, attack: 0, defense: 0, linkMarker: 0, "虚空反击", "反击陷阱：无效并破坏。"),
			new(90010008, ot: 1, alias: 0, setcode: 0, type: (int)(CardType.Monster | CardType.Token), level: 1, lScale: 0, rScale: 0, race: (int)CardRace.Rock, attribute: (int)CardAttribute.Earth, attack: 0, defense: 0, linkMarker: 0, "岩石衍生物", "Token 不应出现在检索结果中。"),
		};

		var namedRepo = new InMemoryNamedCardRepository(cards);
		var baseRepo = new InMemoryCardRepository(cards.Select(static c => (Card)c));

		var setcodes = SetcodeCatalog.FromText("""
			!setname 0x00aa 星咏
			!setname 0x10aa 星咏圣殿
			!setname 0x00bb 辉光
			!setname 0x00cc 虚空
			""");

		var banlists = BanlistCatalog.FromText("""
			!2026.04 OCG 测试表
			90010001 1
			90010007 0
			90010006 2
			!白名单测试表
			$whitelist
			90010001 2
			""");

		var genders = new EraMonsterGenderRegistry();
		genders.SetMonsterGenderOverride(90010001, EraGender.Female);

		return (namedRepo, baseRepo, setcodes, banlists, genders);
	}

	[Fact]
	public void BanlistCatalogEnforcesStrictAliasAndWhitelistLimits()
	{
		(_, _, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		Assert.Equal(3, banlists.Summaries.Count); // OCG测试表 + 白名单测试表 + N/A

		Banlist? ocg = banlists.ResolveBanlist("2026.04 OCG 测试表");
		Assert.NotNull(ocg);
		Assert.Equal(1, BanlistCatalog.GetStrictQuantity(ocg, 90010001, 0));
		// 异画卡（90010002 alias=90010001）必须共享限制 1
		Assert.Equal(1, BanlistCatalog.GetStrictQuantity(ocg, 90010002, 90010001));
		Assert.Equal(0, BanlistCatalog.GetStrictQuantity(ocg, 90010007, 0));
		Assert.Equal(2, BanlistCatalog.GetStrictQuantity(ocg, 90010006, 0));

		Banlist? wl = banlists.ResolveBanlist("白名单测试表");
		Assert.NotNull(wl);
		Assert.Equal(2, BanlistCatalog.GetStrictQuantity(wl, 90010001, 0));
		Assert.Equal(2, BanlistCatalog.GetStrictQuantity(wl, 90010002, 90010001)); // |90010002-90010001| < 10 异画继承
		Assert.Equal(0, BanlistCatalog.GetStrictQuantity(wl, 90010003, 0)); // 未列入白名单为 0

		Banlist? na = banlists.ResolveBanlist(BanlistCatalog.UnrestrictedId);
		Assert.Null(na);
		Assert.Equal(3, BanlistCatalog.GetStrictQuantity(na, 90010007, 0));
	}

	[Fact]
	public void SetcodeCatalogResolvesSubAndBaseArchetypes()
	{
		(_, _, SetcodeCatalog setcodes, _, _) = CreateSampleEnvironment();
		IReadOnlyList<string> names = setcodes.ResolveSetcodeNames(0x0000_0000_10AA_00BB);
		Assert.Contains("辉光", names);
		Assert.Contains("星咏圣殿", names);
		Assert.Contains("星咏", names); // 12位父字段自动继承
	}

	[Fact]
	public void CardSearchSupportsAtSetcodeQuestionMarkLinkExcludeAndAllSortModes()
	{
		(INamedCardRepository named, _, SetcodeCatalog setcodes, BanlistCatalog banlists, EraMonsterGenderRegistry genders) = CreateSampleEnvironment();
		var search = new CardCatalogSearchService(named, setcodes, banlists, genders);

		// Token 被自动排除（8张源卡中仅7张可检索）
		Assert.Equal(7, search.TotalIndexedCount);

		// @系列 前缀 + 多词 AND
		CardSearchResult atRes = search.Search(new CardSearchQuery { Keyword = "@星咏 速攻" });
		Assert.Equal(1, atRes.TotalCount);
		Assert.Equal(90010006, atRes.Items[0].Code);

		// '?' 原本攻守 (-2) 精确匹配；并且 DEF 筛选绝不误命中 Link 怪兽（Link 的 defense 字段存着 LinkMarker=5）
		CardSearchResult qRes = search.Search(new CardSearchQuery
		{
			AtkMin = CardSearchQuery.ParseStatInput("?"),
		});
		Assert.Equal(1, qRes.TotalCount);
		Assert.Equal(90010003, qRes.Items[0].Code);

		CardSearchResult defLinkGuard = search.Search(new CardSearchQuery
		{
			DefMin = 5,
		});
		Assert.Equal(0, defLinkGuard.TotalCount); // 绝不能把 LinkMarker=5 的 90010004 当成 DEF=5！

		// 8 向连接箭头严格子集 AND
		CardSearchResult linkRes = search.Search(new CardSearchQuery { LinkMarkerMask = 0x0005 });
		Assert.Equal(1, linkRes.TotalCount);
		Assert.Equal(90010004, linkRes.Items[0].Code);

		// 折叠异画
		CardSearchResult hideAlt = search.Search(new CardSearchQuery { HideAltArts = true });
		Assert.Equal(6, hideAlt.TotalCount);
		Assert.DoesNotContain(hideAlt.Items, static c => c.Code == 90010002);

		// Era 四性别筛选（90010001 覆写为 Female，其余怪兽默认 Genderless）
		CardSearchResult femaleRes = search.Search(new CardSearchQuery { Gender = EraGender.Female });
		Assert.Equal(1, femaleRes.TotalCount);
		Assert.Equal(90010001, femaleRes.Items[0].Code);

		// 全部 12 种排序模式必须满足严格弱序零异常
		foreach (CardSortMode mode in Enum.GetValues<CardSortMode>())
		{
			CardSearchResult r = search.Search(new CardSearchQuery { SortMode = mode });
			Assert.Equal(7, r.TotalCount);
		}
	}

	[Fact]
	public void DeckWorkspaceCrudUndoRedoAliasLimitAndYdkeRoundtrip()
	{
		(INamedCardRepository named, ICardRepository baseRepo, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_DeckTest_" + Guid.NewGuid().ToString("N"));
		try
		{
			using var mount = new ExternalDataMount(explicitRoot: null, allowAutoDetect: false, tempWorkRoot: Path.Combine(tempDir, "work"));
			var ws = new DeckWorkspaceService(Path.Combine(tempDir, "decks"), mount, named, baseRepo, banlists);

			DeckEditSession session = ws.CreateNewDeck("TestDeck", "竞技分组", "2026.04 OCG 测试表");
			Assert.True(session.IsEditable);
			Assert.Equal("竞技分组", session.Group);

			// 1. 限制卡 + 异画共享上限检验：90010001 限 1，加入后异画 90010002 必须被拦截
			Assert.True(session.TryAddCard(90010001, DeckZoneKind.Main).Success);
			Assert.False(session.TryAddCard(90010002, DeckZoneKind.Main).Success);

			// 2. 禁止卡 90010007 被拦截；切至 N/A 后允许加入
			Assert.False(session.TryAddCard(90010007, DeckZoneKind.Main).Success);
			session.ActiveBanlistId = BanlistCatalog.UnrestrictedId;
			Assert.True(session.TryAddCard(90010007, DeckZoneKind.Main).Success);

			// 3. 额外卡自动分流到 Extra 区
			DeckMutationResult extraAdd = session.TryAddCard(90010004, DeckZoneKind.Main);
			Assert.True(extraAdd.Success);
			Assert.Equal(DeckZoneKind.Extra, extraAdd.AffectedZone);
			Assert.Single(session.Extra);

			// 4. Undo / Redo 完整闭环
			Assert.True(session.CanUndo);
			Assert.True(session.Undo());
			Assert.Empty(session.Extra);
			Assert.True(session.CanRedo);
			Assert.True(session.Redo());
			Assert.Single(session.Extra);

			// 5. 保存 + 大小写仅变化重命名（Windows 安全）
			session.Metadata = new DeckExtendedMetadata { PickupCodes = [90010001, 90010004] };
			(bool saved, _) = ws.SaveSession(session, renameTo: "testdeck");
			Assert.True(saved);
			Assert.False(session.IsDirty);

			// 6. 重载保留扩展 #pickup 元数据 + YDKE 往返无损
			DeckEditSession reopened = ws.OpenDeck(session.DeckId, BanlistCatalog.UnrestrictedId);
			Assert.Equal([90010001, 90010004], reopened.Metadata.PickupCodes);
			Assert.Equal(session.Main.Count, reopened.Main.Count);
			Assert.Equal(session.Extra.Count, reopened.Extra.Count);

			string ydke = reopened.ExportYdke();
			Assert.StartsWith("ydke://", ydke);
			reopened.Clear();
			Assert.Empty(reopened.Main);
			Assert.True(reopened.TryImportFromText(ydke).Success);
			Assert.Equal(session.Main.Count, reopened.Main.Count);
			Assert.Equal(session.Extra.Count, reopened.Extra.Count);

			// 7. 删除本地卡组
			Assert.True(ws.DeleteLocalDeck(reopened.DeckId).Success);
		}
		finally
		{
			try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void DeckHistoryTracksActualSavedContentIncludingPickupAndAppearance()
	{
		(INamedCardRepository named, ICardRepository cards, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		DirectoryInfo temp = Directory.CreateTempSubdirectory("EgoPro_DeckHistory_");
		try
		{
			using var mount = new ExternalDataMount(explicitRoot: null, allowAutoDetect: false, tempWorkRoot: Path.Combine(temp.FullName, "work"));
			var workspace = new DeckWorkspaceService(Path.Combine(temp.FullName, "decks"), mount, named, cards, banlists);
			var session = workspace.CreateNewDeck("History", "", BanlistCatalog.UnrestrictedId);
			Assert.True(session.TryAddCard(90010001).Success);
			Assert.True(session.TogglePickupCard(90010001).Success);
			Assert.True(session.SetCosmetics(101, 201, 301, 401).Success);
			Assert.True(workspace.SaveSession(session).Success);
			Assert.True(session.Undo());
			Assert.True(session.IsDirty);
			Assert.True(session.Redo());
			Assert.False(session.IsDirty);
			Assert.True(session.TryMoveCard(DeckZoneKind.Main, 0, DeckZoneKind.Side).Success);
			Assert.True(session.IsDirty);
			Assert.True(session.Undo());
			Assert.False(session.IsDirty);
			Assert.True(session.TogglePickupCard(90010001).Success);
			Assert.True(session.IsDirty);
			Assert.True(session.TogglePickupCard(90010001).Success);
			Assert.False(session.IsDirty);
			Assert.False(session.CanRedo);
		}
		finally { temp.Delete(true); }
	}

	[Fact]
	public void FailedDeckSaveKeepsOriginalAndEditableDraft()
	{
		(INamedCardRepository named, ICardRepository cards, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		DirectoryInfo temp = Directory.CreateTempSubdirectory("EgoPro_DeckSave_");
		try
		{
			using var mount = new ExternalDataMount(explicitRoot: null, allowAutoDetect: false, tempWorkRoot: Path.Combine(temp.FullName, "work"));
			string root = Path.Combine(temp.FullName, "decks");
			var workspace = new DeckWorkspaceService(root, mount, named, cards, banlists);
			var session = workspace.CreateNewDeck("Original", "", BanlistCatalog.UnrestrictedId);
			string oldFile = session.FilePath!;
			string saved = File.ReadAllText(oldFile);
			Assert.True(session.TryAddCard(90010001).Success);
			File.WriteAllText(Path.Combine(root, "blocked"), "occupied");
			Assert.False(workspace.SaveSession(session, "New", "blocked").Success);
			Assert.Equal(saved, File.ReadAllText(oldFile));
			Assert.Equal(oldFile, session.FilePath);
			Assert.True(session.IsDirty);
			Assert.True(workspace.SaveSession(session, "New", "available").Success);
			Assert.False(session.IsDirty);
			Assert.False(File.Exists(oldFile));
			Assert.Equal([90010001], workspace.OpenDeck(session.DeckId).Main);
		}
		finally { temp.Delete(true); }
	}

	[Fact]
	public void OpenDeckSessionUsesCurrentProjectTextAfterReload()
	{
		(INamedCardRepository named, ICardRepository cards, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		var active = new EraGameContentSnapshot
		{
			Texts = new Dictionary<string, string> { ["deck.workspace.import.empty"] = "Input required" }
		};
		var session = new DeckEditSession("local:demo", "demo", "", "local", true, null,
			BanlistCatalog.UnrestrictedId, [90010001], [], [], null, named, cards, banlists, () => active);
		Assert.Equal("Input required", session.TryImportFromText("").Message);
		active = new EraGameContentSnapshot
		{
			Texts = new Dictionary<string, string>
			{
				["deck.workspace.import.empty"] = "请输入卡组",
				["deck.workspace.import.success"] = "{side}/{extra}/{main}"
			}
		};
		Assert.Equal("请输入卡组", session.TryImportFromText("").Message);
		Assert.Equal("2/0/1", session.TryImportFromText("#main\n90010001\n!side\n90010002\n90010007\n").Message);
		Assert.True(session.Undo());
		Assert.Empty(session.Side);
	}

	[Fact]
	public void DeckAppearanceWithoutPickupSurvivesFileImportAndUndoRedo()
	{
		(INamedCardRepository named, ICardRepository baseRepo, _, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		DirectoryInfo temp = Directory.CreateTempSubdirectory("EgoPro_DeckAppearance_");
		try
		{
			using var mount = new ExternalDataMount(explicitRoot: null, allowAutoDetect: false, tempWorkRoot: Path.Combine(temp.FullName, "work"));
			var workspace = new DeckWorkspaceService(Path.Combine(temp.FullName, "decks"), mount, named, baseRepo, banlists);
			var session = workspace.CreateNewDeck("appearance", activeBanlistId: BanlistCatalog.UnrestrictedId);
			Assert.True(session.TryAddCard(90010001).Success);
			Assert.True(session.TogglePickupCard(90010001).Success);
			Assert.True(session.SetCosmetics(101, 201, 301, 401).Success);
			string original = session.ExportYdkText();

			const string incoming = "#main\n90010007\n#extra\n90010004\n!side\n90010002\n#case\n#102\n#protector\n#202\n#field\n#302\n#grave\n#502\n#stand\n#602\n#mate\n#402\n";
			Assert.True(session.TryImportFromText(incoming).Success);
			Assert.Empty(session.Metadata.PickupCodes);
			Assert.Equal(102, session.Metadata.CaseId);
			Assert.Equal(202, session.Metadata.ProtectorId);
			Assert.Equal(302, session.Metadata.FieldId);
			Assert.Equal(502, session.Metadata.GraveId);
			Assert.Equal(602, session.Metadata.StandId);
			Assert.Equal(402, session.Metadata.MateId);
			Assert.Equal([90010007], session.Main);
			Assert.Equal([90010004], session.Extra);
			Assert.Equal([90010002], session.Side);
			string imported = session.ExportYdkText();
			Assert.True(session.Undo());
			Assert.Equal(original, session.ExportYdkText());
			Assert.True(session.Undo());
			Assert.Equal(0, session.Metadata.CaseId);
			Assert.Equal([90010001], session.Metadata.PickupCodes);
			Assert.True(session.Undo());
			Assert.Empty(session.Metadata.PickupCodes);
			Assert.True(session.Redo());
			Assert.True(session.Redo());
			Assert.Equal(original, session.ExportYdkText());
			Assert.True(session.Redo());
			Assert.Equal(imported, session.ExportYdkText());
			Assert.True(workspace.SaveSession(session).Success);
			Assert.Equal(imported, workspace.OpenDeck(session.DeckId).ExportYdkText());
		}
		finally
		{
			temp.Delete(recursive: true);
		}
	}

	[Fact]
	public void P1CategoryFilterAndAllowedCodesSubsetWorkTogether()
	{
		(INamedCardRepository named, _, SetcodeCatalog setcodes, BanlistCatalog banlists, EraMonsterGenderRegistry genders) = CreateSampleEnvironment();
		var categories = new Dictionary<int, uint>
		{
			[90010001] = 0x0000_0200U | 0x0004_0000U, // 卡组检索 + 特殊召唤
			[90010006] = 0x0000_0100U | 0x0000_0200U, // 抽卡辅助 + 卡组检索
			[90010007] = 0x8000_0000U | 0x0000_0002U, // 效果无效 + 怪兽破坏
		};
		var search = new CardCatalogSearchService(named, setcodes, banlists, genders, categories);

		// 单分类 bit 匹配
		CardSearchResult searchers = search.Search(new CardSearchQuery { CategoryMask = 0x0000_0200U });
		Assert.Equal(2, searchers.TotalCount);
		Assert.Contains(searchers.Items, static c => c.Code == 90010001);
		Assert.Contains(searchers.Items, static c => c.Code == 90010006);

		// 双分类 AND 匹配
		CardSearchResult searchAndDraw = search.Search(new CardSearchQuery { CategoryMask = 0x0000_0200U | 0x0000_0100U });
		Assert.Equal(1, searchAndDraw.TotalCount);
		Assert.Equal(90010006, searchAndDraw.Items[0].Code);

		// AllowedCodes 收藏夹子集检索
		CardSearchResult subset = search.Search(new CardSearchQuery
		{
			AllowedCodes = new HashSet<int> { 90010001, 90010007 },
			CategoryMask = 0x8000_0000U,
		});
		Assert.Equal(1, subset.TotalCount);
		Assert.Equal(90010007, subset.Items[0].Code);
	}

	[Fact]
	public void P1BookmarkStoreMultiListPersistsRoundtrip()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_BookmarkTest_" + Guid.NewGuid().ToString("N"));
		try
		{
			var store = new CardBookmarkStore(tempDir);
			Assert.Single(store.GetListSummaries());
			Assert.Equal(CardBookmarkStore.DefaultListName, store.ActiveListName);

			(bool added, _) = store.ToggleCard(90010001);
			Assert.True(added);
			Assert.True(store.ContainsCard(90010001));

			(bool created, _) = store.CreateList("泛用手坑", initialCardCode: 90010007);
			Assert.True(created);
			Assert.Equal("泛用手坑", store.ActiveListName);
			Assert.True(store.ContainsCard(90010007, "泛用手坑"));

			// 从磁盘重新加载验证持久化完整性
			var reloaded = new CardBookmarkStore(tempDir);
			Assert.Equal(2, reloaded.GetListSummaries().Count);
			Assert.Equal("泛用手坑", reloaded.ActiveListName);
			Assert.True(reloaded.ContainsCard(90010001, CardBookmarkStore.DefaultListName));
			Assert.True(reloaded.ContainsCard(90010007, "泛用手坑"));
			Assert.Equal(2, reloaded.GetListsContaining(90010007).Count + reloaded.GetListsContaining(90010001).Count);

			(bool delOk, _) = reloaded.DeleteList("泛用手坑");
			Assert.True(delOk);
			Assert.Single(reloaded.GetListSummaries());
		}
		finally
		{
			try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void P1RelatedCardsEngineFindsAltArtMentionsSetcodesAndLuaRefs()
	{
		// 构造包含双向「卡名」点名与系列字段的纯原创测试卡池
		var cards = new List<NamedCard>
		{
			new(90020001, 1, 0, 0x0000_0000_0000_00AA, (int)(CardType.Monster | CardType.Effect), 4, 0, 0, (int)CardRace.SpellCaster, (int)CardAttribute.Light, 1800, 1200, 0, "星咏引路人", "召唤成功时检索1张「星咏回响」。"),
			new(90020002, 1, 90020001, 0x0000_0000_0000_00AA, (int)(CardType.Monster | CardType.Effect), 4, 0, 0, (int)CardRace.SpellCaster, (int)CardAttribute.Light, 1800, 1200, 0, "星咏引路人", "异画版本。"),
			new(90020003, 1, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0, 0, "星咏回响", "把墓地1只「星咏引路人」加入手卡。"),
			new(90020004, 1, 0, 0x0000_0000_0000_00AA, (int)(CardType.Trap), 0, 0, 0, 0, 0, 0, 0, 0, "星咏屏障", "同系列防御陷阱。"),
			new(90020005, 1, 0, 0x0000_0000_0000_00FF, (int)(CardType.Monster | CardType.Normal), 4, 0, 0, (int)CardRace.Warrior, (int)CardAttribute.Earth, 1500, 1500, 0, "无关路人甲", "毫无关联。"),
		};
		var repo = new InMemoryNamedCardRepository(cards);
		var engine = new RelatedCardsEngine(repo);

		IReadOnlyList<RelatedCardEntry> related = engine.FindRelatedCards(90020001);
		Assert.Equal(3, related.Count);
		Assert.Equal(90020003, related[0].Card.Id); // 双向点名（90+85=175）应排第一
		Assert.Equal("双向关联", related[0].Reason);
		Assert.Contains(related, static r => r.Card.Id == 90020002 && r.Reason == "异画同名");
		Assert.Contains(related, static r => r.Card.Id == 90020004 && r.Reason == "同子系列");
		Assert.DoesNotContain(related, static r => r.Card.Id == 90020005);

		// 验证 Lua 脚本解析器能精准抽取 aux.AddCodeList 与 IsSetCard
		var luaCodes = new HashSet<int>();
		var luaSetcodes = new HashSet<int>();
		RelatedCardsEngine.ExtractLuaReferences("""
			aux.AddCodeList(c, 90020001, 90020003)
			function s.filter(c) return c:IsSetCard(0x10aa) and c:IsCode(90020004) end
			""", luaCodes, luaSetcodes);
		Assert.Contains(90020001, luaCodes);
		Assert.Contains(90020003, luaCodes);
		Assert.Contains(90020004, luaCodes);
		Assert.Contains(0x10aa, luaSetcodes);
	}

	[Fact]
	public void P1DeckAnalyticsComputesExactHypergeometricAndBatchWorkspaceOps()
	{
		// 精确超几何分布检验：40卡投入3张，抽5张>=1概率 = 1 - C(37,5)/C(40,5) ≈ 33.75736%
		double p5 = DeckAnalyticsService.HypergeometricAtLeast(40, 3, 5, 1);
		double p6 = DeckAnalyticsService.HypergeometricAtLeast(40, 3, 6, 1);
		Assert.InRange(p5, 0.3375, 0.3377);
		Assert.InRange(p6, 0.3942, 0.3944);

		CustomGroupOdds groupOdds = DeckAnalyticsService.ComputeCustomGroupOdds(40, 12);
		Assert.InRange(groupOdds.Prob5AtLeast1, 0.84, 0.86);
		Assert.Equal(1.0, groupOdds.Prob5AtLeast1 + groupOdds.Prob5Zero, precision: 10);

		(INamedCardRepository named, ICardRepository baseRepo, SetcodeCatalog setcodes, BanlistCatalog banlists, _) = CreateSampleEnvironment();
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_P1WsTest_" + Guid.NewGuid().ToString("N"));
		try
		{
			using var mount = new ExternalDataMount(explicitRoot: null, allowAutoDetect: false, tempWorkRoot: Path.Combine(tempDir, "work"));
			var ws = new DeckWorkspaceService(Path.Combine(tempDir, "decks"), mount, named, baseRepo, banlists);

			DeckEditSession d1 = ws.CreateNewDeck("Alpha", "", BanlistCatalog.UnrestrictedId);
			d1.TryAddCard(90010001, DeckZoneKind.Main);
			d1.TryAddCard(90010001, DeckZoneKind.Main);
			d1.TryAddCard(90010006, DeckZoneKind.Main);
			d1.TryAddCard(90010004, DeckZoneKind.Extra);
			Assert.True(d1.TogglePickupCard(90010001).Success);
			Assert.True(d1.IsPickupCard(90010001));
			ws.SaveSession(d1);

			DeckEditSession d2 = ws.CreateNewDeck("Beta", "", BanlistCatalog.UnrestrictedId);
			ws.SaveSession(d2);

			DeckAnalyticsReport report = DeckAnalyticsService.AnalyzeDeck(d1, named, setcodes);
			Assert.Equal(3, report.Breakdown.MainTotal);
			Assert.Equal(1, report.Breakdown.ExtraLink);
			Assert.Equal(2, report.MainCardOdds.Count);
			Assert.NotEmpty(report.TopArchetypes);

			DeckPreviewData? preview = ws.QuickLoadDeckPreview(d1.DeckId);
			Assert.NotNull(preview);
			Assert.Equal(3, preview!.Main.Length);
			Assert.Contains(90010001, preview.PickupCodes);

			// 批量移动分组 & 批量删除
			(int moved, int moveFailed, _) = ws.BatchMoveLocalDecksToGroup([d1.DeckId, d2.DeckId], "竞技");
			Assert.Equal(2, moved);
			Assert.Equal(0, moveFailed);
			Assert.Contains("竞技", ws.ListLocalGroups());

			IReadOnlyList<DeckListItem> afterMove = ws.ListAllDecks().Where(static d => d.IsEditable).ToArray();
			Assert.Equal(2, afterMove.Count);
			Assert.All(afterMove, static d => Assert.Equal("竞技", d.Group));

			(int deleted, int delFailed, _) = ws.BatchDeleteLocalDecks(afterMove.Select(static d => d.Id));
			Assert.Equal(2, deleted);
			Assert.Equal(0, delFailed);
		}
		finally
		{
			try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public async Task P1SolitairePlayableHandTestStartsWithoutShuffleAndReachesMain1()
	{
		await using var svc = new DuelBackendService(allowAutoDetectExternal: false);
		// 构造确定性 40 张原创卡组（前 5 张为特定卡，开启 NoShuffleDeck 应按序入手）
		var main = new List<int>(40)
		{
			OriginalStarlightPack.AriaAceCode,
			90000109,
			90000110,
			90000103,
			90000104,
		};
		while (main.Count < 40)
			main.Add(90000105);

		var inlineDeck = new YdkDeckData("单人试手卡组", main, [], [], []);
		await svc.StartDuelAsync(new StartDuelRequest(
			PlayerName: "玩家",
			SolitaireHandTest: true,
			NoShuffleDeck: true,
			StartHand: 5,
			StartLp: 8000,
			SolitaireGoFirst: true,
			InlinePlayerDeck: inlineDeck));

		Assert.True(svc.IsSolitaireHandTest);

		// 等待自动跳过猜拳并进入玩家 Turn 1 Main1 待机询问
		DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(8);
		YGOProSharp.AgentBridge.AgentObservation? obs = null;
		while (DateTime.UtcNow < deadline)
		{
			obs = svc.GetCurrentObservation();
			if (obs is not null &&
				obs.State == YGOProSharp.AgentBridge.AgentSessionState.InDuel &&
				obs.PendingPrompt?.PromptType == "select_idle_cmd")
			{
				break;
			}
			await Task.Delay(40);
		}

		Assert.NotNull(obs);
		Assert.Equal("select_idle_cmd", obs!.PendingPrompt?.PromptType);
		Assert.Equal(5, obs.SelfSide.HandCount);
		Assert.Equal(1, obs.TurnCount);

		await svc.StopDuelAsync();
	}

	[Fact]
	public void P2SideDeckChangeSessionValidatesDeltasMultisetAndDiffBadges()
	{
		(INamedCardRepository named, _, _, _, _) = CreateSampleEnvironment();
		var orig = new YdkDeckData(
			"MatchDeck",
			Main: [90010001, 90010003, 90010005, 90010006],
			Extra: [90010004],
			Side: [90010007, 90010006],
			[]);

		var side = new SideDeckChangeSession(orig, named, duelNumber: 2, timeoutSeconds: 120);
		Assert.True(side.Validate().IsValid);

		// 将主卡组第 1 张（90010003）移至副卡组 -> 主 -1 / 副 +1 -> 必须实时拦截！
		Assert.True(side.TryQuickSwap(DeckZoneKind.Main, 1).Success);
		SideChangeValidation unbalanced = side.Validate();
		Assert.False(unbalanced.IsValid);
		Assert.Equal(-1, unbalanced.MainDelta);
		Assert.Equal(+1, unbalanced.SideDelta);

		// 将副卡组第 0 张（90010007）换入主卡组 -> 恢复 4 / 1 / 2 平衡 -> 校验通过且生成精确 +IN / -OUT 差异！
		Assert.True(side.TryQuickSwap(DeckZoneKind.Side, 0).Success);
		SideChangeValidation balanced = side.Validate();
		Assert.True(balanced.IsValid);
		Assert.Equal(0, balanced.MainDelta);
		Assert.Equal(0, balanced.SideDelta);

		SideChangeDiffSummary diff = side.ComputeDiff();
		Assert.Contains(90010007, diff.SidedInToMainOrExtra);
		Assert.Contains(90010003, diff.SidedOutToSide);
		Assert.Equal(1, diff.MainInExcessByCode[90010007]);
		Assert.Equal(1, diff.SideOutExcessByCode[90010003]);

		// Undo -> ResetToOriginal 验证
		Assert.True(side.Undo());
		Assert.False(side.Validate().IsValid);
		Assert.True(side.Redo());
		Assert.True(side.Validate().IsValid);
		side.ResetToOriginal();
		Assert.Empty(side.ComputeDiff().SidedInToMainOrExtra);
		Assert.True(side.Validate().IsValid);
	}

	[Fact]
	public void P2DeckCosmeticsCatalogPersistsPerDeckAppearance()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_CosmTest_" + Guid.NewGuid().ToString("N"));
		try
		{
			var catalog = new DeckCosmeticsCatalog(mount: null, savesRoot: tempDir);
			Assert.NotEmpty(catalog.Cases);
			Assert.NotEmpty(catalog.Protectors);
			Assert.NotEmpty(catalog.Fields);
			Assert.NotEmpty(catalog.Mates);

			var meta = new DeckExtendedMetadata
			{
				PickupCodes = [90010001, 90010004],
				CaseId = 1002,
				ProtectorId = 2003,
				FieldId = 3003,
				MateId = 4001,
			};
			catalog.SaveDeckAppearance("local:my_deck", meta);

			var reloaded = new DeckCosmeticsCatalog(mount: null, savesRoot: tempDir);
			DeckCustomAppearanceOverride ov = reloaded.GetDeckOverride("local:my_deck");
			Assert.Equal("#E9C46A", ov.AccentHex);
		}
		finally
		{
			try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Theory]
	[InlineData("native")]
	[InlineData("edo")]
	[InlineData("kcg")]
	public async Task P2MatchBo3EntersChangeSideAfterGame1AndResumesGame2AfterSwap(string engine)
	{
		await using var svc = new DuelBackendService(allowAutoDetectExternal: false);
		var main = Enumerable.Repeat(OriginalStarlightPack.AriaAceCode, 20)
			.Concat(Enumerable.Repeat(90000103, 20))
			.ToList();
		var side = Enumerable.Repeat(90000105, 5).ToList();
		var matchDeck = new YdkDeckData("Match原创测试", main, [], side, []);

		await svc.StartDuelAsync(new StartDuelRequest(
			PlayerName: "决斗者",
			OcgEngine: engine,
			IsMatch: true,
			InlinePlayerDeck: matchDeck));

		Assert.True(svc.IsActiveDuelMatch);

		// 等待进入 Game 1（猜拳/先后攻或对局内），随后投降第 1 局触发 Match 局间换副卡组 (GameState.Side)
		DateTime g1Deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
		while (DateTime.UtcNow < g1Deadline)
		{
			YGOProSharp.AgentBridge.AgentObservation? obs = svc.GetCurrentObservation();
			if (obs?.PendingPrompt is { PromptType: "rock_paper_scissors" or "select_turn_order" } pre)
			{
				await svc.SubmitPromptResponseAsync(pre.PromptId, 0);
			}
			else if (obs is { State: YGOProSharp.AgentBridge.AgentSessionState.InDuel, TurnCount: >= 1 })
			{
				svc.Surrender();
				break;
			}
			await Task.Delay(40);
		}

		// 等待后端发出 side_decking_started 并进入 SideDecking 状态
		bool sawSideEvent = false;
		DateTime sideDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
		while (DateTime.UtcNow < sideDeadline)
		{
			while (svc.TryDequeueEvent(out BackendOutboundEvent? ev))
			{
				if (ev?.EventType == "side_decking_started")
					sawSideEvent = true;
			}
			YGOProSharp.AgentBridge.AgentObservation? obs = svc.GetCurrentObservation();
			if (sawSideEvent && obs?.State == YGOProSharp.AgentBridge.AgentSessionState.SideDecking)
				break;
			await Task.Delay(40);
		}

		Assert.True(sawSideEvent, "Match 第 1 局结束后应发出 side_decking_started 事件。");
		SideDeckChangeSession? sideSession = svc.CreateActiveSideDeckSession();
		Assert.NotNull(sideSession);
		Assert.Equal(2, sideSession!.DuelNumber);

		// 实际互换 1 张主卡组与副卡组卡，提交换备并验证进入 Game 2
		Assert.True(sideSession.TryQuickSwap(DeckZoneKind.Main, 0).Success);
		Assert.True(sideSession.TryQuickSwap(DeckZoneKind.Side, 0).Success);
		Assert.True(sideSession.Validate().IsValid);

		(bool submitOk, string submitMsg) = svc.SubmitSideDeckChange(sideSession.ToYdkDeckData());
		Assert.True(submitOk, submitMsg);

		// 等待 Game 2 重新进入 InDuel（选先后攻或直接开局）
		bool enteredGame2 = false;
		DateTime g2Deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
		while (DateTime.UtcNow < g2Deadline)
		{
			YGOProSharp.AgentBridge.AgentObservation? obs = svc.GetCurrentObservation();
			if (obs?.State == YGOProSharp.AgentBridge.AgentSessionState.InDuel)
			{
				enteredGame2 = true;
				break;
			}
			await Task.Delay(40);
		}
		Assert.True(enteredGame2, "提交合法换备后应顺利进入 Match 第 2 局。");

		await svc.StopDuelAsync();
	}

	[Fact]
	public void BanlistCatalog_ParsesGenesysPointsFromLflistAndSupportsAliasLookup()
	{
		const string lfText = """
			!2026.1 OCG
			90000101 1 -- Limited
			!2026.1 Genesys
			$credit
			90000101 12 -- Original Starlight Ace
			90000201 25 -- Original Ego Core
			""";

		BanlistCatalog catalog = BanlistCatalog.FromText(lfText);
		Assert.True(catalog.TryGetGenesysPoints(90000101, 0, out int pts1));
		Assert.Equal(12, pts1);

		// Alt-art alias fallback inherits primary card's Genesys point value
		Assert.True(catalog.TryGetGenesysPoints(90009999, 90000201, out int pts2));
		Assert.Equal(25, pts2);

		Assert.False(catalog.TryGetGenesysPoints(90000999, 0, out int ptsNone));
		Assert.Equal(0, ptsNone);
	}

	[Fact]
	public void CardRarityStore_PersistsAndTogglesAllFourFoilTiersCleanly()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_RarityTest_" + Guid.NewGuid().ToString("N"));
		try
		{
			string savePath = Path.Combine(tempDir, "card_rarities.json");
			var store = new CardRarityStore(savePath);

			Assert.Equal(CardFoilRarity.Normal, store.GetRarity(90000101));

			// Toggle through R / UR / GR / MR and verify mutual exclusivity & toggle-off to Normal
			Assert.Equal(CardFoilRarity.Shine, store.ToggleRarity(90000101, CardFoilRarity.Shine));
			Assert.Equal(CardFoilRarity.Royal, store.ToggleRarity(90000101, CardFoilRarity.Royal));
			Assert.Equal(CardFoilRarity.Normal, store.ToggleRarity(90000101, CardFoilRarity.Royal));

			Assert.Equal(CardFoilRarity.Gold, store.ToggleRarity(90000102, CardFoilRarity.Gold));
			Assert.Equal(CardFoilRarity.Millennium, store.ToggleRarity(90000103, CardFoilRarity.Millennium));
			Assert.Equal(CardFoilRarity.Shine, store.ToggleRarity(90000104, CardFoilRarity.Shine));
			Assert.Equal(CardFoilRarity.Royal, store.ToggleRarity(90000105, CardFoilRarity.Royal));

			// Reload from disk and verify lossless round-trip
			var reloaded = new CardRarityStore(savePath);
			Assert.Equal(CardFoilRarity.Normal, reloaded.GetRarity(90000101));
			Assert.Equal(CardFoilRarity.Gold, reloaded.GetRarity(90000102));
			Assert.Equal(CardFoilRarity.Millennium, reloaded.GetRarity(90000103));
			Assert.Equal(CardFoilRarity.Shine, reloaded.GetRarity(90000104));
			Assert.Equal(CardFoilRarity.Royal, reloaded.GetRarity(90000105));
		}
		finally
		{
			try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}
}
