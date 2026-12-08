using System.Text.Json;
using System.Text.Json.Serialization;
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
	string AccentHex);

public sealed record ShopTierDefinition(
	int Level,
	string Title,
	int ShelfCapacity,
	int MaxCustomers,
	int UpgradeCost,
	int RequiredReputation,
	float PriceToleranceBonus,
	string PerkSummary);

public sealed class PlayerCardShopInventoryItem
{
	public int CardCode { get; set; }
	public CardShopRarity Rarity { get; set; }
	public int Quantity { get; set; }
}

public sealed class PlayerCardShopShelfSlot
{
	public int SlotIndex { get; set; }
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
	public int Version { get; set; } = 2;
	public string ShopName { get; set; } = "玩家星辉卡店";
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
	public List<ShopStaffMember> AssignedStaff { get; set; } = [];
	public List<PlayerCardShopInventoryItem> Inventory { get; set; } = [];
	public List<PlayerCardShopShelfSlot> Shelves { get; set; } = [];
}

/// <summary>
/// 纯 C# 开放世界「玩家开店 · 卖卡牌」权威仿真引擎（零 Godot 依赖、100% 原创合规、完整支持外挂 BYOD 卡库与本体原创卡库）：
/// 负责卡包批发进货与拆包、货架陈列与动态市价、访客顾客到店/砍价/以牌促单、店铺升级扩架与 JSON 存档。
/// </summary>
public sealed class PlayerCardShopService
{
	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly IReadOnlyList<BoosterPackDefinition> s_packs =
	[
		new(
			Id: "starter_pack",
			Name: "星辉入门补充包",
			Subtitle: "5 张随机卡牌 · 保底 1 张 R+，适合快速铺满货架走量",
			Cost: 80,
			CardsPerPack: 5,
			GuaranteedMinRarity: CardShopRarity.R,
			AccentHex: "#38BDF8"),
		new(
			Id: "ego_resonance_pack",
			Name: "✦ Ego·自我共鸣主题包",
			Subtitle: "5 张 100% 原创「Ego」系列怪兽/魔法/陷阱 · 保底 1 张 SR+ 自我核心卡！",
			Cost: 180,
			CardsPerPack: 5,
			GuaranteedMinRarity: CardShopRarity.SR,
			AccentHex: "#22D3EE"),
		new(
			Id: "master_pack",
			Name: "大师精选卡包",
			Subtitle: "5 张随机卡牌 · 保底 1 张 SR+，高概率爆出高价 UR 罕贵卡",
			Cost: 220,
			CardsPerPack: 5,
			GuaranteedMinRarity: CardShopRarity.SR,
			AccentHex: "#A855F7"),
		new(
			Id: "legend_box",
			Name: "传说异画珍藏盒",
			Subtitle: "5 张精选闪卡 · 保底 1 张 UR/SER 镇店神卡，收藏家高价抢购！",
			Cost: 520,
			CardsPerPack: 5,
			GuaranteedMinRarity: CardShopRarity.UR,
			AccentHex: "#F59E0B"),
	];

