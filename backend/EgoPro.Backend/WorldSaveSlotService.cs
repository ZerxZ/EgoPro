using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>
/// World progression mode inspired by eraOCG2's <c>@EVENTFIRST</c> mode picker:
/// <list type="bullet">
///   <item><see cref="Story"/>: 故事模式 — 循序渐进解锁卡灵、街区委托、卡店升星与星轨迷宫塔；</item>
///   <item><see cref="Free"/>: 自由模式 — 开局即解锁全部卡灵与高额启动资金，全要素自由探索。</item>
/// </list>
/// </summary>
public enum EraWorldGameMode
{
	Story = 0,
	Free = 1,
}

public sealed record WorldStarterDeckPreset(
	string Id,
	string Title,
	string ShortTag,
	string Description,
	int BonusStartDp,
	string AccentHex);

public sealed record WorldNewGameOptions(
	EraWorldGameMode GameMode = EraWorldGameMode.Story,
	string PlayerName = EraGenderRules.DefaultPlayerName,
	EraGender PlayerGender = EraGenderRules.DefaultPlayerGender,
	string StarterDeckId = "builtin:ego_resonance",
	string StarterDeckDisplayName = "Ego · 自我共鸣",
	bool AutoGenericKojo = true,
	bool SafeStreamMode = true,
	int TargetSaveSlot = 1);

public sealed record WorldSaveSlotMeta(
	int SlotId,
	bool IsAutoSlot,
	bool Exists,
	string Label,
	string SavedAtText,
	string PlayerName,
	string PlayerGenderLabel,
	EraWorldGameMode GameMode,
	string GameModeLabel,
	int Day,
	string Weekday,
	string ClockText,
	string LocationLabel,
	int DpCoins,
	int Reputation,
	int DuelsWon,
	int UnlockedSpiritCount,
	int TotalSpiritCount,
	string StarterDeckId,
	string StarterDeckName,
	int TowerBestFloor,
	bool IsActiveSlot,
	string Note = "");

public sealed record WorldSaveSlotCatalog(
	IReadOnlyList<WorldSaveSlotMeta> ManualSlots,
	IReadOnlyList<WorldSaveSlotMeta> AutoSlots,
	WorldSaveSlotMeta? LatestSlot,
	int ActiveSlotId,
	bool HasAnySave);

public sealed record WorldSaveActionResult(
	bool Success,
	string Message,
	WorldSaveSlotMeta? SlotMeta,
	WorldSaveSlotCatalog Catalog,
	string AppliedDeckId = "",
	bool AppliedSafeStreamMode = true);

public sealed class WorldSaveSlotBundle
{
	public int SchemaVersion { get; set; } = 1;
	public int SlotId { get; set; }
	public bool IsAutoSlot { get; set; }
	public string SavedAtIso { get; set; } = "";
	public string SavedAtText { get; set; } = "";
	public string Note { get; set; } = "";
	public string PlayerName { get; set; } = EraGenderRules.DefaultPlayerName;
	public EraGender PlayerGender { get; set; } = EraGenderRules.DefaultPlayerGender;
	public string SelectedPlayerDeckId { get; set; } = "builtin:ego_resonance";
	public string SelectedPlayerDeckName { get; set; } = "Ego · 自我共鸣";
	public EraWorldGameMode GameMode { get; set; } = EraWorldGameMode.Story;
	public bool AutoGenericKojo { get; set; } = true;
	public bool SafeStreamMode { get; set; } = true;
	public EraRpgSaveData WorldState { get; set; } = new();
	public PlayerCardShopSaveData ShopState { get; set; } = new();
	public RoguelikeDungeonSaveData DungeonState { get; set; } = new();
}

