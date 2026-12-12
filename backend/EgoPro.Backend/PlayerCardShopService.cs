using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public enum CardShopRarity
{
	N = 0,
	R = 1,
	SR = 2,
	UR = 3,
	SER = 4,
}

public sealed record BoosterPackDefinition(
	string Id,
	string Name,
	string Subtitle,
	int Cost,
	int CardsPerPack,
	CardShopRarity GuaranteedMinRarity,
	string AccentHex,
	int DefaultQuota = 8,
	string PoolTag = "general");

public sealed record ShopTierDefinition(
	int Level,
	string Title,
	int ShelfCapacity,
	int MaxCustomers,
	int UpgradeCost,
	int RequiredReputation,
	float PriceToleranceBonus,
	string PerkSummary);

public sealed record ShopFacilityDefinition(
	string Id,
	string Name,
	string Category,
	string Subtitle,
	string IconKey,
	string AccentHex,
	int MaxLevel,
	int BaseCost,
	int CostStep,
	int EffectPerLevel,
	string EffectUnit,
	int UnlockShopLevel);

public sealed class PlayerCardShopInventoryItem
{
	public int CardCode { get; set; }
	public CardShopRarity Rarity { get; set; }
	public int Quantity { get; set; }
}

public sealed class PlayerCardShopShelfSlot
{
	public int SlotIndex { get; set; }
	public string ProductId { get; set; } = "";
	public int CardCode { get; set; }
	public CardShopRarity Rarity { get; set; }
	public int AskPrice { get; set; }
	public int MarketPriceAtList { get; set; }
}

public sealed class PlayerCardShopCustomer
{
	public string CustomerId { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public string ArchetypeId { get; set; } = "";
	public string ArchetypeLabel { get; set; } = "";
	public string BotDeckId { get; set; } = "builtin:vanguard_leon";
	public string AccentHex { get; set; } = "#38BDF8";
	public string HairHex { get; set; } = "#60A5FA";
	public string CloakHex { get; set; } = "#1D4ED8";
	public int TargetSlotIndex { get; set; }
	public int TargetCardCode { get; set; }
	public CardShopRarity TargetRarity { get; set; }
	public int OfferPrice { get; set; }
	public int MaxWillingPrice { get; set; }
	public float Patience { get; set; } = 1.0f;
	public float MaxPatienceSeconds { get; set; } = 65f;
	public float RemainingSeconds { get; set; } = 65f;
	public int HaggleCount { get; set; }
	public string SpeechLine { get; set; } = "";
}

public sealed class ShopStaffMember
{
	public string NpcId { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public string AccentHex { get; set; } = "#38E1FF";
	public int Favorability { get; set; } = 100;
}

public sealed class PlayerCardShopSaveData
{
	public int Version { get; set; } = 4;
	public Dictionary<string, int> SealedStock { get; set; } = [];
	public Dictionary<string, int> Popularity { get; set; } = [];
	public HashSet<int> PurchasedOffers { get; set; } = [];
	public bool Delegated { get; set; }
	public bool ShopOpen { get; set; }
	public int StaffSales { get; set; }
	public string ShopName { get; set; } = "决斗者星辉卡店";
	public int Coins { get; set; } = 420;
	public int Reputation { get; set; } = 10;
	public int ShopLevel { get; set; } = 1;
	public int TotalSalesCount { get; set; }
	public int TotalRevenue { get; set; }
	public int TodayRevenue { get; set; }
	public int PacksOpened { get; set; }
	public int ShopDuelsWon { get; set; }
	public int MarketDaySeed { get; set; } = 1;
	public int RestockCyclesCompleted { get; set; }
	public Dictionary<string, int> PackBoxStock { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, int> PackRestockQuota { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, int> FacilityLevels { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public List<ShopStaffMember> AssignedStaff { get; set; } = [];
	public List<PlayerCardShopInventoryItem> Inventory { get; set; } = [];
	public List<PlayerCardShopShelfSlot> Shelves { get; set; } = [];
}

/// <summary>
/// 纯 C# 开放世界「星辉旗舰卡店」权威仿真引擎（零 Godot 依赖、100% 原创合规、EraScript <c>data/shop/card_shop.erc</c> 驱动）：
/// 负责单包/5 连拆包进货、展柜实时改价、每日热门行情加成、牌客进店议价与对应卡组「以牌促单」、余卡一键回收、
/// Lv.1~Lv.5 店铺扩建以及 4 项店内专项设施升级蓝图。
/// </summary>
public sealed partial class PlayerCardShopService : IEraShopScriptHost
{
	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private sealed record CustomerArchetype(
		string Id,
		string Label,
		string[] Names,
		string AccentHex,
		string HairHex,
		string CloakHex,
		float BaseWillingMult,
		float MaxWillingMult,
		float PatienceSeconds,
		string BotDeckId,
		string[] BrowseLines);

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly Func<int, int, string?> _artPathResolver;
	private readonly Random _rng;
	private readonly EraGameplayRulesEngine _rulesEngine;

	private List<BoosterPackDefinition> _packs = [];
	private List<ShopTierDefinition> _tiers = [];
	private List<ShopFacilityDefinition> _facilities = [];
	private List<CustomerArchetype> _archetypes = [];

	private INamedCardRepository _cardRepo;
	private NamedCard[] _playablePool = [];
	private readonly Dictionary<int, NamedCard> _cardById = new();
	private PlayerCardShopSaveData _state = new();
	private readonly List<PlayerCardShopCustomer> _customers = [];
	private readonly List<string> _recentLog = [];
	private bool _isOpen;
	private float _spawnCooldownSeconds = 2.0f;
	private int _customerSeq;

	public PlayerCardShopService(
		string saveFilePath,
		INamedCardRepository cardRepo,
		Func<int, int, string?>? artPathResolver = null,
		int? deterministicSeed = null,
		EraGameContentSnapshot? initialContent = null,
		IReadOnlyList<string>? initialScripts = null)
	{
		_saveFilePath = saveFilePath;
		_cardRepo = cardRepo ?? throw new ArgumentNullException(nameof(cardRepo));
		_artPathResolver = artPathResolver ?? ((_, _) => null);
		_rng = deterministicSeed.HasValue ? new Random(deterministicSeed.Value) : new Random();
		_rulesEngine = new EraGameplayRulesEngine(shopHost: this, initialScriptPaths: initialScripts);

		ReloadFromContent(initialContent ?? EraGameContentRegistry.GetOrLoadDefault());
		RebuildCardPool(cardRepo);
		LoadOrInitializeState();
	}

	public EraGameplayRulesEngine RulesEngine => _rulesEngine;

	public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths) =>
		_rulesEngine.ReloadScripts(scriptPaths);

	int IEraShopScriptHost.ShopLevel { get { lock (_sync) return _state.ShopLevel; } }
	int IEraShopScriptHost.Coins { get { lock (_sync) return _state.Coins; } }
	int IEraShopScriptHost.Reputation { get { lock (_sync) return _state.Reputation; } }
	int IEraShopScriptHost.StaffCount { get { lock (_sync) return _state.AssignedStaff.Count; } }
	int IEraShopScriptHost.GetFacilityLevel(string facilityId) { lock (_sync) return GetFacilityLevelInternal(facilityId); }

	public Func<int, CardShopRarity, string?>? CardPulledResonanceResolver { get; set; }

	internal int TodayRevenue { get { lock (_sync) return _state.TodayRevenue; } }

	public bool IsOpen
	{
		get { lock (_sync) return _isOpen; }
	}

	public int AssignedStaffCount
	{
		get { lock (_sync) return _state.AssignedStaff.Count; }
	}

	public int MaxStaffCapacity
	{
		get { lock (_sync) return ComputeMaxStaffCapacity(_state.ShopLevel); }
	}

	private static int ComputeMaxStaffCapacity(int shopLevel) =>
		Math.Clamp(shopLevel >= 4 ? 4 : shopLevel + 1, 2, 4);

	public static IReadOnlyList<BoosterPackDefinition> PackCatalog =>
		MapPacks(EraGameContentRegistry.GetOrLoadDefault().ShopPacks);

	public static IReadOnlyList<ShopTierDefinition> TierCatalog =>
		MapTiers(EraGameContentRegistry.GetOrLoadDefault().ShopTiers);

	private static List<BoosterPackDefinition> MapPacks(IReadOnlyList<EraShopPackDef> defs) =>
		defs.Select(static p => new BoosterPackDefinition(
			Id: p.Id,
			Name: p.Name,
			Subtitle: p.Subtitle,
			Cost: Math.Max(20, p.Cost),
			CardsPerPack: Math.Clamp(p.CardsPerPack, 3, 10),
			GuaranteedMinRarity: Enum.TryParse<CardShopRarity>(p.GuaranteedMinRarity, ignoreCase: true, out var r) ? r : CardShopRarity.R,
			AccentHex: p.AccentHex,
			DefaultQuota: Math.Clamp(p.DefaultQuota, 2, 20),
			PoolTag: p.PoolTag)).ToList();

	private static List<ShopTierDefinition> MapTiers(IReadOnlyList<EraShopTierDef> defs) =>
		defs.OrderBy(static t => t.Level)
			.Select(static t => new ShopTierDefinition(
				Level: t.Level,
				Title: t.Title,
				ShelfCapacity: Math.Clamp(t.ShelfCapacity, 2, 16),
				MaxCustomers: Math.Clamp(t.MaxCustomers, 1, 10),
				UpgradeCost: Math.Max(0, t.UpgradeCost),
				RequiredReputation: Math.Max(0, t.RequiredReputation),
				PriceToleranceBonus: Math.Max(0f, t.PriceToleranceBonus),
				PerkSummary: t.PerkSummary)).ToList();

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		EraGameContentSnapshot effective = content ?? EraGameContentRegistry.GetOrLoadDefault();
		lock (_sync)
		{
			_tradeDecks = effective.StarterDecks.Where(d => d.MainCardCodes.Count > 0).ToArray();
			if (effective.ShopPacks.Count > 0)
				_packs = MapPacks(effective.ShopPacks);

			if (effective.ShopTiers.Count > 0)
				_tiers = MapTiers(effective.ShopTiers);
			else if (_tiers.Count == 0)
				_tiers = [new ShopTierDefinition(1, "Lv.1 星辉卡摊", 4, 3, 0, 0, 0f, "开放 4 格基础单卡展柜")];

			if (effective.ShopFacilities.Count > 0)
			{
				_facilities = effective.ShopFacilities.Select(static f => new ShopFacilityDefinition(
					Id: f.Id,
					Name: f.Name,
					Category: f.Category,
					Subtitle: f.Subtitle,
					IconKey: f.IconKey,
					AccentHex: f.AccentHex,
					MaxLevel: Math.Clamp(f.MaxLevel, 1, 5),
					BaseCost: Math.Max(50, f.BaseCost),
					CostStep: Math.Max(50, f.CostStep),
					EffectPerLevel: f.EffectPerLevel,
					EffectUnit: f.EffectUnit,
					UnlockShopLevel: Math.Max(1, f.UnlockShopLevel))).ToList();
			}

			if (effective.ShopCustomers.Count > 0)
			{
				_archetypes = effective.ShopCustomers.Select(static c => new CustomerArchetype(
					Id: c.Id,
					Label: c.Label,
					Names: c.Names.Count > 0 ? [.. c.Names] : [c.Label],
					AccentHex: c.AccentHex,
					HairHex: c.HairHex,
					CloakHex: c.CloakHex,
					BaseWillingMult: c.BaseWillingMult,
					MaxWillingMult: Math.Max(c.BaseWillingMult, c.MaxWillingMult),
					PatienceSeconds: Math.Max(20f, c.PatienceSeconds),
					BotDeckId: string.IsNullOrWhiteSpace(c.BotDeckId) ? "builtin:vanguard_leon" : c.BotDeckId,
					BrowseLines: c.BrowseLines.Count > 0 ? [.. c.BrowseLines] : ["这张卡不错，我想买下来！"])).ToList();
			}
		}
	}

	public PlayerCardShopSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			return JsonSerializer.Deserialize<PlayerCardShopSaveData>(json, s_jsonOptions) ?? new PlayerCardShopSaveData();
		}
	}

