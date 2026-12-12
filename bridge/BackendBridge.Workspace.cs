using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public Godot.Collections.Dictionary get_workspace_info()
	{
		EnsureBackendInitialized();
		EgoProWorkspaceLocator ws = _workspace!;
		DuelBackendService svc = _service!;
		var mounted = new Godot.Collections.Array();
		foreach (string p in _mountedPckPaths.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase))
			mounted.Add(p);
		var locales = new Godot.Collections.Array();
		foreach (string loc in svc.Localization.GetAvailableLocales())
			locales.Add(loc);

		return new Godot.Collections.Dictionary
		{
			["game_root"] = ws.GameRoot,
			["scripts_root"] = ws.ScriptsRoot,
			["data_root"] = ws.DataRoot,
			["localization_root"] = ws.LocalizationRoot,
			["package_root"] = ws.PackageRoot,
			["mods_root"] = ws.ModsRoot,
			["content_root"] = ws.ContentRoot,
			["saves_root"] = ws.SavesRoot,
			["external_data_root"] = ws.ExternalDataRoot,
			["entry_kojo"] = ws.ResolveEntryKojoPath(),
			["title"] = ws.Manifest.Title,
			["version"] = ws.Manifest.Version,
			["author"] = ws.Manifest.Author,
			["package_mode"] = ws.Manifest.PackageMode,
			["resolution_source"] = ws.ResolutionSource,
			["hot_reload_enabled"] = svc.IsHotReloadEnabled,
			["hot_reload_count"] = svc.HotReloadCount,
			["locale"] = svc.ActiveLocale,
			["available_locales"] = locales,
			["scripts_count"] = ws.EnumerateEraScriptFiles().Count,
			["data_count"] = ws.EnumerateDataFiles().Count,
			["localization_count"] = svc.Localization.LoadedSourceCount,
			["localization_zip_count"] = svc.Localization.ZipPackCount,
			["localization_entries_count"] = svc.Localization.TotalEntryCount,
			["package_count"] = ws.EnumeratePackagePckFiles().Count,
			["mods_count"] = ws.EnumerateModDirectories().Count,
			["mounted_packages"] = mounted,
		};
	}

	public Godot.Collections.Dictionary reload_external_project()
	{
		EnsureBackendInitialized();
		int newlyMounted = _workspace is not null ? MountWorkspacePackages(_workspace) : 0;
		ExternalProjectReloadResult res = _service!.TriggerHotReloadNow();
		if (res.Success) SyncUiContent();
		return new Godot.Collections.Dictionary
		{
			["success"] = res.Success,
			["reload_count"] = res.ReloadNumber,
			["scripts_count"] = res.ScriptsCount,
			["data_count"] = res.DataCount,
			["localization_count"] = res.LocalizationCount,
			["localization_zip_count"] = res.LocalizationZipCount,
			["localization_entries_count"] = res.LocalizationEntryCount,
			["package_count"] = res.PackageCount,
			["mods_count"] = res.ModsCount,
			["mounted_new_packages"] = newlyMounted,
			["error"] = res.ErrorMessage,
		};
	}

	public void set_hot_reload_enabled(bool enabled)
	{
		EnsureBackendInitialized();
		_service!.SetHotReloadEnabled(enabled);
	}

	public string set_locale(string locale)
	{
		EnsureBackendInitialized();
		_service!.SetLocale(locale);
		SyncUiContent();
		_userSettings.Locale = _service.ActiveLocale;
		SaveUserSettingsSafe();
		return _service.ActiveLocale;
	}
}