	private static readonly IReadOnlyList<ShopTierDefinition> s_tiers =
	[
		new(1, "Lv.1 街角星辉卡摊", ShelfCapacity: 4, MaxCustomers: 2, UpgradeCost: 0, RequiredReputation: 0, PriceToleranceBonus: 0.00f, "4 格展示货架 · 最多 2 位顾客同时排队"),
		new(2, "Lv.2 精品星辉卡屋", ShelfCapacity: 6, MaxCustomers: 3, UpgradeCost: 600, RequiredReputation: 35, PriceToleranceBonus: 0.08f, "6 格展示货架 · 最多 3 位顾客 · 顾客容忍溢价 +8%"),
		new(3, "Lv.3 传说决斗旗舰店", ShelfCapacity: 8, MaxCustomers: 4, UpgradeCost: 1500, RequiredReputation: 110, PriceToleranceBonus: 0.16f, "8 格展示货架 · 最多 4 位顾客 · 贵宾出价 +16%"),
	];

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
		string[] BrowseLines);

	private static readonly CustomerArchetype[] s_archetypes =
	[
		new(
			Id: "collector",
			Label: "罕贵收藏家",
			Names: ["收藏家 · 希露", "卡册藏家 · 诺亚", "异画猎人 · 薇薇"],
			AccentHex: "#C084FC",
			HairHex: "#E9D5FF",
			CloakHex: "#581C87",
			BaseWillingMult: 1.04f,
			MaxWillingMult: 1.32f,
			PatienceSeconds: 75f,
			BrowseLines:
			[
				"这张卡品相真不错！我愿意出高价收进卡册。",
				"终于在星辉城里刷到这张稀有单卡了，开个价吧店长！",
			]),
		new(
			Id: "competitive",
			Label: "竞技牌手",
			Names: ["竞技牌手 · 岚", "上位构筑师 · 泽", "大赛选手 · 莉娜"],
			AccentHex: "#38BDF8",
			HairHex: "#7DD3FC",
			CloakHex: "#0C4A6E",
			BaseWillingMult: 0.98f,
			MaxWillingMult: 1.20f,
			PatienceSeconds: 60f,
			BrowseLines:
			[
				"我主卡组正好差这一张！顺便能和店长实战试牌吗？",
				"价格合适我直接秒了，顺带想切磋一局检验手感！",
			]),
		new(
			Id: "bargain",
			Label: "砍价达人",
			Names: ["淘卡达人 · 帕克", "省钱牌手 · 柚子", "跳蚤买家 · 阿哲"],
			AccentHex: "#34D399",
			HairHex: "#6EE7B7",
			CloakHex: "#065F46",
			BaseWillingMult: 0.86f,
			MaxWillingMult: 1.08f,
			PatienceSeconds: 55f,
			BrowseLines:
			[
				"老板，老顾客了能不能便宜点？合适我立刻带走！",
				"这价位稍微有点高呀，要是能稍微让步我就成交！",
			]),
		new(
			Id: "vip",
			Label: "星辉贵宾",
			Names: ["星辉贵宾 · 赛琳", "豪气赞助商 · 维克", "远方商会 · 琉璃"],
			AccentHex: "#FBBF24",
			HairHex: "#FDE68A",
			CloakHex: "#78350F",
			BaseWillingMult: 1.15f,
			MaxWillingMult: 1.48f,
			PatienceSeconds: 80f,
			BrowseLines:
			[
				"久仰星辉卡店大名！这张镇店好卡我直接溢价拿下！",
				"只要品质够稀有，星辉币不是问题，请店长割爱！",
			]),
	];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly Func<int, int, string?> _artPathResolver;
	private readonly Random _rng;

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
		int? deterministicSeed = null)
	{
		_saveFilePath = saveFilePath;
		_cardRepo = cardRepo ?? throw new ArgumentNullException(nameof(cardRepo));
		_artPathResolver = artPathResolver ?? ((_, _) => null);
		_rng = deterministicSeed.HasValue ? new Random(deterministicSeed.Value) : new Random();

		RebuildCardPool(cardRepo);
		LoadOrInitializeState();
	}

	/// <summary>
	/// Optional resonance callback wired by <see cref="EraRpgWorldService"/>: when a card is pulled from a booster pack,
	/// returns the display name of any newly awakened Card Spirit (or null if none awakened).
	/// </summary>
	public Func<int, CardShopRarity, string?>? CardPulledResonanceResolver { get; set; }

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
		get { lock (_sync) return Math.Min(3, _state.ShopLevel + 1); }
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
			copy.ShopName = string.IsNullOrWhiteSpace(copy.ShopName) ? "玩家星辉卡店" : copy.ShopName.Trim();
			copy.ShopLevel = Math.Clamp(copy.ShopLevel, 1, s_tiers.Count);
			copy.Inventory ??= [];
			copy.Shelves ??= [];
			copy.PackBoxStock ??= new(StringComparer.OrdinalIgnoreCase);
			copy.PackRestockQuota ??= new(StringComparer.OrdinalIgnoreCase);
			copy.AssignedStaff ??= [];
			_state = copy;
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			_customers.Clear();
			_isOpen = false;
			SaveStateSafe();
		}
	}

	public void ResetForNewGame(int startingCoins, int startingReputation = 10, string shopName = "玩家星辉卡店")
	{
		lock (_sync)
		{
			_customers.Clear();
			_recentLog.Clear();
			_isOpen = false;
			_state = new PlayerCardShopSaveData
			{
				Version = 2,
				ShopName = string.IsNullOrWhiteSpace(shopName) ? "玩家星辉卡店" : shopName.Trim(),
				Coins = Math.Max(0, startingCoins),
				Reputation = Math.Max(0, startingReputation),
				ShopLevel = 1,
				MarketDaySeed = 1,
			};
			EnsureDefaultBoxStockInternal(resetStockToQuota: true);
			GrantStarterStock();
			SaveStateSafe();
			AppendLog($"✦ 新旅程卡店已筹备就绪：启动资金 {_state.Coins} 星币、初始口碑 {_state.Reputation}！");
		}
	}

	public static IReadOnlyList<BoosterPackDefinition> PackCatalog => s_packs;
	public static IReadOnlyList<ShopTierDefinition> TierCatalog => s_tiers;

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
					_state.ShopName = string.IsNullOrWhiteSpace(_state.ShopName) ? "玩家星辉卡店" : _state.ShopName.Trim();
					_state.ShopLevel = Math.Clamp(_state.ShopLevel, 1, s_tiers.Count);
					_state.Inventory ??= [];
					_state.Shelves ??= [];
					_state.PackBoxStock ??= new(StringComparer.OrdinalIgnoreCase);
					_state.PackRestockQuota ??= new(StringComparer.OrdinalIgnoreCase);
					_state.AssignedStaff ??= [];
					loaded = true;
				}
			}
			catch
			{
				// Fall back cleanly to fresh state if save file is corrupt
			}
		}

		if (!loaded)
		{
			_state = new PlayerCardShopSaveData
			{
				ShopName = "玩家星辉卡店",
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

		AppendLog("欢迎回到「" + _state.ShopName + "」！上架卡牌并点击【开始营业】即可吸引街区牌手上门选购。");
	}

	private void EnsureDefaultBoxStockInternal(bool resetStockToQuota)
	{
		foreach (BoosterPackDefinition pack in s_packs)
		{
			int defaultQuota = pack.Id switch
			{
				"starter_pack" => 8,
				"ego_resonance_pack" => 6,
				"master_pack" => 5,
				"legend_box" => 3,
				_ => 6,
			};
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

		// Give the player 6 diverse starter singles (including 1 SR centerpiece) so Minute 1 is immediately playable!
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

		// Pre-list 2 cards on shelves 0 and 1 at fair market value so opening the shop attracts customers right away!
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
		int idx = Math.Clamp(_state.ShopLevel - 1, 0, s_tiers.Count - 1);
		return s_tiers[idx];
	}

	public ShopTierDefinition? GetNextTier()
	{
		int idx = _state.ShopLevel;
		return idx < s_tiers.Count ? s_tiers[idx] : null;
	}

	/// <summary>Deterministically calculates fair market StarCoin price for any card + rarity with gentle daily trend.</summary>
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

		if (_cardById.TryGetValue(cardCode, out NamedCard? card))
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

		// Deterministic ±14% market trend per card & day seed
		uint h = unchecked((uint)(cardCode * 73856093) ^ (uint)(_state.MarketDaySeed * 19349663) ^ (uint)((int)rarity * 83492791));
		h ^= h >> 16;
		h *= 0x85ebca6bU;
		float trend = 0.88f + (h % 280) / 1000f; // [0.88 .. 1.16]
		return Math.Max(15, (int)MathF.Round(baseVal * trend / 5f) * 5);
	}

	public IReadOnlyDictionary<string, object?> SetOpen(bool open)
	{
		lock (_sync)
		{
			if (open && _state.Shelves.Count == 0)
			{
				return BuildActionResult(false, "货架还是空的！请先到【进货/仓库】把卡牌上架，或点【一键自动满架】再开门营业。");
			}

			_isOpen = open;
			if (_isOpen)
			{
				_spawnCooldownSeconds = 1.4f; // First customer walks in shortly after opening!
				AppendLog($"🟢「{_state.ShopName}」正式开门营业！当前陈列 {_state.Shelves.Count} 张待售卡牌。");
				if (_customers.Count == 0 && _state.Shelves.Count > 0)
					TrySpawnCustomerInternal();
				return BuildActionResult(true, $"「{_state.ShopName}」已开始营业，星辉城访客正在陆续前来选购卡牌。");
			}
			else
			{
				_customers.Clear();
				_state.MarketDaySeed++;
				SaveStateSafe();
				AppendLog($"🔴「{_state.ShopName}」已打烊歇业（今日累计营收 {_state.TodayRevenue} 星币，明日市价已刷新）。");
				return BuildActionResult(true, "🔴 已打烊收摊，明日卡牌市场行情已刷新。");
			}
		}
	}

	public IReadOnlyDictionary<string, object?> RenameShop(string newName)
	{
		lock (_sync)
		{
			string clean = (newName ?? "").Trim();
			if (clean.Length < 2 || clean.Length > 18)
				return BuildActionResult(false, "店铺名称需在 2~18 个字符之间。");

			_state.ShopName = clean;
			SaveStateSafe();
			AppendLog($"✦ 店铺招牌已更换为「{clean}」。");
			return BuildActionResult(true, $"✦ 已更名为「{clean}」！");
		}
	}

	/// <summary>Buys a wholesale booster pack, opens 5 cards with guaranteed rarity rules, and adds them to player stock.</summary>
	public IReadOnlyDictionary<string, object?> BuyAndOpenPack(string packId)
	{
		lock (_sync)
		{
			BoosterPackDefinition? pack = s_packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, $"未知卡包类型：{packId}");

			if (_playablePool.Length == 0)
				return BuildActionResult(false, "当前没有可用的卡牌数据库，无法拆包。");

			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int stock = _state.PackBoxStock.TryGetValue(pack.Id, out int st) ? st : 0;
			if (stock <= 0)
				return BuildActionResult(false, $"「{pack.Name}」当前箱柜库存已空！可点击【批量补货进箱】或就寝次日自动补货。");

			if (_state.Coins < pack.Cost)
				return BuildActionResult(false, $"星辉币不足（需要 {pack.Cost}，当前 {_state.Coins}）。可以卖卡或打一场决斗赚星币！");

			_state.Coins -= pack.Cost;
			_state.PackBoxStock[pack.Id] = Math.Max(0, stock - 1);
			_state.PacksOpened++;

			var pulledCards = new List<object?>(pack.CardsPerPack);
			var unlockedSpirits = new List<string>();
			CardShopRarity bestPull = CardShopRarity.N;

			for (int i = 0; i < pack.CardsPerPack; i++)
			{
				bool isGuaranteedSlot = i == pack.CardsPerPack - 1;
				CardShopRarity rarity = RollPackRarity(pack, isGuaranteedSlot);
				if (rarity > bestPull)
					bestPull = rarity;

				NamedCard card = string.Equals(pack.Id, "ego_resonance_pack", StringComparison.OrdinalIgnoreCase)
					? PickRandomEgoArchetypeCardForRarity(rarity)
					: PickRandomCardForRarity(rarity);
				AddInventoryItemInternal(card.Id, rarity, 1);

				int market = ComputeMarketPrice(card.Id, rarity);
				pulledCards.Add(SerializeCardMeta(card.Id, rarity, market));

				// Card Spirit Resonance check (inspired by eraOCG2 CARD_SHOP spirit unlock!)
				string? awakened = CardPulledResonanceResolver?.Invoke(card.Id, rarity);
				if (!string.IsNullOrWhiteSpace(awakened) && !unlockedSpirits.Contains(awakened, StringComparer.Ordinal))
					unlockedSpirits.Add(awakened);
			}

			SaveStateSafe();
			string bestTag = FormatRarityBadge(bestPull);
			string spiritSuffix = unlockedSpirits.Count > 0
				? $" ✨ 灵魂共鸣！唤醒卡灵：{string.Join("、", unlockedSpirits)}！"
				: "";
			string msg = $"🎁 拆开「{pack.Name}」获得 {pack.CardsPerPack} 张卡！最高出货：{bestTag}{spiritSuffix}";
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["pulled_cards"] = pulledCards;
			res["best_rarity"] = bestPull.ToString();
			res["unlocked_spirits"] = unlockedSpirits.Cast<object?>().ToList();
			return res;
		}
	}

	/// <summary>
	/// Restocks all booster pack boxes up to their configured quota.
	/// Daily morning auto-restock is complimentary wholesale delivery; manual express restock charges a small courier fee (40 DP).
	/// </summary>
	public IReadOnlyDictionary<string, object?> RestockAllBoxes(bool isDailyAutoRestock = false)
	{
		lock (_sync)
		{
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int missingTotal = 0;
			foreach (BoosterPackDefinition pack in s_packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, 6);
				int cur = _state.PackBoxStock.GetValueOrDefault(pack.Id, 0);
				if (cur < quota)
					missingTotal += (quota - cur);
			}

			if (missingTotal <= 0)
				return BuildActionResult(true, "全部卡包箱柜目前库存已满，无需额外补货。");

			const int expressFee = 40;
			if (!isDailyAutoRestock)
			{
				if (_state.Coins < expressFee)
					return BuildActionResult(false, $"紧急物流进箱需要 {expressFee} 星辉币（当前 {_state.Coins}），也可就寝至次日免费自动补货。");
				_state.Coins -= expressFee;
			}

			foreach (BoosterPackDefinition pack in s_packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, 6);
				_state.PackBoxStock[pack.Id] = Math.Max(_state.PackBoxStock.GetValueOrDefault(pack.Id, 0), quota);
			}
			_state.RestockCyclesCompleted++;
			SaveStateSafe();

			string msg = isDailyAutoRestock
				? $"📦 晨间星轨物流已送达：共为卡店补满 {missingTotal} 包卡箱库存！"
				: $"📦 紧急补货完成（-{expressFee} 星币）：全部卡包箱柜已补充 +{missingTotal} 包！";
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
			BoosterPackDefinition? pack = s_packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, $"未知卡包类型：{packId}");
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int cur = _state.PackRestockQuota.GetValueOrDefault(pack.Id, 6);
			int next = Math.Clamp(cur + delta, 2, 15);
			_state.PackRestockQuota[pack.Id] = next;
			SaveStateSafe();
			string msg = $"📋 已将「{pack.Name}」每日自动进箱配额调整为 {next} 包。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>
	/// Toggles an unlocked character or Card Spirit as an assigned Card Shop Staff member.
	/// Staff speed up customer visits, increase customer patience &amp; price tolerance, and generate passive daily DP!
	/// </summary>
	public (bool IsNowAssigned, string Message) ToggleShopStaff(string npcId, string displayName, string accentHex, int favorability)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return (false, "无效的店员角色。");

		lock (_sync)
		{
			ShopStaffMember? existing = _state.AssignedStaff.FirstOrDefault(s => string.Equals(s.NpcId, npcId, StringComparison.Ordinal));
			if (existing is not null)
			{
				_state.AssignedStaff.Remove(existing);
				SaveStateSafe();
				string offMsg = $"已将「{existing.DisplayName}」调离卡店店员岗位（当前店员 {_state.AssignedStaff.Count}/{Math.Min(3, _state.ShopLevel + 1)}）。";
				AppendLog(offMsg);
				return (false, offMsg);
			}

			int maxStaff = Math.Min(3, _state.ShopLevel + 1);
			if (_state.AssignedStaff.Count >= maxStaff)
				return (false, $"当前店铺等级最多派遣 {maxStaff} 名店员（升级卡店可解锁更多编制）。");

			_state.AssignedStaff.Add(new ShopStaffMember
			{
				NpcId = npcId,
				DisplayName = string.IsNullOrWhiteSpace(displayName) ? npcId : displayName,
				AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex,
				Favorability = Math.Max(0, favorability),
			});
			SaveStateSafe();
			string onMsg = $"🏪 已派遣「{displayName}」驻守星辉卡店（客流加速、出价+6%、每日自动创收）！";
			AppendLog(onMsg);
			return (true, onMsg);
		}
	}

	/// <summary>
	/// Computes and deposits passive daily revenue earned by assigned Card Shop staff when advancing to a new day.
	/// </summary>
	public (int CoinsEarned, int RepEarned, int StaffCount, string Summary) ApplyDailyStaffPassiveRevenue()
	{
		lock (_sync)
		{
			_state.TodayRevenue = 0;
			int count = _state.AssignedStaff.Count;
			if (count == 0)
				return (0, 0, 0, "");

			int coins = 0;
			int rep = 0;
			foreach (ShopStaffMember staff in _state.AssignedStaff)
			{
				coins += 50 + Math.Clamp(staff.Favorability / 10, 0, 70);
				rep += 3;
			}
			_state.Coins += coins;
			_state.Reputation += rep;
			_state.TotalRevenue += coins;
			SaveStateSafe();

			string names = string.Join("、", _state.AssignedStaff.Select(static s => s.DisplayName.Split('·')[^1].Trim()));
			string summary = $"🏪 驻店店员（{names}）昨日代班结算：创收 +{coins} DP、口碑 +{rep}！";
			AppendLog(summary);
			return (coins, rep, count, summary);
		}
	}

	/// <summary>Lists 1 copy of an inventory card onto a specific shelf slot at <paramref name="askPrice"/>.</summary>
	public IReadOnlyDictionary<string, object?> ListCardOnShelf(int slotIndex, int cardCode, CardShopRarity rarity, int askPrice)
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			if (slotIndex < 0 || slotIndex >= tier.ShelfCapacity)
				return BuildActionResult(false, $"货架编号越界（当前等级开放 1~{tier.ShelfCapacity} 号货架）。");

			PlayerCardShopInventoryItem? inv = _state.Inventory.FirstOrDefault(i => i.CardCode == cardCode && i.Rarity == rarity && i.Quantity > 0);
			if (inv is null)
				return BuildActionResult(false, "仓库中已没有该稀有度的这张卡牌。");

			// If the slot already holds another card, return the old one to inventory cleanly
			PlayerCardShopShelfSlot? existing = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (existing is not null)
			{
				AddInventoryItemInternal(existing.CardCode, existing.Rarity, 1);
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
			string msg = $"📦 已将 [{rarity}] {cardName} 上架至 {slotIndex + 1} 号货架，标价 {clampedPrice} 星币。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Convenience one-click auto-fill: fills all empty shelf slots with highest-value inventory cards at +10% smart pricing.</summary>
	public IReadOnlyDictionary<string, object?> AutoStockEmptyShelves()
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			int filled = 0;

			for (int slot = 0; slot < tier.ShelfCapacity; slot++)
			{
				if (_state.Shelves.Any(s => s.SlotIndex == slot))
					continue;
				if (_state.Inventory.Count == 0)
					break;

				// Pick highest market-value card in inventory first
				PlayerCardShopInventoryItem best = _state.Inventory
					.OrderByDescending(i => ComputeMarketPrice(i.CardCode, i.Rarity))
					.First();
				int market = ComputeMarketPrice(best.CardCode, best.Rarity);
				int smartPrice = Math.Max(15, (int)MathF.Round(market * 1.10f / 5f) * 5);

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
				return BuildActionResult(false, _state.Inventory.Count == 0 ? "仓库暂无余卡，请先批发卡包拆包进货！" : "所有货架均已摆满卡牌！");

			_state.Shelves.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
			SaveStateSafe();
			string msg = $"✨ 一键自动补货完成！已为 {filled} 个空货架按推荐精品价（市价 +10%）陈列好卡牌。";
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
				return BuildActionResult(false, "该货架已经是空的。");

			AddInventoryItemInternal(slot.CardCode, slot.Rarity, 1);
			_state.Shelves.Remove(slot);
			RemoveCustomersTargetingSlot(slotIndex);
			SaveStateSafe();

			string msg = $"↩ 已将 {slotIndex + 1} 号货架的 {ResolveCardName(slot.CardCode)} 收回仓库。";
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Ticks customer arrivals &amp; patience while the player is exploring or running the shop in the open world.</summary>
	public bool TickWorld(float deltaSeconds)
	{
		if (deltaSeconds <= 0f)
			return false;

		lock (_sync)
		{
			if (!_isOpen)
				return false;

			bool changed = false;

			// 1. Decay patience of waiting customers
			for (int i = _customers.Count - 1; i >= 0; i--)
			{
				PlayerCardShopCustomer c = _customers[i];
				c.RemainingSeconds = MathF.Max(0f, c.RemainingSeconds - deltaSeconds);
				c.Patience = c.MaxPatienceSeconds > 0.1f ? Math.Clamp(c.RemainingSeconds / c.MaxPatienceSeconds, 0f, 1f) : 0f;
				if (c.RemainingSeconds <= 0f)
				{
					AppendLog($"💨 {c.DisplayName} 等得有点久，遗憾地离开了卡店。");
					_customers.RemoveAt(i);
					changed = true;
				}
			}

			// 2. Spawn new customers if shelves have cards and queue has space
			ShopTierDefinition tier = GetCurrentTier();
			if (_state.Shelves.Count > 0 && _customers.Count < tier.MaxCustomers)
			{
				_spawnCooldownSeconds -= deltaSeconds;
				if (_spawnCooldownSeconds <= 0f)
				{
					if (TrySpawnCustomerInternal())
						changed = true;
					float pace = _state.ShopLevel >= 3 ? 6.5f : (_state.ShopLevel == 2 ? 8.5f : 11.0f);
					float staffPaceMult = MathF.Max(0.68f, 1.0f - _state.AssignedStaff.Count * 0.11f);
					_spawnCooldownSeconds = pace * staffPaceMult + (float)_rng.NextDouble() * 4.0f;
				}
			}

			return changed;
		}
	}

	/// <summary>Handles player checkout interaction: <c>accept</c>, <c>haggle</c>, <c>refuse</c>, or <c>duel</c>.</summary>
	public IReadOnlyDictionary<string, object?> ServeCustomer(string customerId, string action)
	{
		lock (_sync)
		{
			PlayerCardShopCustomer? cust = _customers.FirstOrDefault(c => string.Equals(c.CustomerId, customerId, StringComparison.Ordinal));
			if (cust is null)
				return BuildActionResult(false, "该顾客已经离开柜台。");

			string act = (action ?? "").Trim().ToLowerInvariant();
			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == cust.TargetSlotIndex && s.CardCode == cust.TargetCardCode);

			switch (act)
			{
				case "accept":
				{
					if (shelf is null)
					{
						_customers.Remove(cust);
						return BuildActionResult(false, "货架上这张卡已被下架或售出。");
					}

					int earned = Math.Max(10, cust.OfferPrice);
					int repGain = cust.TargetRarity switch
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
					_state.Shelves.Remove(shelf);
					_customers.Remove(cust);
					RemoveCustomersTargetingSlot(shelf.SlotIndex);
					SaveStateSafe();

					string msg = $"💰 成交！向「{cust.DisplayName}」售出 [{shelf.Rarity}] {ResolveCardName(shelf.CardCode)}，入账 +{earned} 星币，口碑 +{repGain}！";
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
						return BuildActionResult(false, "目标卡牌已不在货架上。");
					}

					cust.HaggleCount++;
					int desiredRaise = Math.Max(10, (int)MathF.Round(cust.OfferPrice * 1.15f / 5f) * 5);
					if (desiredRaise <= cust.MaxWillingPrice && cust.HaggleCount <= 2)
					{
						cust.OfferPrice = desiredRaise;
						cust.RemainingSeconds = MathF.Max(12f, cust.RemainingSeconds - 10f);
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = $"好吧店长算你厉害，我加价到 {cust.OfferPrice} 星币，成交吗？";
						string msg = $"💬 议价成功！「{cust.DisplayName}」同意将出价提高至 {cust.OfferPrice} 星币！";
						AppendLog(msg);
						return BuildActionResult(true, msg);
					}
					else
					{
						// Counter-offer exceeded customer's ceiling!
						if (cust.HaggleCount >= 2 || cust.Patience < 0.42f)
						{
							_customers.Remove(cust);
							string msg = $"😅 抬价太狠了！「{cust.DisplayName}」摇摇头转身离开了卡店。";
							AppendLog(msg);
							return BuildActionResult(false, msg);
						}

						cust.RemainingSeconds = MathF.Max(10f, cust.RemainingSeconds * 0.55f);
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = $"这真的太贵了……{cust.OfferPrice} 星币已经是我的底线了！";
						string warn = $"⚠「{cust.DisplayName}」拒绝再加价（耐心下降），当前最高仍出 {cust.OfferPrice} 星币。";
						AppendLog(warn);
						return BuildActionResult(false, warn);
					}
				}

				case "duel":
				{
					string msg = $"⚔ 接受「{cust.DisplayName}」的以牌促单挑战！完成决斗后对方将以 +25% 溢价买单并赠予星币赏金！";
					AppendLog(msg);
					var res = BuildActionResult(true, msg);
					res["launch_duel"] = true;
					res["customer_id"] = cust.CustomerId;
					res["customer_name"] = cust.DisplayName;
					return res;
				}

				case "refuse":
				default:
				{
					_customers.Remove(cust);
					string msg = $"👋 已礼貌婉拒「{cust.DisplayName}」的报价。";
					AppendLog(msg);
					return BuildActionResult(true, msg);
				}
			}
		}
	}

	/// <summary>Rewards the player when returning to the open world after a shop customer duel or town duel.</summary>
	public IReadOnlyDictionary<string, object?> ClaimDuelReward(string? customerId = null)
	{
		lock (_sync)
		{
			int baseBounty = 120 + _state.ShopLevel * 35;
			int repGain = 15;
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
						_state.Shelves.Remove(shelf);
						RemoveCustomersTargetingSlot(shelf.SlotIndex);
						_state.TotalSalesCount++;
						_state.TotalRevenue += saleCoins;
						_state.TodayRevenue += saleCoins;
						extraDesc = $"，「{cust.DisplayName}」心服口服以 +25% 溢价（{saleCoins} 星币）买走了 {ResolveCardName(shelf.CardCode)}";
					}
					_customers.Remove(cust);
					repGain = 26;
				}
			}

			int totalEarned = baseBounty + saleCoins;
			_state.Coins += totalEarned;
			_state.Reputation += repGain;
			_state.ShopDuelsWon++;
			SaveStateSafe();

			string msg = $"🏆 决斗归来！获赠决斗赏金 +{baseBounty} 星币、口碑 +{repGain}{extraDesc}！";
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["total_coins_gained"] = totalEarned;
			res["rep_gain"] = repGain;
			return res;
		}
	}

	/// <summary>
	/// Grants DP coins, reputation, and an optional rare card directly from Starlight City Duel Storyteller dispatches
	/// (e.g., Ego Drop Pods, Raid Repulsion bounties, Caravan Trade Duels, League Bounties).
	/// </summary>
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
			string msg = $"✦ {title}：星辉币 +{safeCoins}、口碑 +{safeRep}{cardBonusText}！";
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["coins_gained"] = safeCoins;
			res["rep_gained"] = safeRep;
			res["reward_card"] = cardMeta;
			return res;
		}
	}

	/// <summary>Returns current wealth, reputation, and shop-open status for the Storyteller &amp; NPC AI.</summary>
	public (int Coins, int Reputation, bool IsOpen) GetEconomySummary()
	{
		lock (_sync)
		{
			return (_state.Coins, _state.Reputation, _isOpen);
		}
	}

	/// <summary>Deducts coins cleanly for RPG world purchases (e.g. gifts for NPCs) and persists immediately.</summary>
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
				AppendLog($"💸 -{amount} 星辉币：{reason.Trim()}");
			return true;
		}
	}

	public IReadOnlyDictionary<string, object?> UpgradeShopTier()
	{
		lock (_sync)
		{
			ShopTierDefinition? next = GetNextTier();
			if (next is null)
				return BuildActionResult(false, "你的卡店已经达到最高等级【传说决斗旗舰店】！");

			if (_state.Coins < next.UpgradeCost)
				return BuildActionResult(false, $"星辉币不足（升级需要 {next.UpgradeCost} 星币，当前 {_state.Coins}）。");

			if (_state.Reputation < next.RequiredReputation)
				return BuildActionResult(false, $"店铺口碑不足（需要 {next.RequiredReputation} 声望，当前 {_state.Reputation}）。多成交卖卡或以牌促单即可提升！");

			_state.Coins -= next.UpgradeCost;
			_state.ShopLevel = next.Level;
			SaveStateSafe();

			string msg = $"🌟 恭喜店铺升级为【{next.Title}】！{next.PerkSummary}";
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
		if (_state.Shelves.Count == 0)
			return false;

		// Prefer shelves not currently targeted by another customer
		var targetedSlots = new HashSet<int>(_customers.Select(static c => c.TargetSlotIndex));
		var candidates = _state.Shelves.Where(s => !targetedSlots.Contains(s.SlotIndex)).ToList();
		if (candidates.Count == 0)
			candidates = [.. _state.Shelves];

		PlayerCardShopShelfSlot target = candidates[_rng.Next(candidates.Count)];
		int market = ComputeMarketPrice(target.CardCode, target.Rarity);

		// Higher shop level & higher card rarity attract VIPs & Collectors more frequently
		int roll = _rng.Next(100);
		CustomerArchetype arch = (target.Rarity >= CardShopRarity.UR || _state.ShopLevel >= 3) && roll < 32
			? s_archetypes[3] // VIP
			: roll < 58 ? s_archetypes[0] // Collector
			: roll < 82 ? s_archetypes[1] // Competitive
			: s_archetypes[2]; // Bargain

		ShopTierDefinition tier = GetCurrentTier();
		float repBonus = Math.Min(0.14f, _state.Reputation * 0.0008f);
		float staffPriceBonus = _state.AssignedStaff.Count * 0.06f;
		float maxWillingRatio = arch.MaxWillingMult + tier.PriceToleranceBonus + repBonus + staffPriceBonus;
		int maxWilling = Math.Max(15, (int)MathF.Round(market * maxWillingRatio / 5f) * 5);

		// If the player overpriced wildly beyond customer's max willing price, customer still offers below ask price to negotiate!
		int baseOffer = Math.Max(15, (int)MathF.Round(market * (arch.BaseWillingMult + tier.PriceToleranceBonus * 0.5f + staffPriceBonus * 0.5f) / 5f) * 5);
		int initialOffer = target.AskPrice <= baseOffer
			? target.AskPrice // Great deal! Customer gladly pays full asking price!
			: Math.Min(target.AskPrice, Math.Max((int)MathF.Round(market * 0.85f / 5f) * 5, Math.Min(maxWilling, (baseOffer + target.AskPrice) / 2)));

		string name = arch.Names[_rng.Next(arch.Names.Length)];
		string line = target.AskPrice <= baseOffer
			? $"这标价太良心了！{initialOffer} 星币我直接全款买下！"
			: arch.BrowseLines[_rng.Next(arch.BrowseLines.Length)];

		float boostedPatience = arch.PatienceSeconds * (1f + _state.AssignedStaff.Count * 0.18f);
		var customer = new PlayerCardShopCustomer
		{
			CustomerId = $"cust_{++_customerSeq}",
			DisplayName = name,
			ArchetypeId = arch.Id,
			ArchetypeLabel = arch.Label,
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
		AppendLog($"🛎️ 顾客「{customer.DisplayName}」进店看中了 [{target.Rarity}] {ResolveCardName(target.CardCode)}，出价 {customer.OfferPrice} 星币！");
		return true;
	}

	private void RemoveCustomersTargetingSlot(int slotIndex)
	{
		_customers.RemoveAll(c => c.TargetSlotIndex == slotIndex);
	}

	private CardShopRarity RollPackRarity(BoosterPackDefinition pack, bool guaranteed)
	{
		int r = _rng.Next(100);
		CardShopRarity rolled = pack.Id switch
		{
			"legend_box" => r < 22 ? CardShopRarity.SER : (r < 68 ? CardShopRarity.UR : CardShopRarity.SR),
			"ego_resonance_pack" => r < 10 ? CardShopRarity.SER : (r < 34 ? CardShopRarity.UR : (r < 72 ? CardShopRarity.SR : CardShopRarity.R)),
			"master_pack" => r < 6 ? CardShopRarity.SER : (r < 24 ? CardShopRarity.UR : (r < 62 ? CardShopRarity.SR : CardShopRarity.R)),
			_ => r < 2 ? CardShopRarity.UR : (r < 14 ? CardShopRarity.SR : (r < 48 ? CardShopRarity.R : CardShopRarity.N)),
		};

		if (guaranteed && rolled < pack.GuaranteedMinRarity)
			rolled = pack.GuaranteedMinRarity;
		return rolled;
	}

	private NamedCard PickRandomCardForRarity(CardShopRarity rarity)
	{
		// Bias UR/SER pulls toward exciting high-ATK or Extra Deck centerpiece cards when available!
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

		// Bias UR/SER slots toward Ego Ace Monsters (ATK >= 2400) or signature Ego Spells/Traps!
		if (rarity >= CardShopRarity.UR)
		{
			int[] aces =
			[
				OriginalEgoArchetypePack.EgoAceDragonCode, // 90000208 Ego·终焉箱庭龙
				90000207, // Ego·王座主宰者
				90000209, // Ego·箱庭展开
				90000212, // Ego·星辉苏生回路
				90000215, // Ego·共鸣反击波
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
		CardShopRarity.SER => "★SER 传说闪",
		CardShopRarity.UR => "◆UR 极罕",
		CardShopRarity.SR => "◇SR 精罕",
		CardShopRarity.R => "●R 稀有",
		_ => "○N 普通",
	};

	private Dictionary<string, object?> SerializeCardMeta(int cardCode, CardShopRarity rarity, int marketPrice)
	{
		_cardById.TryGetValue(cardCode, out NamedCard? card);
		string? artPath = card is not null ? _artPathResolver(card.Id, card.Alias) : _artPathResolver(cardCode, 0);
		return new Dictionary<string, object?>
		{
			["code"] = cardCode,
			["name"] = ResolveCardName(cardCode),
			["rarity"] = rarity.ToString(),
			["rarity_label"] = FormatRarityBadge(rarity),
			["market_price"] = marketPrice,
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
				int liveMarket = ComputeMarketPrice(slot.CardCode, slot.Rarity);
				Dictionary<string, object?> d = SerializeCardMeta(slot.CardCode, slot.Rarity, liveMarket);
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
			int liveMarket = ComputeMarketPrice(c.TargetCardCode, c.TargetRarity);
			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == c.TargetSlotIndex);
			return (object?)new Dictionary<string, object?>
			{
				["customer_id"] = c.CustomerId,
				["name"] = c.DisplayName,
				["archetype_id"] = c.ArchetypeId,
				["archetype_label"] = c.ArchetypeLabel,
				["accent_hex"] = c.AccentHex,
				["hair_hex"] = c.HairHex,
				["cloak_hex"] = c.CloakHex,
				["slot_index"] = c.TargetSlotIndex,
				["card_code"] = c.TargetCardCode,
				["card_name"] = ResolveCardName(c.TargetCardCode),
				["rarity"] = c.TargetRarity.ToString(),
				["rarity_label"] = FormatRarityBadge(c.TargetRarity),
				["ask_price"] = shelf?.AskPrice ?? c.OfferPrice,
				["market_price"] = liveMarket,
				["offer_price"] = c.OfferPrice,
				["patience"] = c.Patience,
				["haggle_count"] = c.HaggleCount,
				["speech"] = c.SpeechLine,
			};
		}).ToList();

		EnsureDefaultBoxStockInternal(resetStockToQuota: false);
		var packList = s_packs.Select(p => (object?)new Dictionary<string, object?>
		{
			["id"] = p.Id,
			["name"] = p.Name,
			["subtitle"] = p.Subtitle,
			["cost"] = p.Cost,
			["cards_per_pack"] = p.CardsPerPack,
			["min_rarity"] = p.GuaranteedMinRarity.ToString(),
			["accent_hex"] = p.AccentHex,
			["box_stock"] = _state.PackBoxStock.GetValueOrDefault(p.Id, 0),
			["restock_quota"] = _state.PackRestockQuota.GetValueOrDefault(p.Id, 6),
		}).ToList();

		var staffList = _state.AssignedStaff.Select(static s => (object?)new Dictionary<string, object?>
		{
			["npc_id"] = s.NpcId,
			["name"] = s.DisplayName,
			["accent_hex"] = s.AccentHex,
			["favorability"] = s.Favorability,
		}).ToList();

		int maxStaff = Math.Min(3, _state.ShopLevel + 1);
		string staffBonusLabel = _state.AssignedStaff.Count > 0
			? $"驻店 {_state.AssignedStaff.Count}/{maxStaff} 人 · 客流 +{_state.AssignedStaff.Count * 11}% · 溢价 +{_state.AssignedStaff.Count * 6}%"
			: $"暂未派遣店员（0/{maxStaff} · 可在角色情报中派遣卡灵或伙伴驻店）";

		return new Dictionary<string, object?>
		{
			["shop_name"] = _state.ShopName,
			["is_open"] = _isOpen,
			["coins"] = _state.Coins,
			["reputation"] = _state.Reputation,
			["shop_level"] = _state.ShopLevel,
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
			["assigned_staff"] = staffList,
			["assigned_staff_count"] = _state.AssignedStaff.Count,
			["max_staff"] = maxStaff,
			["staff_bonus_label"] = staffBonusLabel,
			["playable_card_pool_count"] = _playablePool.Length,
			["has_next_tier"] = next is not null,
			["next_tier_title"] = next?.Title ?? "已达最高等级",
			["next_tier_cost"] = next?.UpgradeCost ?? 0,
			["next_tier_rep"] = next?.RequiredReputation ?? 0,
			["next_tier_perk"] = next?.PerkSummary ?? "全部 8 格货架与最高贵宾溢价已解锁！",
			["shelves"] = shelfList,
			["inventory"] = invList,
			["customers"] = custList,
			["packs"] = packList,
			["logs"] = _recentLog.Cast<object?>().ToList(),
		};
	}

	private void AppendLog(string entry)
	{
		_recentLog.Insert(0, entry);
		if (_recentLog.Count > 12)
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
			// Best-effort persistence
		}
	}
}
