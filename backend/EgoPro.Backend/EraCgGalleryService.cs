using System.Text.Json;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>
/// 单个 CG 图鉴与事件 CG 条目的只读视图快照（纯 C# 14，零 Godot 依赖）。
/// </summary>
public sealed record EraCgViewEntry(
	string Id,
	string Title,
	string Subtitle,
	string Category,
	string CharacterId,
	string CharacterLabel,
	string ImagePath,
	string ThumbnailPath,
	string Description,
	string UnlockHint,
	string AccentHex,
	bool IsUnlocked,
	bool IsFavorite,
	string UnlockedAtUtc,
	bool SafeForStream,
	int SortOrder,
	string ModId,
	bool ExistsOnDisk);

/// <summary>
/// CG 鉴赏室分类页签统计快照。
/// </summary>
public sealed record CgGalleryCategoryTab(
	string Key,
	string Label,
	int UnlockedCount,
	int TotalCount);

/// <summary>
/// 完整的 CG 图鉴与当前舞台活跃事件 CG 状态快照。
/// </summary>
public sealed record CgGallerySnapshot(
	int Revision,
	int UnlockedCount,
	int TotalCount,
	int FavoriteCount,
	string ActiveCgId,
	string ActiveCgTitle,
	string ActiveCgCaption,
	string ActiveCgImagePath,
	IReadOnlyList<EraCgViewEntry> Entries,
	IReadOnlyList<CgGalleryCategoryTab> Categories,
	IReadOnlyList<(string CharacterId, string Label)> Characters);

public sealed class CgGallerySaveData
{
	public int SchemaVersion { get; set; } = 1;
	public List<string> UnlockedIds { get; set; } = [];
	public List<string> FavoriteIds { get; set; } = [];
	public Dictionary<string, string> UnlockedTimestamps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 纯 C# 14 / .NET 10 CG 图鉴收集、解锁持久化与剧情事件 CG 播放服务（零 Godot 依赖）：
/// <list type="bullet">
///   <item>自动从 <see cref="EraGameContentSnapshot.Cgs"/>（本体 <c>data/cg/*.erc</c> 与已启用 Mod <c>mods/&lt;id&gt;/data/cg/*.erc</c>）加载全部声明式 CG；</item>
///   <item>自动补充扫描本体与已启用 Mod 下的 <c>cg/*.png|jpg|webp</c> 未声明散图，支持零配置即放即用；</item>
///   <item>持久化玩家解锁进度、解锁时间与收藏标记到 <c>saves/cg_gallery.json</c>；</item>
///   <item>为探索舞台与 VN 剧场提供 <see cref="ShowEventCg"/> / <see cref="HideEventCg"/> 实时事件 CG 状态联动。</item>
/// </list>
/// </summary>
public sealed class EraCgGalleryService
{
	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
	};

	private static readonly string[] s_imageExtensions = [".png", ".jpg", ".jpeg", ".webp"];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly Dictionary<string, ResolvedCgRecord> _definitions = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<string> _orderedIds = [];
	private readonly HashSet<string> _unlockedIds = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _favoriteIds = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _unlockedTimestamps = new(StringComparer.OrdinalIgnoreCase);

	private int _revision = 1;
	private string _activeCgId = "";
	private string _activeCgCaption = "";

	public event Action<CgGallerySnapshot>? GalleryChanged;

	public EraCgGalleryService(
		string saveFilePath,
		EraGameContentSnapshot? initialContent = null,
		EgoProWorkspaceLocator? workspace = null)
	{
		_saveFilePath = saveFilePath;
		LoadSaveLocked();
		ReloadFromContentInternal(initialContent ?? EraGameContentRegistry.GetOrLoadDefault(), workspace);
	}

	public CgGallerySnapshot GetSnapshot()
	{
		lock (_sync)
			return BuildSnapshotLocked();
	}

