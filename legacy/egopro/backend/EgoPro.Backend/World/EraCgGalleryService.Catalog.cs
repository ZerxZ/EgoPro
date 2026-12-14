using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraCgGalleryService
{
	private EraGameContentSnapshot _content = null!;

	private void ReloadFromContentInternal(EraGameContentSnapshot content, EgoProWorkspaceLocator? workspace)
	{
		_content = content;
		_definitions.Clear();
		_orderedIds.Clear();

		var registeredPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var charaNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (EraCharaDef ch in content.Characters)
		{
			if (!string.IsNullOrWhiteSpace(ch.Id))
				charaNames[ch.Id] = content.UiText($"chara.{ch.Id}.name", string.IsNullOrWhiteSpace(ch.Name) ? ch.Id : ch.Name);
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
					: (string.IsNullOrWhiteSpace(def.CharacterId) ? content.UiText("gallery.ensemble") : def.CharacterId));

			string inferredMod = !string.IsNullOrWhiteSpace(def.ModId)
				? def.ModId
				: InferModIdFromPath(def.SourceFile);

			EraCgDef normalized = def with
			{
				Category = NormalizeCategoryKey(def.Category),
				Title = content.UiText($"cg.{def.Id}.title", def.Title),
				Subtitle = content.UiText($"cg.{def.Id}.subtitle", def.Subtitle),
				Description = content.UiText($"cg.{def.Id}.description", def.Description),
				UnlockHint = content.UiText($"cg.{def.Id}.unlock_hint", def.UnlockHint),
				CharacterLabel = content.UiText($"cg.{def.Id}.character_label", charaLabel),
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

	private void DiscoverUnregisteredCgFolders(
		EgoProWorkspaceLocator? workspace,
		HashSet<string> registeredPaths,
		List<ResolvedCgRecord> target)
	{
		var scanRoots = new List<(string Dir, string ModId)>();
		if (workspace is null && EraGameContentRegistry.ProbeDefaultDataDirectory() is { Length: > 0 } data &&
			Directory.GetParent(data) is { } parent)
			workspace = new EgoProWorkspaceLocator(parent.FullName, new(), "gallery");
		if (workspace is null) return;

		scanRoots.Add((Path.Combine(workspace.GameRoot, "cg"), ""));
		foreach (string modDir in workspace.EnumerateOrderedEnabledModDirectories())
		{
			string modId = Path.GetFileName(modDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			scanRoots.Add((Path.Combine(modDir, "cg"), modId));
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
						Subtitle: string.IsNullOrWhiteSpace(modId) ? _content.UiText("gallery.external") : _content.FormatText("gallery.mod", ("mod", modId)),
						Category: "story",
						CharacterId: "",
						CharacterLabel: string.IsNullOrWhiteSpace(modId) ? _content.UiText("gallery.uncategorized") : modId,
						ImagePath: full,
						ThumbnailPath: full,
						Description: _content.UiText("gallery.auto_description"),
						UnlockHint: _content.UiText("gallery.auto_hint"),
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

	private string FormatCategoryLabel(string key) => _content.UiText($"gallery.category.{key}", key);
}