	public void ImportSaveData(PlayerCardShopSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			PlayerCardShopSaveData copy = JsonSerializer.Deserialize<PlayerCardShopSaveData>(json, s_jsonOptions) ?? new PlayerCardShopSaveData();
			copy.ShopName = string.IsNullOrWhiteSpace(copy.ShopName) ? "决斗者星辉卡店" : copy.ShopName.Trim();
			copy.ShopLevel = Math.Clamp(copy.ShopLevel, 1, Math.Max(1, _tiers.Count));
			copy.Inventory ??= [];
			copy.Shelves ??= [];
			copy.PackBoxStock ??= new(StringComparer.OrdinalIgnoreCase);
			copy.PackRestockQuota ??= new(StringComparer.OrdinalIgnoreCase);
			copy.FacilityLevels ??= new(StringComparer.OrdinalIgnoreCase);
			copy.AssignedStaff ??= [];
			_state = copy;
			NormalizeMarket();
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			_customers.Clear();
			_spawnCooldownSeconds = 0;
			SaveStateSafe();
		}
	}

	public void ResetForNewGame(int startingCoins, int startingReputation = 10, string shopName = "决斗者星辉卡店")
	{
		lock (_sync)
		{
			_customers.Clear();
			_recentLog.Clear();
			_isOpen = false;
			_state = new PlayerCardShopSaveData
			{
				Version = 4,
				ShopName = string.IsNullOrWhiteSpace(shopName) ? "决斗者星辉卡店" : shopName.Trim(),
				Coins = Math.Max(0, startingCoins),
				Reputation = Math.Max(0, startingReputation),
				ShopLevel = 1,
				MarketDaySeed = 1,
			};
			EnsureDefaultBoxStockInternal(resetStockToQuota: true);
			GrantStarterStock();
			SaveStateSafe();
			AppendLog($"新旅程旗舰卡店已筹备就绪：启动资金 {_state.Coins} DP、初始口碑 {_state.Reputation}！");
		}
	}

	public void RefreshCardPool(INamedCardRepository cardRepo)
	{
		lock (_sync)
		{
			RebuildCardPool(cardRepo);
		}
	}

	private void RebuildCardPool(INamedCardRepository cardRepo)
	{
		_cardRepo = cardRepo;
		_cardById.Clear();
		var list = new List<NamedCard>();
		foreach (NamedCard c in cardRepo.GetAllCards())
		{
			if (c.Id <= 0 || c.HasType(CardType.Token))
				continue;
			_cardById[c.Id] = c;
			list.Add(c);
		}
		list.Sort(static (a, b) => a.Id.CompareTo(b.Id));
		_playablePool = list.ToArray();
	}

	private void LoadOrInitializeState()
	{
		bool loaded = false;
		if (File.Exists(_saveFilePath))
		{
			try
			{
				string json = File.ReadAllText(_saveFilePath);
				PlayerCardShopSaveData? parsed = JsonSerializer.Deserialize<PlayerCardShopSaveData>(json, s_jsonOptions);
				if (parsed is not null)
				{
					_state = parsed;
					NormalizeMarket();
					_state.ShopName = string.IsNullOrWhiteSpace(_state.ShopName) ? "决斗者星辉卡店" : _state.ShopName.Trim();
					_state.ShopLevel = Math.Clamp(_state.ShopLevel, 1, Math.Max(1, _tiers.Count));
					_state.Inventory ??= [];
					_state.Shelves ??= [];
					_state.PackBoxStock ??= new(StringComparer.OrdinalIgnoreCase);
					_state.PackRestockQuota ??= new(StringComparer.OrdinalIgnoreCase);
					_state.FacilityLevels ??= new(StringComparer.OrdinalIgnoreCase);
					_state.AssignedStaff ??= [];
					loaded = true;
				}
			}
			catch
			{
			}
		}

		if (!loaded)
		{
			_state = new PlayerCardShopSaveData
			{
				ShopName = "决斗者星辉卡店",
				Coins = 420,
				Reputation = 10,
				ShopLevel = 1,
				MarketDaySeed = 1,
			};
			EnsureDefaultBoxStockInternal(resetStockToQuota: true);
			GrantStarterStock();
			SaveStateSafe();
		}
		else
		{
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
		}

		AppendLog("欢迎回到「" + _state.ShopName + "」！陈列单卡并开启【营业中】即可实时接待进店牌客。");
	}

	private void EnsureDefaultBoxStockInternal(bool resetStockToQuota)
	{
		int logisticsLv = GetFacilityLevelInternal("auto_logistics");
		foreach (BoosterPackDefinition pack in _packs)
		{
			int defaultQuota = pack.DefaultQuota + logisticsLv * 2;
			if (!_state.PackRestockQuota.TryGetValue(pack.Id, out int quota) || quota < 1)
			{
				quota = defaultQuota;
				_state.PackRestockQuota[pack.Id] = quota;
			}
			if (resetStockToQuota || !_state.PackBoxStock.ContainsKey(pack.Id))
			{
				_state.PackBoxStock[pack.Id] = quota;
			}
		}
	}

	private void GrantStarterStock()
	{
		if (_playablePool.Length == 0)
			return;

		CardShopRarity[] starterRarities =
		[
			CardShopRarity.N,
			CardShopRarity.N,
			CardShopRarity.R,
			CardShopRarity.R,
			CardShopRarity.SR,
			CardShopRarity.R,
		];
		for (int i = 0; i < starterRarities.Length; i++)
		{
			NamedCard picked = PickRandomCardForRarity(starterRarities[i]);
			AddInventoryItemInternal(picked.Id, starterRarities[i], 1);
		}

		for (int slot = 0; slot < Math.Min(2, _state.Inventory.Count); slot++)
		{
			var item = _state.Inventory[0];
			int market = ComputeMarketPrice(item.CardCode, item.Rarity);
			item.Quantity--;
			if (item.Quantity <= 0)
				_state.Inventory.RemoveAt(0);
			_state.Shelves.Add(new PlayerCardShopShelfSlot
			{
				SlotIndex = slot,
				CardCode = item.CardCode,
				Rarity = item.Rarity,
				AskPrice = market,
				MarketPriceAtList = market,
			});
		}
	}

	public ShopTierDefinition GetCurrentTier()
	{
		int idx = Math.Clamp(_state.ShopLevel - 1, 0, _tiers.Count - 1);
		return _tiers[idx];
	}

	public ShopTierDefinition? GetNextTier()
	{
		int idx = _state.ShopLevel;
		return idx < _tiers.Count ? _tiers[idx] : null;
	}

	private int GetFacilityLevelInternal(string facilityId) =>
		_state.FacilityLevels.TryGetValue(facilityId, out int lv) ? Math.Max(0, lv) : 0;

	private int ComputePackEffectiveCost(BoosterPackDefinition pack)
	{
		int logisticsLv = GetFacilityLevelInternal("auto_logistics");
		if (logisticsLv <= 0)
			return pack.Cost;
		float mult = Math.Clamp(1f - logisticsLv * 0.07f, 0.70f, 1f);
		return Math.Max(20, (int)MathF.Round(pack.Cost * mult / 5f) * 5);
	}