	public (string Id, string Title, string Caption, string ImagePath, int UnlockedCount, int TotalCount) GetActiveStageState()
	{
		lock (_sync)
		{
			int unlocked = 0;
			foreach (string id in _orderedIds)
			{
				if (_definitions.TryGetValue(id, out ResolvedCgRecord? r) && IsUnlockedLocked(r))
					unlocked++;
			}

			if (!string.IsNullOrEmpty(_activeCgId) &&
				_definitions.TryGetValue(_activeCgId, out ResolvedCgRecord? active))
			{
				string caption = !string.IsNullOrWhiteSpace(_activeCgCaption)
					? _activeCgCaption
					: (!string.IsNullOrWhiteSpace(active.Def.Subtitle) ? active.Def.Subtitle : active.Def.Description);
				return (active.Def.Id, active.Def.Title, caption, active.ResolvedImagePath, unlocked, _orderedIds.Count);
			}

			return ("", "", "", "", unlocked, _orderedIds.Count);
		}
	}

	public void ReloadFromContent(EraGameContentSnapshot content, EgoProWorkspaceLocator? workspace = null)
	{
		CgGallerySnapshot snap;
		lock (_sync)
		{
			ReloadFromContentInternal(content, workspace);
			_revision++;
			snap = BuildSnapshotLocked();
		}
		GalleryChanged?.Invoke(snap);
	}

	public bool IsUnlocked(string cgId)
	{
		if (string.IsNullOrWhiteSpace(cgId))
			return false;

		lock (_sync)
		{
			string key = cgId.Trim();
			if (_definitions.TryGetValue(key, out ResolvedCgRecord? rec))
				return IsUnlockedLocked(rec);
			return _unlockedIds.Contains(key);
		}
	}

	public (bool Found, bool NewlyUnlocked, EraCgViewEntry? Entry) UnlockCg(string cgId)
	{
		if (string.IsNullOrWhiteSpace(cgId))
			return (false, false, null);

		CgGallerySnapshot? changedSnap = null;
		(bool Found, bool NewlyUnlocked, EraCgViewEntry? Entry) result;

		lock (_sync)
		{
			string key = cgId.Trim();
			if (!_definitions.TryGetValue(key, out ResolvedCgRecord? rec))
				return (false, false, null);

			bool wasUnlocked = IsUnlockedLocked(rec);
			bool newlyUnlocked = false;
			if (!wasUnlocked)
			{
				_unlockedIds.Add(rec.Def.Id);
				_unlockedTimestamps[rec.Def.Id] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
				newlyUnlocked = true;
				_revision++;
				SaveLocked();
				changedSnap = BuildSnapshotLocked();
			}

			result = (true, newlyUnlocked, BuildViewEntryLocked(rec));
		}

		if (changedSnap is not null)
			GalleryChanged?.Invoke(changedSnap);
		return result;
	}

	public int UnlockAll()
	{
		CgGallerySnapshot? changedSnap = null;
		int newlyCount = 0;

		lock (_sync)
		{
			string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
			foreach (string id in _orderedIds)
			{
				if (!_definitions.TryGetValue(id, out ResolvedCgRecord? rec))
					continue;
				if (!IsUnlockedLocked(rec))
				{
					_unlockedIds.Add(rec.Def.Id);
					_unlockedTimestamps[rec.Def.Id] = now;
					newlyCount++;
				}
			}

			if (newlyCount > 0)
			{
				_revision++;
				SaveLocked();
				changedSnap = BuildSnapshotLocked();
			}
		}

		if (changedSnap is not null)
			GalleryChanged?.Invoke(changedSnap);
		return newlyCount;
	}

	public (bool Found, bool IsFavorite) ToggleFavorite(string cgId)
	{
		if (string.IsNullOrWhiteSpace(cgId))
			return (false, false);

		CgGallerySnapshot? changedSnap = null;
		bool nowFav = false;

		lock (_sync)
		{
			string key = cgId.Trim();
			if (!_definitions.TryGetValue(key, out ResolvedCgRecord? rec))
				return (false, false);

			if (_favoriteIds.Contains(rec.Def.Id))
			{
				_favoriteIds.Remove(rec.Def.Id);
				nowFav = false;
			}
			else
			{
				_favoriteIds.Add(rec.Def.Id);
				nowFav = true;
			}

			_revision++;
			SaveLocked();
			changedSnap = BuildSnapshotLocked();
		}

		GalleryChanged?.Invoke(changedSnap);
		return (true, nowFav);
	}

