using System.Globalization;
using System.Text;
using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 本地可写卡组工作区服务（纯 C# 零 Godot 依赖）：
/// 管理 <c>&lt;Workspace&gt;/decks/</c> 下的本地可写 <c>.ydk</c> 卡组（含 1 级分组子目录、MDPro3 兼容扩展头、Windows 大小写安全重命名），
/// 同时只读汇总外部 BYOD 卡组与内置原创预组，提供「克隆到本地编辑」与剪贴板自动导入能力，绝不修改只读 BYOD 外部目录。
/// </summary>
public sealed partial class DeckWorkspaceService
{
	public const string LocalIdPrefix = "local:";
	public const string StoryIdPrefix = "story:";

	private readonly string _localDecksRoot;
	private readonly ExternalDataMount _mount;
	private readonly Func<EraGameContentSnapshot> _contentSource;
	private EraGameContentSnapshot Content => _contentSource();
	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _cardRepo;
	private readonly BanlistCatalog _banlists;
	private readonly string _idPrefix;
	private readonly bool _includeExternalAndBuiltInDecks;

	public DeckWorkspaceService(
		string localDecksRoot,
		ExternalDataMount mount,
		INamedCardRepository namedCards,
		ICardRepository cardRepo,
		BanlistCatalog banlists,
		string idPrefix = LocalIdPrefix,
		bool includeExternalAndBuiltInDecks = true,
		Func<EraGameContentSnapshot>? contentSource = null)
	{
		_localDecksRoot = Path.GetFullPath(localDecksRoot);
		_mount = mount;
		_namedCards = namedCards;
		_cardRepo = cardRepo;
		_banlists = banlists;
		_contentSource = contentSource ?? EraGameContentRegistry.GetOrLoadDefault;
		_idPrefix = string.IsNullOrWhiteSpace(idPrefix) ? LocalIdPrefix : idPrefix;
		_includeExternalAndBuiltInDecks = includeExternalAndBuiltInDecks;
	}

	public string LocalDecksRoot => _localDecksRoot;
	public string IdPrefix => _idPrefix;
	public bool IsStoryIsolated => !_includeExternalAndBuiltInDecks;

