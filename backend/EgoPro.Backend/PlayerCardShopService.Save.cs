using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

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
			RestoreShopState(copy);
			SaveStateSafe();
		}
	}

	private void RestoreShopState(PlayerCardShopSaveData copy)
	{
		copy.ShopName = string.IsNullOrWhiteSpace(copy.ShopName) ? StartingShop(false).Name : copy.ShopName.Trim();
		// 内容暂时未加载或等级表缩短时，保留已经购买的店铺等级。
		copy.ShopLevel = Math.Max(1, copy.ShopLevel);
		copy.Inventory ??= [];
		copy.Shelves ??= [];
		copy.PackBoxStock ??= new(StringComparer.OrdinalIgnoreCase);
		copy.PackRestockQuota ??= new(StringComparer.OrdinalIgnoreCase);
		copy.FacilityLevels ??= new(StringComparer.OrdinalIgnoreCase);
		copy.AssignedStaff ??= [];
		_state = copy;
		_recentLog.Clear();
		NormalizeMarket();
		EnsureDefaultBoxStockInternal(resetStockToQuota: false);
		_customers.Clear();
		_spawnCooldownSeconds = 0;
	}

	public void ResetForNewGame(int startingCoins, int? startingReputation = null, string? shopName = null)
	{
		lock (_sync)
		{
			var defaults = StartingShop(false);
			_customers.Clear();
			_recentLog.Clear();
			_isOpen = false;
			_state = new PlayerCardShopSaveData
			{
				ShopName = string.IsNullOrWhiteSpace(shopName) ? defaults.Name : shopName.Trim(),
				Coins = Math.Max(0, startingCoins),
				Reputation = Math.Max(0, startingReputation ?? defaults.Reputation)
			};
			EnsureDefaultBoxStockInternal(resetStockToQuota: true);
			GrantStarterStock();
			SaveStateSafe();
			AppendLog(_shopContent.FormatText("shop.start.ready", ("coins", _state.Coins), ("reputation", _state.Reputation)));
		}
	}

	private void LoadOrInitializeState()
	{
		PlayerCardShopSaveData? saved = null;
		if (File.Exists(_saveFilePath))
		{
			try
			{
				saved = JsonSerializer.Deserialize<PlayerCardShopSaveData>(File.ReadAllText(_saveFilePath), s_jsonOptions);
			}
			catch (JsonException) { }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}

		if (saved is not null)
			RestoreShopState(saved);
		else
		{
			var defaults = StartingShop(false);
			ResetForNewGame(defaults.Coins, defaults.Reputation, defaults.Name);
		}
		AppendLog(_shopContent.FormatText("shop.start.welcome", ("name", _state.ShopName)));
	}

	private void NormalizeMarket()
	{
		_state.Version = 4;
		_state.SealedStock ??= [];
		_state.Popularity ??= [];
		_state.PurchasedOffers ??= [];
		_state.AssignedStaff ??= [];
		_state.Shelves ??= [];
		if (_state.AssignedStaff.Count == 0) _state.Delegated = false;
		_isOpen = _state.ShopOpen;
		foreach (var slot in _state.Shelves) slot.ProductId ??= "";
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
