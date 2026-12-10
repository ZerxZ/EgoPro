using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;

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
/// 卡组外观与配件目录（纯 C# 零 Godot 依赖，由 <c>data/cosmetics/deck_cosmetics.erc</c> 驱动 + BYOD 外挂贴图只读扫描）：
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

	private readonly object _gate = new();
	private readonly string? _savesRoot;
	private readonly Dictionary<string, DeckCustomAppearanceOverride> _overrides = new(StringComparer.OrdinalIgnoreCase);

	private IReadOnlyList<CosmeticPresetOption> _cases = [];
	private IReadOnlyList<CosmeticPresetOption> _protectors = [];
	private IReadOnlyList<CosmeticPresetOption> _fields = [];
	private IReadOnlyList<CosmeticPresetOption> _mates = [];

	public DeckCosmeticsCatalog(ExternalDataMount? mount = null, string? savesRoot = null, EraGameContentSnapshot? content = null)
	{
		_savesRoot = string.IsNullOrWhiteSpace(savesRoot) ? null : Path.GetFullPath(savesRoot);
		ReloadFromContent(content, mount);
		LoadOverrides();
	}

	public static IReadOnlyList<CosmeticPresetOption> BuiltInCases => ResolveBaseOptions("case", null, "默认卡盒");
	public static IReadOnlyList<CosmeticPresetOption> BuiltInProtectors => ResolveBaseOptions("protector", null, "默认卡背");
	public static IReadOnlyList<CosmeticPresetOption> BuiltInFields => ResolveBaseOptions("field", null, "默认场地");
	public static IReadOnlyList<CosmeticPresetOption> BuiltInMates => ResolveBaseOptions("mate", null, "无桌宠标记");

	public IReadOnlyList<CosmeticPresetOption> Cases => _cases;
	public IReadOnlyList<CosmeticPresetOption> Protectors => _protectors;
	public IReadOnlyList<CosmeticPresetOption> Fields => _fields;
	public IReadOnlyList<CosmeticPresetOption> Mates => _mates;

	public void ReloadFromContent(EraGameContentSnapshot? content = null, ExternalDataMount? mount = null)
	{
		EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
		var cases = ResolveBaseOptions("case", snap, "默认卡盒");
		var protectors = BuildProtectorsWithByod(ResolveBaseOptions("protector", snap, "默认卡背"), mount);
		var fields = BuildFieldsWithByod(ResolveBaseOptions("field", snap, "默认场地"), mount);
		var mates = ResolveBaseOptions("mate", snap, "无桌宠标记");

		lock (_gate)
		{
			_cases = cases;
			_protectors = protectors;
			_fields = fields;
			_mates = mates;
		}
	}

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

	private static List<CosmeticPresetOption> ResolveBaseOptions(string kind, EraGameContentSnapshot? content, string fallbackZeroName)
	{
		EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
		var list = snap.Cosmetics
			.Where(c => string.Equals(c.Kind, kind, StringComparison.OrdinalIgnoreCase))
			.Select(static c => new CosmeticPresetOption(
				c.NumericId,
				c.Name,
				c.AccentHex,
				string.IsNullOrWhiteSpace(c.TexturePath) ? null : c.TexturePath))
			.ToList();

		if (list.Count == 0)
			list.Add(new CosmeticPresetOption(0, fallbackZeroName, "#56CFE1"));
		return list;
	}

	private static IReadOnlyList<CosmeticPresetOption> BuildProtectorsWithByod(
		List<CosmeticPresetOption> baseList,
		ExternalDataMount? mount)
	{
		var list = new List<CosmeticPresetOption>(baseList);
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

	private static IReadOnlyList<CosmeticPresetOption> BuildFieldsWithByod(
		List<CosmeticPresetOption> baseList,
		ExternalDataMount? mount)
	{
		var list = new List<CosmeticPresetOption>(baseList);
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
