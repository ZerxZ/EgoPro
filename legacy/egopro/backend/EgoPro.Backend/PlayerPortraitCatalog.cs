namespace EgoPro.Backend;

public sealed record PlayerPortraitOption(
	string Id,
	string Label,
	string Subtitle,
	string GenderTag,
	string SourceKind,
	string ResourcePath,
	string? FilePath = null,
	string ModId = "")
{
	public bool MatchesGenderFilter(string? filter)
	{
		if (string.IsNullOrWhiteSpace(filter) || string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase))
			return true;
		if (string.Equals(filter, "custom", StringComparison.OrdinalIgnoreCase))
			return SourceKind is "custom" or "mod";
		if (string.Equals(GenderTag, "any", StringComparison.OrdinalIgnoreCase))
			return true;
		return string.Equals(GenderTag, filter, StringComparison.OrdinalIgnoreCase);
	}
}

/// <summary>
/// Pure C# 14 / .NET 10 protagonist standing portrait catalog (zero Godot dependencies):
/// <list type="bullet">
///   <item>12 built-in original duelist protagonist portraits (6 Male + 6 Female) packaged under <c>res://assets/portraits/player/</c>;</item>
///   <item>Automatic Mod discovery from <c>mods/&lt;id&gt;/assets/portraits/player/</c>, <c>mods/&lt;id&gt;/portraits/player/</c>, and <c>data/portraits/player/</c>;</item>
///   <item>Player custom portrait import &amp; management under <c>saves/custom_portraits/player/</c>.</item>
/// </list>
/// </summary>
public sealed class PlayerPortraitCatalog
{
	public const string DefaultMalePortraitId = "builtin:male_01_youth";
	public const string DefaultFemalePortraitId = "builtin:female_02_ponytail_slim";

	private static readonly HashSet<string> s_supportedExts = new(StringComparer.OrdinalIgnoreCase)
	{
		".png", ".jpg", ".jpeg", ".webp",
	};

	public static readonly IReadOnlyList<PlayerPortraitOption> BuiltInPortraits =
	[
		// ── Male Built-In Protagonists (6) ──
		new("builtin:male_01_youth", "绯红少年", "短翘黑发 · 压帽微笑", "male", "builtin", "res://assets/portraits/player/male/male_01_youth.png"),
		new("builtin:male_02_classic", "经典决斗者", "正面立姿 · 护目镜红夹克", "male", "builtin", "res://assets/portraits/player/male/male_02_classic.png"),
		new("builtin:male_03_cool", "冷峻青年", "侧身压帽 · 右手插袋", "male", "builtin", "res://assets/portraits/player/male/male_03_cool.png"),
		new("builtin:male_04_tall", "修长决斗者", "绯红风衣 · 左手插袋", "male", "builtin", "res://assets/portraits/player/male/male_04_tall.png"),
		new("builtin:male_05_longhair", "黑长发决斗者", "飘逸长发 · 帅气风衣", "male", "builtin", "res://assets/portraits/player/male/male_05_longhair.png"),
		new("builtin:male_06_slender", "挺拔青年", "条纹内搭 · 锐气风衣", "male", "builtin", "res://assets/portraits/player/male/male_06_slender.png"),

		// ── Female Built-In Protagonists (6) ──
		new("builtin:female_01_short_glam", "利落短发 · 绯红", "飒爽短发 · 成熟御姐风", "female", "builtin", "res://assets/portraits/player/female/female_01_short_glam.png"),
		new("builtin:female_02_ponytail_slim", "高马尾少女", "轻盈纤细 · 活力决斗装", "female", "builtin", "res://assets/portraits/player/female/female_02_ponytail_slim.png"),
		new("builtin:female_03_ponytail_glam", "高马尾御姐", "绯红长风衣 · 叉腰立姿", "female", "builtin", "res://assets/portraits/player/female/female_03_ponytail_glam.png"),
		new("builtin:female_04_ponytail_goggles", "飘逸马尾 · 圆镜", "蓝镜护目镜 · 自信微笑", "female", "builtin", "res://assets/portraits/player/female/female_04_ponytail_goggles.png"),
		new("builtin:female_05_ponytail_athletic", "飒爽高马尾", "标准身形 · 经典风衣", "female", "builtin", "res://assets/portraits/player/female/female_05_ponytail_athletic.png"),
		new("builtin:female_06_bob_slender", "齐耳微卷 · 秀气", "中性短卷发 · 轻盈修身", "any", "builtin", "res://assets/portraits/player/female/female_06_bob_slender.png"),
	];

	private readonly string _savesRootDir;
	private readonly string _projectRootDir;
	private readonly string _modsRootDir;
	private readonly string _customPortraitsDir;