/// <summary>
/// Pure C# 14 / .NET 10 multi-slot Save/Load &amp; New Game orchestrator modeled directly on
/// <c>eraOCG2</c>'s <c>TITLE.ERB</c> (<c>@TITLE_LOADGAME</c> / <c>@TITLE_SAVEGAME</c> / <c>@SYSTEM_AUTOSAVE</c>)
/// and <c>SYSTEM.ERB</c> (<c>@EVENTFIRST</c>):
/// <list type="bullet">
///   <item>10 Manual Slots (<c>1..10</c>) + Latest Auto-Save (<c>#99</c>) + 5 Rolling Auto-Save Slots (<c>51..55</c>);</item>
///   <item>Atomically snapshots &amp; restores Exploration World + Card Shop + Roguelike Dungeon + Player Profile + Deck;</item>
///   <item>Zero Godot dependencies; 100% original starter deck presets.</item>
/// </list>
/// </summary>
public sealed class WorldSaveSlotService
{
	public const int SlotsPerPage = 10;
	public const int ManualPageCount = 10;
	public const int ManualSlotCount = ManualPageCount * SlotsPerPage; // 100 Manual Slots across 10 pages (01..100)
	public const int AutoSlotBase = 901;
	public const int AutoRollingSlotCount = 9; // A01..A09 + Latest Auto (#999) = 10 full auto slots
	public const int LatestAutoSlotId = 999;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly WorldStarterDeckPreset s_customByodDeckPreset = new(
		Id: "custom",
		Title: "沿用当前主战卡组（自由构筑）",
		ShortTag: "自由 BYOD",
		Description: "保留你在大厅/卡组编辑器中选定的任意本地或外挂 BYOD 主战卡组踏入星辉城（不额外领取新手卡组补贴）。",
		BonusStartDp: 0,
		AccentHex: "#4ADEB8");

	private readonly object _sync = new();
	private readonly string _slotsDir;
	private readonly EraRpgWorldService _world;
	private readonly PlayerCardShopService _cardShop;
	private readonly RoguelikeDungeonService _dungeon;
	private readonly Func<EraPlayerProfile> _getPlayerProfile;
	private readonly Action<string, EraGender> _setPlayerProfile;
	private readonly Func<string> _getSelectedDeckId;
	private readonly Action<string> _setSelectedDeckId;
	private readonly Func<string, IReadOnlyList<int>?>? _resolveDeckCardCodes;
	private int _activeSlotId = 1;
	private int _rollingAutoCursor;
	private string _selectedDeckName = "Ego · 自我共鸣";
	private bool _safeStreamMode = true;

	public bool SafeStreamMode
	{
		get { lock (_sync) return _safeStreamMode; }
	}

	public void SetSafeStreamMode(bool enabled)
	{
		lock (_sync) _safeStreamMode = enabled;
	}

	public WorldSaveSlotService(
		string savesRootDir,
		EraRpgWorldService world,
		PlayerCardShopService cardShop,
		RoguelikeDungeonService dungeon,
		Func<EraPlayerProfile> getPlayerProfile,
		Action<string, EraGender> setPlayerProfile,
		Func<string> getSelectedDeckId,
		Action<string> setSelectedDeckId,
		Func<string, IReadOnlyList<int>?>? resolveDeckCardCodes = null)
	{
		_slotsDir = Path.Combine(savesRootDir, "world_slots");
		_world = world;
		_cardShop = cardShop;
		_dungeon = dungeon;
		_getPlayerProfile = getPlayerProfile;
		_setPlayerProfile = setPlayerProfile;
		_getSelectedDeckId = getSelectedDeckId;
		_setSelectedDeckId = setSelectedDeckId;
		_resolveDeckCardCodes = resolveDeckCardCodes;

		_world.OnAutoSaveRequested = reason => PerformAutoSave(reason);
		EnsureLegacyWorldMigrated();
	}

	public static IReadOnlyList<WorldStarterDeckPreset> StarterDeckPresets
	{
		get
		{
			EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
			var list = new List<WorldStarterDeckPreset>(snap.StarterDecks.Count + 1);
			foreach (EraStarterDeckDef d in snap.StarterDecks)
			{
				list.Add(new WorldStarterDeckPreset(
					Id: d.Id,
					Title: d.Title,
					ShortTag: d.ShortTag,
					Description: d.Description,
					BonusStartDp: d.BonusStartDp,
					AccentHex: d.AccentHex));
			}
			// Always append user's free BYOD deck slot at the end
			list.Add(s_customByodDeckPreset);
			return list;
		}
	}

