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
public sealed partial class EraCgGalleryService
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

	// 存档只记录脚本明确指定的字幕。留空时恢复后按当前语言读取插画说明。
	internal (string Id, string Caption) CaptureStage()
	{
		lock (_sync) return (_activeCgId, _activeCgCaption);
	}

	internal void RestoreStage(string? id, string? caption)
	{
		CgGallerySnapshot restored;
		lock (_sync)
		{
			// 读旧档、停用 Mod 或载入他人的存档均不应使锁定的 CG 解锁。
			bool canShow = !string.IsNullOrWhiteSpace(id) &&
				_definitions.TryGetValue(id, out var rec) && IsUnlockedLocked(rec);
			string nextId = canShow ? id! : "";
			string nextCaption = canShow ? caption ?? "" : "";
			if (_activeCgId == nextId && _activeCgCaption == nextCaption) return;
			_activeCgId = nextId;
			_activeCgCaption = nextCaption;
			_revision++;
			restored = BuildSnapshotLocked();
		}
		GalleryChanged?.Invoke(restored);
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
