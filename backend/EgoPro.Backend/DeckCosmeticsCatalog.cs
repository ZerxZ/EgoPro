using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

public sealed record CosmeticPresetOption(
	int Id,
	string Name,
	string AccentHex,
	string? TexturePath = null);

public sealed class DeckCustomAppearanceOverride
{
	[JsonPropertyName("card_back_path")]
	public string CardBackPath { get; set; } = "";

	[JsonPropertyName("mat_path")]
	public string MatPath { get; set; } = "";

	[JsonPropertyName("accent_hex")]
	public string AccentHex { get; set; } = "";
}

/// <summary>
/// 卡组外观与配件目录（纯 C# 零 Godot 依赖，100% 原创程序化预设 + BYOD 外挂贴图只读扫描，零第三方版权素材）：
/// 支持 MDPro3 兼容的 <c>#case</c>（卡盒）/ <c>#protector</c>（卡套）/ <c>#field</c>（场地桌布）/ <c>#mate</c>（桌宠标记）数字 ID，
/// 以及按卡组持久化外挂贴图路径到便携 <c>saves/deck_cosmetics.json</c>。
/// </summary>
public sealed class DeckCosmeticsCatalog
{
	public const string OverridesFileName = "deck_cosmetics.json";

	private static readonly JsonSerializerOptions s_json = new()
	{
		PropertyNameCaseInsensitive = true,
		WriteIndented = true,
	};

	public static readonly CosmeticPresetOption[] BuiltInCases =
	[
		new(0, "默认星辉蓝盒", "#56CFE1"),
		new(1001, "绯红炽焰卡盒", "#F06449"),
		new(1002, "辉金圣殿卡盒", "#E9C46A"),
		new(1003, "翡翠翠林卡盒", "#52D18A"),
		new(1004, "紫晶星渊卡盒", "#C084FC"),
		new(1005, "黑曜鎏金卡盒", "#94A3B8"),
	];

	public static readonly CosmeticPresetOption[] BuiltInProtectors =
	[
		new(0, "跟随全局默认卡背", "#56CFE1"),
		new(2001, "星光魔导阵 (蓝青)", "#4EA8DE"),
		new(2002, "炽翼金纹 (暖金)", "#F2CE74"),
		new(2003, "绯夜星芒 (深红)", "#F0785C"),
		new(2004, "极光棱镜 (薄荷)", "#6FF2C6"),
		new(2005, "幽暗星轨 (幻紫)", "#B278F2"),
	];

	public static readonly CosmeticPresetOption[] BuiltInFields =
	[
		new(0, "跟随全局默认场地", "#56CFE1"),
		new(3001, "星辉街角桌布", "#4EA8DE"),
		new(3002, "古代神殿石台", "#E9C46A"),
		new(3003, "星轨霓虹赛博场", "#6FF2C6"),
		new(3004, "暮光绯红祭坛", "#F0785C"),
		new(3005, "深空星渊棋盘", "#B278F2"),
	];

	public static readonly CosmeticPresetOption[] BuiltInMates =
	[
		new(0, "无桌宠标记", "#94A3B8"),
		new(4001, "星光魔导灵", "#56CFE1"),
		new(4002, "苍雷战骑徽", "#F2CE74"),
		new(4003, "咖啡馆猫头鹰", "#6FF2C6"),
		new(4004, "方晶岩偶", "#E5BA7C"),
	];

	private readonly object _gate = new();
	private readonly string? _savesRoot;
	private readonly Dictionary<string, DeckCustomAppearanceOverride> _overrides = new(StringComparer.OrdinalIgnoreCase);

	public DeckCosmeticsCatalog(ExternalDataMount? mount = null, string? savesRoot = null)
	{
		_savesRoot = string.IsNullOrWhiteSpace(savesRoot) ? null : Path.GetFullPath(savesRoot);
		Protectors = BuildProtectorsWithByod(mount);
		Fields = BuildFieldsWithByod(mount);
		LoadOverrides();
	}

	public IReadOnlyList<CosmeticPresetOption> Cases => BuiltInCases;
	public IReadOnlyList<CosmeticPresetOption> Protectors { get; }
	public IReadOnlyList<CosmeticPresetOption> Fields { get; }
	public IReadOnlyList<CosmeticPresetOption> Mates => BuiltInMates;

	public CosmeticPresetOption ResolveCase(int id) =>
		Cases.FirstOrDefault(c => c.Id == id) ?? Cases[0];

	public CosmeticPresetOption ResolveProtector(int id) =>
		Protectors.FirstOrDefault(p => p.Id == id) ?? Protectors[0];

	public CosmeticPresetOption ResolveField(int id) =>
		Fields.FirstOrDefault(f => f.Id == id) ?? Fields[0];

	public CosmeticPresetOption ResolveMate(int id) =>
		Mates.FirstOrDefault(m => m.Id == id) ?? Mates[0];

	public DeckCustomAppearanceOverride GetDeckOverride(string? deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return new DeckCustomAppearanceOverride();
		lock (_gate)
		{
			return _overrides.TryGetValue(deckId.Trim(), out DeckCustomAppearanceOverride? ov)
				? new DeckCustomAppearanceOverride
				{
					CardBackPath = ov.CardBackPath,
					MatPath = ov.MatPath,
					AccentHex = ov.AccentHex,
				}
				: new DeckCustomAppearanceOverride();
		}
	}