	public int ActiveSlotId
	{
		get { lock (_sync) return _activeSlotId; }
	}

	public WorldSaveSlotCatalog ListAllSlots()
	{
		lock (_sync)
		{
			return BuildCatalogInternal();
		}
	}

	/// <summary>
	/// Executes the full eraOCG2-style New Game flow: updates player profile &amp; deck, resets World/CardShop/Dungeon,
	/// seeds the chosen starter deck's cards into the player's owned inventory, applies Story vs Free mode rules,
	/// and writes both the chosen manual slot and Auto #999.
	/// </summary>
	public WorldSaveActionResult StartNewGame(WorldNewGameOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			int targetSlot = Math.Clamp(options.TargetSaveSlot, 1, ManualSlotCount);
			string cleanName = string.IsNullOrWhiteSpace(options.PlayerName)
				? EraGenderRules.DefaultPlayerName
				: options.PlayerName.Trim();
			if (cleanName.Length > 16)
				cleanName = cleanName[..16];

			// Resolve starter deck vs current custom deck
			bool useCustom = string.Equals(options.StarterDeckId, "custom", StringComparison.OrdinalIgnoreCase);
			string resolvedDeckId = useCustom
				? (!string.IsNullOrWhiteSpace(_getSelectedDeckId()) ? _getSelectedDeckId() : "builtin:ego_resonance")
				: (string.IsNullOrWhiteSpace(options.StarterDeckId) ? "builtin:ego_resonance" : options.StarterDeckId.Trim());

			WorldStarterDeckPreset? preset = StarterDeckPresets.FirstOrDefault(p =>
				string.Equals(p.Id, options.StarterDeckId, StringComparison.OrdinalIgnoreCase));
			string resolvedDeckName = !string.IsNullOrWhiteSpace(options.StarterDeckDisplayName)
				? options.StarterDeckDisplayName.Trim()
				: (preset?.Title ?? resolvedDeckId);

			int baseCoins = options.GameMode == EraWorldGameMode.Free ? 1200 : 420;
			int startCoins = baseCoins + (preset?.BonusStartDp ?? 0);
			int startRep = options.GameMode == EraWorldGameMode.Free ? 50 : 10;

			// Apply profile, deck, and fresh world/shop/dungeon state atomically
			_setPlayerProfile(cleanName, options.PlayerGender);
			_setSelectedDeckId(resolvedDeckId);
			_selectedDeckName = resolvedDeckName;
			_safeStreamMode = options.SafeStreamMode;
			_activeSlotId = targetSlot;

			_cardShop.ResetForNewGame(startCoins, startRep, $"{cleanName}的星辉卡店");
			IReadOnlyList<int>? starterCards = ResolveStarterDeckCardCodes(resolvedDeckId);
			if (starterCards is { Count: > 0 })
				_cardShop.SeedDeckCardsIntoInventory(starterCards);
			_dungeon.ResetForNewGame();
			_world.ResetForNewGame(options with
			{
				PlayerName = cleanName,
				StarterDeckId = resolvedDeckId,
				StarterDeckDisplayName = resolvedDeckName,
				TargetSaveSlot = targetSlot,
			});

			WorldSaveSlotMeta savedMeta = WriteSlotInternal(targetSlot, isAuto: false, note: options.GameMode == EraWorldGameMode.Free ? "自由模式新开局" : "故事模式新开局");
			WriteSlotInternal(LatestAutoSlotId, isAuto: true, note: "新开局自动存档");

			string modeText = options.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式";
			return new WorldSaveActionResult(
				Success: true,
				Message: $"✦ 已开启「{modeText}」新游戏（存档位 {targetSlot:D2} · 初始资金 {startCoins} DP）！",
				SlotMeta: savedMeta,
				Catalog: BuildCatalogInternal(),
				AppliedDeckId: resolvedDeckId,
				AppliedSafeStreamMode: _safeStreamMode);
		}
	}

	private IReadOnlyList<int>? ResolveStarterDeckCardCodes(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;

		IReadOnlyList<int>? customResolved = _resolveDeckCardCodes?.Invoke(deckId);
		if (customResolved is { Count: > 0 })
			return customResolved;

		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
		EraStarterDeckDef? ercDeck = snap.StarterDecks.FirstOrDefault(d =>
			string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase));
		if (ercDeck is null)
			return null;

		var all = new List<int>(ercDeck.MainCardCodes.Count + ercDeck.ExtraCardCodes.Count + ercDeck.SideCardCodes.Count);
		all.AddRange(ercDeck.MainCardCodes);
		all.AddRange(ercDeck.ExtraCardCodes);
		all.AddRange(ercDeck.SideCardCodes);
		return all;
	}

	public WorldSaveActionResult SaveToSlot(int slotId, bool alsoUpdateAuto99 = true, string note = "")
	{
		if (slotId is < 1 or > ManualSlotCount && slotId != LatestAutoSlotId && (slotId < AutoSlotBase || slotId >= AutoSlotBase + AutoRollingSlotCount))
		{
			lock (_sync)
				return new WorldSaveActionResult(false, $"无效的存档槽位编号：{slotId}", null, BuildCatalogInternal());
		}

		lock (_sync)
		{
			bool isAuto = slotId == LatestAutoSlotId || slotId >= AutoSlotBase;
			if (!isAuto)
				_activeSlotId = slotId;

			WorldSaveSlotMeta meta = WriteSlotInternal(slotId, isAuto, string.IsNullOrWhiteSpace(note) ? (isAuto ? "自动存档" : "手动存档") : note);
			if (!isAuto && alsoUpdateAuto99)
				WriteSlotInternal(LatestAutoSlotId, isAuto: true, note: $"同步自存档位 {slotId:D2}");

			return new WorldSaveActionResult(
				Success: true,
				Message: $"💾 已保存至【{meta.Label}】（第 {meta.Day} 日 {meta.ClockText} · {meta.LocationLabel}）。",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(),
				AppliedDeckId: meta.StarterDeckId,
				AppliedSafeStreamMode: _safeStreamMode);
		}
	}

	public WorldSaveActionResult PerformAutoSave(string reason = "自动存档")
	{
		lock (_sync)
		{
			WorldSaveSlotMeta latest = WriteSlotInternal(LatestAutoSlotId, isAuto: true, note: reason);
			int rollingSlot = AutoSlotBase + (_rollingAutoCursor % AutoRollingSlotCount);
			_rollingAutoCursor = (_rollingAutoCursor + 1) % AutoRollingSlotCount;
			WriteSlotInternal(rollingSlot, isAuto: true, note: reason);

			return new WorldSaveActionResult(
				Success: true,
				Message: $"自动存档已更新（最新自动 & A{rollingSlot - AutoSlotBase + 1:D2}）。",
				SlotMeta: latest,
				Catalog: BuildCatalogInternal(),
				AppliedDeckId: latest.StarterDeckId,
				AppliedSafeStreamMode: _safeStreamMode);
		}
	}

	public WorldSaveActionResult LoadFromSlot(int slotId)
	{
		lock (_sync)
		{
			WorldSaveSlotBundle? bundle = ReadSlotBundleInternal(slotId);
			if (bundle is null)
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 为空或无法读取。", null, BuildCatalogInternal());

			_setPlayerProfile(bundle.PlayerName, bundle.PlayerGender);
			if (!string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckId))
				_setSelectedDeckId(bundle.SelectedPlayerDeckId);
			_selectedDeckName = string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckName) ? bundle.SelectedPlayerDeckId : bundle.SelectedPlayerDeckName;
			_safeStreamMode = bundle.SafeStreamMode;

			_cardShop.ImportSaveData(bundle.ShopState);
			_dungeon.ImportSaveData(bundle.DungeonState);
			_world.ImportSaveData(bundle.WorldState);

			if (slotId is >= 1 and <= ManualSlotCount)
				_activeSlotId = slotId;
			else if (bundle.WorldState.ActiveSaveSlotId is >= 1 and <= ManualSlotCount)
				_activeSlotId = bundle.WorldState.ActiveSaveSlotId;

			WorldSaveSlotMeta meta = BuildMetaFromBundle(bundle);
			return new WorldSaveActionResult(
				Success: true,
				Message: $"▶ 已读取【{meta.Label}】：第 {meta.Day} 日 ({meta.Weekday}) {meta.ClockText} · {meta.LocationLabel}",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(),
				AppliedDeckId: bundle.SelectedPlayerDeckId,
				AppliedSafeStreamMode: bundle.SafeStreamMode);
		}
	}

	public WorldSaveActionResult QuickContinueLatest()
	{
		lock (_sync)
		{
			WorldSaveSlotCatalog cat = BuildCatalogInternal();
			if (cat.LatestSlot is null || !cat.LatestSlot.Exists)
				return new WorldSaveActionResult(false, "当前尚无已保存的世界存档，请先点击「开始新游戏」创建旅程。", null, cat);

			return LoadFromSlot(cat.LatestSlot.SlotId);
		}
	}

	public WorldSaveActionResult DeleteSlot(int slotId)
	{
		lock (_sync)
		{
			string path = GetSlotPath(slotId);
			if (!File.Exists(path))
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 本身为空。", null, BuildCatalogInternal());

			try
			{
				File.Delete(path);
			}
			catch (Exception ex)
			{
				return new WorldSaveActionResult(false, $"删除存档位 #{slotId:D2} 失败：{ex.Message}", null, BuildCatalogInternal());
			}

			return new WorldSaveActionResult(
				Success: true,
				Message: $"🗑 已清空存档位 #{slotId:D2}。",
				SlotMeta: null,
				Catalog: BuildCatalogInternal());
		}
	}

	private void EnsureLegacyWorldMigrated()
	{
		try
		{
			if (!Directory.Exists(_slotsDir))
				Directory.CreateDirectory(_slotsDir);

			// Lossless migration of legacy auto-save files (slot_99.json & slot_51..55.json where IsAutoSlot == true)
			// into dedicated slot_auto_*.json paths so Manual Slots 01..100 have zero ID collisions.
			MigrateLegacyAutoFileIfNeeded(Path.Combine(_slotsDir, "slot_99.json"), GetSlotPath(LatestAutoSlotId), LatestAutoSlotId);
			for (int i = 0; i < 5; i++)
			{
				string legacyRolling = Path.Combine(_slotsDir, $"slot_{51 + i:D2}.json");
				MigrateLegacyAutoFileIfNeeded(legacyRolling, GetSlotPath(AutoSlotBase + i), AutoSlotBase + i);
			}

			bool hasAnySlot = Directory.EnumerateFiles(_slotsDir, "slot_*.json").Any();
			if (!hasAnySlot && _world.HasExistingWorldSaveFile())
			{
				WriteSlotInternal(LatestAutoSlotId, isAuto: true, note: "自动迁移既有星辉城进度");
			}
		}
		catch
		{
		}
	}

	private static void MigrateLegacyAutoFileIfNeeded(string legacyPath, string targetPath, int newSlotId)
	{
		if (!File.Exists(legacyPath) || File.Exists(targetPath))
			return;
		try
		{
			string json = File.ReadAllText(legacyPath);
			WorldSaveSlotBundle? b = JsonSerializer.Deserialize<WorldSaveSlotBundle>(json, s_jsonOptions);
			if (b is null || !b.IsAutoSlot)
				return;
			b.SlotId = newSlotId;
			File.WriteAllText(targetPath, JsonSerializer.Serialize(b, s_jsonOptions));
			File.Delete(legacyPath);
		}
		catch
		{
		}
	}

	private WorldSaveSlotMeta WriteSlotInternal(int slotId, bool isAuto, string note)
	{
		EraPlayerProfile profile = _getPlayerProfile();
		string deckId = _getSelectedDeckId();
		if (string.IsNullOrWhiteSpace(deckId))
			deckId = "builtin:ego_resonance";

		EraRpgSaveData worldData = _world.ExportSaveDataCopy();
		worldData.ActiveSaveSlotId = isAuto ? _activeSlotId : slotId;
		PlayerCardShopSaveData shopData = _cardShop.ExportSaveDataCopy();
		RoguelikeDungeonSaveData dungeonData = _dungeon.ExportSaveDataCopy();
		DateTime now = DateTime.Now;

		var bundle = new WorldSaveSlotBundle
		{
			SchemaVersion = 1,
			SlotId = slotId,
			IsAutoSlot = isAuto,
			SavedAtIso = now.ToString("O"),
			SavedAtText = now.ToString("yyyy-MM-dd HH:mm"),
			Note = note,
			PlayerName = profile.Name,
			PlayerGender = profile.Gender,
			SelectedPlayerDeckId = deckId,
			SelectedPlayerDeckName = string.IsNullOrWhiteSpace(_selectedDeckName) ? deckId : _selectedDeckName,
			GameMode = worldData.GameMode,
			AutoGenericKojo = worldData.AutoGenericKojo,
			SafeStreamMode = _safeStreamMode,
			WorldState = worldData,
			ShopState = shopData,
			DungeonState = dungeonData,
		};

		try
		{
			Directory.CreateDirectory(_slotsDir);
			File.WriteAllText(GetSlotPath(slotId), JsonSerializer.Serialize(bundle, s_jsonOptions));
		}
		catch
		{
		}

		return BuildMetaFromBundle(bundle);
	}

	private WorldSaveSlotCatalog BuildCatalogInternal()
	{
		var manual = new List<WorldSaveSlotMeta>(ManualSlotCount);
		var auto = new List<WorldSaveSlotMeta>(AutoRollingSlotCount + 1);
		WorldSaveSlotMeta? latest = null;
		DateTime latestTime = DateTime.MinValue;

		void TrackLatest(WorldSaveSlotBundle? b, WorldSaveSlotMeta m)
		{
			if (!m.Exists || b is null)
				return;
			DateTime dt = DateTime.TryParse(b.SavedAtIso, out DateTime parsed) ? parsed : DateTime.MinValue;
			if (latest is null || dt > latestTime || (dt == latestTime && m.SlotId == LatestAutoSlotId))
			{
				latest = m;
				latestTime = dt;
			}
		}

		for (int id = 1; id <= ManualSlotCount; id++)
		{
			WorldSaveSlotBundle? b = ReadSlotBundleInternal(id);
			WorldSaveSlotMeta m = b is not null ? BuildMetaFromBundle(b) : BuildEmptyMeta(id, isAuto: false);
			manual.Add(m);
			TrackLatest(b, m);
		}

		// Latest Auto #99 first (just like eraOCG2 TITLE.ERB!)
		WorldSaveSlotBundle? auto99 = ReadSlotBundleInternal(LatestAutoSlotId);
		WorldSaveSlotMeta auto99Meta = auto99 is not null ? BuildMetaFromBundle(auto99) : BuildEmptyMeta(LatestAutoSlotId, isAuto: true);
		auto.Add(auto99Meta);
		TrackLatest(auto99, auto99Meta);

		for (int i = 0; i < AutoRollingSlotCount; i++)
		{
			int id = AutoSlotBase + i;
			WorldSaveSlotBundle? b = ReadSlotBundleInternal(id);
			WorldSaveSlotMeta m = b is not null ? BuildMetaFromBundle(b) : BuildEmptyMeta(id, isAuto: true);
			auto.Add(m);
			TrackLatest(b, m);
		}

		bool hasAny = latest is not null;
		return new WorldSaveSlotCatalog(manual, auto, latest, _activeSlotId, hasAny);
	}

	private WorldSaveSlotBundle? ReadSlotBundleInternal(int slotId)
	{
		string path = GetSlotPath(slotId);
		if (!File.Exists(path))
			return null;
		try
		{
			string json = File.ReadAllText(path);
			return JsonSerializer.Deserialize<WorldSaveSlotBundle>(json, s_jsonOptions);
		}
		catch
		{
			return null;
		}
	}

	private WorldSaveSlotMeta BuildMetaFromBundle(WorldSaveSlotBundle b)
	{
		int day = Math.Max(1, b.WorldState.Day);
		string[] weekdays = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];
		string weekday = weekdays[(day - 1) % weekdays.Length];
		int hh = (b.WorldState.MinuteOfDay / 60) % 24;
		int mm = b.WorldState.MinuteOfDay % 60;
		string clock = $"{hh:D2}:{mm:D2}";

		RpgRoomDef? room = _world.Rooms.FirstOrDefault(r => string.Equals(r.Id, b.WorldState.CurrentRoomId, StringComparison.Ordinal));
		RpgDistrictDef? dist = room is not null
			? _world.Districts.FirstOrDefault(d => string.Equals(d.Id, room.DistrictId, StringComparison.Ordinal))
			: null;
		string loc = dist is not null && room is not null ? $"{dist.Name} · {room.Name}" : "星辉城区 · 星辉决斗大厅";

		int totalSpirits = b.WorldState.Npcs.Count(static n => n.IsCardSpirit);
		int unlockedSpirits = b.WorldState.Npcs.Count(static n => n.IsCardSpirit && n.IsUnlocked);

		return new WorldSaveSlotMeta(
			SlotId: b.SlotId,
			IsAutoSlot: b.IsAutoSlot,
			Exists: true,
			Label: FormatSlotLabel(b.SlotId, b.IsAutoSlot),
			SavedAtText: b.SavedAtText,
			PlayerName: string.IsNullOrWhiteSpace(b.PlayerName) ? EraGenderRules.DefaultPlayerName : b.PlayerName,
			PlayerGenderLabel: b.PlayerGender.ToDisplayName(),
			GameMode: b.GameMode,
			GameModeLabel: b.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
			Day: day,
			Weekday: weekday,
			ClockText: clock,
			LocationLabel: loc,
			DpCoins: b.ShopState.Coins,
			Reputation: b.ShopState.Reputation,
			DuelsWon: b.WorldState.TotalDuelsWon,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: Math.Max(totalSpirits, unlockedSpirits),
			StarterDeckId: b.SelectedPlayerDeckId,
			StarterDeckName: string.IsNullOrWhiteSpace(b.SelectedPlayerDeckName) ? b.SelectedPlayerDeckId : b.SelectedPlayerDeckName,
			TowerBestFloor: b.DungeonState.BestFloorReached,
			IsActiveSlot: b.SlotId == _activeSlotId,
			Note: b.Note);
	}

	private WorldSaveSlotMeta BuildEmptyMeta(int slotId, bool isAuto) => new(
		SlotId: slotId,
		IsAutoSlot: isAuto,
		Exists: false,
		Label: FormatSlotLabel(slotId, isAuto),
		SavedAtText: "----",
		PlayerName: "",
		PlayerGenderLabel: "",
		GameMode: EraWorldGameMode.Story,
		GameModeLabel: "",
		Day: 0,
		Weekday: "",
		ClockText: "",
		LocationLabel: "空存档位",
		DpCoins: 0,
		Reputation: 0,
		DuelsWon: 0,
		UnlockedSpiritCount: 0,
		TotalSpiritCount: 0,
		StarterDeckId: "",
		StarterDeckName: "",
		TowerBestFloor: 0,
		IsActiveSlot: slotId == _activeSlotId,
		Note: "");

	private static string FormatSlotLabel(int slotId, bool isAuto) => slotId switch
	{
		LatestAutoSlotId => "最新自动存档 #AUTO",
		>= AutoSlotBase => $"自动轮转 A{slotId - AutoSlotBase + 1:D2}",
		_ => isAuto ? $"自动存档 #{slotId:D2}" : $"手动存档位 {slotId:D2}",
	};

	private string GetSlotPath(int slotId) => slotId switch
	{
		LatestAutoSlotId => Path.Combine(_slotsDir, "slot_auto_latest.json"),
		>= AutoSlotBase => Path.Combine(_slotsDir, $"slot_auto_{slotId - AutoSlotBase + 1:D2}.json"),
		_ => Path.Combine(_slotsDir, $"slot_{slotId:D2}.json"),
	};
}
