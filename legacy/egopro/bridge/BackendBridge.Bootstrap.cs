using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private bool IsUsingAndroidPublicWorkspace() =>
		_workspace is not null &&
		string.Equals(_workspace.ResolutionSource, "android_egopromobile", StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Android 授予所有文件访问权限后，自动在共享存储创建并切换至 <c>/storage/emulated/0/EgoProMobile</c>
	/// （与 <c>/storage/emulated/0/YGOMobile</c> 同级，方便用户用文件管理器直接投放 Mod 文件夹至 <c>EgoProMobile/mods/</c>）。
	/// </summary>
	public bool TryPromoteAndroidWorkspaceToPublicRoot()
	{
		if (!IsAndroidPlatform() || !HasAndroidAllFilesAccess())
			return false;
		if (IsUsingAndroidPublicWorkspace())
			return false;

		string? sandboxRoot = OS.GetUserDataDir();
		EgoProWorkspaceLocator? publicWs = EgoProWorkspaceLocator.TryEnsureAndroidPublicWorkspace(sandboxRoot);
		if (publicWs is null)
			return false;

		_workspace = publicWs;
		if (_service is not null)
		{
			DuelBackendService oldSvc = _service;
			_service = null;
			try { oldSvc.Dispose(); } catch { }
			InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: false);
			ExplorationSnapshotChanged?.Invoke(_service!.RpgWorld.GetExplorationSnapshot());
			EmitSignal(SignalName.SystemEventEmitted, "android_egopromobile_ready", new Godot.Collections.Dictionary
			{
				["game_root"] = _workspace.GameRoot,
				["mods_root"] = _workspace.ModsRoot,
				["mods_count"] = _workspace.EnumerateModDirectories().Count,
				["message"] = $"已挂载安卓公共目录 {_workspace.GameRoot}（可直接将 Mod 放入 mods/）！",
			});
		}
		return true;
	}

	private void EnsureBackendInitialized()
	{
		if (_service is not null)
			return;

		bool isMobile = OS.HasFeature("android") || OS.HasFeature("ios")
			|| string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(OS.GetName(), "iOS", StringComparison.OrdinalIgnoreCase);

		string? userDataDir = OS.GetUserDataDir();
		EgoProWorkspaceLocator? androidPublicWs = (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			? EgoProWorkspaceLocator.TryEnsureAndroidPublicWorkspace(userDataDir)
			: null;

		if (androidPublicWs is not null)
		{
			_workspace = androidPublicWs;
		}
		else
		{
			string? mobileDataRoot = isMobile ? userDataDir : null;
			string exeDir = isMobile
				? (mobileDataRoot ?? AppContext.BaseDirectory)
				: (System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? AppContext.BaseDirectory);
			string? godotRoot = (!isMobile && OS.HasFeature("editor")) ? ProjectSettings.GlobalizePath("res://") : null;
			string[] allArgs = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();

			_workspace = EgoProWorkspaceLocator.Resolve(
				explicitProjectRoot: null,
				executableDir: exeDir,
				godotProjectRoot: godotRoot,
				commandLineArgs: allArgs,
				mobileUserDataRoot: mobileDataRoot,
				desktopFallbackUserDataRoot: isMobile ? null : userDataDir);
		}

		InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: IsAndroidPlatform());
	}

	private void InitializeServiceFromWorkspace(EgoProWorkspaceLocator ws, bool deferExternalMountOnAndroid = false)
	{
		// 首次打开游戏自动创建全部标准开放目录（external_data/、decks/、avatars/、scripts/、data/voxels/、mods/ 等）与中文使用指南（幂等不覆盖）
		try { WorkspaceBootstrapService.EnsureInitialLayoutAndGuides(ws); }
		catch (Exception ex) { GD.PushWarning($"[BackendBridge] Workspace bootstrap skipped: {ex.Message}"); }

		MountWorkspacePackages(ws);
		ExtractBundledCoreContentIfNeeded(ws);
		ExtractBundledByodPackIfPresent(ws.ExternalDataRoot);
		_userSettings = LauncherUserSettings.Load(ws.SavesRoot);
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = tid =>
		{
			if (_exitingTree) return;
			_userSettings.UiTheme = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(tid);
			SaveUserSettingsSafe();
		};
		EgoPro.GodotBridge.UI.EgoProThemes.PersistReducedMotionCallback = enabled =>
		{
			if (_exitingTree) return;
			_userSettings.ReducedMotion = enabled;
			SaveUserSettingsSafe();
		};
		EgoPro.GodotBridge.UI.EgoProThemes.SetReducedMotion(_userSettings.ReducedMotion, showToast: false, persist: false);

		// Android 首次启动优先以内置原创卡包秒开（<50ms，零 FUSE / 209MB pics.zip / SQLite 主线程卡顿与 ANR），
		// 随后在后台线程静默探测 /storage/emulated/0/YGOMobile 与外部扩展包，就绪后无缝热切换并重启对局。
		try
		{
			_service = CreateConfiguredServiceForWorkspace(ws, _userSettings, skipExternalMount: deferExternalMountOnAndroid);
		}
		catch (Exception ex)
		{
			GD.PushError($"[BackendBridge] Failed to initialize backend service, falling back to clean built-in pack: {ex}");
			_service = new DuelBackendService(
				explicitExternalRoot: null,
				kojoFilePath: null,
				locale: "zh-CN",
				workspace: ws,
				allowAutoDetectExternal: false,
				extraExpansionsDir: null);
		}

		SyncUiContent();
		_service.Mount.ScanAdditionalSpineRoot(ws.GameRoot);
		_service.Mount.ScanAdditionalSpineRoot(ws.ExternalDataRoot);

		if (deferExternalMountOnAndroid)
			ScheduleAndroidDeferredAutoMount(ws);
	}

	private static (string? ExplicitExt, bool AllowAutoDetect, string? ExtraExpansionsDir, List<ByodExternalSourceEntry> ExplicitSources) ResolveExternalMountInputs(
		EgoProWorkspaceLocator ws,
		LauncherUserSettings settings)
	{
		bool allowAutoDetect = !settings.DisableAutoDetectExternalData;
		List<ByodExternalSourceEntry> sources = settings.GetNormalizedExternalSources();

		// 若便携 external_data/ 中用户直接放入了可读的卡库/卡图/脚本/皮肤，且尚未显式列入多源列表，则自动附加叠加
		if (allowAutoDetect &&
			System.IO.Directory.Exists(ws.ExternalDataRoot) &&
			ExternalDataMount.LooksLikeCardDataDir(ws.ExternalDataRoot) &&
			ExternalDataMount.HasReadablePayload(ws.ExternalDataRoot))
		{
			string fullPortable = System.IO.Path.GetFullPath(ws.ExternalDataRoot);
			bool alreadyInList = sources.Any(s =>
				string.Equals(s.Kind, "folder", StringComparison.OrdinalIgnoreCase) &&
				string.Equals(ExternalDataMount.NormalizeSelectedRoot(s.Path), fullPortable, StringComparison.OrdinalIgnoreCase));
			if (!alreadyInList)
			{
				sources.Add(new ByodExternalSourceEntry
				{
					Id = "portable_external_data",
					Path = fullPortable,
					Kind = "folder",
					Label = "external_data (便携目录)",
					Enabled = true,
				});
			}
		}

		string? explicitExt = null;
		if (sources.Count == 0 && !string.IsNullOrWhiteSpace(settings.ExternalDataRoot) && System.IO.Directory.Exists(settings.ExternalDataRoot))
			explicitExt = settings.ExternalDataRoot;

		string? extraExpansionsDir = allowAutoDetect
			? System.IO.Path.Combine(ws.ExternalDataRoot, "expansions")
			: null;

		return (explicitExt, allowAutoDetect, extraExpansionsDir, sources);
	}

	private static DuelBackendService CreateConfiguredServiceForWorkspace(
		EgoProWorkspaceLocator ws,
		LauncherUserSettings settings,
		bool skipExternalMount)
	{
		// EgoPro 本体是中立启动器 / 规则模拟器：仅当挂载了外部 EraScript 项目（--project / EGOPRO_PROJECT_DIR / 同级绿包项目）
		// 或项目清单显式声明了 entry_kojo 时才加载外部剧本，不向启动器本体硬编码角色剧情。
		string? kojoPath = (ws.IsExternalProjectSource || !string.IsNullOrWhiteSpace(ws.Manifest.EntryKojo))
			? ws.ResolveEntryKojoPath()
			: null;

		string? explicitExt = null;
		bool allowAutoDetect = false;
		string? extraExpansionsDir = null;
		List<ByodExternalSourceEntry>? explicitSources = null;
		if (!skipExternalMount)
			(explicitExt, allowAutoDetect, extraExpansionsDir, explicitSources) = ResolveExternalMountInputs(ws, settings);

		string initLocale = !string.IsNullOrWhiteSpace(settings.Locale)
			? settings.Locale
			: (string.IsNullOrWhiteSpace(ws.Manifest.DefaultLocale) ? "zh-CN" : ws.Manifest.DefaultLocale);

		var svc = new DuelBackendService(
			explicitExternalRoot: explicitExt,
			kojoFilePath: kojoPath,
			locale: initLocale,
			workspace: ws,
			allowAutoDetectExternal: allowAutoDetect,
			extraExpansionsDir: extraExpansionsDir,
			explicitExternalSources: explicitSources);

		EraGender savedGender = EraGenderRules.Parse(settings.PlayerGender, EraGenderRules.DefaultPlayerGender);
		string savedName = string.IsNullOrWhiteSpace(settings.PlayerName)
			? EraGenderRules.DefaultPlayerName
			: settings.PlayerName;
		string savedPortrait = !string.IsNullOrWhiteSpace(settings.PlayerPortraitId)
			? settings.PlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(savedGender);
		if (svc.WorldSaves.GetCurrentSlot() is null)
			svc.SetPlayerProfile(savedName, savedGender, savedPortrait);
		svc.SetTurnTimerSeconds(settings.TurnTimerSeconds);
		if (string.Equals(settings.DuelMode, "match_bo3", StringComparison.OrdinalIgnoreCase))
			svc.SetMatchMode(true);
		else
			svc.SetDuelMode(string.Equals(settings.DuelMode, "tag_2v2", StringComparison.OrdinalIgnoreCase));
		svc.SetDeveloperMode(settings.DeveloperMode);
		svc.SetOcgEngine(settings.OcgEngine, requireDeveloperMode: true);
		svc.SetAvatarPath("player", settings.PlayerAvatarPath, emitEvent: false);
		svc.SetAvatarPath("partner", settings.PartnerAvatarPath, emitEvent: false);
		svc.SetAvatarPath("opp1", settings.Opponent1AvatarPath, emitEvent: false);
		svc.SetAvatarPath("opp2", settings.Opponent2AvatarPath, emitEvent: false);
		return svc;
	}
}