	public IReadOnlyList<DeckListItem> ListAllDecks()
	{
		var items = new List<DeckListItem>();

		// 1. 本地可写卡组（<Workspace>/decks/*.ydk 与 <Workspace>/decks/<group>/*.ydk）
		if (Directory.Exists(_localDecksRoot))
		{
			var localFiles = new List<(string FilePath, string Group)>();
			try
			{
				foreach (string f in Directory.EnumerateFiles(_localDecksRoot, "*.ydk", SearchOption.TopDirectoryOnly))
					localFiles.Add((f, ""));
				foreach (string subDir in Directory.EnumerateDirectories(_localDecksRoot))
				{
					string group = Path.GetFileName(subDir);
					if (string.IsNullOrWhiteSpace(group) || group.StartsWith('.'))
						continue;
					try
					{
						foreach (string f in Directory.EnumerateFiles(subDir, "*.ydk", SearchOption.TopDirectoryOnly))
							localFiles.Add((f, group));
					}
					catch { }
				}
			}
			catch { }

			localFiles.Sort(static (a, b) =>
			{
				DateTime ta = File.GetLastWriteTimeUtc(a.FilePath);
				DateTime tb = File.GetLastWriteTimeUtc(b.FilePath);
				int cmp = tb.CompareTo(ta);
				return cmp != 0 ? cmp : string.Compare(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase);
			});

			foreach ((string file, string group) in localFiles)
			{
				string stem = Path.GetFileNameWithoutExtension(file).Trim();
				if (string.IsNullOrWhiteSpace(stem)) continue;

				string relKey = string.IsNullOrEmpty(group) ? stem : $"{group}/{stem}";
				(int m, int e, int s, int[] pickups) = QuickInspectYdkFile(file);
				string disp = string.IsNullOrEmpty(group) ? $"★ {stem}" : $"★ [{group}] {stem}";

				items.Add(new DeckListItem(
					$"{_idPrefix}{relKey}",
					stem,
					disp,
					group,
					IsStoryIsolated ? "story" : "local",
					IsEditable: true,
					Path.GetFullPath(file),
					m, e, s,
					pickups,
					File.GetLastWriteTimeUtc(file)));
			}
		}

		// 2. 外部 BYOD 只读玩家卡组、预组与内置原创卡组（故事模式独立卡组盒时严格隔离，不混入大厅/外部卡组！）
		if (_includeExternalAndBuiltInDecks)
		{
			foreach (DeckOptionInfo opt in _mount.PlayerDecks)
			{
				int m = 0, e = 0, s = 0;
				int[] pickups = [];
				DateTime mtime = DateTime.MinValue;
				if (!string.IsNullOrWhiteSpace(opt.FilePath) && File.Exists(opt.FilePath))
				{
					(m, e, s, pickups) = QuickInspectYdkFile(opt.FilePath);
					mtime = File.GetLastWriteTimeUtc(opt.FilePath);
				}
				else if (opt.Id.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase))
				{
					YdkDeckData built = _mount.LoadDeckData(opt.Id, forBot: false);
					m = built.Main.Count;
					e = built.Extra.Count;
					s = built.Side.Count;
					pickups = PickFallbackCoverCodes(built);
				}

				string cleanName = opt.DisplayName;
				string group = opt.SourceKind switch
				{
					"builtin" => Content.UiText("deck.workspace.group.builtin"),
					"external_user" => Content.UiText("deck.workspace.group.external"),
					"external_ai" => Content.UiText("deck.workspace.group.bot"),
					_ => Content.UiText("deck.workspace.group.other"),
				};

				items.Add(new DeckListItem(
					opt.Id,
					cleanName,
					opt.DisplayName,
					group,
					opt.SourceKind,
					IsEditable: false,
					opt.FilePath,
					m, e, s,
					pickups,
					mtime));
			}
		}