	private (int TrendIndex, string Title, string ShortTag) GetDailyMarketTrendInfo() =>
		(Math.Abs(_state.MarketDaySeed) % 6) switch
		{
			0 => (0, "光属性与星辉构筑热潮", "光属性单卡市价 +28%"),
			1 => (1, "额外卡组王牌争霸赛", "额外卡组怪兽市价 +30%"),
			2 => (2, "速攻与魔法展开潮", "魔法卡市价 +26%"),
			3 => (3, "高攻重装怪兽抢购潮", "ATK ≥ 2400 怪兽市价 +28%"),
			4 => (4, "暗属性与箱庭战术热潮", "暗属性单卡市价 +28%"),
			_ => (5, "反击结界与陷阱防线热潮", "陷阱卡市价 +26%"),
		};

	private bool IsCardMatchingDailyTrend(NamedCard? card, out float surgeMult)
	{
		surgeMult = 1.0f;
		if (card is null)
			return false;
		int idx = Math.Abs(_state.MarketDaySeed) % 6;
		switch (idx)
		{
			case 0 when (card.Attribute & (int)CardAttribute.Light) != 0:
				surgeMult = 1.28f;
				return true;
			case 1 when card.IsExtraCard():
				surgeMult = 1.30f;
				return true;
			case 2 when card.HasType(CardType.Spell):
				surgeMult = 1.26f;
				return true;
			case 3 when card.HasType(CardType.Monster) && card.Attack >= 2400:
				surgeMult = 1.28f;
				return true;
			case 4 when (card.Attribute & (int)CardAttribute.Dark) != 0:
				surgeMult = 1.28f;
				return true;
			case 5 when card.HasType(CardType.Trap):
				surgeMult = 1.26f;
				return true;
			default:
				return false;
		}
	}

	/// <summary>Deterministically calculates fair market DP price for any card + rarity with daily trend &amp; hot surge.</summary>
	public int ComputeMarketPrice(int cardCode, CardShopRarity rarity)
	{
		int baseVal = rarity switch
		{
			CardShopRarity.N => 28,
			CardShopRarity.R => 72,
			CardShopRarity.SR => 175,
			CardShopRarity.UR => 390,
			CardShopRarity.SER => 820,
			_ => 30,
		};

		_cardById.TryGetValue(cardCode, out NamedCard? card);
		if (card is not null)
		{
			if (card.IsExtraCard())
				baseVal = (int)(baseVal * 1.24f);
			else if (card.HasType(CardType.Spell) || card.HasType(CardType.Trap))
				baseVal = (int)(baseVal * 1.08f);

			if (card.HasType(CardType.Monster) && card.Attack >= 2400)
				baseVal = (int)(baseVal * 1.18f);
			else if (card.HasType(CardType.Monster) && card.Level >= 7)
				baseVal = (int)(baseVal * 1.12f);
		}

		uint h = unchecked((uint)(cardCode * 73856093) ^ (uint)(_state.MarketDaySeed * 19349663) ^ (uint)((int)rarity * 83492791));
		h ^= h >> 16;
		h *= 0x85ebca6bU;
		float trend = (0.90f + (h % 240) / 1000f) * (1f + _state.Popularity.GetValueOrDefault($"card:{cardCode}") * 0.025f);
		if (IsCardMatchingDailyTrend(card, out float surgeMult))
			trend *= surgeMult;

		return Math.Max(15, (int)MathF.Round(baseVal * trend / 5f) * 5);
	}

	public IReadOnlyDictionary<string, object?> SetOpen(bool open)
	{
		lock (_sync)
		{
			if (open && _state.Shelves.Count == 0)
			{
				return BuildActionResult(false, "展柜目前为空！请先在库存上架商品，或点击【一键智能满架】后再开门迎客。");
			}

			_isOpen = _state.ShopOpen = open;
			if (_isOpen)
			{
				_spawnCooldownSeconds = 1.2f;
				SaveStateSafe();
				AppendLog($"「{_state.ShopName}」正式挂牌营业！当前陈列 {_state.Shelves.Count} 件商品。");
				if (_customers.Count == 0 && _state.Shelves.Count > 0)
					TrySpawnCustomerInternal();
				return BuildActionResult(true, $"「{_state.ShopName}」已开始营业，街区牌客正在陆续进店选购！");
			}
			else
			{
				_customers.Clear();
				SaveStateSafe();
				AppendLog($"「{_state.ShopName}」已打烊收摊（今日营收 {_state.TodayRevenue} DP）。");
				return BuildActionResult(true, $"已打烊歇业，明日更新行情。");
			}
		}
	}

	public IReadOnlyDictionary<string, object?> RenameShop(string newName)
	{
		lock (_sync)
		{
			string clean = (newName ?? "").Trim();
			if (clean.Length < 2 || clean.Length > 18)
				return BuildActionResult(false, "店铺招牌名称需在 2~18 个字符之间。");

			_state.ShopName = clean;
			SaveStateSafe();
			AppendLog($"店铺门头招牌已焕新为「{clean}」。");
			return BuildActionResult(true, $"已更名为「{clean}」！");
		}
	}

	/// <summary>Buys 1 booster pack, opens 5 cards with guaranteed rarity rules, and adds them to player stock.</summary>
	public IReadOnlyDictionary<string, object?> BuyAndOpenPack(string packId) =>
		BuyAndOpenPackBatch(packId, 1);

	/// <summary>Buys and opens 1 or multiple booster packs (e.g. 5-pack bulk pull) in one ceremony.</summary>
	public IReadOnlyDictionary<string, object?> BuyAndOpenPackBatch(string packId, int requestedCount) => OpenPack(packId, requestedCount, false);