	public (bool Shown, bool NewlyUnlocked, EraCgViewEntry? Entry) ShowEventCg(string cgId, string? caption = null)
	{
		if (string.IsNullOrWhiteSpace(cgId))
			return (false, false, null);

		CgGallerySnapshot changedSnap;
		bool newlyUnlocked = false;
		EraCgViewEntry entry;

		lock (_sync)
		{
			string key = cgId.Trim();
			if (!_definitions.TryGetValue(key, out ResolvedCgRecord? rec))
				return (false, false, null);

			if (!IsUnlockedLocked(rec))
			{
				_unlockedIds.Add(rec.Def.Id);
				_unlockedTimestamps[rec.Def.Id] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
				newlyUnlocked = true;
				SaveLocked();
			}

			_activeCgId = rec.Def.Id;
			_activeCgCaption = string.IsNullOrWhiteSpace(caption) ? "" : caption.Trim();
			_revision++;
			entry = BuildViewEntryLocked(rec);
			changedSnap = BuildSnapshotLocked();
		}

		GalleryChanged?.Invoke(changedSnap);
		return (true, newlyUnlocked, entry);
	}

	public bool HideEventCg()
	{
		CgGallerySnapshot? changedSnap = null;
		lock (_sync)
		{
			if (string.IsNullOrEmpty(_activeCgId) && string.IsNullOrEmpty(_activeCgCaption))
				return false;

			_activeCgId = "";
			_activeCgCaption = "";
			_revision++;
			changedSnap = BuildSnapshotLocked();
		}

		GalleryChanged?.Invoke(changedSnap);
		return true;
	}

	private void ReloadFromContentInternal(EraGameContentSnapshot content, EgoProWorkspaceLocator? workspace)
	{
		_definitions.Clear();
		_orderedIds.Clear();

		var registeredPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var charaNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (EraCharaDef ch in content.Characters)
		{
			if (!string.IsNullOrWhiteSpace(ch.Id))
				charaNames[ch.Id] = string.IsNullOrWhiteSpace(ch.Name) ? ch.Id : ch.Name;
		}

		var allRecords = new List<ResolvedCgRecord>();
		foreach (EraCgDef def in content.Cgs)
		{
			if (string.IsNullOrWhiteSpace(def.Id))
				continue;

			string resolvedImage = ResolveAssetPath(def.ImagePath, def.SourceFile, workspace);
			string resolvedThumb = !string.IsNullOrWhiteSpace(def.ThumbnailPath)
				? ResolveAssetPath(def.ThumbnailPath, def.SourceFile, workspace)
				: resolvedImage;
			bool exists = !string.IsNullOrWhiteSpace(resolvedImage) && File.Exists(resolvedImage);
			if (exists)
				registeredPaths.Add(Path.GetFullPath(resolvedImage));

			string charaLabel = !string.IsNullOrWhiteSpace(def.CharacterLabel)
				? def.CharacterLabel
				: (!string.IsNullOrWhiteSpace(def.CharacterId) && charaNames.TryGetValue(def.CharacterId, out string? nm)
					? nm
					: (string.IsNullOrWhiteSpace(def.CharacterId) ? "合集 / 群像" : def.CharacterId));

			string inferredMod = !string.IsNullOrWhiteSpace(def.ModId)
				? def.ModId
				: InferModIdFromPath(def.SourceFile);

			EraCgDef normalized = def with
			{
				Category = NormalizeCategoryKey(def.Category),
				CharacterLabel = charaLabel,
				ModId = inferredMod,
			};

			allRecords.Add(new ResolvedCgRecord(normalized, resolvedImage, resolvedThumb, exists));
		}

		// Auto-discover unregistered PNG/JPG/WEBP files under <GameRoot>/cg and <EnabledMod>/cg
		DiscoverUnregisteredCgFolders(workspace, registeredPaths, allRecords);

		foreach (ResolvedCgRecord rec in allRecords
			.OrderBy(static r => r.Def.SortOrder)
			.ThenBy(static r => r.Def.Id, StringComparer.OrdinalIgnoreCase))
		{
			if (_definitions.TryAdd(rec.Def.Id, rec))
				_orderedIds.Add(rec.Def.Id);
		}

		if (!string.IsNullOrEmpty(_activeCgId) && !_definitions.ContainsKey(_activeCgId))
		{
			_activeCgId = "";
			_activeCgCaption = "";
		}
	}

