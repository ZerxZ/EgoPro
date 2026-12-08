using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;
using EraScript.Diagnostics;
using EraScript.Parsing;
using EraScript.Semantics;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class EraScriptOpenWorldAndModApiTests
{
	private static string ResolveRepoRoot()
	{
		string? cur = AppContext.BaseDirectory;
		for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
		{
			if (File.Exists(Path.Combine(cur, "EgoPro.csproj")))
				return cur;
			cur = Directory.GetParent(cur)?.FullName;
		}
		return Directory.GetCurrentDirectory();
	}

	[Fact]
	public void EraGameContentRegistry_LoadsAllShippedErcFiles_WithZeroErrors()
	{
		string repoRoot = ResolveRepoRoot();
		string dataDir = Path.Combine(repoRoot, "data");
		Assert.True(Directory.Exists(dataDir), $"data directory missing: {dataDir}");

		EraGameContentSnapshot snap = EraGameContentRegistry.LoadFromDirectories([dataDir]);

		Assert.True(snap.Diagnostics.Count == 0, string.Join("\n", snap.Diagnostics.Take(8)));
		Assert.NotNull(snap.Project);
		Assert.Equal("egopro_starlight", snap.Project!.Id);

		// Cards & Starter Decks authored in data/cards/starlight_and_ego.erc
		Assert.Equal(25, snap.Cards.Count);
		Assert.All(snap.Cards, c => Assert.Equal(EraGender.Genderless, c.Gender));
		Assert.Equal(3, snap.StarterDecks.Count);
		Assert.Contains(snap.StarterDecks, d => d.Id == "builtin:ego_resonance" && d.MainCardCodes.Count == 40);

		// Multi-City Open World Free Node Graph authored in data/world/open_world.erc (3 cities · 28+ district nodes — zero 3×3 cap!)
		Assert.True(snap.Cities.Count >= 3);
		Assert.Contains(snap.Cities, c => c.CityId == "city_starlight");
		Assert.Contains(snap.Cities, c => c.CityId == "city_aurora_port");
		Assert.Contains(snap.Cities, c => c.CityId == "city_sky_citadel");
		Assert.True(snap.Districts.Count >= 28);
		Assert.True(snap.Districts.Count(d => d.CityId == "city_starlight") >= 10);
		Assert.True(snap.Rooms.Count >= 80);

		// Characters & Card Spirits authored in data/characters/cast.erc
		Assert.True(snap.Characters.Count >= 13);
		Assert.Contains(snap.Characters, ch => ch.Id == "aria" && ch.Talents is { Count: >= 3 });
		Assert.Contains(snap.Characters, ch => ch.Id == "marina" && ch.HomeCityId == "city_aurora_port");
		Assert.Contains(snap.Characters, ch => ch.Id == "celestia" && ch.HomeCityId == "city_sky_citadel");
		Assert.All(snap.Characters.Where(static c => c.IsCardSpirit), sp => Assert.Equal(EraGender.Genderless, sp.Gender));
	}

	[Fact]
	public void EraGameContentRegistry_ModOverride_AndStudioWorldErcRoundTrip_Succeed()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_erc_mod_{Guid.NewGuid():N}");
		string baseDir = Path.Combine(tempDir, "base_data");
		string modDir = Path.Combine(tempDir, "mod_data");
		Directory.CreateDirectory(baseDir);
		Directory.CreateDirectory(modDir);

		try
		{
			string repoData = Path.Combine(ResolveRepoRoot(), "data");
			File.WriteAllText(Path.Combine(modDir, "mod_override.erc"), """
				city("city_nebula")
					set_name("星云边境城")
					set_subtitle("由外部 Mod 扩展的第四开放都市")
					set_region("外域星云带")
					set_accent("#F472B6")
					set_travel_minutes(50)
					set_order(3)
					set_desc("Mod 追加的全新开放世界城市。")

				district("dist_nebula_core")
					set_city("city_nebula")
					set_name("星云核心枢纽")
					set_subtitle("Mod 中心片区")
					set_accent("#F472B6")
					set_background("dist_observatory")
					set_grid_x(1)
					set_grid_y(1)
					set_entry_room("nebula_hub")

				room("nebula_hub")
					set_district("dist_nebula_core")
					set_name("星云决斗枢纽")
					set_desc("Mod 扩展城市主大厅。")
					set_grid_x(1)
					set_grid_y(1)
					set_marker("D")
					set_can_sleep(true)
					set_has_shop(true)
					set_is_transit_hub(true)
				""");

			EraGameContentSnapshot merged = EraGameContentRegistry.LoadFromDirectories([repoData, modDir]);
			Assert.Empty(merged.Diagnostics);
			Assert.Contains(merged.Cities, c => c.CityId == "city_nebula" && c.Name == "星云边境城");

			// Round-trip FormatWorldErc -> Parse back (Studio Map Editor persistence!)
			string serialized = EraGameContentRegistry.FormatWorldErc(merged.Cities, merged.Districts, merged.Rooms);
			EraGameContentSnapshot reparsed = EraGameContentRegistry.LoadFromSource(serialized, "roundtrip_world.erc");
			Assert.Empty(reparsed.Diagnostics);
			Assert.Equal(merged.Cities.Count, reparsed.Cities.Count);
			Assert.Equal(merged.Districts.Count, reparsed.Districts.Count);
			Assert.Equal(merged.Rooms.Count, reparsed.Rooms.Count);
			var nebulaRoom = Assert.Single(reparsed.Rooms, r => r.RoomId == "nebula_hub");
			Assert.True(nebulaRoom.CanSleep && nebulaRoom.HasShop && nebulaRoom.IsTransitHub);
		}
		finally
		{
			if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void EraWorldScriptEngine_RunsShippedStoryErs_AndMultiCityTravelHooks()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_ow_script_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			string repoRoot = ResolveRepoRoot();
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromDirectories([Path.Combine(repoRoot, "data")]);
			var namedCards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedCards, (_, _) => "");
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile("测试玩家", EraGender.Male),
				seed: 202607,
				initialContent: content);

			string storyScript = Path.Combine(repoRoot, "scripts", "world_story.ers");
			Assert.True(File.Exists(storyScript));
			world.AttachWorldScripts([storyScript]);
			Assert.Equal("", world.WorldScriptEngine!.LastError);
			Assert.True(((IEraWorldScriptHost)world).HasFlag("intro_welcomed"));

			// Travel to City 2 (极光港城) -> fires on_enter_city("city_aurora_port") in EraScript!
			int repBefore = shop.GetEconomySummary().Reputation;
			ExplorationActionOutcome toAurora = world.TravelToCityTyped("city_aurora_port");
			Assert.True(toAurora.Success, toAurora.Message);
			Assert.Equal("city_aurora_port", toAurora.Snapshot.CurrentCityId);
			Assert.Equal("极光港城", toAurora.Snapshot.CurrentCityName);
			Assert.True(((IEraWorldScriptHost)world).HasFlag("visited_aurora_port"));
			Assert.Equal(repBefore + 4, shop.GetEconomySummary().Reputation);
			Assert.Equal(3, toAurora.Snapshot.Cities!.Count);
			Assert.True(toAurora.Snapshot.AllCityTransitDistricts!.Count >= 28); // 10 in Starlight + 9 Aurora + 9 Sky Citadel!

			// Verify Mod script can dynamically register a new city + node + edge via Roslyn [EraModule]
			var (modOk, modErr) = world.WorldScriptEngine.ExecuteSource("""
				export function mod_boot() {
					World.register_city_node("city_mod_sky", "云端模组城", "动态注册测试", "Mod区", "#F472B6", 25, 0.16, 0.78, "由 .ers 动态注册")
					World.connect_cities("city_starlight", "city_mod_sky")
					World.register_district_node("dist_mod_node_11", "city_starlight", "第十一拓展节点", "突破九宫格限制", "#4ADEB8", 0.91, 0.14, "")
					World.connect_districts("dist_star_spire", "dist_mod_node_11")
					Chara.add_favor("aria", 15)
					Story.narrate("Mod 脚本成功注入动态城市、自由节点与连线！")
				}
				""", "mod_test.ers");
			Assert.True(modOk, modErr);
			Assert.True(world.WorldScriptEngine.TryInvokeHook("mod_boot"));
			Assert.NotNull(world.OpenWorld.FindCity("city_mod_sky"));
			Assert.NotNull(world.OpenWorld.FindDistrict("dist_mod_node_11"));
			Assert.True(world.OpenWorld.GetDistrictsInCity("city_starlight").Count >= 11);
		}
		finally
		{
			if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void ShippedKojoErkFile_ParsesCleanly_WithZeroErrors()
	{
		string kojoPath = Path.Combine(ResolveRepoRoot(), "scripts", "kojo", "starlight_world.erk");
		Assert.True(File.Exists(kojoPath));
		string src = File.ReadAllText(kojoPath);
		var (ast, diags) = EraParser.Parse(src, kojoPath, HostTypeCatalog.CreateStandalone());
		Assert.NotNull(ast);
		Assert.DoesNotContain(diags, d => d.Severity == DiagnosticSeverity.Error);
	}

	[Fact]
	public void ShippedActionsAndStorytellersErc_And_RuntimeEraScriptRegistration_WorkEndToEnd()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_erc_cmd_st_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);
		try
		{
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromDirectories([Path.Combine(repoRoot, "data")]);
			Assert.Empty(content.Diagnostics);
			Assert.True(content.CommandCategories.Count >= 5);
			Assert.True(content.Commands.Count >= 10);
			Assert.True(content.Storytellers.Count >= 4);
			Assert.True(content.IncidentTemplates.Count >= 6);

			var namedCards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedCards, (_, _) => "");
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile("玩家", EraGender.Male),
				seed: 202607,
				initialContent: content);

			string storyScript = Path.Combine(repoRoot, "scripts", "world_story.ers");
			world.AttachWorldScripts([storyScript]);
			Assert.Equal("", world.WorldScriptEngine!.LastError);

			// All 5 shipped categories should now be populated to full 3×5 = 15 spacious SLG buttons!
			ExplorationUiSnapshot snap = world.GetExplorationSnapshot();
			Assert.Equal(5, snap.CommandCategories!.Count);
			foreach (CommandCategorySnapshot cat in snap.CommandCategories)
				Assert.Equal(15, cat.Commands.Count);

			// Executing EraScript-registered button [601] 星轨占卜 calls on_cmd_star_fortune in scripts/world_story.ers (+45 DP)
			int dpBefore = shop.GetEconomySummary().Coins;
			ExplorationActionOutcome fortuneOut = world.ExecuteCommandByCode(601);
			Assert.True(fortuneOut.Success, fortuneOut.Message);
			Assert.Equal(dpBefore + 45, shop.GetEconomySummary().Coins);

			// Executing EraScript-registered button [605] VN 剧情剧场 returns OpenPanelKey == "vn_theater"
			ExplorationActionOutcome vnOut = world.ExecuteCommandByCode(605);
			Assert.True(vnOut.Success, vnOut.Message);
			Assert.Equal("vn_theater", vnOut.OpenPanelKey);

			// Dynamic Mod .ers registration of custom button category, custom command, custom storyteller & custom incident template!
			var (modOk, modErr) = world.WorldScriptEngine.ExecuteSource("""
				export function mod_register_ext() {
					World.register_command_category("mod_extra", "模组扩展", "sparkles", "#F472B6", 90)
					World.register_command(777, "mod_extra", "星海祈愿", "测试按钮", "sparkles", "#38E1FF", "on_mod_wish", false, false, false, 0, 0, true)
					Story.register_storyteller("mod_aurora", "极光导演·模组", "极光", "测试自定义叙事导演", "#A78BFA", 12, 3, 20, 30, 20, 10, 10, 10)
					Story.set_storyteller("mod_aurora")
					Story.register_incident_template("mod_inc_meteor", "drop_pod", "模组流星空投", "流星空投", "来自 EraScript 的测试事件。", "#38E1FF", 180, 12, false, "立即接收", "")
					Story.push_incident("mod_inc_meteor")
				}
				export function on_mod_wish(room_id: string, target_id: string) {
					World.add_dp(88, "模组星海祈愿")
					Story.narrate("模组自定义按钮执行成功！")
				}
				""", "mod_cmd_st_test.ers");
			Assert.True(modOk, modErr);
			Assert.True(world.WorldScriptEngine.TryInvokeHook("mod_register_ext"));

			ExplorationUiSnapshot afterMod = world.GetExplorationSnapshot();
			Assert.Contains(afterMod.CommandCategories!, c => c.Key == "mod_extra" && c.Commands.Any(b => b.Code == 777));
			Assert.Equal("mod_aurora", afterMod.StorytellerId);
			Assert.Contains(afterMod.Incidents, i => i.Title == "模组流星空投");

			int dpBeforeWish = shop.GetEconomySummary().Coins;
			ExplorationActionOutcome wishOut = world.ExecuteCommandByCode(777);
			Assert.True(wishOut.Success, wishOut.Message);
			Assert.Equal(dpBeforeWish + 88, shop.GetEconomySummary().Coins);
		}
		finally
		{
			if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
		}
	}
}