	private IReadOnlyDictionary<string, object?> OpenPack(string packId, int requestedCount, bool owned)
	{
		lock (_sync)
		{
			int packCount = Math.Clamp(requestedCount, 1, 10);
			BoosterPackDefinition? pack = _packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, $"未知卡包类型：{packId}");

			if (_playablePool.Length == 0)
				return BuildActionResult(false, "当前没有可用的卡牌数据库，无法拆包。");

			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int stock = owned ? _state.SealedStock.GetValueOrDefault("pack:" + pack.Id) : _state.PackBoxStock.GetValueOrDefault(pack.Id, 0);
			if (stock <= 0)
				return BuildActionResult(false, $"「{pack.Name}」当前箱柜库存已空！可点击【紧急物流补满箱柜】或就寝次日免费补货。");

			int actualPacks = Math.Min(packCount, stock);
			int unitCost = owned ? 0 : ComputePackEffectiveCost(pack);
			int totalCost = unitCost * actualPacks;
			if (_state.Coins < totalCost)
			{
				if (actualPacks > 1 && _state.Coins >= unitCost)
				{
					actualPacks = Math.Max(1, _state.Coins / unitCost);
					totalCost = unitCost * actualPacks;
				}
				else
				{
					return BuildActionResult(false, $"星辉币不足（拆包需要 {totalCost} DP，当前 {_state.Coins} DP）。");
				}
			}

			_state.Coins -= totalCost;
			if (owned) _state.SealedStock["pack:" + pack.Id] = stock - actualPacks;
			else _state.PackBoxStock[pack.Id] = stock - actualPacks;
			_state.PacksOpened += actualPacks;

			var pulledCards = new List<object?>(pack.CardsPerPack * actualPacks);
			var unlockedSpirits = new List<string>();
			CardShopRarity bestPull = CardShopRarity.N;

			for (int p = 0; p < actualPacks; p++)
			{
				for (int i = 0; i < pack.CardsPerPack; i++)
				{
					bool isGuaranteedSlot = i == pack.CardsPerPack - 1;
					CardShopRarity rarity = RollPackRarity(pack, isGuaranteedSlot);
					if (rarity > bestPull)
						bestPull = rarity;

					NamedCard card = string.Equals(pack.PoolTag, "ego", StringComparison.OrdinalIgnoreCase)
						|| string.Equals(pack.Id, "ego_resonance_pack", StringComparison.OrdinalIgnoreCase)
						? PickRandomEgoArchetypeCardForRarity(rarity)
						: PickRandomCardForRarity(rarity);
					AddInventoryItemInternal(card.Id, rarity, 1);

					int market = ComputeMarketPrice(card.Id, rarity);
					pulledCards.Add(SerializeCardMeta(card.Id, rarity, market));

					string? awakened = CardPulledResonanceResolver?.Invoke(card.Id, rarity);
					if (!string.IsNullOrWhiteSpace(awakened) && !unlockedSpirits.Contains(awakened, StringComparer.Ordinal))
						unlockedSpirits.Add(awakened);
				}
			}

			SaveStateSafe();
			string bestTag = FormatRarityBadge(bestPull);
			string spiritSuffix = unlockedSpirits.Count > 0
				? $" · 灵魂共鸣唤醒卡灵：{string.Join("、", unlockedSpirits)}！"
				: "";
			string packLabel = actualPacks > 1 ? $"{actualPacks} 连拆「{pack.Name}」" : $"拆开「{pack.Name}」";
			string msg = $"{packLabel}获得 {pulledCards.Count} 张卡（-{totalCost} DP）！最高出货：{bestTag}{spiritSuffix}";
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["pulled_cards"] = pulledCards;
			res["packs_opened_now"] = actualPacks;
			res["best_rarity"] = bestPull.ToString();
			res["unlocked_spirits"] = unlockedSpirits.Cast<object?>().ToList();
			return res;
		}
	}

	/// <summary>Recycles surplus N/R copies beyond <paramref name="keepPerStack"/> into instant DP coins.</summary>
	public IReadOnlyDictionary<string, object?> RecycleSurplusCommonCards(int keepPerStack = 2)
	{
		lock (_sync)
		{
			int safeKeep = Math.Clamp(keepPerStack, 1, 5);
			int logisticsLv = GetFacilityLevelInternal("auto_logistics");
			float buybackRatio = 0.55f + logisticsLv * 0.08f;

			int recycledCount = 0;
			int gainedDp = 0;
			for (int i = _state.Inventory.Count - 1; i >= 0; i--)
			{
				PlayerCardShopInventoryItem item = _state.Inventory[i];
				if (item.Rarity > CardShopRarity.R || item.Quantity <= safeKeep)
					continue;

				int surplus = item.Quantity - safeKeep;
				int market = ComputeMarketPrice(item.CardCode, item.Rarity);
				int unitRecycle = _rulesEngine.TryInvokeInt("calc_recycle_unit_price", out int scriptedUnit, market, logisticsLv)
					? Math.Max(1, scriptedUnit)
					: Math.Max(8, (int)MathF.Round(market * buybackRatio / 5f) * 5);
				item.Quantity = safeKeep;
				recycledCount += surplus;
				gainedDp += surplus * unitRecycle;
			}

			if (recycledCount <= 0)
				return BuildActionResult(false, $"金库中暂无超过 {safeKeep} 张的富余 N/R 散卡可回收。");

			_state.Coins += gainedDp;
			_state.TotalRevenue += gainedDp;
			_state.TodayRevenue += gainedDp;
			SaveStateSafe();

			string msg = $"批量清仓回收了 {recycledCount} 张富余 N/R 散卡，折算入账 +{gainedDp} DP！";
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["recycled_count"] = recycledCount;
			res["coins_gained"] = gainedDp;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> RestockAllBoxes(bool isDailyAutoRestock = false)
	{
		lock (_sync)
		{
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int missingTotal = 0;
			foreach (BoosterPackDefinition pack in _packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
				int cur = _state.PackBoxStock.GetValueOrDefault(pack.Id, 0);
				if (cur < quota)
					missingTotal += (quota - cur);
			}

			if (missingTotal <= 0)
				return BuildActionResult(true, "全部卡包箱柜目前库存已满，无需额外补货。");

			int logisticsLv = GetFacilityLevelInternal("auto_logistics");
			int expressFee = Math.Max(15, 40 - logisticsLv * 10);
			if (!isDailyAutoRestock)
			{
				if (_state.Coins < expressFee)
					return BuildActionResult(false, $"紧急物流进箱需要 {expressFee} DP（当前 {_state.Coins} DP），也可就寝至次日免费自动补货。");
				_state.Coins -= expressFee;
			}

			foreach (BoosterPackDefinition pack in _packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
				_state.PackBoxStock[pack.Id] = Math.Max(_state.PackBoxStock.GetValueOrDefault(pack.Id, 0), quota);
			}
			_state.RestockCyclesCompleted++;
			SaveStateSafe();

			string msg = isDailyAutoRestock
				? $"晨间星轨物流已送达：共为卡店补满 {missingTotal} 包卡箱库存！"
				: $"紧急补货完成（-{expressFee} DP）：全部卡包箱柜已补充 +{missingTotal} 包！";
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["restocked_packs"] = missingTotal;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> AdjustPackQuota(string packId, int delta)
	{
		lock (_sync)
		{
			BoosterPackDefinition? pack = _packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, $"未知卡包类型：{packId}");
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int cur = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
			int next = Math.Clamp(cur + delta, 2, 20);
			_state.PackRestockQuota[pack.Id] = next;
			SaveStateSafe();
			string msg = $"已将「{pack.Name}」每日自动进箱配额调整为 {next} 包。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public (bool IsNowAssigned, string Message) ToggleShopStaff(string npcId, string displayName, string accentHex, int favorability)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return (false, "无效的店员角色。");

		lock (_sync)
		{
			int maxStaff = ComputeMaxStaffCapacity(_state.ShopLevel);
			ShopStaffMember? existing = _state.AssignedStaff.FirstOrDefault(s => string.Equals(s.NpcId, npcId, StringComparison.Ordinal));
			if (existing is not null)
			{
				_state.AssignedStaff.Remove(existing);
				if (_state.AssignedStaff.Count == 0) _state.Delegated = false;
				SaveStateSafe();
				string offMsg = $"已将「{existing.DisplayName}」调离卡店驻店岗位（当前店员 {_state.AssignedStaff.Count}/{maxStaff}）。";
				AppendLog(offMsg);
				return (false, offMsg);
			}

			if (_state.AssignedStaff.Count >= maxStaff)
				return (false, $"当前店铺规模最多派遣 {maxStaff} 名驻店伙伴（扩建店铺可提升编制）。");

			_state.AssignedStaff.Add(new ShopStaffMember
			{
				NpcId = npcId,
				DisplayName = string.IsNullOrWhiteSpace(displayName) ? npcId : displayName,
				AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex,
				Favorability = Math.Max(0, favorability),
			});
			SaveStateSafe();
			string onMsg = $"已派遣「{displayName}」驻守星辉卡店（客流提速、出价容忍 +6%、每日代班分红）！";
			AppendLog(onMsg);
			return (true, onMsg);
		}
	}

	public (int CoinsEarned, int RepEarned, int StaffCount, string Summary) ApplyDailyStaffPassiveRevenue()
	{
		lock (_sync)
		{
			_state.TodayRevenue = 0;
			_state.PurchasedOffers.Clear();
			foreach (var key in _state.Popularity.Keys.ToArray())
				if (--_state.Popularity[key] <= 0) _state.Popularity.Remove(key);
			_state.MarketDaySeed++;
			int count = _state.AssignedStaff.Count;
			if (count == 0)
			{
				SaveStateSafe();
				return (0, 0, 0, "");
			}

			int coins = 0;
			int rep = 0;
			foreach (ShopStaffMember staff in _state.AssignedStaff)
			{
				coins += _rulesEngine.TryInvokeInt("calc_daily_staff_member_coins", out int sc, staff.Favorability, _state.ShopLevel)
					? Math.Max(0, sc)
					: 55 + Math.Clamp(staff.Favorability / 10, 0, 75);
				rep += _rulesEngine.TryInvokeInt("calc_daily_staff_member_rep", out int sr, staff.Favorability, _state.ShopLevel)
					? Math.Max(0, sr)
					: 4;
			}
			_state.Coins += coins;
			_state.Reputation += rep;
			_state.TotalRevenue += coins;
			SaveStateSafe();

			string names = string.Join("、", _state.AssignedStaff.Select(static s => s.DisplayName.Split('·')[^1].Trim()));
			string summary = $"驻店店员（{names}）昨日代班结算：创收 +{coins} DP、口碑 +{rep}！";
			AppendLog(summary);
			return (coins, rep, count, summary);
		}
	}

	public IReadOnlyDictionary<string, object?> ListCardOnShelf(int slotIndex, int cardCode, CardShopRarity rarity, int askPrice)
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			if (slotIndex < 0 || slotIndex >= tier.ShelfCapacity)
				return BuildActionResult(false, $"展柜编号越界（当前开放 1~{tier.ShelfCapacity} 号展柜）。");

			PlayerCardShopInventoryItem? inv = _state.Inventory.FirstOrDefault(i => i.CardCode == cardCode && i.Rarity == rarity && i.Quantity > 0);
			if (inv is null)
				return BuildActionResult(false, "金库中已没有该稀有度的这张卡牌。");

			PlayerCardShopShelfSlot? existing = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (existing is not null)
			{
				ReturnMerchandise(existing);
				_state.Shelves.Remove(existing);
				RemoveCustomersTargetingSlot(slotIndex);
			}

			int market = ComputeMarketPrice(cardCode, rarity);
			int clampedPrice = Math.Clamp(askPrice <= 0 ? market : askPrice, 10, 99999);

			inv.Quantity--;
			if (inv.Quantity <= 0)
				_state.Inventory.Remove(inv);

			_state.Shelves.Add(new PlayerCardShopShelfSlot
			{
				SlotIndex = slotIndex,
				CardCode = cardCode,
				Rarity = rarity,
				AskPrice = clampedPrice,
				MarketPriceAtList = market,
			});
			_state.Shelves.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
			SaveStateSafe();

			string cardName = ResolveCardName(cardCode);
			string msg = $"已将 [{rarity}]「{cardName}」陈列至 {slotIndex + 1} 号展柜，标价 {clampedPrice} DP。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Updates the asking price of an already-listed shelf card on the fly without removing it.</summary>
	public IReadOnlyDictionary<string, object?> RepriceShelfItem(int slotIndex, int newAskPrice)
	{
		lock (_sync)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (slot is null)
				return BuildActionResult(false, "该展柜尚未陈列商品。");

			int clamped = Math.Clamp(newAskPrice, 10, 99999);
			slot.AskPrice = clamped;
			SaveStateSafe();
			string msg = $"已将 {slotIndex + 1} 号展柜「{MerchandiseName(slot)}」调价为 {clamped} DP。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public IReadOnlyDictionary<string, object?> AutoStockEmptyShelves()
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			int showcaseLv = GetFacilityLevelInternal("showcase_lighting");
			float premiumRatio = 1.10f + showcaseLv * 0.04f;
			int filled = 0;

			for (int slot = 0; slot < tier.ShelfCapacity; slot++)
			{
				if (_state.Shelves.Any(s => s.SlotIndex == slot))
					continue;
				if (_state.Inventory.Count == 0)
					break;

				PlayerCardShopInventoryItem best = _state.Inventory
					.OrderByDescending(i => ComputeMarketPrice(i.CardCode, i.Rarity))
					.First();
				int market = ComputeMarketPrice(best.CardCode, best.Rarity);
				int smartPrice = _rulesEngine.TryInvokeInt("calc_shelf_smart_price", out int sp, market, showcaseLv)
					? Math.Max(15, sp)
					: Math.Max(15, (int)MathF.Round(market * premiumRatio / 5f) * 5);

				best.Quantity--;
				if (best.Quantity <= 0)
					_state.Inventory.Remove(best);

				_state.Shelves.Add(new PlayerCardShopShelfSlot
				{
					SlotIndex = slot,
					CardCode = best.CardCode,
					Rarity = best.Rarity,
					AskPrice = smartPrice,
					MarketPriceAtList = market,
				});
				filled++;
			}

			if (filled == 0)
				return BuildActionResult(false, _state.Inventory.Count == 0 ? "金库暂无余卡，请先前往【拆包鉴赏台】拆包进货！" : "所有展柜均已陈列满单卡！");

			_state.Shelves.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
			SaveStateSafe();
			int pct = (int)MathF.Round((premiumRatio - 1f) * 100f);
			string msg = $"一键智能满架完成！已为 {filled} 个空展柜按推荐溢价（市价 +{pct}%）陈列高价值单卡。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public IReadOnlyDictionary<string, object?> RemoveShelfItem(int slotIndex)
	{
		lock (_sync)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (slot is null)
				return BuildActionResult(false, "该展柜已经是空的。");

			ReturnMerchandise(slot);
			_state.Shelves.Remove(slot);
			RemoveCustomersTargetingSlot(slotIndex);
			SaveStateSafe();

			string msg = $"已将 {slotIndex + 1} 号展柜的「{MerchandiseName(slot)}」收回金库。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Ticks customer arrivals &amp; live patience bars continuously while the shop is open (both in world and inside shop UI).</summary>
	public bool TickWorld(float deltaSeconds)
	{
		if (deltaSeconds <= 0f)
			return false;

		lock (_sync)
		{
			if (!_isOpen)
				return false;

			// 大段时间推进时，先结算在顾客离开前本应完成的代售。
			bool changed = SettleDelegatedSales(deltaSeconds);

			for (int i = _customers.Count - 1; i >= 0; i--)
			{
				PlayerCardShopCustomer c = _customers[i];
				float beforePatience = c.Patience;
				c.RemainingSeconds = MathF.Max(0f, c.RemainingSeconds - deltaSeconds);
				c.Patience = c.MaxPatienceSeconds > 0.1f ? Math.Clamp(c.RemainingSeconds / c.MaxPatienceSeconds, 0f, 1f) : 0f;
				if (MathF.Abs(c.Patience - beforePatience) >= 0.004f)
					changed = true;

				if (c.RemainingSeconds <= 0f)
				{
					AppendLog($"{c.DisplayName} 等候多时无人接待，遗憾地离开了卡店。");
					_customers.RemoveAt(i);
					changed = true;
				}
			}

			ShopTierDefinition tier = GetCurrentTier();
			if (_state.Shelves.Count > 0 && _customers.Count < tier.MaxCustomers)
			{
				_spawnCooldownSeconds -= deltaSeconds;
				if (_spawnCooldownSeconds <= 0f)
				{
					if (TrySpawnCustomerInternal())
						changed = true;

					int signboardLv = GetFacilityLevelInternal("holo_signboard");
					float basePace = MathF.Max(4.2f, 10.5f - (_state.ShopLevel - 1) * 1.4f);
					float staffMult = MathF.Max(0.65f, 1.0f - _state.AssignedStaff.Count * 0.11f);
					float signMult = MathF.Max(0.55f, 1.0f - signboardLv * 0.14f);
					_spawnCooldownSeconds = basePace * staffMult * signMult + (float)_rng.NextDouble() * 3.2f;
				}
			}

			return changed;
		}
	}

	public IReadOnlyDictionary<string, object?> ServeCustomer(string customerId, string action)
	{
		lock (_sync)
		{
			PlayerCardShopCustomer? cust = _customers.FirstOrDefault(c => string.Equals(c.CustomerId, customerId, StringComparison.Ordinal));
			if (cust is null)
				return BuildActionResult(false, "该牌客已经离开柜台。");

			string act = (action ?? "").Trim().ToLowerInvariant();
			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == cust.TargetSlotIndex && s.CardCode == cust.TargetCardCode);

			switch (act)
			{
				case "accept":
				{
					if (shelf is null)
					{
						_customers.Remove(cust);
						return BuildActionResult(false, "展柜上的商品已下架或售出。");
					}

					int earned = Math.Max(10, cust.OfferPrice);
					int repGain = _rulesEngine.TryInvokeInt("calc_sale_rep_gain", out int scriptedRep, cust.TargetRarity.ToString())
						? Math.Max(1, scriptedRep)
						: cust.TargetRarity switch
						{
							CardShopRarity.SER => 18,
							CardShopRarity.UR => 12,
							CardShopRarity.SR => 8,
							CardShopRarity.R => 5,
							_ => 3,
						};
					_state.Coins += earned;
					_state.Reputation += repGain;
					_state.TotalSalesCount++;
					_state.TotalRevenue += earned;
					_state.TodayRevenue += earned;
					RegisterSale(shelf);
					_state.Shelves.Remove(shelf);
					_customers.Remove(cust);
					RemoveCustomersTargetingSlot(shelf.SlotIndex);
					SaveStateSafe();

					string msg = $"成交！向「{cust.DisplayName}」售出 [{ShelfBadge(shelf)}]「{MerchandiseName(shelf)}」，入账 +{earned} DP，口碑 +{repGain}！";
					AppendLog(msg);
					var res = BuildActionResult(true, msg);
					res["sold_coins"] = earned;
					res["rep_gain"] = repGain;
					return res;
				}

				case "haggle":
				{
					if (shelf is null)
					{
						_customers.Remove(cust);
						return BuildActionResult(false, "目标卡牌已不在展柜上。");
					}

					cust.HaggleCount++;
					int desiredRaise = _rulesEngine.TryInvokeInt("calc_haggle_raise_price", out int scriptedRaise, cust.OfferPrice)
						? Math.Max(10, scriptedRaise)
						: Math.Max(10, (int)MathF.Round(cust.OfferPrice * 1.15f / 5f) * 5);
					if (desiredRaise <= cust.MaxWillingPrice && cust.HaggleCount <= 2)
					{
						cust.OfferPrice = desiredRaise;
						cust.RemainingSeconds = MathF.Max(12f, cust.RemainingSeconds - 9f);
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = $"店长眼光毒辣！我加价到 {cust.OfferPrice} DP，这下可以成交了吧？";
						string msg = $"议价成功！「{cust.DisplayName}」同意将出价提高至 {cust.OfferPrice} DP！";
						AppendLog(msg);
						return BuildActionResult(true, msg);
					}
					else
					{
						if (cust.HaggleCount >= 2 || cust.Patience < 0.40f)
						{
							_customers.Remove(cust);
							string msg = $"抬价超出了心理底线！「{cust.DisplayName}」摇摇头离开了卡店。";
							AppendLog(msg);
							return BuildActionResult(false, msg);
						}

						cust.RemainingSeconds = MathF.Max(10f, cust.RemainingSeconds * 0.58f);
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = $"再贵就真买不起啦……{cust.OfferPrice} DP 已经是我的最高预算了！";
						string warn = $"「{cust.DisplayName}」拒绝继续加价（耐心下降），当前最高出价 {cust.OfferPrice} DP。";
						AppendLog(warn);
						return BuildActionResult(false, warn);
					}
				}

				case "duel":
				{
					int tableLv = GetFacilityLevelInternal("vip_duel_table");
					int extraBounty = tableLv * 55;
					string bonusNote = extraBounty > 0 ? $"（含全息试牌台加成 +{extraBounty} DP）" : "";
					string msg = $"接受「{cust.DisplayName}」的以牌促单切磋！获胜后对方将以 +25% 溢价买单并奉上试牌赏金{bonusNote}！";
					AppendLog(msg);
					var res = BuildActionResult(true, msg);
					res["launch_duel"] = true;
					res["customer_id"] = cust.CustomerId;
					res["customer_name"] = cust.DisplayName;
					res["bot_deck_id"] = cust.BotDeckId;
					return res;
				}

				case "refuse":
				default:
				{
					_customers.Remove(cust);
					string msg = $"已礼貌送别「{cust.DisplayName}」。";
					AppendLog(msg);
					return BuildActionResult(true, msg);
				}
			}
		}
	}

	public IReadOnlyDictionary<string, object?> ClaimDuelReward(string? customerId = null)
	{
		lock (_sync)
		{
			int tableLv = GetFacilityLevelInternal("vip_duel_table");
			int baseBounty = _rulesEngine.TryInvokeInt("calc_shop_duel_bounty", out int scriptedBounty, _state.ShopLevel, tableLv)
				? Math.Max(0, scriptedBounty)
				: 120 + _state.ShopLevel * 35 + tableLv * 55;
			int repGain = 15 + tableLv * 5;
			int saleCoins = 0;
			string extraDesc = "";

			if (!string.IsNullOrWhiteSpace(customerId))
			{
				PlayerCardShopCustomer? cust = _customers.FirstOrDefault(c => string.Equals(c.CustomerId, customerId, StringComparison.Ordinal));
				if (cust is not null)
				{
					PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == cust.TargetSlotIndex && s.CardCode == cust.TargetCardCode);
					if (shelf is not null)
					{
						saleCoins = Math.Max(20, (int)MathF.Round(cust.OfferPrice * 1.25f / 5f) * 5);
						RegisterSale(shelf);
						_state.Shelves.Remove(shelf);
						RemoveCustomersTargetingSlot(shelf.SlotIndex);
						_state.TotalSalesCount++;
						_state.TotalRevenue += saleCoins;
						_state.TodayRevenue += saleCoins;
						extraDesc = $"，「{cust.DisplayName}」心服口服以 +25% 溢价（{saleCoins} DP）买走了「{MerchandiseName(shelf)}」";
					}
					_customers.Remove(cust);
					repGain = 26 + tableLv * 6;
				}
			}

			int totalEarned = baseBounty + saleCoins;
			_state.Coins += totalEarned;
			_state.Reputation += repGain;
			_state.ShopDuelsWon++;
			SaveStateSafe();

			string msg = $"试牌决斗凯旋！获赠赏金 +{baseBounty} DP、口碑 +{repGain}{extraDesc}！";
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["total_coins_gained"] = totalEarned;
			res["rep_gain"] = repGain;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> GrantStorytellerReward(
		int bonusCoins,
		int bonusReputation,
		int bonusCardCode = 0,
		CardShopRarity rarity = CardShopRarity.SR,
		string reason = "")
	{
		lock (_sync)
		{
			int safeCoins = Math.Max(0, bonusCoins);
			int safeRep = Math.Max(0, bonusReputation);
			_state.Coins += safeCoins;
			_state.Reputation += safeRep;

			string cardBonusText = "";
			Dictionary<string, object?>? cardMeta = null;
			if (bonusCardCode > 0)
			{
				AddInventoryItemInternal(bonusCardCode, rarity, 1);
				int market = ComputeMarketPrice(bonusCardCode, rarity);
				cardMeta = SerializeCardMeta(bonusCardCode, rarity, market);
				cardBonusText = $"、获得 [{FormatRarityBadge(rarity)}]「{ResolveCardName(bonusCardCode)}」×1";
			}

			SaveStateSafe();
			string title = string.IsNullOrWhiteSpace(reason) ? "叙事事件结算" : reason.Trim();
			string msg = $"{title}：星辉币 +{safeCoins}、口碑 +{safeRep}{cardBonusText}！";
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["coins_gained"] = safeCoins;
			res["rep_gained"] = safeRep;
			res["reward_card"] = cardMeta;
			return res;
		}
	}

	/// <summary>
	/// Ensures the player owns at least the required copy count of every card in their chosen starter deck
	/// inside <see cref="PlayerCardShopSaveData.Inventory"/> (used by Story Mode owned-card-pool deck building).
	/// </summary>
	public void SeedDeckCardsIntoInventory(IEnumerable<int> cardCodes)
	{
		if (cardCodes is null)
			return;

		lock (_sync)
		{
			var requiredByCode = new Dictionary<int, int>();
			foreach (int code in cardCodes)
			{
				if (code <= 0)
					continue;
				requiredByCode[code] = requiredByCode.GetValueOrDefault(code, 0) + 1;
			}

			if (requiredByCode.Count == 0)
				return;

			bool changed = false;
			foreach ((int code, int requiredQty) in requiredByCode)
			{
				int currentQty = 0;
				foreach (PlayerCardShopInventoryItem item in _state.Inventory)
				{
					if (item.CardCode == code && item.Quantity > 0)
						currentQty += item.Quantity;
				}

				if (currentQty < requiredQty)
				{
					AddInventoryItemInternal(code, CardShopRarity.R, requiredQty - currentQty);
					changed = true;
				}
			}

			if (changed)
				SaveStateSafe();
		}
	}

	/// <summary>
	/// Returns the player's owned card quantities grouped by card code across all rarities in personal inventory.
	/// </summary>
	public IReadOnlyDictionary<int, int> GetOwnedCardCountsByCode()
	{
		lock (_sync)
		{
			var counts = new Dictionary<int, int>();
			foreach (PlayerCardShopInventoryItem item in _state.Inventory)
			{
				if (item.CardCode > 0 && item.Quantity > 0)
					counts[item.CardCode] = counts.GetValueOrDefault(item.CardCode, 0) + item.Quantity;
			}
			return counts;
		}
	}

	/// <summary>
	/// Credits Solo Mode / Mission Wall progression rewards (DP coins, free booster pack openings into player collection,
	/// and explicit reward cards) directly into <see cref="PlayerCardShopService"/>.
	/// </summary>
	public IReadOnlyDictionary<string, object?> GrantProgressionReward(
		int bonusCoins,
		string rewardPackId = "",
		int rewardPackCount = 0,
		int bonusCardCode = 0,
		CardShopRarity bonusCardRarity = CardShopRarity.UR,
		string reason = "")
	{
		lock (_sync)
		{
			int safeCoins = Math.Max(0, bonusCoins);
			_state.Coins += safeCoins;

			var parts = new List<string>();
			if (safeCoins > 0)
				parts.Add($"+{safeCoins} DP");

			var pulledCards = new List<object?>();
			int actualPacksGranted = 0;
			if (!string.IsNullOrWhiteSpace(rewardPackId) && rewardPackCount > 0)
			{
				int safePacks = Math.Clamp(rewardPackCount, 1, 20);
				BoosterPackDefinition? pack = _packs.FirstOrDefault(p =>
					string.Equals(p.Id, rewardPackId.Trim(), StringComparison.OrdinalIgnoreCase))
					?? _packs.FirstOrDefault();

				if (pack is not null)
				{
					actualPacksGranted = safePacks;
					EnsureDefaultBoxStockInternal(resetStockToQuota: false);
					if (_playablePool.Length > 0)
					{
						_state.PacksOpened += safePacks;
						for (int p = 0; p < safePacks; p++)
						{
							for (int i = 0; i < pack.CardsPerPack; i++)
							{
								bool isGuaranteedSlot = i == pack.CardsPerPack - 1;
								CardShopRarity rarity = RollPackRarity(pack, isGuaranteedSlot);
								NamedCard card = string.Equals(pack.PoolTag, "ego", StringComparison.OrdinalIgnoreCase)
									|| string.Equals(pack.Id, "ego_resonance_pack", StringComparison.OrdinalIgnoreCase)
									? PickRandomEgoArchetypeCardForRarity(rarity)
									: PickRandomCardForRarity(rarity);
								AddInventoryItemInternal(card.Id, rarity, 1);
								int market = ComputeMarketPrice(card.Id, rarity);
								pulledCards.Add(SerializeCardMeta(card.Id, rarity, market));
								CardPulledResonanceResolver?.Invoke(card.Id, rarity);
							}
						}
						parts.Add($"免费开启「{pack.Name}」×{safePacks}（获 {pulledCards.Count} 张新卡）");
					}
					else
					{
						_state.PackBoxStock[pack.Id] = _state.PackBoxStock.GetValueOrDefault(pack.Id, 0) + safePacks;
						parts.Add($"「{pack.Name}」×{safePacks}");
					}
				}
			}

			if (bonusCardCode > 0)
			{
				AddInventoryItemInternal(bonusCardCode, bonusCardRarity, 1);
				parts.Add($"[{FormatRarityBadge(bonusCardRarity)}]「{ResolveCardName(bonusCardCode)}」×1");
				CardPulledResonanceResolver?.Invoke(bonusCardCode, bonusCardRarity);
			}

			SaveStateSafe();
			string title = string.IsNullOrWhiteSpace(reason) ? "试炼与任务奖励" : reason.Trim();
			string rewardSummary = parts.Count > 0 ? string.Join("、", parts) : "进度已记录";
			string msg = $"🎁 {title}：{rewardSummary}！";
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["coins_gained"] = safeCoins;
			res["packs_granted"] = actualPacksGranted;
			res["pulled_cards"] = pulledCards;
			res["reward_card_code"] = bonusCardCode;
			return res;
		}
	}

	public (int Coins, int Reputation, bool IsOpen) GetEconomySummary()
	{
		lock (_sync)
		{
			return (_state.Coins, _state.Reputation, _isOpen);
		}
	}

	public bool TrySpendCoins(int amount, string reason = "")
	{
		if (amount <= 0)
			return true;
		lock (_sync)
		{
			if (_state.Coins < amount)
				return false;
			_state.Coins -= amount;
			SaveStateSafe();
			if (!string.IsNullOrWhiteSpace(reason))
				AppendLog($"-{amount} DP：{reason.Trim()}");
			return true;
		}
	}

	public IReadOnlyDictionary<string, object?> UpgradeShopTier()
	{
		lock (_sync)
		{
			ShopTierDefinition? next = GetNextTier();
			if (next is null)
				return BuildActionResult(false, "你的卡店已经达到最高星级【星辉殿堂级总店】！");

			if (_state.Coins < next.UpgradeCost)
				return BuildActionResult(false, $"星辉币不足（扩建需要 {next.UpgradeCost} DP，当前 {_state.Coins} DP）。");

			if (_state.Reputation < next.RequiredReputation)
				return BuildActionResult(false, $"店铺口碑不足（扩建需要 {next.RequiredReputation} 声望，当前 {_state.Reputation}）。多成交单卡或以牌促单即可快速积累口碑！");

			_state.Coins -= next.UpgradeCost;
			_state.ShopLevel = next.Level;
			SaveStateSafe();

			string msg = $"恭喜店铺成功扩建为【{next.Title}】！{next.PerkSummary}";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Upgrades one of the 4 interior shop facilities (Lv.0 → Lv.3).</summary>
	public IReadOnlyDictionary<string, object?> UpgradeFacility(string facilityId)
	{
		lock (_sync)
		{
			ShopFacilityDefinition? fac = _facilities.FirstOrDefault(f => string.Equals(f.Id, facilityId, StringComparison.OrdinalIgnoreCase));
			if (fac is null)
				return BuildActionResult(false, $"未知的店内设施：{facilityId}");

			if (_state.ShopLevel < fac.UnlockShopLevel)
				return BuildActionResult(false, $"「{fac.Name}」需店铺达到 Lv.{fac.UnlockShopLevel} 后解锁施工。");

			int curLv = GetFacilityLevelInternal(fac.Id);
			if (curLv >= fac.MaxLevel)
				return BuildActionResult(false, $"「{fac.Name}」已升至满级 Lv.{fac.MaxLevel}！");

			int cost = fac.BaseCost + curLv * fac.CostStep;
			if (_state.Coins < cost)
				return BuildActionResult(false, $"星辉币不足（升级「{fac.Name}」需要 {cost} DP，当前 {_state.Coins} DP）。");

			_state.Coins -= cost;
			int nextLv = curLv + 1;
			_state.FacilityLevels[fac.Id] = nextLv;
			if (string.Equals(fac.Id, "auto_logistics", StringComparison.OrdinalIgnoreCase))
			{
				foreach (BoosterPackDefinition p in _packs)
				{
					_state.PackRestockQuota[p.Id] = Math.Clamp(_state.PackRestockQuota.GetValueOrDefault(p.Id, p.DefaultQuota) + 2, 2, 20);
					_state.PackBoxStock[p.Id] = _state.PackBoxStock.GetValueOrDefault(p.Id, 0) + 2;
				}
			}

			SaveStateSafe();
			string msg = $"店内设施【{fac.Name}】已升级至 Lv.{nextLv}（当前总加成：+{nextLv * fac.EffectPerLevel}{fac.EffectUnit}）！";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public IReadOnlyDictionary<string, object?> GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	private bool TrySpawnCustomerInternal()
	{
		if (_state.Shelves.Count == 0 || _archetypes.Count == 0)
			return false;

		var targetedSlots = new HashSet<int>(_customers.Select(static c => c.TargetSlotIndex));
		var candidates = _state.Shelves.Where(s => !targetedSlots.Contains(s.SlotIndex)).ToList();
		if (candidates.Count == 0)
			candidates = [.. _state.Shelves];

		PlayerCardShopShelfSlot target = candidates[_rng.Next(candidates.Count)];
		int market = ShelfPrice(target);

		int roll = _rng.Next(100);
		CustomerArchetype vipArch = _archetypes.FirstOrDefault(static a => a.Id == "vip") ?? _archetypes[^1];
		CustomerArchetype colArch = _archetypes.FirstOrDefault(static a => a.Id == "collector") ?? _archetypes[0];
		CustomerArchetype cmpArch = _archetypes.FirstOrDefault(static a => a.Id == "competitive") ?? _archetypes[Math.Min(1, _archetypes.Count - 1)];
		CustomerArchetype brgArch = _archetypes.FirstOrDefault(static a => a.Id == "bargain") ?? _archetypes[Math.Min(2, _archetypes.Count - 1)];

		CustomerArchetype arch = (target.Rarity >= CardShopRarity.UR || _state.ShopLevel >= 3) && roll < 34
			? vipArch
			: roll < 60 ? colArch
			: roll < 84 ? cmpArch
			: brgArch;

		ShopTierDefinition tier = GetCurrentTier();
		int showcaseLv = GetFacilityLevelInternal("showcase_lighting");
		int signboardLv = GetFacilityLevelInternal("holo_signboard");

		int maxWilling = _rulesEngine.TryInvokeInt(
			"calc_customer_max_willing",
			out int scriptedMax,
			market,
			(double)arch.MaxWillingMult,
			(double)tier.PriceToleranceBonus,
			_state.Reputation,
			_state.AssignedStaff.Count,
			showcaseLv)
			? Math.Max(15, scriptedMax)
			: Math.Max(15, (int)MathF.Round(market * (arch.MaxWillingMult + tier.PriceToleranceBonus + Math.Min(0.16f, _state.Reputation * 0.0008f) + _state.AssignedStaff.Count * 0.06f + showcaseLv * 0.06f) / 5f) * 5);

		int baseOffer = Math.Max(15, (int)MathF.Round(market * (arch.BaseWillingMult + tier.PriceToleranceBonus * 0.5f + _state.AssignedStaff.Count * 0.03f + showcaseLv * 0.03f) / 5f) * 5);
		int initialOffer = _rulesEngine.TryInvokeInt(
			"calc_customer_initial_offer",
			out int scriptedOffer,
			market,
			target.AskPrice,
			maxWilling,
			(double)arch.BaseWillingMult,
			(double)tier.PriceToleranceBonus,
			_state.AssignedStaff.Count,
			showcaseLv)
			? Math.Max(15, scriptedOffer)
			: (target.AskPrice <= baseOffer
				? target.AskPrice
				: Math.Min(target.AskPrice, Math.Max((int)MathF.Round(market * 0.86f / 5f) * 5, Math.Min(maxWilling, (baseOffer + target.AskPrice) / 2))));

		string name = arch.Names[_rng.Next(arch.Names.Length)];
		string line = target.AskPrice <= baseOffer
			? $"这标价很公道！{initialOffer} DP 我直接全款买下！"
			: arch.BrowseLines[_rng.Next(arch.BrowseLines.Length)];

		float boostedPatience = arch.PatienceSeconds * (1f + _state.AssignedStaff.Count * 0.18f + signboardLv * 0.12f);
		var customer = new PlayerCardShopCustomer
		{
			CustomerId = $"cust_{++_customerSeq}",
			DisplayName = name,
			ArchetypeId = arch.Id,
			ArchetypeLabel = arch.Label,
			BotDeckId = PopularOpponentDeck(arch.BotDeckId),
			AccentHex = arch.AccentHex,
			HairHex = arch.HairHex,
			CloakHex = arch.CloakHex,
			TargetSlotIndex = target.SlotIndex,
			TargetCardCode = target.CardCode,
			TargetRarity = target.Rarity,
			OfferPrice = initialOffer,
			MaxWillingPrice = Math.Max(initialOffer, maxWilling),
			Patience = 1.0f,
			MaxPatienceSeconds = boostedPatience,
			RemainingSeconds = boostedPatience,
			SpeechLine = line,
		};

		_customers.Add(customer);
		AppendLog($"顾客「{customer.DisplayName}」进店看中了 {target.SlotIndex + 1} 号柜 [{ShelfBadge(target)}]「{MerchandiseName(target)}」，出价 {customer.OfferPrice} DP。");
		return true;
	}

	private void RemoveCustomersTargetingSlot(int slotIndex)
	{
		_customers.RemoveAll(c => c.TargetSlotIndex == slotIndex);
	}

	private CardShopRarity RollPackRarity(BoosterPackDefinition pack, bool guaranteed)
	{
		int r = _rng.Next(100);
		if (_rulesEngine.TryInvokeString(
			"roll_pack_rarity",
			out string rarityKey,
			pack.Id,
			pack.GuaranteedMinRarity.ToString(),
			guaranteed,
			r) &&
			Enum.TryParse<CardShopRarity>(rarityKey, ignoreCase: true, out CardShopRarity scriptedRarity))
		{
			return scriptedRarity;
		}

		CardShopRarity fallback = r < 2 ? CardShopRarity.UR : (r < 14 ? CardShopRarity.SR : (r < 48 ? CardShopRarity.R : CardShopRarity.N));
		return (guaranteed && fallback < pack.GuaranteedMinRarity) ? pack.GuaranteedMinRarity : fallback;
	}

	private NamedCard PickRandomCardForRarity(CardShopRarity rarity)
	{
		if (rarity >= CardShopRarity.UR && _playablePool.Length > 8)
		{
			for (int attempt = 0; attempt < 8; attempt++)
			{
				NamedCard candidate = _playablePool[_rng.Next(_playablePool.Length)];
				if (candidate.IsExtraCard() || candidate.Attack >= 2200 || candidate.Level >= 6)
					return candidate;
			}
		}
		return _playablePool[_rng.Next(_playablePool.Length)];
	}

	private NamedCard PickRandomEgoArchetypeCardForRarity(CardShopRarity rarity)
	{
		IReadOnlyList<DiyCardEntry> entries = OriginalEgoArchetypePack.Entries;
		if (entries.Count == 0)
			return PickRandomCardForRarity(rarity);

		if (rarity >= CardShopRarity.UR)
		{
			int[] aces =
			[
				OriginalEgoArchetypePack.EgoAceDragonCode,
				90000207,
				90000209,
				90000212,
				90000215,
			];
			int chosenId = aces[_rng.Next(aces.Length)];
			if (_cardById.TryGetValue(chosenId, out NamedCard? aceCard))
				return aceCard;
		}

		DiyCardEntry picked = entries[_rng.Next(entries.Count)];
		if (_cardById.TryGetValue(picked.Id, out NamedCard? found))
			return found;

		return picked.ToNamedCard();
	}

	private void AddInventoryItemInternal(int cardCode, CardShopRarity rarity, int deltaQty)
	{
		if (deltaQty <= 0)
			return;
		PlayerCardShopInventoryItem? existing = _state.Inventory.FirstOrDefault(i => i.CardCode == cardCode && i.Rarity == rarity);
		if (existing is not null)
		{
			existing.Quantity += deltaQty;
		}
		else
		{
			_state.Inventory.Add(new PlayerCardShopInventoryItem
			{
				CardCode = cardCode,
				Rarity = rarity,
				Quantity = deltaQty,
			});
		}
	}

	private string ResolveCardName(int cardCode) =>
		_cardById.TryGetValue(cardCode, out NamedCard? card) && !string.IsNullOrWhiteSpace(card.Name)
			? card.Name
			: $"原创卡牌 #{cardCode}";

	private static string FormatRarityBadge(CardShopRarity r) => r switch
	{
		CardShopRarity.SER => "SER 传说闪",
		CardShopRarity.UR => "UR 极罕",
		CardShopRarity.SR => "SR 精罕",
		CardShopRarity.R => "R 稀有",
		_ => "N 普通",
	};

	private Dictionary<string, object?> SerializeCardMeta(int cardCode, CardShopRarity rarity, int marketPrice)
	{
		_cardById.TryGetValue(cardCode, out NamedCard? card);
		string? artPath = card is not null ? _artPathResolver(card.Id, card.Alias) : _artPathResolver(cardCode, 0);
		bool isHot = IsCardMatchingDailyTrend(card, out _);
		return new Dictionary<string, object?>
		{
			["code"] = cardCode,
			["name"] = ResolveCardName(cardCode),
			["rarity"] = rarity.ToString(),
			["rarity_label"] = FormatRarityBadge(rarity),
			["market_price"] = marketPrice,
			["is_hot_trend"] = isHot,
			["card_type"] = card?.Type ?? 0,
			["attribute"] = card?.Attribute ?? 0,
			["attack"] = card?.Attack ?? 0,
			["defense"] = card?.Defense ?? 0,
			["level"] = card?.Level ?? 0,
			["art_path"] = artPath ?? "",
		};
	}

	private Dictionary<string, object?> BuildActionResult(bool success, string message) => new()
	{
		["success"] = success,
		["message"] = message,
		["snapshot"] = BuildSnapshotInternal(),
	};

	private Dictionary<string, object?> BuildSnapshotInternal()
	{
		ShopTierDefinition tier = GetCurrentTier();
		ShopTierDefinition? next = GetNextTier();
		(_, string trendTitle, string trendDetail) = GetDailyMarketTrendInfo();

		var shelfList = new List<object?>(tier.ShelfCapacity);
		for (int i = 0; i < tier.ShelfCapacity; i++)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == i);
			if (slot is null)
			{
				shelfList.Add(new Dictionary<string, object?>
				{
					["slot_index"] = i,
					["occupied"] = false,
				});
			}
			else
			{
				int liveMarket = ShelfPrice(slot);
				Dictionary<string, object?> d = SerializeCardMeta(slot.CardCode, slot.Rarity, liveMarket);
				d["name"] = MerchandiseName(slot);
				d["product_id"] = slot.ProductId;
				d["slot_index"] = i;
				d["occupied"] = true;
				d["ask_price"] = slot.AskPrice;
				d["listed_market_price"] = slot.MarketPriceAtList;
				shelfList.Add(d);
			}
		}

		var invList = _state.Inventory
			.Where(static i => i.Quantity > 0)
			.OrderByDescending(i => (int)i.Rarity)
			.ThenByDescending(i => ComputeMarketPrice(i.CardCode, i.Rarity))
			.Select(i =>
			{
				int m = ComputeMarketPrice(i.CardCode, i.Rarity);
				Dictionary<string, object?> d = SerializeCardMeta(i.CardCode, i.Rarity, m);
				d["quantity"] = i.Quantity;
				return (object?)d;
			})
			.ToList();

		var custList = _customers.Select(c =>
		{

			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == c.TargetSlotIndex);
			_cardById.TryGetValue(c.TargetCardCode, out NamedCard? tc);
			return (object?)new Dictionary<string, object?>
			{
				["customer_id"] = c.CustomerId,
				["name"] = c.DisplayName,
				["archetype_id"] = c.ArchetypeId,
				["archetype_label"] = c.ArchetypeLabel,
				["bot_deck_id"] = c.BotDeckId,
				["accent_hex"] = c.AccentHex,
				["hair_hex"] = c.HairHex,
				["cloak_hex"] = c.CloakHex,
				["slot_index"] = c.TargetSlotIndex,
				["card_code"] = c.TargetCardCode,
				["card_name"] = shelf is null ? "" : MerchandiseName(shelf),
				["card_type"] = tc?.Type ?? 0x21,
				["attribute"] = tc?.Attribute ?? 0x10,
				["level"] = tc?.Level ?? 4,
				["attack"] = tc?.Attack ?? 1600,
				["defense"] = tc?.Defense ?? 1200,
				["rarity"] = c.TargetRarity.ToString(),
				["rarity_label"] = FormatRarityBadge(c.TargetRarity),
				["ask_price"] = shelf?.AskPrice ?? c.OfferPrice,
				["market_price"] = shelf is null ? 0 : ShelfPrice(shelf),
				["offer_price"] = c.OfferPrice,
				["patience"] = c.Patience,
				["haggle_count"] = c.HaggleCount,
				["speech"] = c.SpeechLine,
			};
		}).ToList();

		EnsureDefaultBoxStockInternal(resetStockToQuota: false);
		var packList = _packs.Select(p =>
		{
			int effCost = ComputePackEffectiveCost(p);
			return (object?)new Dictionary<string, object?>
			{
				["id"] = p.Id,
				["name"] = p.Name,
				["subtitle"] = p.Subtitle,
				["cost"] = effCost,
				["base_cost"] = p.Cost,
				["cards_per_pack"] = p.CardsPerPack,
				["min_rarity"] = p.GuaranteedMinRarity.ToString(),
				["accent_hex"] = p.AccentHex,
				["box_stock"] = _state.PackBoxStock.GetValueOrDefault(p.Id, 0),
				["restock_quota"] = _state.PackRestockQuota.GetValueOrDefault(p.Id, p.DefaultQuota),
			};
		}).ToList();

		var tierList = _tiers.Select(t => (object?)new Dictionary<string, object?>
		{
			["level"] = t.Level,
			["title"] = t.Title,
			["shelf_capacity"] = t.ShelfCapacity,
			["max_customers"] = t.MaxCustomers,
			["upgrade_cost"] = t.UpgradeCost,
			["required_rep"] = t.RequiredReputation,
			["price_tolerance"] = (int)MathF.Round(t.PriceToleranceBonus * 100f),
			["perk"] = t.PerkSummary,
			["is_current"] = t.Level == _state.ShopLevel,
			["is_unlocked"] = t.Level <= _state.ShopLevel,
		}).ToList();

		var facilityList = _facilities.Select(f =>
		{
			int lv = GetFacilityLevelInternal(f.Id);
			int nextCost = lv < f.MaxLevel ? f.BaseCost + lv * f.CostStep : 0;
			return (object?)new Dictionary<string, object?>
			{
				["id"] = f.Id,
				["name"] = f.Name,
				["category"] = f.Category,
				["subtitle"] = f.Subtitle,
				["icon"] = f.IconKey,
				["accent_hex"] = f.AccentHex,
				["level"] = lv,
				["max_level"] = f.MaxLevel,
				["next_cost"] = nextCost,
				["effect_per_level"] = f.EffectPerLevel,
				["effect_unit"] = f.EffectUnit,
				["current_bonus_label"] = lv > 0 ? $"+{lv * f.EffectPerLevel}{f.EffectUnit}" : "尚未建造",
				["next_bonus_label"] = lv < f.MaxLevel ? $"下一级：+{(lv + 1) * f.EffectPerLevel}{f.EffectUnit}" : "已达满级",
				["unlock_shop_level"] = f.UnlockShopLevel,
				["is_unlocked"] = _state.ShopLevel >= f.UnlockShopLevel,
			};
		}).ToList();

		var staffList = _state.AssignedStaff.Select(static s => (object?)new Dictionary<string, object?>
		{
			["npc_id"] = s.NpcId,
			["name"] = s.DisplayName,
			["accent_hex"] = s.AccentHex,
			["favorability"] = s.Favorability,
		}).ToList();

		int maxStaff = ComputeMaxStaffCapacity(_state.ShopLevel);
		string staffBonusLabel = _state.AssignedStaff.Count > 0
			? $"驻店 {_state.AssignedStaff.Count}/{maxStaff} 人 · 客流 +{_state.AssignedStaff.Count * 11}% · 溢价 +{_state.AssignedStaff.Count * 6}%"
			: $"暂未派遣店员（0/{maxStaff} · 可在角色情报中委派伙伴或卡灵驻店）";

		int recyclableSurplusCount = _state.Inventory
			.Where(static i => i.Rarity <= CardShopRarity.R && i.Quantity > 2)
			.Sum(static i => i.Quantity - 2);

		return new Dictionary<string, object?>
		{
			["shop_name"] = _state.ShopName,
			["is_open"] = _isOpen,
			["coins"] = _state.Coins,
			["reputation"] = _state.Reputation,
			["shop_level"] = _state.ShopLevel,
			["max_shop_level"] = _tiers.Count,
			["tier_title"] = tier.Title,
			["tier_perk"] = tier.PerkSummary,
			["shelf_capacity"] = tier.ShelfCapacity,
			["max_customers"] = tier.MaxCustomers,
			["total_sales"] = _state.TotalSalesCount,
			["total_revenue"] = _state.TotalRevenue,
			["today_revenue"] = _state.TodayRevenue,
			["packs_opened"] = _state.PacksOpened,
			["shop_duels_won"] = _state.ShopDuelsWon,
			["restock_cycles"] = _state.RestockCyclesCompleted,
			["market_day"] = _state.MarketDaySeed,
			["market_trend_title"] = trendTitle,
			["market_trend_detail"] = trendDetail,
			["recyclable_surplus_count"] = recyclableSurplusCount,
			["assigned_staff"] = staffList,
			["assigned_staff_count"] = _state.AssignedStaff.Count,
			["max_staff"] = maxStaff,
			["staff_bonus_label"] = staffBonusLabel,
			["delegated"] = _state.Delegated,
			["staff_sales"] = _state.StaffSales,
			["playable_card_pool_count"] = _playablePool.Length,
			["has_next_tier"] = next is not null,
			["next_tier_title"] = next?.Title ?? "已达最高星级",
			["next_tier_cost"] = next?.UpgradeCost ?? 0,
			["next_tier_rep"] = next?.RequiredReputation ?? 0,
			["next_tier_perk"] = next?.PerkSummary ?? "全部 12 格殿堂展柜与最高贵宾溢价均已解锁！",
			["shelves"] = shelfList,
			["inventory"] = invList,
			["customers"] = custList,
			["packs"] = packList,
			["tiers"] = tierList,
			["facilities"] = facilityList,
			["logs"] = _recentLog.Cast<object?>().ToList(),
		};
	}

	private void AppendLog(string entry)
	{
		_recentLog.Insert(0, entry);
		if (_recentLog.Count > 16)
			_recentLog.RemoveAt(_recentLog.Count - 1);
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			File.WriteAllText(_saveFilePath, json);
		}
		catch
		{
		}
	}
}
