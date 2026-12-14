using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService : IEraShopScriptHost
{
	private EraGameContentSnapshot _shopContent = null!;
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
	private float _spawnCooldownSeconds;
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

	public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths)
	{
		lock (_sync)
		{
			var result = _rulesEngine.ReloadScripts(scriptPaths);
			if (result.Success) _pendingPackPurchase = null;
			return result;
		}
	}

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

	public IReadOnlyDictionary<string, object?> SetOpen(bool open)
	{
		lock (_sync)
		{
			if (open && _state.Shelves.Count == 0)
			{
				return BuildActionResult(false, _shopContent.UiText("shop.counter.empty"));
			}

			_isOpen = _state.ShopOpen = open;
			if (_isOpen)
			{
				_spawnCooldownSeconds = RuleSeconds("shop_opening_delay", 0f);
				SaveStateSafe();
				AppendLog(_shopContent.FormatText("shop.counter.open_log", ("name", _state.ShopName), ("count", _state.Shelves.Count)));
				if (_customers.Count == 0 && _state.Shelves.Count > 0)
					TrySpawnCustomerInternal();
				return BuildActionResult(true, _shopContent.FormatText("shop.counter.open", ("name", _state.ShopName)));
			}
			else
			{
				_customers.Clear();
				SaveStateSafe();
				AppendLog(_shopContent.FormatText("shop.counter.close_log", ("name", _state.ShopName), ("revenue", _state.TodayRevenue)));
				return BuildActionResult(true, _shopContent.UiText("shop.counter.close"));
			}
		}
	}

	public IReadOnlyDictionary<string, object?> RenameShop(string newName)
	{
		lock (_sync)
		{
			string clean = (newName ?? "").Trim();
			int max = RuleInt("shop_name_limit", 64, 1, 64);
			int min = RuleInt("shop_name_minimum", 1, 1, max);
			if (clean.Length < min || clean.Length > max)
				return BuildActionResult(false, _shopContent.FormatText("shop.counter.name_length", ("min", min), ("max", max)));

			_state.ShopName = clean;
			SaveStateSafe();
			AppendLog(_shopContent.FormatText("shop.counter.rename_log", ("name", clean)));
			return BuildActionResult(true, _shopContent.FormatText("shop.counter.rename", ("name", clean)));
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
			return amount == 0;
		lock (_sync)
		{
			if (_state.Coins < amount)
				return false;
			_state.Coins -= amount;
			SaveStateSafe();
			if (!string.IsNullOrWhiteSpace(reason))
				AppendLog(_shopContent.FormatText("shop.counter.spend", ("amount", amount), ("reason", reason.Trim())));
			return true;
		}
	}

	private void AppendLog(string entry)
	{
		_recentLog.Insert(0, entry);
		int limit = RuleInt("shop_log_limit", 1, 1, 256);
		if (_recentLog.Count > limit)
			_recentLog.RemoveRange(limit, _recentLog.Count - limit);
	}
}
