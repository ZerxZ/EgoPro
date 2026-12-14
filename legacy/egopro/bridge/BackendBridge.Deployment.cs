using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public string translate_key(string key, string fallback = "")
	{
		EnsureBackendInitialized();
		return _service!.Translate(key, string.IsNullOrEmpty(fallback) ? null : fallback);
	}

	public Godot.Collections.Dictionary export_localization_zip(string locale, string outputZipPath)
	{
		EnsureBackendInitialized();
		string targetZip = string.IsNullOrWhiteSpace(outputZipPath)
			? System.IO.Path.Combine(_workspace!.LocalizationRoot, $"{(string.IsNullOrWhiteSpace(locale) ? "all" : ExternalLocalizationManager.NormalizeLocale(locale))}-pack.zip")
			: outputZipPath;
		(bool ok, string outPath, int count, string msg) = ExternalLocalizationManager.ExportLocaleToZip(_workspace!.LocalizationRoot, locale, targetZip);
		if (ok)
			_service!.TriggerHotReloadNow();
		return new Godot.Collections.Dictionary
		{
			["success"] = ok,
			["output_path"] = outPath,
			["file_count"] = count,
			["message"] = msg,
		};
	}

	public Godot.Collections.Dictionary create_external_project(string targetDir, string title, string author, bool switchToProject = true)
	{
		if (string.IsNullOrWhiteSpace(targetDir))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "目标工程路径不能为空。",
			};
		}

		try
		{
			EgoProWorkspaceLocator created = EgoProWorkspaceLocator.CreateExternalProjectScaffold(targetDir, title, author);
			if (switchToProject)
				return switch_project_root(created.GameRoot);

			return new Godot.Collections.Dictionary
			{
				["success"] = true,
				["game_root"] = created.GameRoot,
				["message"] = $"已创建外部工程：{created.GameRoot}",
			};
		}
		catch (Exception ex)
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = ex.Message,
			};
		}
	}

	public Godot.Collections.Dictionary switch_project_root(string projectDir)
	{
		if (string.IsNullOrWhiteSpace(projectDir) || !System.IO.Directory.Exists(projectDir))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = $"目录不存在：{projectDir}",
			};
		}

		DuelBackendService? oldSvc = _service;
		_service = null;
		DisposeServiceInBackground(oldSvc);

		_workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: projectDir);
		InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: false);

		Godot.Collections.Dictionary info = get_workspace_info();
		info["success"] = true;
		return info;
	}

	public Godot.Collections.Dictionary deploy_game(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		string srcRoot = ReadString(options, "source_root", _workspace!.GameRoot);
		string outDir = ReadString(options, "output_dir", "");
		string title = ReadString(options, "title", _workspace.Manifest.Title);
		string version = ReadString(options, "version", _workspace.Manifest.Version);
		string author = ReadString(options, "author", _workspace.Manifest.Author);
		string exeName = ReadString(options, "exe_name", "EgoPro");
		string pkgMode = ReadString(options, "package_mode", "open_folder");
		string templateDir = ReadString(options, "runtime_template_dir", "");
		bool includeMods = ReadBool(options, "include_mods", true);
		bool includeByod = ReadBool(options, "include_byod", true);
		bool cleanOut = ReadBool(options, "clean_output", false);

		DeployGameResult res = GameDeployService.DeployGame(new DeployGameOptions(
			SourceProjectRoot: srcRoot,
			OutputDirectory: outDir,
			GameTitle: title,
			Version: version,
			Author: author,
			ExecutableBaseName: exeName,
			PackageMode: pkgMode,
			RuntimeTemplateDir: string.IsNullOrWhiteSpace(templateDir) ? null : templateDir,
			IncludeModsFolder: includeMods,
			IncludeByodPlaceholder: includeByod,
			CleanOutputBeforeCopy: cleanOut));

		var warns = new Godot.Collections.Array();
		foreach (string w in res.Warnings)
			warns.Add(w);

		return new Godot.Collections.Dictionary
		{
			["success"] = res.Success,
			["output_directory"] = res.OutputDirectory,
			["copied_content_files"] = res.CopiedContentFiles,
			["copied_mod_files"] = res.CopiedModFiles,
			["copied_runtime_files"] = res.CopiedRuntimeFiles,
			["has_executable_runtime"] = res.HasExecutableRuntime,
			["warnings"] = warns,
			["summary"] = res.Summary,
		};
	}
}
