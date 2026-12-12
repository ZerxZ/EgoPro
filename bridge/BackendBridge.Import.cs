using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public Godot.Collections.Dictionary import_external_archive(string archivePath)
	{
		EnsureBackendInitialized();
		string resolvedArchive = ExternalDataMount.TryConvertAndroidContentUriToPath(archivePath ?? "");
		if (string.IsNullOrWhiteSpace(resolvedArchive) || !System.IO.File.Exists(resolvedArchive))
		{
			var errPayload = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = archivePath ?? "",
				["message"] = $"卡包文件不存在：{resolvedArchive}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", errPayload);
			return errPayload;
		}

		string targetExternalRoot = _workspace!.ExternalDataRoot;
		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台导入扩展卡包：{System.IO.Path.GetFileName(resolvedArchive)}...",
			preBuildAction: () =>
			{
				ExternalArchiveImportResult res = ExternalDataMount.ImportExternalArchive(resolvedArchive, targetExternalRoot);
				return res.Success ? (true, res.Message) : (false, res.Message);
			},
			onBuilt: (_, preMsg) => (true, string.IsNullOrWhiteSpace(preMsg) ? "已导入扩展包" : preMsg, true),
			enableAutoDetectAfterPreBuild: true);

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台导入扩展包..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public void pick_external_data_folder_async()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			if (!RequestAndroidStoragePermissionCore())
			{
				var permHint = new Godot.Collections.Dictionary
				{
					["success"] = false,
					["needs_permission"] = true,
					["message"] = "请先在系统页开启「允许管理所有文件」，返回后将自动读取 /storage/emulated/0/YGOMobile 或再选目录！",
				};
				EmitSignal(SignalName.SystemEventEmitted, "external_data_error", permHint);
				return;
			}
		}

		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: (IsAndroidPlatform()
				? (System.IO.Directory.Exists("/storage/emulated/0/YGOMobile") ? "/storage/emulated/0/YGOMobile" : "/storage/emulated/0")
				: _workspace!.GameRoot);

		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"选择本机 YGOMobile / MDPro3 / YGOPro 目录（只读挂载，绝不修改原目录）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenDir,
				[],
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalDataFolder, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"选择本机 YGOMobile / MDPro3 / YGOPro 目录",
			startDir,
			FileDialog.FileModeEnum.OpenDir,
			[],
			path => OnPickedExternalDataFolder(path));
	}

	public (bool Success, string Message) InstallModZipAndHotReload(string zipPath)
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			TryPromoteAndroidWorkspaceToPublicRoot();
		if (_workspace is null)
			return (false, "工作区尚未就绪。");

		var (ok, _, msg) = EgoPro.Backend.Studio.StudioManifestService.InstallModFromZip(zipPath, _workspace.ModsRoot);
		if (ok && _service is not null)
		{
			MountWorkspacePackages(_workspace);
			_service.TriggerHotReloadNow();
			ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
		}
		return (ok, msg);
	}

	public void pick_mod_zip_file_async()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			RequestAndroidStoragePermissionWithPayload("mod_zip_import");
			return;
		}
		if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			TryPromoteAndroidWorkspaceToPublicRoot();

		string startDir = IsAndroidPlatform()
			? (System.IO.Directory.Exists("/storage/emulated/0/Download")
				? "/storage/emulated/0/Download"
				: (System.IO.Directory.Exists(EgoProWorkspaceLocator.AndroidPublicRootPath) ? EgoProWorkspaceLocator.AndroidPublicRootPath : "/storage/emulated/0"))
			: (_workspace?.ModsRoot ?? _workspace?.GameRoot ?? "");

		string[] filters = ["*.zip ; EgoPro Mod 压缩包 (*.zip)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"导入 EgoPro Mod 压缩包 (*.zip) — 将自动解压至 mods/ 并热重载",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedModZipFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"导入 EgoPro Mod 压缩包 (*.zip)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedModZipFile(path));
	}

	private void OnPickedModZipFile(string filePath)
	{
		var (ok, msg) = InstallModZipAndHotReload(filePath);
		var payload = new Godot.Collections.Dictionary
		{
			["success"] = ok,
			["message"] = msg,
			["mods_root"] = _workspace?.ModsRoot ?? "",
		};
		EmitSignal(SignalName.SystemEventEmitted, "mod_zip_imported", payload);
	}

	public void pick_external_archive_file_async()
	{
		EnsureBackendInitialized();
		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: _workspace!.GameRoot;

		string[] filters = ["*.ypk,*.zip ; YGOPro / MDPro3 扩展卡包 (*.ypk, *.zip)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"导入 YGOPro / MDPro3 扩展卡包 (.ypk / .zip)",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalArchiveFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"导入 YGOPro / MDPro3 扩展卡包 (.ypk / .zip)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedExternalArchiveFile(path));
	}

	public void pick_external_source_file_async()
	{
		EnsureBackendInitialized();
		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: _workspace!.ExternalDataRoot;

		string[] filters = ["*.ypk,*.zip,*.cdb ; BYOD 外部来源 (*.ypk, *.zip, *.cdb)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"外链添加外部扩展包 / 卡图包 / 卡库文件（只读挂载，不复制原文件）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalSourceFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"外链添加外部扩展包 / 卡库文件 (.ypk / .zip / .cdb)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedExternalSourceFile(path));
	}

	private void OnPickedExternalDataFolder(string folderPath) => add_external_data_source(folderPath, "folder");
	private void OnPickedExternalArchiveFile(string archivePath) => import_external_archive(archivePath);
	private void OnPickedExternalSourceFile(string filePath) => add_external_data_source(filePath, "");

	private void ShowFallbackFileDialog(
		string title,
		string startDir,
		FileDialog.FileModeEnum mode,
		string[] filters,
		Action<string> onSelected)
	{
		var dlg = new FileDialog
		{
			Title = title,
			Access = FileDialog.AccessEnum.Filesystem,
			FileMode = mode,
			CurrentDir = startDir,
			Filters = filters,
		};
		if (mode == FileDialog.FileModeEnum.OpenDir)
		{
			dlg.DirSelected += dir =>
			{
				dlg.QueueFree();
				onSelected(dir);
			};
		}
		else
		{
			dlg.FileSelected += file =>
			{
				dlg.QueueFree();
				onSelected(file);
			};
		}
		dlg.Canceled += () => dlg.QueueFree();
		GetTree().Root.AddChild(dlg);
		dlg.PopupCentered(new Vector2I(780, 520));
	}
}