	public void SaveDeckAppearance(string deckId, DeckExtendedMetadata metadata)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return;

		CosmeticPresetOption prot = ResolveProtector(metadata.ProtectorId);
		CosmeticPresetOption fld = ResolveField(metadata.FieldId);
		CosmeticPresetOption cas = ResolveCase(metadata.CaseId);

		lock (_gate)
		{
			_overrides[deckId.Trim()] = new DeckCustomAppearanceOverride
			{
				CardBackPath = prot.TexturePath ?? "",
				MatPath = fld.TexturePath ?? "",
				AccentHex = cas.AccentHex,
			};
			SaveOverridesUnlocked();
		}
	}

	private static IReadOnlyList<CosmeticPresetOption> BuildProtectorsWithByod(ExternalDataMount? mount)
	{
		var list = new List<CosmeticPresetOption>(BuiltInProtectors);
		if (mount is null || mount.MountedRoots.Count == 0)
			return list;

		int nextId = 29001;
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string root in mount.MountedRoots)
		{
			if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
				continue;
			string[] dirs =
			[
				Path.Combine(root, "skins"),
				Path.Combine(root, "textures"),
				Path.Combine(root, "Picture", "CardBack"),
			];
			foreach (string dir in dirs)
			{
				if (!Directory.Exists(dir)) continue;
				try
				{
					foreach (string f in Directory.EnumerateFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
						.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
					{
						string ext = Path.GetExtension(f).ToLowerInvariant();
						if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
						string name = Path.GetFileNameWithoutExtension(f);
						if (!name.Contains("cover", StringComparison.OrdinalIgnoreCase) &&
							!name.Contains("back", StringComparison.OrdinalIgnoreCase) &&
							!name.Contains("sleeve", StringComparison.OrdinalIgnoreCase) &&
							!dir.EndsWith("CardBack", StringComparison.OrdinalIgnoreCase))
							continue;
						string full = Path.GetFullPath(f);
						if (!seen.Add(full)) continue;
						list.Add(new CosmeticPresetOption(nextId++, $"BYOD卡套: {name}", "#6FF2C6", full));
						if (list.Count >= 24) return list;
					}
				}
				catch { }
			}
		}
		return list;
	}

	private static IReadOnlyList<CosmeticPresetOption> BuildFieldsWithByod(ExternalDataMount? mount)
	{
		var list = new List<CosmeticPresetOption>(BuiltInFields);
		if (mount is null || mount.MountedRoots.Count == 0)
			return list;

		int nextId = 39001;
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string root in mount.MountedRoots)
		{
			if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
				continue;
			string[] dirs =
			[
				Path.Combine(root, "skins"),
				Path.Combine(root, "textures"),
				Path.Combine(root, "Picture", "Mat"),
			];
			foreach (string dir in dirs)
			{
				if (!Directory.Exists(dir)) continue;
				try
				{
					foreach (string f in Directory.EnumerateFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
						.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
					{
						string ext = Path.GetExtension(f).ToLowerInvariant();
						if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
						string name = Path.GetFileNameWithoutExtension(f);
						if (!name.Contains("bg", StringComparison.OrdinalIgnoreCase) &&
							!name.Contains("mat", StringComparison.OrdinalIgnoreCase) &&
							!name.Contains("field", StringComparison.OrdinalIgnoreCase) &&
							!dir.EndsWith("Mat", StringComparison.OrdinalIgnoreCase))
							continue;
						string full = Path.GetFullPath(f);
						if (!seen.Add(full)) continue;
						list.Add(new CosmeticPresetOption(nextId++, $"BYOD场地: {name}", "#E9C46A", full));
						if (list.Count >= 24) return list;
					}
				}
				catch { }
			}
		}
		return list;
	}

	private void LoadOverrides()
	{
		if (string.IsNullOrWhiteSpace(_savesRoot))
			return;
		string path = Path.Combine(_savesRoot, OverridesFileName);
		if (!File.Exists(path))
			return;
		try
		{
			Dictionary<string, DeckCustomAppearanceOverride>? parsed =
				JsonSerializer.Deserialize<Dictionary<string, DeckCustomAppearanceOverride>>(File.ReadAllText(path, Encoding.UTF8), s_json);
			if (parsed is null) return;
			foreach (KeyValuePair<string, DeckCustomAppearanceOverride> kv in parsed)
			{
				if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value is not null)
					_overrides[kv.Key] = kv.Value;
			}
		}
		catch { }
	}

	private void SaveOverridesUnlocked()
	{
		if (string.IsNullOrWhiteSpace(_savesRoot))
			return;
		try
		{
			Directory.CreateDirectory(_savesRoot);
			string path = Path.Combine(_savesRoot, OverridesFileName);
			string tmp = path + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(_overrides, s_json), new UTF8Encoding(false));
			File.Move(tmp, path, overwrite: true);
		}
		catch { }
	}
}