	public PlayerPortraitCatalog(string savesRootDir, string? projectRootDir = null, string? modsRootDir = null)
	{
		_savesRootDir = Path.GetFullPath(savesRootDir);
		_projectRootDir = !string.IsNullOrWhiteSpace(projectRootDir)
			? Path.GetFullPath(projectRootDir)
			: Directory.GetCurrentDirectory();
		_modsRootDir = !string.IsNullOrWhiteSpace(modsRootDir)
			? Path.GetFullPath(modsRootDir)
			: Path.Combine(_projectRootDir, "mods");
		_customPortraitsDir = Path.Combine(_savesRootDir, "custom_portraits", "player");
	}

	public string CustomPortraitsDir => _customPortraitsDir;

	public static string ResolveDefaultPortraitId(EraGender gender) => gender switch
	{
		EraGender.Female or EraGender.Futanari => DefaultFemalePortraitId,
		_ => DefaultMalePortraitId,
	};

	public IReadOnlyList<PlayerPortraitOption> ListAllPortraits()
	{
		var result = new List<PlayerPortraitOption>(BuiltInPortraits.Count + 16);
		var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		// 1. Built-in 12 portraits (always packaged in Desktop & Android)
		foreach (PlayerPortraitOption b in BuiltInPortraits)
		{
			string relDisk = b.ResourcePath.StartsWith("res://", StringComparison.OrdinalIgnoreCase)
				? b.ResourcePath["res://".Length..].Replace('/', Path.DirectorySeparatorChar)
				: b.ResourcePath;
			string absDisk = Path.Combine(_projectRootDir, relDisk);
			result.Add(b with { FilePath = File.Exists(absDisk) ? absDisk : null });
			seenIds.Add(b.Id);
		}

		// 2. Player custom portraits (saves/custom_portraits/player/{male,female,any}/ or root)
		ScanDirectoryInto(_customPortraitsDir, "custom", modId: "", result, seenIds);

		// 3. Project external data portraits (data/portraits/player/)
		ScanDirectoryInto(Path.Combine(_projectRootDir, "data", "portraits", "player"), "mod", modId: "project_data", result, seenIds);

		// 4. Mod portraits (mods/<modId>/assets/portraits/player/ & mods/<modId>/portraits/player/)
		if (Directory.Exists(_modsRootDir))
		{
			try
			{
				foreach (string modDir in Directory.EnumerateDirectories(_modsRootDir).OrderBy(static d => d, StringComparer.OrdinalIgnoreCase))
				{
					string modId = Path.GetFileName(modDir);
					if (string.IsNullOrWhiteSpace(modId) || modId.StartsWith('.'))
						continue;
					ScanDirectoryInto(Path.Combine(modDir, "assets", "portraits", "player"), "mod", modId, result, seenIds);
					ScanDirectoryInto(Path.Combine(modDir, "portraits", "player"), "mod", modId, result, seenIds);
				}
			}
			catch
			{
			}
		}

		return result;
	}

	public IReadOnlyList<PlayerPortraitOption> ListPortraits(string? genderFilter = null)
	{
		IReadOnlyList<PlayerPortraitOption> all = ListAllPortraits();
		if (string.IsNullOrWhiteSpace(genderFilter) || string.Equals(genderFilter, "all", StringComparison.OrdinalIgnoreCase))
			return all;
		return all.Where(p => p.MatchesGenderFilter(genderFilter)).ToList();
	}

	public PlayerPortraitOption ResolvePortrait(string? portraitId, EraGender fallbackGender = EraGender.Male)
	{
		IReadOnlyList<PlayerPortraitOption> all = ListAllPortraits();
		if (!string.IsNullOrWhiteSpace(portraitId))
		{
			string trimmed = portraitId.Trim();
			PlayerPortraitOption? exact = all.FirstOrDefault(p =>
				string.Equals(p.Id, trimmed, StringComparison.OrdinalIgnoreCase));
			if (exact is not null)
				return exact;

			// Direct custom file path fallback
			string directPath = trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
				? trimmed[5..].Trim()
				: trimmed;
			if (File.Exists(directPath) && s_supportedExts.Contains(Path.GetExtension(directPath)))
			{
				string stem = Path.GetFileNameWithoutExtension(directPath);
				return new PlayerPortraitOption(
					Id: $"file:{directPath}",
					Label: string.IsNullOrWhiteSpace(stem) ? "自定义立绘" : stem,
					Subtitle: "本地自定义立绘",
					GenderTag: "any",
					SourceKind: "custom",
					ResourcePath: "",
					FilePath: directPath);
			}
		}

		string defId = ResolveDefaultPortraitId(fallbackGender);
		return all.FirstOrDefault(p => string.Equals(p.Id, defId, StringComparison.OrdinalIgnoreCase))
			?? all[0];
	}