		return items;
	}

	public IReadOnlyList<DeckOptionInfo> GetLocalDeckOptions()
	{
		return ListAllDecks()
			.Where(static d => d.IsEditable)
			.Select(d => new DeckOptionInfo(d.Id, d.DisplayName, IsStoryIsolated ? "story" : "local", d.FilePath, d.Name))
			.ToArray();
	}

	public bool TryLoadDeckDataById(string? deckId, out YdkDeckData? data)
	{
		data = null;
		if (string.IsNullOrWhiteSpace(deckId))
			return false;

		if (deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
		{
			string? path = ResolveLocalDeckPath(deckId);
			if (path is not null && File.Exists(path))
			{
				data = YdkSerializer.LoadFile(path);
				return true;
			}
		}

		return false;
	}

	public DeckEditSession OpenDeck(string? deckId, string? activeBanlistId = null)
	{
		string resolvedBanlist = string.IsNullOrWhiteSpace(activeBanlistId)
			? _banlists.DefaultBanlistId
			: activeBanlistId;

		if (!string.IsNullOrWhiteSpace(deckId) && deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
		{
			string? path = ResolveLocalDeckPath(deckId);
			if (path is not null && File.Exists(path))
			{
				string rel = deckId[_idPrefix.Length..].Replace('\\', '/');
				int slash = rel.LastIndexOf('/');
				string group = slash > 0 ? rel[..slash] : "";
				string name = slash >= 0 ? rel[(slash + 1)..] : rel;
				string content = File.ReadAllText(path, Encoding.UTF8);
				(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(content, name);
				return new DeckEditSession(
					deckId, name, group, IsStoryIsolated ? "story" : "local", isEditable: true, path, resolvedBanlist,
					parsed.Main, parsed.Extra, parsed.Side, meta, _namedCards, _cardRepo, _banlists, _contentSource);
			}
		}

		// 查找外部 / 内置只读卡组（故事模式仅检索本角色目录）
		DeckListItem? match = !string.IsNullOrWhiteSpace(deckId)
			? ListAllDecks().FirstOrDefault(d => string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase))
			: ListAllDecks().FirstOrDefault();

		if (match is not null)
		{
			if (match.IsEditable && match.FilePath is not null && File.Exists(match.FilePath))
			{
				string content = File.ReadAllText(match.FilePath, Encoding.UTF8);
				(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(content, match.Name);
				return new DeckEditSession(
					match.Id, match.Name, match.Group, match.SourceKind, true, match.FilePath, resolvedBanlist,
					parsed.Main, parsed.Extra, parsed.Side, meta, _namedCards, _cardRepo, _banlists, _contentSource);
			}

			YdkDeckData ydk = _mount.LoadDeckData(match.Id, forBot: false);
			DeckExtendedMetadata metaRo = new();
			if (match.FilePath is not null && File.Exists(match.FilePath))
			{
				try { (_, metaRo) = ParseExtendedYdk(File.ReadAllText(match.FilePath, Encoding.UTF8), match.Name); }
				catch { }
			}
			return new DeckEditSession(
				match.Id, match.Name, match.Group, match.SourceKind, isEditable: false, match.FilePath, resolvedBanlist,
				ydk.Main, ydk.Extra, ydk.Side, metaRo, _namedCards, _cardRepo, _banlists, _contentSource);
		}

		// 兜底新建一套本地卡组
		return CreateNewDeck(IsStoryIsolated ? Content.UiText("deck.workspace.file.story_default") : Content.UiText("deck.workspace.file.default"), "", resolvedBanlist);
	}

	/// <summary>将指定卡表（如故事模式初始预组）实体化写入本工作区可编辑 .ydk。</summary>
	public DeckEditSession MaterializeDeckFromData(string desiredName, YdkDeckData sourceData, string? activeBanlistId = null)
	{
		Directory.CreateDirectory(_localDecksRoot);
		string baseName = SanitizeDeckFileName(StripBracketPrefix(desiredName));
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = FileStem(Content.UiText("deck.workspace.file.story"));
		string uniqueName = AllocateUniqueDeckName(_localDecksRoot, baseName);
		string fullPath = Path.Combine(_localDecksRoot, uniqueName + ".ydk");
		string id = $"{_idPrefix}{uniqueName}";
		int[] pickups = PickFallbackCoverCodes(sourceData);
		var meta = new DeckExtendedMetadata { PickupCodes = pickups };
		var session = new DeckEditSession(
			id, uniqueName, "", IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			activeBanlistId ?? _banlists.DefaultBanlistId,
			sourceData.Main, sourceData.Extra, sourceData.Side, meta, _namedCards, _cardRepo, _banlists, _contentSource);
		SaveSession(session);
		return session;
	}

	public DeckEditSession CreateNewDeck(string? desiredName, string group = "", string? activeBanlistId = null, string? clipboardImportText = null, IReadOnlyDictionary<int, int>? ownedCardLimits = null)
	{
		Directory.CreateDirectory(_localDecksRoot);
		string cleanGroup = SanitizeFolderSegment(group);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		string baseName = SanitizeDeckFileName(desiredName);
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = FileStem(Content.FormatText("deck.workspace.file.new", ("time", DateTime.Now.ToString("MMdd_HHmm", CultureInfo.InvariantCulture))));

		string uniqueName = AllocateUniqueDeckName(targetDir, baseName);
		string fullPath = Path.Combine(targetDir, uniqueName + ".ydk");
		string relKey = string.IsNullOrEmpty(cleanGroup) ? uniqueName : $"{cleanGroup}/{uniqueName}";
		string id = $"{_idPrefix}{relKey}";

		IReadOnlyList<int> main = [];
		IReadOnlyList<int> extra = [];
		IReadOnlyList<int> side = [];
		DeckExtendedMetadata meta = new();

		var session = new DeckEditSession(
			id, uniqueName, cleanGroup, IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			activeBanlistId ?? _banlists.DefaultBanlistId,
			main, extra, side, meta, _namedCards, _cardRepo, _banlists, _contentSource)
		{
			OwnedCardLimits = ownedCardLimits,
		};

		if (!string.IsNullOrWhiteSpace(clipboardImportText))
			session.TryImportFromText(clipboardImportText);

		SaveSession(session);
		return session;
	}

	public DeckEditSession CloneToLocal(DeckEditSession source, string? customName = null, string group = "")
	{
		string rawBase = !string.IsNullOrWhiteSpace(customName)
			? customName
			: StripBracketPrefix(source.DeckName);
		string baseName = SanitizeDeckFileName(rawBase);
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = FileStem(Content.UiText("deck.workspace.file.local"));

		Directory.CreateDirectory(_localDecksRoot);
		string cleanGroup = SanitizeFolderSegment(group);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		string uniqueName = AllocateUniqueDeckName(targetDir, baseName);
		string fullPath = Path.Combine(targetDir, uniqueName + ".ydk");
		string relKey = string.IsNullOrEmpty(cleanGroup) ? uniqueName : $"{cleanGroup}/{uniqueName}";
		string id = $"{_idPrefix}{relKey}";

		var cloned = new DeckEditSession(
			id, uniqueName, cleanGroup, IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			source.ActiveBanlistId,
			source.Main, source.Extra, source.Side, source.Metadata,
			_namedCards, _cardRepo, _banlists, _contentSource);

		SaveSession(cloned);
		return cloned;
	}

	public (bool Success, string Message) SaveSession(DeckEditSession session, string? renameTo = null, string? moveToGroup = null)
	{
		if (!session.IsEditable)
			return (false, Content.UiText("deck.workspace.file.read_only"));

		string targetName = renameTo is not null ? SanitizeDeckFileName(renameTo) : SanitizeDeckFileName(session.DeckName);
		if (string.IsNullOrWhiteSpace(targetName))
			return (false, Content.UiText("deck.workspace.file.invalid_name"));

		string targetGroup = moveToGroup is not null ? SanitizeFolderSegment(moveToGroup) : SanitizeFolderSegment(session.Group);
		string targetDir = string.IsNullOrEmpty(targetGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, targetGroup);
		string? writeTmp = null;
		try
		{
			Directory.CreateDirectory(targetDir);
			string destPath = Path.GetFullPath(Path.Combine(targetDir, targetName + ".ydk"));
			string? oldPath = !string.IsNullOrWhiteSpace(session.FilePath) ? Path.GetFullPath(session.FilePath) : null;
			bool sameFile = string.Equals(oldPath, destPath, OperatingSystem.IsWindows()
				? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
			if (!sameFile && File.Exists(destPath))
				return (false, Content.FormatText("deck.workspace.file.duplicate", ("name", targetName)));

			// 新内容完整写入后才替换文件。改名或分组移动失败时保持原文件及当前会话可用。
			string text = SerializeExtendedYdk(session.ToYdkDeckData(), session.Metadata);
			writeTmp = Path.Combine(targetDir, $".saving-{Guid.NewGuid():N}.tmp");
			File.WriteAllText(writeTmp, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			File.Move(writeTmp, destPath, overwrite: sameFile);
			writeTmp = null;
			if (!sameFile && oldPath is not null)
			{
				try { File.Delete(oldPath); }
				catch
				{
					File.Delete(destPath);
					throw;
				}
			}

			string relKey = string.IsNullOrEmpty(targetGroup) ? targetName : $"{targetGroup}/{targetName}";
			session.DeckId = $"{_idPrefix}{relKey}";
			session.DeckName = targetName;
			session.Group = targetGroup;
			session.FilePath = destPath;
			session.MarkSaved();
			return (true, Content.FormatText("deck.workspace.file.saved", ("name", targetName)));
		}
		catch (Exception ex)
		{
			return (false, Content.FormatText("deck.workspace.file.save_failed", ("reason", ex.Message)));
		}
		finally
		{
			if (writeTmp is not null)
			{
				try { File.Delete(writeTmp); }
				catch (IOException) { }
				catch (UnauthorizedAccessException) { }
			}
		}
	}

	public (bool Success, string Message) DeleteLocalDeck(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId) || !deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
			return (false, Content.UiText("deck.workspace.file.local_only"));

		string? path = ResolveLocalDeckPath(deckId);
		if (path is null || !File.Exists(path))
			return (false, Content.UiText("deck.workspace.file.missing"));

		try
		{
			File.Delete(path);
			return (true, Content.UiText("deck.workspace.file.deleted"));
		}
		catch (Exception ex)
		{
			return (false, Content.FormatText("deck.workspace.file.delete_failed", ("reason", ex.Message)));
		}
	}

	public (DeckEditSession? Cloned, string Message) DuplicateLocalDeck(string deckId, string? activeBanlistId = null)
	{
		DeckEditSession src = OpenDeck(deckId, activeBanlistId);
		DeckEditSession dup = CloneToLocal(src, Content.FormatText("deck.workspace.file.copy_name", ("name", StripBracketPrefix(src.DeckName))), src.IsEditable ? src.Group : "");
		return (dup, Content.FormatText("deck.workspace.file.copied", ("name", dup.DeckName)));
	}

	public IReadOnlyList<string> ListLocalGroups()
	{
		if (!Directory.Exists(_localDecksRoot))
			return [];
		try
		{
			return Directory.EnumerateDirectories(_localDecksRoot)
				.Select(static d => Path.GetFileName(d))
				.Where(static name => !string.IsNullOrWhiteSpace(name) && !name.StartsWith('.'))
				.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}
		catch
		{
			return [];
		}
	}

	/// <summary>
	/// 轻量加载指定卡组的卡密与统计摘要，供卡组管理器右侧实时 2D 缩略预览窗使用（不触发磁盘写或会话变更）。
	/// </summary>
	public DeckPreviewData? QuickLoadDeckPreview(string? deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;

		DeckEditSession temp = OpenDeck(deckId);
		int[] pickups = temp.Metadata.PickupCodes.Length > 0
			? temp.Metadata.PickupCodes
			: temp.Extra.Take(3).Concat(temp.Main).Distinct().Take(3).ToArray();
		string disp = temp.IsEditable
			? (string.IsNullOrEmpty(temp.Group) ? $"★ {temp.DeckName}" : $"★ [{temp.Group}] {temp.DeckName}")
			: temp.DeckName;

		return new DeckPreviewData(
			temp.DeckId,
			temp.DeckName,
			disp,
			temp.Group,
			temp.SourceKind,
			temp.IsEditable,
			temp.Main.ToArray(),
			temp.Extra.ToArray(),
			temp.Side.ToArray(),
			pickups,
			temp.ComputeBreakdown());
	}

	public (int DeletedCount, int FailedCount, string Message) BatchDeleteLocalDecks(IEnumerable<string> deckIds)
	{
		int deleted = 0, failed = 0;
		foreach (string id in deckIds.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			(bool ok, _) = DeleteLocalDeck(id);
			if (ok) deleted++;
			else failed++;
		}
		string msg = failed == 0
			? Content.FormatText("deck.workspace.batch.deleted", ("count", deleted))
			: Content.FormatText("deck.workspace.batch.delete_skipped", ("count", deleted), ("skipped", failed));
		return (deleted, failed, msg);
	}

	public (int MovedCount, int FailedCount, string Message) BatchMoveLocalDecksToGroup(IEnumerable<string> deckIds, string? targetGroup)
	{
		string cleanGroup = SanitizeFolderSegment(targetGroup);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		int moved = 0, failed = 0;
		foreach (string id in deckIds.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			string? srcPath = ResolveLocalDeckPath(id);
			if (srcPath is null || !File.Exists(srcPath))
			{
				failed++;
				continue;
			}

			try
			{
				string stem = Path.GetFileNameWithoutExtension(srcPath);
				string destPath = Path.GetFullPath(Path.Combine(targetDir, stem + ".ydk"));
				if (string.Equals(Path.GetFullPath(srcPath), destPath, StringComparison.OrdinalIgnoreCase))
				{
					moved++;
					continue;
				}
				if (File.Exists(destPath))
				{
					string unique = AllocateUniqueDeckName(targetDir, stem);
					destPath = Path.Combine(targetDir, unique + ".ydk");
				}
				File.Move(srcPath, destPath);
				moved++;
			}
			catch
			{
				failed++;
			}
		}

		string groupLabel = string.IsNullOrEmpty(cleanGroup) ? Content.UiText("deck.workspace.group.ungrouped") : Content.FormatText("deck.workspace.group.named", ("group", cleanGroup));
		string msg = failed == 0
			? Content.FormatText("deck.workspace.batch.moved", ("count", moved), ("group", groupLabel))
			: Content.FormatText("deck.workspace.batch.move_skipped", ("count", moved), ("group", groupLabel), ("skipped", failed));
		return (moved, failed, msg);
	}

	public string? ResolveLocalDeckPath(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId) || !deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
			return null;

		string rel = deckId[_idPrefix.Length..].Replace('\\', '/').Trim('/');
		if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..", StringComparison.Ordinal))
			return null;

		string candidate = Path.GetFullPath(Path.Combine(_localDecksRoot, rel.Replace('/', Path.DirectorySeparatorChar) + ".ydk"));
		string rootWithSep = _localDecksRoot.EndsWith(Path.DirectorySeparatorChar)
			? _localDecksRoot
			: _localDecksRoot + Path.DirectorySeparatorChar;
		if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
			return null;

		return candidate;
	}

	private static string AllocateUniqueDeckName(string dir, string baseName)
	{
		if (!File.Exists(Path.Combine(dir, baseName + ".ydk")))
			return baseName;
		for (int i = 2; i < 1000; i++)
		{
			string candidate = $"{baseName}_{i}";
			if (!File.Exists(Path.Combine(dir, candidate + ".ydk")))
				return candidate;
		}
		return $"{baseName}_{Guid.NewGuid().ToString("N")[..6]}";
	}

	private static string FileStem(string localizedName) =>
		SanitizeDeckFileName(localizedName) is { Length: > 0 } clean ? clean : "Deck";

	public static string SanitizeDeckFileName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			return "";
		char[] invalid = Path.GetInvalidFileNameChars();
		var sb = new StringBuilder(name.Length);
		foreach (char ch in name.Trim())
		{
			if (ch is '/' or '\\' || Array.IndexOf(invalid, ch) >= 0)
				continue;
			sb.Append(ch);
		}
		string cleaned = sb.ToString().Trim().TrimEnd('.');
		return cleaned.Length > 64 ? cleaned[..64].Trim() : cleaned;
	}

	public static string SanitizeFolderSegment(string? group)
	{
		if (string.IsNullOrWhiteSpace(group))
			return "";
		string cleaned = SanitizeDeckFileName(group);
		if (cleaned is "." or "..")
			return "";
		return cleaned;
	}

	private static string StripBracketPrefix(string name)
	{
		string s = (name ?? "").Trim();
		if (s.StartsWith("★ ", StringComparison.Ordinal)) s = s[2..].Trim();
		if (s.StartsWith('[') && s.IndexOf(']') is int end && end > 0 && end < s.Length - 1)
			s = s[(end + 1)..].Trim();
		return s;
	}
}