	private static void DiscoverUnregisteredCgFolders(
		EgoProWorkspaceLocator? workspace,
		HashSet<string> registeredPaths,
		List<ResolvedCgRecord> target)
	{
		var scanRoots = new List<(string Dir, string ModId)>();
		if (workspace is not null)
		{
			if (!string.IsNullOrWhiteSpace(workspace.GameRoot))
				scanRoots.Add((Path.Combine(workspace.GameRoot, "cg"), ""));

			foreach (string modDir in workspace.EnumerateOrderedEnabledModDirectories())
			{
				string modId = Path.GetFileName(modDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
				scanRoots.Add((Path.Combine(modDir, "cg"), modId));
			}
		}
		else
		{
			string? defaultData = EraGameContentRegistry.ProbeDefaultDataDirectory();
			string? projectRoot = !string.IsNullOrWhiteSpace(defaultData) ? Directory.GetParent(defaultData)?.FullName : null;
			if (!string.IsNullOrWhiteSpace(projectRoot))
			{
				scanRoots.Add((Path.Combine(projectRoot, "cg"), ""));
				string modsRoot = Path.Combine(projectRoot, "mods");
				if (Directory.Exists(modsRoot))
				{
					try
					{
						foreach (string modDir in Directory.EnumerateDirectories(modsRoot)
							.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
						{
							string modId = Path.GetFileName(modDir);
							scanRoots.Add((Path.Combine(modDir, "cg"), modId));
						}
					}
					catch
					{
					}
				}
			}
		}

		int autoOrder = 900;
		foreach ((string cgDir, string modId) in scanRoots)
		{
			if (string.IsNullOrWhiteSpace(cgDir) || !Directory.Exists(cgDir))
				continue;

			try
			{
				foreach (string file in Directory.EnumerateFiles(cgDir, "*.*", SearchOption.TopDirectoryOnly)
					.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
				{
					string ext = Path.GetExtension(file);
					if (!s_imageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
						continue;

					string full = Path.GetFullPath(file);
					if (!registeredPaths.Add(full))
						continue;

					string stem = Path.GetFileNameWithoutExtension(file);
					string id = string.IsNullOrWhiteSpace(modId) ? $"auto_{stem}" : $"auto_{modId}_{stem}";
					var def = new EraCgDef(
						Id: id,
						Title: stem.Replace('_', ' '),
						Subtitle: string.IsNullOrWhiteSpace(modId) ? "外置 CG 收藏" : $"Mod · {modId}",
						Category: "story",
						CharacterId: "",
						CharacterLabel: string.IsNullOrWhiteSpace(modId) ? "未分类" : modId,
						ImagePath: full,
						ThumbnailPath: full,
						Description: "自动从外置 cg/ 目录发现的事件插画。",
						UnlockHint: "放入 cg/ 目录即可自动收录",
						AccentHex: "#38E1FF",
						UnlockedByDefault: true,
						SafeForStream: true,
						SortOrder: autoOrder++,
						SourceFile: full,
						ModId: modId);

					target.Add(new ResolvedCgRecord(def, full, full, true));
				}
			}
			catch
			{
			}
		}
	}

	private static string ResolveAssetPath(string? rawPath, string? sourceFile, EgoProWorkspaceLocator? workspace)
	{
		if (string.IsNullOrWhiteSpace(rawPath))
			return "";

		string trimmed = rawPath.Trim();
		if (Path.IsPathRooted(trimmed) && File.Exists(trimmed))
			return Path.GetFullPath(trimmed);

		string rel = trimmed.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
		var candidates = new List<string>(8);

		if (!string.IsNullOrWhiteSpace(sourceFile))
		{
			try
			{
				string? srcDir = Path.GetDirectoryName(Path.GetFullPath(sourceFile));
				if (!string.IsNullOrWhiteSpace(srcDir))
				{
					candidates.Add(Path.Combine(srcDir, rel));

					// Walk up to find the mod/game root that owns `data/`
					DirectoryInfo? cur = new DirectoryInfo(srcDir);
					for (int i = 0; i < 4 && cur is not null; i++)
					{
						candidates.Add(Path.Combine(cur.FullName, rel));
						if (string.Equals(cur.Name, "data", StringComparison.OrdinalIgnoreCase) && cur.Parent is not null)
							candidates.Add(Path.Combine(cur.Parent.FullName, rel));
						cur = cur.Parent;
					}
				}
			}
			catch
			{
			}
		}

		if (workspace is not null)
		{
			if (!string.IsNullOrWhiteSpace(workspace.GameRoot))
				candidates.Add(Path.Combine(workspace.GameRoot, rel));

			foreach (string modDir in workspace.EnumerateOrderedEnabledModDirectories())
				candidates.Add(Path.Combine(modDir, rel));
		}

		try { candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), rel)); } catch { }
		try { candidates.Add(Path.Combine(AppContext.BaseDirectory, rel)); } catch { }

		foreach (string c in candidates)
		{
			if (!string.IsNullOrWhiteSpace(c) && File.Exists(c))
				return Path.GetFullPath(c);
		}

		return trimmed;
	}

	private static string InferModIdFromPath(string? sourceFile)
	{
		if (string.IsNullOrWhiteSpace(sourceFile))
			return "";

		string norm = sourceFile.Replace('\\', '/');
		int idx = norm.IndexOf("/mods/", StringComparison.OrdinalIgnoreCase);
		if (idx < 0)
			return "";

		string after = norm[(idx + "/mods/".Length)..];
		int slash = after.IndexOf('/');
		return slash > 0 ? after[..slash] : "";
	}

	private static string NormalizeCategoryKey(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
	{
		"character" or "chara" or "personal" or "角色" or "角色剧情" => "character",
		"group" or "family" or "ensemble" or "合影" or "群像" => "group",
		"duel" or "battle" or "决斗" => "duel",
		"special" or "extra" or "bonus" or "特别" => "special",
		_ => "story",
	};

	private static string FormatCategoryLabel(string key) => key switch
	{
		"all" => "全部 CG",
		"character" => "角色剧情",
		"group" => "合影群像",
		"story" => "主线插画",
		"duel" => "决斗名场面",
		"special" => "特别收藏",
		"favorites" => "我的收藏",
		_ => key,
	};

	private bool IsUnlockedLocked(ResolvedCgRecord rec) =>
		rec.Def.UnlockedByDefault || _unlockedIds.Contains(rec.Def.Id);

	private EraCgViewEntry BuildViewEntryLocked(ResolvedCgRecord rec)
	{
		bool unlocked = IsUnlockedLocked(rec);
		bool favorite = _favoriteIds.Contains(rec.Def.Id);
		_unlockedTimestamps.TryGetValue(rec.Def.Id, out string? unlockedAt);
		return new EraCgViewEntry(
			Id: rec.Def.Id,
			Title: rec.Def.Title,
			Subtitle: rec.Def.Subtitle,
			Category: rec.Def.Category,
			CharacterId: rec.Def.CharacterId,
			CharacterLabel: rec.Def.CharacterLabel,
			ImagePath: rec.ResolvedImagePath,
			ThumbnailPath: rec.ResolvedThumbnailPath,
			Description: rec.Def.Description,
			UnlockHint: rec.Def.UnlockHint,
			AccentHex: string.IsNullOrWhiteSpace(rec.Def.AccentHex) ? "#38E1FF" : rec.Def.AccentHex,
			IsUnlocked: unlocked,
			IsFavorite: favorite,
			UnlockedAtUtc: unlockedAt ?? "",
			SafeForStream: rec.Def.SafeForStream,
			SortOrder: rec.Def.SortOrder,
			ModId: rec.Def.ModId,
			ExistsOnDisk: rec.ExistsOnDisk);
	}

	private CgGallerySnapshot BuildSnapshotLocked()
	{
		var entries = new List<EraCgViewEntry>(_orderedIds.Count);
		var catTotals = new Dictionary<string, (int Unlocked, int Total)>(StringComparer.OrdinalIgnoreCase);
		var charMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		int unlockedCount = 0;
		int favCount = 0;

		foreach (string id in _orderedIds)
		{
			if (!_definitions.TryGetValue(id, out ResolvedCgRecord? rec))
				continue;

			EraCgViewEntry view = BuildViewEntryLocked(rec);
			entries.Add(view);

			if (view.IsUnlocked) unlockedCount++;
			if (view.IsFavorite) favCount++;

			(int u, int t) = catTotals.GetValueOrDefault(view.Category);
			catTotals[view.Category] = (u + (view.IsUnlocked ? 1 : 0), t + 1);

			if (!string.IsNullOrWhiteSpace(view.CharacterId))
				charMap.TryAdd(view.CharacterId, view.CharacterLabel);
		}

		var categories = new List<CgGalleryCategoryTab>
		{
			new("all", FormatCategoryLabel("all"), unlockedCount, entries.Count),
		};

		string[] orderedCatKeys = ["character", "group", "story", "duel", "special"];
		foreach (string ck in orderedCatKeys)
		{
			if (catTotals.TryGetValue(ck, out var stat) && stat.Total > 0)
				categories.Add(new CgGalleryCategoryTab(ck, FormatCategoryLabel(ck), stat.Unlocked, stat.Total));
		}

		categories.Add(new CgGalleryCategoryTab("favorites", FormatCategoryLabel("favorites"), favCount, favCount));

		var characters = charMap
			.OrderBy(static kv => kv.Key, StringComparer.OrdinalIgnoreCase)
			.Select(static kv => (kv.Key, kv.Value))
			.ToList();

		string activeTitle = "";
		string activeCaption = "";
		string activePath = "";
		if (!string.IsNullOrEmpty(_activeCgId) && _definitions.TryGetValue(_activeCgId, out ResolvedCgRecord? active))
		{
			activeTitle = active.Def.Title;
			activeCaption = !string.IsNullOrWhiteSpace(_activeCgCaption)
				? _activeCgCaption
				: (!string.IsNullOrWhiteSpace(active.Def.Subtitle) ? active.Def.Subtitle : active.Def.Description);
			activePath = active.ResolvedImagePath;
		}

		return new CgGallerySnapshot(
			Revision: _revision,
			UnlockedCount: unlockedCount,
			TotalCount: entries.Count,
			FavoriteCount: favCount,
			ActiveCgId: _activeCgId,
			ActiveCgTitle: activeTitle,
			ActiveCgCaption: activeCaption,
			ActiveCgImagePath: activePath,
			Entries: entries,
			Categories: categories,
			Characters: characters);
	}

	private void LoadSaveLocked()
	{
		if (string.IsNullOrWhiteSpace(_saveFilePath) || !File.Exists(_saveFilePath))
			return;

		try
		{
			string json = File.ReadAllText(_saveFilePath);
			CgGallerySaveData? loaded = JsonSerializer.Deserialize<CgGallerySaveData>(json, s_jsonOptions);
			if (loaded is null)
				return;

			_unlockedIds.Clear();
			foreach (string id in loaded.UnlockedIds ?? [])
			{
				if (!string.IsNullOrWhiteSpace(id))
					_unlockedIds.Add(id.Trim());
			}

			_favoriteIds.Clear();
			foreach (string id in loaded.FavoriteIds ?? [])
			{
				if (!string.IsNullOrWhiteSpace(id))
					_favoriteIds.Add(id.Trim());
			}

			_unlockedTimestamps.Clear();
			if (loaded.UnlockedTimestamps is not null)
			{
				foreach (var kv in loaded.UnlockedTimestamps)
				{
					if (!string.IsNullOrWhiteSpace(kv.Key))
						_unlockedTimestamps[kv.Key.Trim()] = kv.Value ?? "";
				}
			}
		}
		catch
		{
			// Fail-soft on corrupt or unreadable gallery save
		}
	}

	private void SaveLocked()
	{
		if (string.IsNullOrWhiteSpace(_saveFilePath))
			return;

		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrWhiteSpace(dir))
				Directory.CreateDirectory(dir);

			var data = new CgGallerySaveData
			{
				SchemaVersion = 1,
				UnlockedIds = _unlockedIds.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList(),
				FavoriteIds = _favoriteIds.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList(),
				UnlockedTimestamps = new Dictionary<string, string>(_unlockedTimestamps, StringComparer.OrdinalIgnoreCase),
			};

			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			string tmp = _saveFilePath + ".tmp";
			File.WriteAllText(tmp, json);
			File.Move(tmp, _saveFilePath, overwrite: true);
		}
		catch
		{
		}
	}

	private sealed record ResolvedCgRecord(
		EraCgDef Def,
		string ResolvedImagePath,
		string ResolvedThumbnailPath,
		bool ExistsOnDisk);
}