	/// <summary>
	/// Copies a user-selected local image (.png/.jpg/.jpeg/.webp) into <c>saves/custom_portraits/player/</c>
	/// so custom portraits remain portable and valid even if the original source file is moved.
	/// </summary>
	public (bool Success, string Message, PlayerPortraitOption? Option) ImportCustomPortrait(string sourceFilePath, string? genderTag = null)
	{
		if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
			return (false, "未找到所选立绘图片文件。", null);

		string ext = Path.GetExtension(sourceFilePath);
		if (!s_supportedExts.Contains(ext))
			return (false, "仅支持 PNG / JPG / WebP 格式的立绘图片。", null);

		try
		{
			string cleanTag = NormalizeGenderSubfolder(genderTag);
			string targetDir = string.IsNullOrEmpty(cleanTag)
				? _customPortraitsDir
				: Path.Combine(_customPortraitsDir, cleanTag);
			Directory.CreateDirectory(targetDir);

			string stem = SanitizeFileStem(Path.GetFileNameWithoutExtension(sourceFilePath));
			if (string.IsNullOrWhiteSpace(stem))
				stem = $"custom_{DateTime.Now:yyyyMMdd_HHmmss}";

			string destName = stem + ext.ToLowerInvariant();
			string destPath = Path.Combine(targetDir, destName);
			int suffix = 2;
			while (File.Exists(destPath))
			{
				destName = $"{stem}_{suffix++}{ext.ToLowerInvariant()}";
				destPath = Path.Combine(targetDir, destName);
			}

			File.Copy(sourceFilePath, destPath, overwrite: false);
			string relKey = string.IsNullOrEmpty(cleanTag) ? destName : $"{cleanTag}/{destName}";
			var opt = new PlayerPortraitOption(
				Id: $"custom:{relKey}",
				Label: stem,
				Subtitle: "决斗者自定义立绘",
				GenderTag: string.IsNullOrEmpty(cleanTag) ? "any" : cleanTag,
				SourceKind: "custom",
				ResourcePath: "",
				FilePath: destPath);
			return (true, $"已导入自定义立绘「{stem}」。", opt);
		}
		catch (Exception ex)
		{
			return (false, $"导入自定义立绘失败：{ex.Message}", null);
		}
	}

	public bool DeleteCustomPortrait(string portraitId)
	{
		if (string.IsNullOrWhiteSpace(portraitId) || !portraitId.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
			return false;
		PlayerPortraitOption? opt = ListAllPortraits().FirstOrDefault(p =>
			string.Equals(p.Id, portraitId, StringComparison.OrdinalIgnoreCase) && p.SourceKind == "custom");
		if (opt?.FilePath is null || !File.Exists(opt.FilePath))
			return false;
		try
		{
			File.Delete(opt.FilePath);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void ScanDirectoryInto(
		string baseDir,
		string sourceKind,
		string modId,
		List<PlayerPortraitOption> result,
		HashSet<string> seenIds)
	{
		if (!Directory.Exists(baseDir))
			return;

		void ScanFolder(string folder, string genderTag, string relPrefix)
		{
			if (!Directory.Exists(folder))
				return;
			try
			{
				foreach (string file in Directory.EnumerateFiles(folder).OrderBy(static f => f, StringComparer.OrdinalIgnoreCase))
				{
					string ext = Path.GetExtension(file);
					if (!s_supportedExts.Contains(ext))
						continue;
					string fileName = Path.GetFileName(file);
					string stem = Path.GetFileNameWithoutExtension(file);
					string relKey = string.IsNullOrEmpty(relPrefix) ? fileName : $"{relPrefix}/{fileName}";
					string id = sourceKind == "custom"
						? $"custom:{relKey}"
						: $"mod:{modId}:{relKey}";
					if (!seenIds.Add(id))
						continue;

					string sub = sourceKind == "custom"
						? "决斗者自定义立绘"
						: $"Mod 立绘 · {modId}";
					result.Add(new PlayerPortraitOption(
						Id: id,
						Label: stem,
						Subtitle: sub,
						GenderTag: genderTag,
						SourceKind: sourceKind,
						ResourcePath: "",
						FilePath: Path.GetFullPath(file),
						ModId: modId));
				}
			}
			catch
			{
			}
		}

		ScanFolder(baseDir, "any", "");
		ScanFolder(Path.Combine(baseDir, "male"), "male", "male");
		ScanFolder(Path.Combine(baseDir, "female"), "female", "female");
		ScanFolder(Path.Combine(baseDir, "any"), "any", "any");
	}

	private static string NormalizeGenderSubfolder(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
	{
		"male" or "m" => "male",
		"female" or "f" => "female",
		_ => "",
	};

	private static string SanitizeFileStem(string raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return "";
		char[] invalid = Path.GetInvalidFileNameChars();
		var chars = new char[raw.Length];
		int len = 0;
		for (int i = 0; i < raw.Length && len < 40; i++)
		{
			char ch = raw[i];
			if (ch == '/' || ch == '\\' || ch == ':' || Array.IndexOf(invalid, ch) >= 0)
				chars[len++] = '_';
			else if (!char.IsControl(ch))
				chars[len++] = ch;
		}
		return new string(chars, 0, len).Trim(' ', '.', '_');
	}
}
