using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public bool IsHotReloadEnabled => _hotReloader?.IsEnabled ?? false;
	public int HotReloadCount => _hotReloader?.ReloadCount ?? 0;
	public int AriaFavor => _cutinEngine.CurrentAriaFavor;

	public void SetLocale(string locale)
	{
		_localization.SetLocale(locale);
		_cardShop.ReloadFromContent(_eraContent);
		_cgGallery.ReloadFromContent(_eraContent, _workspace);
		_dungeon.ReloadFromContent(_eraContent);
		_alterSphere.RefreshLanguage(_eraContent);
		_rpgWorld.RefreshLocalizedContent();
		EnqueueSystem("locale_changed", new Dictionary<string, object?>
		{
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
		});
	}

	public string Translate(string key, string? fallback = null, string? explicitLocale = null) =>
		_localization.Translate(key, fallback, explicitLocale);

	public void SetHotReloadEnabled(bool enabled) => _hotReloader?.SetEnabled(enabled);

	public ExternalProjectReloadResult TriggerHotReloadNow()
	{
		if (_hotReloader is not null)
			return _hotReloader.TriggerManualReload();

		return new ExternalProjectReloadResult(
			Success: true,
			ReloadNumber: 0,
			ChangedFiles: [],
			ScriptsCount: _cutinEngine.LoadedScriptCount,
			DataCount: 0,
			PackageCount: 0,
			ModsCount: 0,
			ErrorMessage: "未绑定外部项目工作区");
	}

	private readonly object _reloadGate = new();

	private ExternalProjectReloadResult PerformWorkspaceHotReload(IReadOnlyList<string> changedFiles)
	{
		lock (_reloadGate) return ReloadWorkspaceLocked(changedFiles);
	}

	private ExternalProjectReloadResult ReloadWorkspaceLocked(IReadOnlyList<string> changedFiles)
	{
		EgoProWorkspaceLocator ws = _workspace!;
		IReadOnlyList<string> dataFiles = ws.EnumerateDataFiles();
		IReadOnlyList<string> locFiles = ws.EnumerateLocalizationFiles();
		IReadOnlyList<string> scriptFiles = ws.EnumerateEraScriptFiles();
		IReadOnlyList<string> pckFiles = ws.EnumeratePackagePckFiles();
		IReadOnlyList<string> modDirs = ws.EnumerateModDirectories();

		EraGameContentRegistry.InvalidateCache();
		var content = EraGameContentRegistry.LoadFromWorkspace(ws);
		ExternalProjectReloadResult Rejected(string message) => new(
			false, _hotReloader?.ReloadCount ?? 0, changedFiles, _cutinEngine.LoadedScriptCount,
			dataFiles.Count, pckFiles.Count, modDirs.Count, message, _localization.LoadedSourceCount,
			_localization.ZipPackCount, _localization.TotalEntryCount);

		// 先编译。编辑器写到一半的项目文件不应覆盖上一次有效的快照和语言包。
		if (content.Diagnostics.Count > 0) return Rejected(string.Join(Environment.NewLine, content.Diagnostics));
		bool shouldLoadScripts = ws.IsExternalProjectSource ||
								 !string.IsNullOrWhiteSpace(ws.Manifest.EntryKojo) ||
								 Directory.Exists(ws.ScriptsRoot);
		(bool ok, int loadedScripts, string err) = shouldLoadScripts
			? _cutinEngine.ReloadExternalScripts(scriptFiles)
			: (true, 0, "");
		if (!ok) return Rejected(err);

		LocalizationSnapshot locSnap = _localization.ReloadFromFiles(locFiles, ws.GameRoot);
		_eraContent = content.WithLocalization(_localization);
		_mount.RefreshWorkspaceArt(ws);
		_monsterGenders.ReloadFromDataFiles(dataFiles);
		_characterWorkspace.ReloadAll();
		_duelBridge.ReloadFromContent(_eraContent);
		_cosmetics.ReloadFromContent(_eraContent, _mount);
		_cardShop.ReloadFromContent(_eraContent);
		_dungeon.ReloadFromContent(_eraContent);
		_alterSphere.ReloadFromContent(_eraContent);
		_lobbyProgression.ReloadFromContent(_eraContent);
		_cgGallery.ReloadFromContent(_eraContent, ws);
		_rpgWorld.ReloadOpenWorldFromContent(_eraContent);

		IReadOnlyList<string> gameplayScripts = EraScriptFileLocator.DiscoverScriptFiles(ws);
		if (gameplayScripts.Count > 0)
		{
			_duelBridge.ReloadScripts(gameplayScripts);
			_cardShop.ReloadScripts(gameplayScripts);
			_dungeon.ReloadScripts(gameplayScripts);
			_alterSphere.ReloadScripts(gameplayScripts);
			_rpgWorld.AttachWorldScripts(gameplayScripts);
		}

		return new ExternalProjectReloadResult(
			Success: true,
			ReloadNumber: (_hotReloader?.ReloadCount ?? 0) + 1,
			ChangedFiles: changedFiles,
			ScriptsCount: loadedScripts,
			DataCount: dataFiles.Count,
			PackageCount: pckFiles.Count,
			ModsCount: modDirs.Count,
			ErrorMessage: err,
			LocalizationCount: locSnap.Sources.Count,
			LocalizationZipCount: locSnap.ZipPackCount,
			LocalizationEntryCount: locSnap.TotalEntryCount);
	}

	private void OnHotReloadCompleted(ExternalProjectReloadResult res)
	{
		EnqueueSystem("project_hot_reloaded", new Dictionary<string, object?>
		{
			["success"] = res.Success,
			["reload_count"] = res.ReloadNumber,
			["changed_files"] = res.ChangedFiles.Cast<object?>().ToList(),
			["scripts_count"] = res.ScriptsCount,
			["data_count"] = res.DataCount,
			["localization_count"] = res.LocalizationCount,
			["localization_zip_count"] = res.LocalizationZipCount,
			["localization_entries_count"] = res.LocalizationEntryCount,
			["package_count"] = res.PackageCount,
			["mods_count"] = res.ModsCount,
			["has_external_era_script"] = _cutinEngine.HasExternalScriptLoaded,
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
			["error"] = res.ErrorMessage,
		});
	}
}
