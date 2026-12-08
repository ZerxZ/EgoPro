using System.Text.Json;

namespace EgoPro.Backend;

/// <summary>
/// 卡牌表面箔膜罕贵度（对齐 MDPro3 四档切换：R=面闪 / UR=钻碎 / GR=金浮雕 / MR=千年虹彩，重复点击已激活档位归零为 Normal）。
/// 纯 C# 零 Godot 依赖。
/// </summary>
public enum CardFoilRarity : byte
{
	Normal = 0,
	Shine = 1,      // R  — 银青镜面斜扫光
	Royal = 2,      // UR — 棱镜碎钻虹彩
	Gold = 3,       // GR — 黄金浮雕微晶
	Millennium = 4, // MR — 千年几何神纹 + 卡种色虹彩
}

/// <summary>
/// 纯 C# 卡牌罕贵度持久化存储（<c>saves/card_rarities.json</c>），供卡组编辑器、高清灯箱与决斗舞台共享。
/// </summary>
public sealed class CardRarityStore
{
	private sealed class PersistenceModel
	{
		public List<int> Shine { get; set; } = [];
		public List<int> Royal { get; set; } = [];
		public List<int> Gold { get; set; } = [];
		public List<int> Millennium { get; set; } = [];
	}

	private readonly object _gate = new();
	private readonly string _filePath;
	private readonly Dictionary<int, CardFoilRarity> _map = [];

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true,
	};

	public CardRarityStore(string savesRoot)
	{
		string dir = string.IsNullOrWhiteSpace(savesRoot) ? "." : savesRoot;
		_filePath = Path.Combine(dir, "card_rarities.json");
		LoadFromDisk();
	}

	public CardFoilRarity GetRarity(int cardCode)
	{
		if (cardCode <= 0)
			return CardFoilRarity.Normal;
		lock (_gate)
			return _map.TryGetValue(cardCode, out CardFoilRarity r) ? r : CardFoilRarity.Normal;
	}

	public CardFoilRarity SetRarity(int cardCode, CardFoilRarity rarity)
	{
		if (cardCode <= 0)
			return CardFoilRarity.Normal;

		lock (_gate)
		{
			if (rarity == CardFoilRarity.Normal)
				_map.Remove(cardCode);
			else
				_map[cardCode] = rarity;
			SaveToDiskLocked();
			return rarity;
		}
	}

	/// <summary>
	/// 切换目标罕贵度：若当前已是 <paramref name="target"/> 则取消并恢复为 <see cref="CardFoilRarity.Normal"/>（与 MDPro3 五边形钮一致）。
	/// </summary>
	public CardFoilRarity ToggleRarity(int cardCode, CardFoilRarity target)
	{
		if (cardCode <= 0)
			return CardFoilRarity.Normal;

		lock (_gate)
		{
			CardFoilRarity current = _map.TryGetValue(cardCode, out CardFoilRarity existing)
				? existing
				: CardFoilRarity.Normal;
			CardFoilRarity next = current == target ? CardFoilRarity.Normal : target;
			if (next == CardFoilRarity.Normal)
				_map.Remove(cardCode);
			else
				_map[cardCode] = next;
			SaveToDiskLocked();
			return next;
		}
	}

	public static string GetShortBadge(CardFoilRarity rarity) => rarity switch
	{
		CardFoilRarity.Shine => "R",
		CardFoilRarity.Royal => "UR",
		CardFoilRarity.Gold => "GR",
		CardFoilRarity.Millennium => "MR",
		_ => "",
	};

	public static string GetDisplayName(CardFoilRarity rarity) => rarity switch
	{
		CardFoilRarity.Shine => "面闪 (R)",
		CardFoilRarity.Royal => "钻碎 (UR)",
		CardFoilRarity.Gold => "黄金浮雕 (GR)",
		CardFoilRarity.Millennium => "千年虹彩 (MR)",
		_ => "普通 (N)",
	};

	private void LoadFromDisk()
	{
		if (!File.Exists(_filePath))
			return;
		try
		{
			string json = File.ReadAllText(_filePath);
			PersistenceModel? model = JsonSerializer.Deserialize<PersistenceModel>(json, s_jsonOptions);
			if (model is null)
				return;

			lock (_gate)
			{
				_map.Clear();
				foreach (int id in model.Shine) if (id > 0) _map[id] = CardFoilRarity.Shine;
				foreach (int id in model.Royal) if (id > 0) _map[id] = CardFoilRarity.Royal;
				foreach (int id in model.Gold) if (id > 0) _map[id] = CardFoilRarity.Gold;
				foreach (int id in model.Millennium) if (id > 0) _map[id] = CardFoilRarity.Millennium;
			}
		}
		catch
		{
		}
	}

	private void SaveToDiskLocked()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_filePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);

			var model = new PersistenceModel();
			foreach (KeyValuePair<int, CardFoilRarity> kv in _map)
			{
				switch (kv.Value)
				{
					case CardFoilRarity.Shine: model.Shine.Add(kv.Key); break;
					case CardFoilRarity.Royal: model.Royal.Add(kv.Key); break;
					case CardFoilRarity.Gold: model.Gold.Add(kv.Key); break;
					case CardFoilRarity.Millennium: model.Millennium.Add(kv.Key); break;
				}
			}
			model.Shine.Sort();
			model.Royal.Sort();
			model.Gold.Sort();
			model.Millennium.Sort();

			File.WriteAllText(_filePath, JsonSerializer.Serialize(model, s_jsonOptions));
		}
		catch
		{
		}
	}
}
