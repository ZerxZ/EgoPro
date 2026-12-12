using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public bool has_external_data_mounted()
	{
		EnsureBackendInitialized();
		return _service!.Mount.HasExternalData;
	}

	public bool is_external_data_loading() => Volatile.Read(ref _externalReloadInFlight) != 0;

	public Godot.Collections.Dictionary scan_or_authorize_mobile_external_data()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			bool alreadyGranted = RequestAndroidStoragePermissionCore();

			if (!alreadyGranted && !HasAndroidAllFilesAccess())
			{
				const string msg = "请在弹出的系统页开启「允许管理所有文件」，切回 EgoPro 后将自动后台加载 /storage/emulated/0/YGOMobile！";
				var waitPayload = new Godot.Collections.Dictionary
				{
					["success"] = false,
					["needs_permission"] = true,
					["message"] = msg,
				};
				EmitSignal(SignalName.SystemEventEmitted, "external_data_error", waitPayload);
				return waitPayload;
			}
		}

		_userSettings.DisableAutoDetectExternalData = false;
		if (!string.IsNullOrWhiteSpace(_userSettings.ExternalDataRoot) &&
			(!System.IO.Directory.Exists(_userSettings.ExternalDataRoot) || !ExternalDataMount.HasReadablePayload(_userSettings.ExternalDataRoot)))
		{
			_userSettings.ExternalDataRoot = "";
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: IsAndroidPlatform()
				? "正在后台扫描 /storage/emulated/0/YGOMobile 卡库与卡图，请稍候..."
				: "正在后台扫描外部 MDPro3 / YGOPro / YGOMobile 卡库...",
			onBuilt: svc =>
			{
				if (svc.Mount.HasExternalData)
				{
					string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
					string okMsg = $"已挂载 {svc.Mount.DetectedClientKind}（{svc.Mount.MountedRoot} · {svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
					return (true, okMsg, true);
				}

				string failMsg = IsAndroidPlatform()
					? "未在 /storage/emulated/0/YGOMobile 等常用路径找到可读的 cards.cdb / pics.zip（请确认已授予「所有文件访问权限」或手动选择目录）"
					: "未自动检测到外部 MDPro3 / YGOPro / YGOMobile 目录，请点击「选择目录」手动指定。";
				return (false, failMsg, false);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台加载外部卡库..." : "已有外部卡库扫描任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary set_external_data_root(string folderPath)
	{
		EnsureBackendInitialized();
		string normalizedPath = ExternalDataMount.NormalizeSelectedRoot(folderPath ?? "");
		if (IsAndroidPlatform() &&
			!string.IsNullOrWhiteSpace(normalizedPath) &&
			System.IO.Directory.Exists(normalizedPath) &&
			!ExternalDataMount.HasReadablePayload(normalizedPath))
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			RequestAndroidStoragePermissionCore();

			var permErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["needs_permission"] = true,
				["path"] = normalizedPath,
				["message"] = $"Android 未授予「所有文件访问权限」，无法读取 {normalizedPath} 内的 cards.cdb / pics.zip。请在系统权限页开启后返回重试！",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", permErr);
			return permErr;
		}

		if (string.IsNullOrWhiteSpace(normalizedPath) || !System.IO.Directory.Exists(normalizedPath))
		{
			var missErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = folderPath ?? "",
				["message"] = $"目录不存在：{normalizedPath}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", missErr);
			return missErr;
		}

		if (!ExternalDataMount.LooksLikeCardDataDir(normalizedPath))
		{
			var invalidErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = folderPath ?? "",
				["message"] = "该目录中未检测到 YGOMobile / MDPro3 / YGOPro 结构（cards.cdb、pics.zip、scripts/、Data/、expansions/）。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", invalidErr);
			return invalidErr;
		}

		_userSettings.AddOrUpdateExternalSource(normalizedPath, "folder", enabled: true);
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台叠加加载外部目录：{normalizedPath}...",
			onBuilt: svc =>
			{
				string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
				string summary = $"已挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
				return (true, summary, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台挂载外部目录..." : "已有外部卡库加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary add_external_data_source(string rawPath, string kind = "", string label = "")
	{
		EnsureBackendInitialized();
		string normKind = ByodExternalSourceEntry.NormalizeKind(kind, rawPath);
		if (normKind == "folder")
			return set_external_data_root(rawPath);

		string resolvedPath = ExternalDataMount.TryConvertAndroidContentUriToPath(rawPath ?? "");
		if (string.IsNullOrWhiteSpace(resolvedPath) || !System.IO.File.Exists(resolvedPath))
		{
			var missErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = rawPath ?? "",
				["message"] = $"外部来源文件不存在：{resolvedPath}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", missErr);
			return missErr;
		}

		string ext = System.IO.Path.GetExtension(resolvedPath);
		if (normKind == "archive" && !ext.Equals(".ypk", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
		{
			var extErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = resolvedPath,
				["message"] = "仅支持挂载 .ypk 或 .zip 扩展包/卡图包/脚本包。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", extErr);
			return extErr;
		}
		if (normKind == "database" && !ext.Equals(".cdb", StringComparison.OrdinalIgnoreCase))
		{
			var extErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = resolvedPath,
				["message"] = "仅支持挂载 .cdb SQLite 卡片数据库文件。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", extErr);
			return extErr;
		}

		_userSettings.AddOrUpdateExternalSource(resolvedPath, normKind, label, enabled: true);
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		string fileName = System.IO.Path.GetFileName(resolvedPath);
		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台叠加挂载外部来源：{fileName}...",
			onBuilt: svc =>
			{
				string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
				string summary = $"已叠加挂载 {fileName} · 当前共 {svc.NamedCards.GetAllCards().Count} 张卡{warnSuffix}";
				return (true, summary, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? $"正在叠加挂载 {fileName}..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary remove_external_data_source(string idOrPath)
	{
		EnsureBackendInitialized();
		if (!_userSettings.RemoveExternalSource(idOrPath))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "未找到指定的外部素材来源。",
			};
		}

		if (_userSettings.ExternalDataSources.Count == 0)
			_userSettings.DisableAutoDetectExternalData = true;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在更新外部素材来源列表...",
			onBuilt: svc =>
			{
				string msg = svc.Mount.HasExternalData
					? $"已移除指定来源 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）"
					: "已移除全部外部来源，切换回内置 100% 原创星光卡包";
				return (true, msg, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在更新外部来源..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary toggle_external_data_source(string idOrPath)
	{
		EnsureBackendInitialized();
		if (!_userSettings.ToggleExternalSource(idOrPath))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "未找到指定的外部素材来源。",
			};
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在切换外部素材来源启停状态...",
			onBuilt: svc =>
			{
				string msg = svc.Mount.HasExternalData
					? $"已更新启停状态 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）"
					: "所有外部来源已停用 · 当前使用内置 100% 原创星光卡包";
				return (true, msg, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在应用来源启停..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary move_external_data_source(string idOrPath, int delta)
	{
		EnsureBackendInitialized();
		if (!_userSettings.MoveExternalSource(idOrPath, delta))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "该来源已位于边界位置。",
			};
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在按新优先级重新叠加外部来源...",
			onBuilt: svc => (true, $"已调整来源优先级 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）", true));

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在调整优先级..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary open_external_data_directory()
	{
		EnsureBackendInitialized();
		if (_workspace is null)
			return new Godot.Collections.Dictionary { ["success"] = false, ["message"] = "工作区未初始化。" };

		WorkspaceBootstrapService.EnsureInitialLayoutAndGuides(_workspace);
		string dir = _workspace.ExternalDataRoot;
		try
		{
			OS.ShellOpen(dir);
			return new Godot.Collections.Dictionary
			{
				["success"] = true,
				["path"] = dir,
				["message"] = $"已打开 BYOD 外部素材目录：{dir}",
			};
		}
		catch (Exception ex)
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = dir,
				["message"] = $"目录路径：{dir}（打开文件管理器失败：{ex.Message}）",
			};
		}
	}

	public Godot.Collections.Dictionary clear_external_data_root()
	{
		EnsureBackendInitialized();
		_userSettings.ClearAllExternalSources();
		_userSettings.DisableAutoDetectExternalData = true;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在切换回内置 100% 原创星光卡包...",
			onBuilt: _ => (true, "已切换回内置 100% 原创星光卡包（已卸载全部外部来源）", true));

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在切换内置卡包..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary reload_external_data()
	{
		EnsureBackendInitialized();
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		bool prevHasExt = _service?.Mount.HasExternalData ?? false;
		string prevRoot = _service?.Mount.MountedRoot ?? "";

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在后台重新扫描外部卡库与卡图...",
			onBuilt: svc =>
			{
				bool changed = svc.Mount.HasExternalData != prevHasExt ||
					!string.Equals(svc.Mount.MountedRoot ?? "", prevRoot, StringComparison.OrdinalIgnoreCase);
				if (svc.Mount.HasExternalData)
				{
					string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
					return (true, $"已挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}", true);
				}

				string msg = IsAndroidPlatform() && !HasAndroidAllFilesAccess()
					? "Android 尚未授予「所有文件访问权限」，请点「一键读取 YGOMobile / 授权存储」开启权限"
					: "重新扫描完成：当前使用内置 100% 原创星光卡包";
				return (true, msg, changed);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台重新扫描..." : "已有扫描任务正在进行，请稍候。",
		};
	}
}
