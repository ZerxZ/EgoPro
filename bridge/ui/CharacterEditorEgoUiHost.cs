using System.Runtime.InteropServices;
using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using EgoPro.Backend.Studio;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 一体化「EgoPro 游戏与 Mod 创作工作台 &amp; 分类启动清单管理器」Godot 4.7 <c>[Tool]</c> EgoGui 宿主控件
/// （保持 <c>CharacterEditorEgoUiHost</c> 类名与 <c>main.tscn</c> 挂载兼容）：
/// <list type="bullet">
///   <item><b>清单管理</b>：按分类归档/保存当前工程与 Mod 组合快照、导入导出 JSON 与一键切换/启动游玩；</item>
///   <item><b>剧本</b>：LetsGal 风格四栏可视化积木流 + 实时 VN 预览舞台 + <c>.erk/.ers</c> 双向编辑；</item>
///   <item><b>资产与角色</b>：完整保留 RPG Maker/WebGAL <c>.erc</c> 角色数据库 + 资产总览审计 + Spine 动态浏览；</item>
///   <item><b>叙事地图</b>：交互式章节/分支节点画布 + 变量目录 + 分支索引；</item>
///   <item><b>Mod 工坊</b>：<c>mod.json</c> 与 <c>mod_load_order.json</c> 可视化编辑及单 Mod 作用域直编；</item>
///   <item><b>工程与发布</b>：<c>egopro.project.json</c> 配置与 <see cref="GameDeployService"/> 一键导出绿色包。</item>
/// </list>
/// </summary>
[Tool]
[GlobalClass]
public partial class CharacterEditorEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void CloseRequestedEventHandler();
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);
	[Signal] public delegate void LaunchManifestRequestedEventHandler(string projectRoot, string playerDeckId, string botDeckId);
	[Signal] public delegate void PlaytestStoryEventRequestedEventHandler(string eventName, int simSelfLp, int simTurn);
	[Signal] public delegate void PlaytestInDuelRequestedEventHandler(string eventName, string playerDeckId, string botDeckId);

	private readonly StudioWorkbenchState _studio = new();
	private CharacterEditorState _state => _studio.Characters;

	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;

	public override void _Ready()
	{
		StudioShellViews.Callbacks cb = BuildStudioCallbacks();
		RenderCallback = ui =>
		{
			StudioShellViews.RenderAll(ui, this, _studio, in cb);
			RenderStudioCommandPalette(ui);
		};

		if (Engine.IsEditorHint())
		{
			PopulateEditorPreviewSample();
			RequestEditorPreviewRefresh();
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge is not null)
				_bridge.SystemEventEmitted += OnBridgeSystemEvent;
			if (Visible && _bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				ReloadStudioWorkspace();
			}
		}

		base._Ready();
	}

	private void OnBridgeSystemEvent(string eventType, Godot.Collections.Dictionary payload)
	{
		if (eventType is not ("mod_zip_imported" or "android_egopromobile_ready"))
			return;
		string msg = payload.ContainsKey("message") ? payload["message"].AsString() : "";
		bool ok = !payload.ContainsKey("success") || payload["success"].AsBool();
		if (ok)
			ReloadStudioWorkspace(_state.Draft.Key);
		if (!string.IsNullOrWhiteSpace(msg))
			_studio.ShowToast(ok ? msg : ("✖ " + msg), isError: !ok);
		QueueRedraw();
	}

	public override void _ExitTree()
	{
		if (_bridge is not null)
			_bridge.SystemEventEmitted -= OnBridgeSystemEvent;
		_state.SpineLoadGeneration++;
		_state.SpinePreviewInstance = null;
		_state.SpinePreviewDrawer.Instance = null;

		_studio.SpineBrowserLoadGen++;
		_studio.SpineBrowserInstance = null;
		_studio.SpineBrowserDrawer.Instance = null;

		_artLoader?.Dispose();
		_artLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		float dt = (float)Math.Clamp(delta, 0.0001, 0.05);
		if (_state.StatusTimer > 0f)
		{
			_state.StatusTimer = MathF.Max(0f, _state.StatusTimer - dt);
			if (_state.StatusTimer <= 0f)
				_state.StatusBanner = "";
		}

		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			if (_artLoader?.PumpGpuUploads(this, IsMobilePlatform ? 2 : 4) == true)
				QueueRedraw();

			SyncLiveSpinePreviewForPrimaryCard();
			if (_state.SpinePreviewInstance is { } spInst)
			{
				spInst.Update(dt);
				QueueRedraw();
			}

			if (_studio.ActiveModule == StudioTopModule.AssetsAndCharacters &&
				_studio.AssetsSubTab == 2 &&
				_studio.SpineBrowserInstance is { } browserInst)
			{
				browserInst.Update(dt);
				QueueRedraw();
			}

			if (StudioScriptMapAssetViews.TickLiveStoryPreview(_studio, dt))
				QueueRedraw();
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			HandleKeyboardShortcuts();
			SyncNativeLineEdits();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_editor(string preferredCharaKey = "")
	{
		string targetModule = string.IsNullOrWhiteSpace(preferredCharaKey) ? "manifest" : "characters";
		open_studio(targetModule, preferredCharaKey);
	}

	public void open_studio(string initialModule = "manifest", string preferredCharaKey = "")
	{
		if (Engine.IsEditorHint())
			return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is not { } svc)
			return;

		UiFontScale = _bridge.UserSettings.UiFontScale;
		if (_artLoader is null)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
		else
			_artLoader.UpdateMount(svc.Mount);

		CloseAllStudioModals();
		_state.IsProfilePreviewMode = false;
		_state.CharacterHubOpen = string.IsNullOrWhiteSpace(preferredCharaKey);

		switch ((initialModule ?? "").Trim().ToLowerInvariant())
		{
			case "script":
			case "scripts":
				_studio.ActiveModule = StudioTopModule.ScriptEditor;
				break;
			case "chara":
			case "character":
			case "characters":
				_studio.ActiveModule = StudioTopModule.AssetsAndCharacters;
				_studio.AssetsSubTab = 0;
				break;
			case "asset":
			case "assets":
				_studio.ActiveModule = StudioTopModule.AssetsAndCharacters;
				_studio.AssetsSubTab = 1;
				break;
			case "spine":
				_studio.ActiveModule = StudioTopModule.AssetsAndCharacters;
				_studio.AssetsSubTab = 2;
				break;
			case "map":
			case "narrative":
				_studio.ActiveModule = StudioTopModule.NarrativeMap;
				break;
			case "world":
			case "world_map":
			case "worldmap":
				_studio.ActiveModule = StudioTopModule.WorldMapEditor;
				break;
			case "mod":
			case "mods":
				_studio.ActiveModule = StudioTopModule.ModWorkshop;
				break;
			case "project":
			case "deploy":
				_studio.ActiveModule = StudioTopModule.ProjectSettings;
				break;
			default:
				_studio.ActiveModule = StudioTopModule.ManifestManager;
				break;
		}

		ReloadStudioWorkspace(preferredCharaKey);
		if (_bridge?.StudioGetOpenWorldCatalog() is { } worldCat)
			_studio.WorldMap.SyncDraftsFromCatalog(worldCat);
		ExecuteCardSearch();
		Visible = true;
		QueueRedraw();
	}

	public void close_editor_immediate()
	{
		CloseAllStudioModals();
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	public void suspend_for_story_playtest()
	{
		_studio.PreviewPlaying = false;
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	public void resume_after_story_playtest(string bannerMsg = "", bool isError = false)
	{
		Visible = true;
		if (!string.IsNullOrWhiteSpace(bannerMsg))
			_studio.ShowToast(bannerMsg, isError);
		QueueRedraw();
	}

	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		if (_studio.ShowCommandPalette) { _studio.ShowCommandPalette = false; return true; }
		if (_studio.ShowNewProjectModal) { _studio.ShowNewProjectModal = false; return true; }
		if (_studio.ShowNewScriptModal) { _studio.ShowNewScriptModal = false; return true; }
		if (_studio.ShowNewModModal) { _studio.ShowNewModModal = false; return true; }
		if (_studio.ConfirmDeleteModModal) { _studio.ConfirmDeleteModModal = false; return true; }
		if (_state.ShowDeckPickerModal) { _state.ShowDeckPickerModal = false; return true; }
		if (_state.ConfirmDeleteModalOpen) { _state.ConfirmDeleteModalOpen = false; return true; }

		if (_studio.ActiveModule == StudioTopModule.AssetsAndCharacters &&
			_studio.AssetsSubTab == 0)
		{
			if (_state.WorkspaceMode != 0)
			{
				_state.WorkspaceMode = 0;
				return true;
			}
			if (!_state.CharacterHubOpen)
			{
				_state.CharacterHubOpen = true;
				return true;
			}
		}

		CloseAndEmit();
		return true;
	}

	public void refresh_after_external_data_change()
	{
		if (Engine.IsEditorHint() || !Visible)
			return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			_artLoader?.ClearPendingQueue();
			_artLoader?.UpdateMount(svc.Mount);
			ClearDynamicLruTextures();
			ReloadStudioWorkspace(_state.Draft.Key);
			ExecuteCardSearch();
			QueueRedraw();
		}
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, MaxAccessibleFontScale);
		QueueRedraw();
	}

	// =========================================================================
	// Unified Studio Callbacks
	// =========================================================================

	private StudioShellViews.Callbacks BuildStudioCallbacks() => new(
		CharaCallbacks: BuildCharacterCallbacks(),
		OnCloseStudio: CloseAndEmit,
		OnSaveActiveModule: SaveActiveStudioModule,
		OnHotReloadWorkspace: HotReloadStudioWorkspace,
		OnApplyManifest: ApplyLaunchManifest,
		OnSaveCurrentManifestDraft: SaveCurrentManifestDraft,
		OnCreateSnapshotManifest: CreateSnapshotManifestFromWorkspace,
		OnDeleteManifest: DeleteManifestById,
		OnExportSelectedManifest: ExportSelectedManifestAsync,
		OnImportManifestFile: ImportManifestFileAsync,
		OnCreateNewExternalProject: CreateNewExternalProject,
		OnPickProjectFolderForManifest: PickProjectFolderForManifestAsync,
		OnSaveModDraftAndOrder: SaveModDraftAndLoadOrder,
		OnCreateNewMod: CreateNewModScaffold,
		OnDeleteMod: DeleteModByFolder,
		OnSwitchEditScope: SwitchEditingScope,
		OnSaveCurrentScript: SaveCurrentScriptDocument,
		OnCreateNewScript: CreateNewScriptChapter,
		OnSaveProjectSettings: SaveProjectSettings,
		OnDeployGreenPackage: DeployGreenPackage,
		OnPickDeployOutputDir: PickDeployOutputDirAsync,
		OnSelectSpineBrowserKey: SelectSpineBrowserKey,
		GetSpineCatalog: () => _bridge?.SpineService?.Catalog.Entries ?? Array.Empty<SpineAssetDescriptor>(),
		ResolveSpeakerPortrait: ResolveSpeakerPortraitTexture,
		OnRebuildFlowcharts: RebuildFlowchartsOnly,
		OnPlaytestStoryLive: HandlePlaytestStoryLive,
		OnPlaytestInDuelLive: HandlePlaytestInDuelLive,
		GetOpenWorldCatalog: () => _bridge?.StudioGetOpenWorldCatalog(),
		OnSaveWorldMapErc: SaveWorldMapErc,
		OnImportModZip: ImportModZipFileAsync,
		GetModsRootPath: () => _bridge?.Workspace?.ModsRoot ?? "mods/");

	private CharacterEditorViews.Callbacks BuildCharacterCallbacks() => new(
		OnClose: CloseAndEmit,
		OnSelectCharacter: key =>
		{
			EmitSfx("button");
			SelectCharacterByKey(key);
			_state.CharacterHubOpen = false;
		},
		OnCreateNew: category =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc)
			{
				var draft = svc.CharacterWorkspace.CreateNewDraft(category);
				_state.LoadRecord(draft, isNewUnsaved: true, svc.CharacterWorkspace.CustomTalents);
				_state.CharacterHubOpen = false;
				_state.WorkspaceMode = 0;
				RefreshCustomImageTextures();
				_studio.ShowToast($"已创建新角色草稿：{draft.Key}（点击顶部保存写入 .erc）");
			}
		},
		OnDuplicateCurrent: () =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc)
			{
				var dup = !_state.IsNewUnsaved && svc.CharacterWorkspace.DuplicateCharacter(_state.OriginalKey) is { } existingDup
					? existingDup
					: CreateInlineClone(_state.Draft, svc.CharacterWorkspace);
				_state.LoadRecord(dup, isNewUnsaved: true, svc.CharacterWorkspace.CustomTalents);
				_state.CharacterHubOpen = false;
				_state.WorkspaceMode = 0;
				RefreshCustomImageTextures();
				_studio.ShowToast($"已复制为新草稿：{dup.Key}");
			}
		},
		OnRequestDeleteCurrent: () =>
		{
			EmitSfx("button");
			if (_state.IsNewUnsaved)
			{
				ReloadCharacterWorkspaceData();
				_studio.ShowToast("已放弃未保存的新角色草稿");
				return;
			}
			_state.ConfirmDeleteModalOpen = true;
		},
		OnConfirmDeleteCurrent: () =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc && !_state.IsNewUnsaved)
			{
				var (ok, msg) = svc.CharacterWorkspace.DeleteCharacter(_state.OriginalKey);
				ReloadCharacterWorkspaceData();
				RebuildStudioAnalytics();
				_studio.ShowToast(msg, isError: !ok);
			}
		},
		OnSaveCurrent: SaveCurrentCharacter,
		OnRunCheck: RunCompilerCheck,
		OnReloadWorkspace: () =>
		{
			EmitSfx("button");
			ReloadStudioWorkspace(_state.Draft.Key);
			_studio.ShowToast($"✓ 已重新扫描工作区，共 {_state.Roster.Count} 名角色 · {_studio.Scripts.Count} 份剧本 · {_studio.Mods.Count} 个 Mod");
		},
		OnPickExternalDirectory: PickExternalDirectoryAsync,
		OnExportTalentSchema: () =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc)
			{
				string path = svc.CharacterWorkspace.ExportTalentSchemaFile();
				_studio.ShowToast($"✓ 已导出标准分类特质定义表：{path}");
			}
		},
		OnPickImageFile: PickCharacterImageAsync,
		OnClearImageFile: kind =>
		{
			if (kind == "avatar") _state.Draft.AvatarPath = "";
			else if (kind == "portrait") _state.Draft.PortraitPath = "";
			else if (kind.StartsWith("expr:", StringComparison.OrdinalIgnoreCase))
				_state.Draft.ExpressionPortraits.Remove(kind[5..]);
			RefreshCustomImageTextures();
			_state.MarkEdited();
		},
		ResolveCardArt: ResolveCardArtVisual,
		LookupCard: code =>
		{
			if (code <= 0 || Engine.IsEditorHint()) return null;
			return _bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) ? nc : null;
		});

	// =========================================================================
	// Workspace Loading & Derived Analytics
	// =========================================================================

	private void ReloadStudioWorkspace(string? preferredCharaKey = null)
	{
		if (_bridge?.Workspace is not { } ws || _bridge.Service is not { } svc)
			return;

		_studio.ActiveProjectRoot = ws.GameRoot;
		_studio.ActiveProjectDisplayPath = ".";
		_studio.ProjectDraft = EgoProWorkspaceLocator.LoadManifestOrDefault(ws.GameRoot);
		_studio.ProjectDraftDirty = false;

		if (string.IsNullOrWhiteSpace(_studio.DeployOutDir))
			_studio.DeployOutDir = "../EgoPro_Release";
		if (string.IsNullOrWhiteSpace(_studio.DeployExeName))
			_studio.DeployExeName = "EgoPro";

		// 1. Scan Mods & load order
		string prevModFolder = _studio.CurrentMod?.FolderName ?? "";
		_studio.Mods.Clear();
		_studio.Mods.AddRange(StudioManifestService.ScanMods(ws.ModsRoot));
		_studio.ModOrderDirty = false;

		int modIdx = string.IsNullOrEmpty(prevModFolder)
			? (_studio.Mods.Count > 0 ? 0 : -1)
			: _studio.Mods.FindIndex(m => string.Equals(m.FolderName, prevModFolder, StringComparison.OrdinalIgnoreCase));
		if (modIdx < 0 && _studio.Mods.Count > 0)
			modIdx = 0;
		_studio.SelectModIndex(modIdx);

		// 2. Load Categorized Launch Manifests
		string prevMfId = _studio.SelectedManifestId;
		_studio.ManifestStore = StudioManifestService.LoadLaunchManifests(ws.SavesRoot, ws.GameRoot, _studio.Mods);
		StudioLaunchManifest? pickedMf = _studio.ManifestStore.Manifests.FirstOrDefault(m => m.Id == prevMfId)
			?? _studio.ManifestStore.Manifests.FirstOrDefault(m => m.Id == _studio.ManifestStore.ActiveManifestId)
			?? _studio.ManifestStore.Manifests.FirstOrDefault();
		_studio.SelectManifest(pickedMf);

		// 3. Resolve Active Editing Scope (Core vs specific Mod)
		if (_studio.ActiveEditingScope != "core" &&
			!_studio.Mods.Any(m => string.Equals(m.FolderName, _studio.ActiveEditingScope, StringComparison.OrdinalIgnoreCase)))
		{
			_studio.ActiveEditingScope = "core";
		}

		_studio.ActiveEditingRoot = _studio.ActiveEditingScope == "core"
			? ws.GameRoot
			: System.IO.Path.Combine(ws.ModsRoot, _studio.ActiveEditingScope);

		// 4. Scan Scripts (Core + enabled Mods when in Core scope, or focused Mod scope)
		string prevScriptPath = _studio.CurrentScript?.FilePath ?? "";
		_studio.Scripts.Clear();
		if (_studio.ActiveEditingScope == "core")
		{
			_studio.Scripts.AddRange(StudioScriptAndAssetService.ScanScripts(ws.GameRoot, "core"));
			foreach (var mod in _studio.Mods)
			{
				if (mod.Enabled && !string.IsNullOrWhiteSpace(mod.FolderPath))
					_studio.Scripts.AddRange(StudioScriptAndAssetService.ScanScripts(mod.FolderPath, mod.FolderName));
			}
		}
		else
		{
			_studio.Scripts.AddRange(StudioScriptAndAssetService.ScanScripts(_studio.ActiveEditingRoot, _studio.ActiveEditingScope));
		}

		int scIdx = string.IsNullOrEmpty(prevScriptPath)
			? 0
			: _studio.Scripts.FindIndex(d => string.Equals(d.FilePath, prevScriptPath, StringComparison.OrdinalIgnoreCase));
		_studio.SelectedScriptIdx = scIdx >= 0 && scIdx < _studio.Scripts.Count ? scIdx : 0;
		if (_studio.CurrentScript is { } curDoc)
			_studio.SelectedBlockIdx = Math.Clamp(_studio.SelectedBlockIdx, 0, Math.Max(0, curDoc.Blocks.Count - 1));
		else
			_studio.SelectedBlockIdx = 0;

		// 5. Point Character Workspace to Core data/ or selected Mod data/
		string desiredDataDir = _studio.ActiveEditingScope == "core"
			? ws.DataRoot
			: System.IO.Path.Combine(_studio.ActiveEditingRoot, "data");
		if (!string.Equals(svc.CharacterWorkspace.WritableDataRoot, System.IO.Path.GetFullPath(desiredDataDir), StringComparison.OrdinalIgnoreCase))
			svc.CharacterWorkspace.SetCustomDataDirectory(desiredDataDir);

		ReloadCharacterWorkspaceData(preferredCharaKey);

		// 6. Rebuild Narrative Map, Variable Catalog & Asset Reference Audit
		RebuildStudioAnalytics();
	}

	private void RebuildFlowchartsOnly()
	{
		_studio.ScriptFlowchart = StudioScriptAndAssetService.BuildStoryFlowchart(_studio.CurrentScript, _studio.FlowchartHorizontal);
		_studio.NarrativeMap = StudioScriptAndAssetService.BuildNarrativeMap(_studio.Scripts, _studio.FlowchartHorizontal);
		QueueRedraw();
	}

	private void RebuildStudioAnalytics()
	{
		_studio.ScriptFlowchart = StudioScriptAndAssetService.BuildStoryFlowchart(_studio.CurrentScript, _studio.FlowchartHorizontal);
		_studio.NarrativeMap = StudioScriptAndAssetService.BuildNarrativeMap(_studio.Scripts, _studio.FlowchartHorizontal);
		_studio.Variables.Clear();
		_studio.Variables.AddRange(StudioScriptAndAssetService.BuildVariableCatalog(_studio.Scripts, _state.Roster));
		string assetRoot = string.IsNullOrWhiteSpace(_studio.ActiveEditingRoot) ? _studio.ActiveProjectRoot : _studio.ActiveEditingRoot;
		_studio.AssetReport = StudioScriptAndAssetService.ScanProjectAssets(assetRoot, _studio.Scripts, _state.Roster);
	}

	private void ReloadCharacterWorkspaceData(string? preferredKey = null)
	{
		if (_bridge?.Service is not { } svc)
			return;

		svc.CharacterWorkspace.ReloadAll();
		_state.WorkspacePathDisplay = StudioManifestService.ToPortableRelativePath(
			svc.CharacterWorkspace.CharactersRoot, _studio.ActiveProjectRoot);
		_state.Roster.Clear();
		_state.Roster.AddRange(svc.CharacterWorkspace.GetAllCharacters());

		_state.AvailableDecks.Clear();
		Godot.Collections.Dictionary cat = _bridge.get_catalog_snapshot();
		AppendDecksFromSnapshot(cat, "player_decks", _state.AvailableDecks);
		AppendDecksFromSnapshot(cat, "bot_decks", _state.AvailableDecks);

		var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		_state.AvailableDecks.RemoveAll(d => !seenIds.Add(d.Id));

		ErcCharacterRecord? picked = null;
		if (!string.IsNullOrWhiteSpace(preferredKey))
			picked = _state.Roster.FirstOrDefault(r => string.Equals(r.Key, preferredKey, StringComparison.Ordinal));
		picked ??= _state.Roster.FirstOrDefault();

		if (picked is not null)
		{
			_state.LoadRecord(picked, isNewUnsaved: false, svc.CharacterWorkspace.CustomTalents, markDirty: false);
		}
		else
		{
			var fresh = svc.CharacterWorkspace.CreateNewDraft("card_spirit");
			_state.LoadRecord(fresh, isNewUnsaved: true, svc.CharacterWorkspace.CustomTalents, markDirty: false);
		}

		RefreshCustomImageTextures();
	}

	// =========================================================================
	// Module Actions: Save / HotReload / Manifests / Mods / Scripts / Deploy
	// =========================================================================

	private void SaveActiveStudioModule()
	{
		ReleaseAllNativeLineEditFocus();
		switch (_studio.ActiveModule)
		{
			case StudioTopModule.ManifestManager:
				SaveCurrentManifestDraft();
				break;
			case StudioTopModule.ScriptEditor:
			case StudioTopModule.NarrativeMap:
				SaveCurrentScriptDocument();
				break;
			case StudioTopModule.AssetsAndCharacters:
				if (_studio.AssetsSubTab == 0)
					SaveCurrentCharacter();
				else
					_studio.ShowToast("当前位于资产只读审计视图；切换到「角色数据库」可保存 .erc 档案");
				break;
			case StudioTopModule.ModWorkshop:
				SaveModDraftAndLoadOrder();
				break;
			case StudioTopModule.WorldMapEditor:
				SaveWorldMapErc();
				break;
			case StudioTopModule.ProjectSettings:
				SaveProjectSettings();
				break;
		}
	}

	private void SaveWorldMapErc()
	{
		EmitSfx("button");
		if (_bridge is null)
			return;
		var (ok, _, msg) = _bridge.StudioSaveOpenWorldErc();
		if (ok)
			_studio.WorldMap.IsDirty = false;
		_studio.ShowToast(msg, isError: !ok);
		QueueRedraw();
	}

	private void HotReloadStudioWorkspace()
	{
		EmitSfx("button");
		if (_bridge is null)
			return;
		var res = _bridge.reload_external_project();
		bool ok = res.ContainsKey("success") && res["success"].AsBool();
		ReloadStudioWorkspace(_state.Draft.Key);
		if (ok)
			_studio.ShowToast($"✓ 热重载完成（剧本 {_studio.Scripts.Count} · 角色 {_state.Roster.Count} · 启用 Mod {_studio.Mods.Count(static m => m.Enabled)}）");
		else
			_studio.ShowToast("✖ 热重载遇到错误：" + (res.ContainsKey("error") ? res["error"].AsString() : "未知错误"), isError: true);
		QueueRedraw();
	}

	private void SaveCurrentManifestDraft()
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		EmitSfx("button");
		ReleaseAllNativeLineEditFocus();

		var draft = _studio.ManifestDraft;
		if (string.IsNullOrWhiteSpace(draft.Id))
			draft.Id = "mf_" + Guid.NewGuid().ToString("N")[..10];
		if (string.IsNullOrWhiteSpace(draft.Name))
			draft.Name = "未命名清单";
		draft.ProjectRoot = string.IsNullOrWhiteSpace(draft.ProjectRoot)
			? "."
			: StudioManifestService.ToPortableRelativePath(draft.ProjectRoot, ws.GameRoot);
		draft.EntryScript = StudioManifestService.ToPortableRelativePath(draft.EntryScript, ws.GameRoot);
		draft.UpdatedUtc = DateTime.UtcNow.ToString("O");

		int idx = _studio.ManifestStore.Manifests.FindIndex(m => m.Id == draft.Id);
		if (idx >= 0)
			_studio.ManifestStore.Manifests[idx] = draft.Clone();
		else
			_studio.ManifestStore.Manifests.Add(draft.Clone());

		_studio.SelectedManifestId = draft.Id;
		_studio.ManifestDraftDirty = false;
		StudioManifestService.SaveLaunchManifests(ws.SavesRoot, _studio.ManifestStore);
		_studio.ShowToast($"✓ 已保存启动清单「{draft.Name}」");
		QueueRedraw();
	}

	private void CreateSnapshotManifestFromWorkspace()
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		EmitSfx("button");
		string cat = _studio.ManifestCategoryFilter == "all" ? "game" : _studio.ManifestCategoryFilter;
		string title = string.IsNullOrWhiteSpace(_studio.ProjectDraft.Title) ? "工作区快照" : _studio.ProjectDraft.Title;
		string name = $"{title} · {DateTime.Now:MM-dd HH:mm}";
		var snap = StudioManifestService.CreateSnapshotManifest(
			name,
			cat,
			$"包含 {_studio.Mods.Count(static m => m.Enabled)} 个启用模组的快速启动快照",
			ws,
			_studio.Mods);

		_studio.ManifestStore.Manifests.Add(snap);
		_studio.SelectManifest(snap);
		StudioManifestService.SaveLaunchManifests(ws.SavesRoot, _studio.ManifestStore);
		_studio.ShowToast($"✓ 已创建当前工作区清单快照「{snap.Name}」");
		QueueRedraw();
	}

	private void DeleteManifestById(string id)
	{
		if (_bridge?.Workspace is not { } ws || string.IsNullOrWhiteSpace(id))
			return;
		EmitSfx("button");
		_studio.ManifestStore.Manifests.RemoveAll(m => m.Id == id);
		if (_studio.ManifestStore.ActiveManifestId == id)
			_studio.ManifestStore.ActiveManifestId = _studio.ManifestStore.Manifests.FirstOrDefault()?.Id ?? "";
		StudioManifestService.SaveLaunchManifests(ws.SavesRoot, _studio.ManifestStore);
		_studio.SelectManifest(_studio.ManifestStore.Manifests.FirstOrDefault());
		_studio.ShowToast("已移除所选启动清单");
		QueueRedraw();
	}

	private void ApplyLaunchManifest(StudioLaunchManifest manifest, bool alsoLaunchGame)
	{
		if (_bridge?.Workspace is not { } ws)
			return;

		ReleaseAllNativeLineEditFocus();

		// Auto-commit unsaved edits on the selected manifest before applying
		if (_studio.ManifestDraftDirty && manifest.Id == _studio.ManifestDraft.Id)
		{
			SaveCurrentManifestDraft();
			manifest = _studio.ManifestStore.Manifests.FirstOrDefault(m => m.Id == _studio.SelectedManifestId) ?? manifest;
		}

		string storedRoot = string.IsNullOrWhiteSpace(manifest.ProjectRoot) ? "." : manifest.ProjectRoot.Trim();
		manifest.ProjectRoot = StudioManifestService.ToPortableRelativePath(storedRoot, ws.GameRoot);
		string resolvedRoot = StudioManifestService.ResolvePortablePath(manifest.ProjectRoot, ws.GameRoot);

		var (ok, msg) = StudioManifestService.ApplyManifestModOrder(manifest, ws.GameRoot);
		if (!ok)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		_studio.ManifestStore.ActiveManifestId = manifest.Id;
		StudioManifestService.SaveLaunchManifests(ws.SavesRoot, _studio.ManifestStore);

		bool switchedRoot = !string.Equals(
			System.IO.Path.GetFullPath(resolvedRoot),
			System.IO.Path.GetFullPath(ws.GameRoot),
			StringComparison.OrdinalIgnoreCase);

		if (switchedRoot)
		{
			var swRes = _bridge.switch_project_root(resolvedRoot);
			if (!swRes.ContainsKey("success") || !swRes["success"].AsBool())
			{
				EmitSfx("cancel");
				_studio.ShowToast("✖ 切换工程失败：" + (swRes.ContainsKey("message") ? swRes["message"].AsString() : manifest.ProjectRoot), isError: true);
				return;
			}
		}
		else
		{
			_bridge.reload_external_project();
		}

		if (!string.IsNullOrWhiteSpace(manifest.DefaultLocale))
			_bridge.set_locale(manifest.DefaultLocale);
		if (!string.IsNullOrWhiteSpace(manifest.DefaultPlayerDeck))
			_bridge.set_selected_player_deck_id(manifest.DefaultPlayerDeck);

		EmitSfx("button");
		if (alsoLaunchGame)
		{
			close_editor_immediate();
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.LaunchManifestRequested, resolvedRoot, manifest.DefaultPlayerDeck ?? "", manifest.DefaultBotDeck ?? "");
			return;
		}

		_studio.ActiveEditingScope = "core";
		ReloadStudioWorkspace();
		_studio.ShowToast(msg + " · 已热重载工作区");
		QueueRedraw();
	}

	private void CreateNewExternalProject(string dir, string title, string author)
	{
		if (_bridge?.Workspace is not { } ws)
			return;

		ReleaseAllNativeLineEditFocus();
		string cleanTitle = string.IsNullOrWhiteSpace(title) ? "我的星光物语" : title.Trim();
		string cleanAuthor = string.IsNullOrWhiteSpace(author) ? "Creator" : author.Trim();
		string targetDir = dir?.Trim() ?? "";
		if (string.IsNullOrWhiteSpace(targetDir))
		{
			string slug = StudioManifestService.SanitizeFolderKey(cleanTitle);
			if (string.IsNullOrWhiteSpace(slug))
				slug = "egopro_project_" + DateTime.Now.ToString("yyyyMMdd_HHmm");
			string parent = System.IO.Path.GetDirectoryName(ws.GameRoot) ?? ws.GameRoot;
			targetDir = System.IO.Path.Combine(parent, slug);
		}

		var res = _bridge.create_external_project(targetDir, cleanTitle, cleanAuthor, switchToProject: true);
		bool ok = res.ContainsKey("success") && res["success"].AsBool();
		if (!ok)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ 创建工程失败：" + (res.ContainsKey("message") ? res["message"].AsString() : "未知错误"), isError: true);
			return;
		}

		EmitSfx("button");
		_studio.ActiveEditingScope = "core";
		ReloadStudioWorkspace();
		CreateSnapshotManifestFromWorkspace();
		_studio.ShowToast($"✓ 已创建并切换至新工程：{cleanTitle}");
		QueueRedraw();
	}

	private void SaveModDraftAndLoadOrder()
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		ReleaseAllNativeLineEditFocus();

		if (_studio.CurrentMod is { } cur)
		{
			var (ok, msg) = StudioManifestService.SaveModManifest(_studio.ModDraft);
			if (!ok)
			{
				EmitSfx("cancel");
				_studio.ShowToast("✖ " + msg, isError: true);
				return;
			}
			_studio.Mods[_studio.SelectedModIdx] = _studio.ModDraft.Clone();
			_studio.ModDraftDirty = false;
		}

		StudioManifestService.SaveModOrderConfig(ws.ModsRoot, _studio.Mods);
		_studio.ModOrderDirty = false;
		_bridge.reload_external_project();
		EmitSfx("button");
		ReloadStudioWorkspace(_state.Draft.Key);
		_studio.ShowToast($"✓ 已保存 Mod 配置与加载顺序（启用 {_studio.Mods.Count(static m => m.Enabled)}/{_studio.Mods.Count}）并热重载");
		QueueRedraw();
	}

	private void CreateNewModScaffold(string modId, string name, string author, string kind)
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		ReleaseAllNativeLineEditFocus();

		var (ok, created, msg) = StudioManifestService.CreateModScaffold(ws.ModsRoot, modId, name, author, kind);
		if (!ok || created is null)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		EmitSfx("button");
		_studio.Mods.Add(created);
		StudioManifestService.SaveModOrderConfig(ws.ModsRoot, _studio.Mods);
		_bridge.reload_external_project();
		ReloadStudioWorkspace(_state.Draft.Key);
		int idx = _studio.Mods.FindIndex(m => string.Equals(m.FolderName, created.FolderName, StringComparison.OrdinalIgnoreCase));
		if (idx >= 0) _studio.SelectModIndex(idx);
		_studio.ShowToast(msg);
		QueueRedraw();
	}

	private void DeleteModByFolder(string folderName)
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		var (ok, msg) = StudioManifestService.DeleteMod(ws.ModsRoot, folderName);
		if (!ok)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		EmitSfx("button");
		if (string.Equals(_studio.ActiveEditingScope, folderName, StringComparison.OrdinalIgnoreCase))
			_studio.ActiveEditingScope = "core";
		_studio.Mods.RemoveAll(m => string.Equals(m.FolderName, folderName, StringComparison.OrdinalIgnoreCase));
		StudioManifestService.SaveModOrderConfig(ws.ModsRoot, _studio.Mods);
		_bridge.reload_external_project();
		ReloadStudioWorkspace(_state.Draft.Key);
		_studio.ShowToast(msg);
		QueueRedraw();
	}

	private void HandlePlaytestStoryLive(string eventName)
	{
		EmitSfx("button");
		FlushPendingScriptAndReload();
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName.Trim();
		int simLp = (int)Math.Round(_studio.PreviewSimVars.GetValueOrDefault("duel.self_lp", 8000));
		int simTurn = (int)Math.Round(_studio.PreviewSimVars.GetValueOrDefault("duel.turn", 3));
		suspend_for_story_playtest();
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaytestStoryEventRequested, ev, simLp, simTurn);
	}

	private void HandlePlaytestInDuelLive(string eventName)
	{
		EmitSfx("button");
		FlushPendingScriptAndReload();
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName.Trim();
		var activeMf = _studio.ManifestStore.Manifests.FirstOrDefault(m => m.Id == _studio.SelectedManifestId)
			?? _studio.ManifestStore.Manifests.FirstOrDefault();
		string pDeck = activeMf?.DefaultPlayerDeck ?? "";
		string bDeck = activeMf?.DefaultBotDeck ?? "";
		close_editor_immediate();
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaytestInDuelRequested, ev, pDeck, bDeck);
	}

	private void FlushPendingScriptAndReload()
	{
		ReleaseAllNativeLineEditFocus();
		if (_studio.CurrentScript is { IsDirty: true } doc)
		{
			if (_studio.ScriptViewMode == 1)
				doc.Blocks = StudioScriptAndAssetService.ParseBlocks(doc.RawSource);
			StudioScriptAndAssetService.SaveDocument(doc, syncBlocksToSource: _studio.ScriptViewMode == 0);
		}
		if (_state.IsDirty && _bridge?.Service is { } svc)
		{
			if (!_state.ErcSourceDirty || TryApplyEditedErcSourceToDraft(svc.CharacterWorkspace.CustomTalents))
			{
				var res = svc.CharacterWorkspace.SaveCharacter(
					_state.Draft,
					previousKey: _state.IsNewUnsaved ? null : _state.OriginalKey,
					previousFilePath: _state.IsNewUnsaved ? null : _state.OriginalFilePath);
				if (res.Success)
					ReloadCharacterWorkspaceData(_state.Draft.Key);
			}
		}
		_bridge?.reload_external_project();
	}

	private void SwitchEditingScope(string scope)
	{
		string norm = string.IsNullOrWhiteSpace(scope) ? "core" : scope.Trim();
		_studio.ActiveEditingScope = norm;
		EmitSfx("button");
		ReloadStudioWorkspace();
		_studio.ShowToast(norm == "core" ? "✓ 已切换回主工程作用域 (Core)" : $"✓ 已切换至模组作用域：mods/{norm}");
		QueueRedraw();
	}

	private void SaveCurrentScriptDocument()
	{
		var doc = _studio.CurrentScript;
		if (doc is null)
		{
			_studio.ShowToast("当前没有可保存的剧本章节", isError: true);
			return;
		}
		ReleaseAllNativeLineEditFocus();

		bool syncFromBlocks = _studio.ScriptViewMode == 0;
		if (!syncFromBlocks)
			doc.Blocks = StudioScriptAndAssetService.ParseBlocks(doc.RawSource);
		var (ok, msg) = StudioScriptAndAssetService.SaveDocument(doc, syncBlocksToSource: syncFromBlocks);
		if (!ok)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		EmitSfx("button");
		_bridge?.reload_external_project();
		RebuildStudioAnalytics();
		_studio.ShowToast(msg + " · 已同步叙事地图与热重载");
		QueueRedraw();
	}

	private void CreateNewScriptChapter(string fileStem, string chapterTitle)
	{
		if (string.IsNullOrWhiteSpace(_studio.ActiveEditingRoot))
			return;
		ReleaseAllNativeLineEditFocus();

		var (ok, doc, msg) = StudioScriptAndAssetService.CreateScriptFile(
			_studio.ActiveEditingRoot, fileStem, chapterTitle, _studio.ActiveEditingScope);
		if (!ok || doc is null)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		EmitSfx("button");
		_studio.Scripts.Add(doc);
		_studio.SelectedScriptIdx = _studio.Scripts.Count - 1;
		_studio.SelectedBlockIdx = 0;
		_bridge?.reload_external_project();
		RebuildStudioAnalytics();
		_studio.ShowToast(msg);
		QueueRedraw();
	}

	private void SaveProjectSettings()
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		ReleaseAllNativeLineEditFocus();

		try
		{
			EgoProWorkspaceLocator.SaveManifest(ws.GameRoot, _studio.ProjectDraft);
			_studio.ProjectDraftDirty = false;
			_bridge.set_hot_reload_enabled(_studio.ProjectDraft.HotReloadEnabled);
			if (!string.IsNullOrWhiteSpace(_studio.ProjectDraft.DefaultLocale))
				_bridge.set_locale(_studio.ProjectDraft.DefaultLocale);
			_bridge.reload_external_project();
			EmitSfx("button");
			_studio.ShowToast("✓ 已保存 egopro.project.json 并同步热重载设置");
			QueueRedraw();
		}
		catch (Exception ex)
		{
			EmitSfx("cancel");
			_studio.ShowToast($"✖ 保存工程清单失败：{ex.Message}", isError: true);
		}
	}

	private void DeployGreenPackage()
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		ReleaseAllNativeLineEditFocus();

		string outDirRaw = _studio.DeployOutDir.Trim();
		if (string.IsNullOrWhiteSpace(outDirRaw))
		{
			_studio.ShowToast("请先指定绿色游戏包的导出目录", isError: true);
			return;
		}
		string outDir = StudioManifestService.ResolvePortablePath(outDirRaw, ws.GameRoot);

		var opts = new Godot.Collections.Dictionary
		{
			["source_root"] = ws.GameRoot,
			["output_dir"] = outDir,
			["title"] = _studio.ProjectDraft.Title,
			["version"] = _studio.ProjectDraft.Version,
			["author"] = _studio.ProjectDraft.Author,
			["exe_name"] = string.IsNullOrWhiteSpace(_studio.DeployExeName) ? "EgoPro" : _studio.DeployExeName.Trim(),
			["package_mode"] = "open_folder",
			["include_mods"] = _studio.DeployIncludeMods,
			["include_byod"] = true,
		};

		var res = _bridge.deploy_game(opts);
		bool ok = res.ContainsKey("success") && res["success"].AsBool();
		string summary = res.ContainsKey("summary") ? res["summary"].AsString() : "";
		_studio.LastDeploySummary = summary;
		EmitSfx(ok ? "button" : "cancel");
		_studio.ShowToast(ok ? "✓ 绿色游戏包导出成功！" : $"✖ 导出失败：{summary}", isError: !ok);
		QueueRedraw();
	}

	private void SelectSpineBrowserKey(string key)
	{
		_studio.SelectedSpineBrowserKey = key ?? "";
		_studio.SpineBrowserInstance = null;
		_studio.SpineBrowserDrawer.Instance = null;
		int gen = ++_studio.SpineBrowserLoadGen;

		if (string.IsNullOrWhiteSpace(key) || _bridge?.SpineService is not { } svc)
			return;

		EmitSfx("button");
		svc.RequestByKey(key, gen, (asset, _) =>
		{
			if (_studio.SpineBrowserLoadGen != gen || asset is null)
				return;
			var inst = asset.CreateInstance();
			string? anim = inst.ResolveDefaultAnimationName();
			if (anim is not null)
				inst.SetAnimation(0, anim, loop: true, mixDuration: 0f);
			_studio.SpineBrowserInstance = inst;
			_studio.SpineBrowserDrawer.Instance = inst;
			QueueRedraw();
		});
	}

	// =========================================================================
	// Character Database Actions (100% Preserved)
	// =========================================================================

	private void SelectCharacterByKey(string key)
	{
		if (_bridge?.Service is not { } svc)
			return;
		var hit = svc.CharacterWorkspace.FindByKey(key)
			?? _state.Roster.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.Ordinal));
		if (hit is not null)
		{
			_state.LoadRecord(hit, isNewUnsaved: false, svc.CharacterWorkspace.CustomTalents);
			RefreshCustomImageTextures();
			QueueRedraw();
		}
	}

	private void SaveCurrentCharacter()
	{
		if (_bridge?.Service is not { } svc)
			return;

		ReleaseAllNativeLineEditFocus();
		if (_state.ErcSourceDirty && !TryApplyEditedErcSourceToDraft(svc.CharacterWorkspace.CustomTalents))
		{
			EmitSfx("cancel");
			QueueRedraw();
			return;
		}
		var res = svc.CharacterWorkspace.SaveCharacter(
			_state.Draft,
			previousKey: _state.IsNewUnsaved ? null : _state.OriginalKey,
			previousFilePath: _state.IsNewUnsaved ? null : _state.OriginalFilePath);

		_state.Diagnostics.Clear();
		_state.Diagnostics.AddRange(res.Diagnostics);

		if (!res.Success)
		{
			EmitSfx("cancel");
			_studio.ShowToast("✖ " + res.Message, isError: true);
			QueueRedraw();
			return;
		}

		EmitSfx("button");
		ReloadCharacterWorkspaceData(_state.Draft.Key);
		RebuildStudioAnalytics();
		_studio.ShowToast("✓ " + res.Message);
		QueueRedraw();
	}

	private void RunCompilerCheck()
	{
		EmitSfx("button");
		var customTalents = _bridge?.Service?.CharacterWorkspace.CustomTalents;
		_state.RefreshLiveSourceAndDiagnostics(customTalents);
		int errs = _state.Diagnostics.Count(static d => d.IsError);
		if (errs == 0)
			_studio.ShowToast($"✓ EraCompiler 检查通过（{_state.Draft.Key}.erc · 0 错误，{_state.Diagnostics.Count} 条提示）");
		else
			_studio.ShowToast($"✖ 检查发现 {errs} 处错误：{_state.Diagnostics.First(static d => d.IsError).Message}", isError: true);
	}

	private void ExecuteCardSearch()
	{
		if (_bridge?.Service is not { } svc)
			return;
		var res = svc.CardSearch.Search(new CardSearchQuery { Keyword = _state.CardSearchKeyword }, maxResults: 30);
		_state.CardSearchHits.Clear();
		_state.CardSearchHits.AddRange(res.Items);
	}

	private bool TryApplyEditedErcSourceToDraft(IReadOnlyList<EraScript.Semantics.EraTalentDefinition>? customTalents)
	{
		var (parsedChars, parsedDiags) = ErcCharacterCodec.ParseCharactersFromSource(
			_state.LiveErcSource, $"{_state.Draft.Key}.erc", customTalents);
		_state.Diagnostics.Clear();
		_state.Diagnostics.AddRange(parsedDiags);
		if (parsedDiags.Any(static d => d.IsError) || parsedChars.Count == 0)
		{
			string errMsg = parsedDiags.FirstOrDefault(static d => d.IsError)?.Message ?? "源码中未找到有效的 chara 块";
			_studio.ShowToast($"✖ .erc 源码存在错误，无法保存：{errMsg}", isError: true);
			return false;
		}
		var updated = parsedChars[0];
		updated.SourceFilePath = _state.Draft.SourceFilePath;
		_state.Draft = updated;
		_state.ErcSourceDirty = false;
		return true;
	}

	private readonly List<EgoCommandItem> _commandPaletteBuffer = new(48);

	private void RenderStudioCommandPalette(EgoUi ui)
	{
		if (!_studio.ShowCommandPalette)
			return;

		_commandPaletteBuffer.Clear();
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:manifest", "切换到 · 清单管理", "导航", "管理分类启动清单与工程快照"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:script", "切换到 · 剧本工作台", "导航", "LetsGal 四栏积木流 + CodeMirror 源码"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:characters", "切换到 · 角色数据库 (.erc)", "导航", "编辑角色属性、立绘、卡组与 .erc 代码"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:assets", "切换到 · 资产总览与审计", "导航", "检查图片/音频体积排行与游离资产"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:spine", "切换到 · Spine 动态图像浏览", "导航", "预览与测试外部 Spine 骨骼动画"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:map", "切换到 · 剧情流程图 / 叙事地图", "导航", "可视化分支跳转、变量表与分支索引"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:mods", "切换到 · Mod 工坊", "导航", "管理模组加载顺序与单 Mod 直编"));
		_commandPaletteBuffer.Add(new EgoCommandItem("mod:project", "切换到 · 工程设置与绿包发布", "导航", "配置 egopro.project.json 与导出"));

		_commandPaletteBuffer.Add(new EgoCommandItem("act:code_erk", "剧本 · 切换 CodeMirror .erk 代码编辑器", "代码编辑器", "支持语法高亮、折叠、查找替换、自动补全与迷你地图"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:code_erc", "角色 · 打开 CodeMirror .erc 源码编辑器", "代码编辑器", "实时静态校验波浪线与双向同步图形界面"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:save", "保存当前模块", "操作", "立即写入磁盘并刷新分析", "Ctrl+S"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:reload", "热重载外部工程", "操作", "重新编译 EraScript 与刷新资产", "F5"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:theme", "切换界面主题配色", "外观", $"当前：{EgoProThemes.Current.Name}"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:play_story", "实机试玩当前剧情事件", "试玩", "隐藏工作台并在主舞台播放当前剧本"));
		_commandPaletteBuffer.Add(new EgoCommandItem("act:play_duel", "在真实决斗中测试当前剧本", "试玩", "进入 3D 决斗盘并挂载当前口上事件"));

		for (int i = 0; i < _studio.Scripts.Count && i < 16; i++)
		{
			var sc = _studio.Scripts[i];
			_commandPaletteBuffer.Add(new EgoCommandItem($"script:{i}", $"打开剧本 · {sc.Title}", "剧本文件", sc.RelativePath));
		}
		for (int i = 0; i < _state.Roster.Count && i < 16; i++)
		{
			var ch = _state.Roster[i];
			_commandPaletteBuffer.Add(new EgoCommandItem($"chara:{ch.Key}", $"编辑角色 · {ch.Name}", "角色库", $"{ch.Key}.erc · {ch.Category}"));
		}

		string? activated = EgoCommandPalette.Render(
			ui, "studio_cmd_pal",
			ref _studio.ShowCommandPalette,
			ref _studio.CommandPaletteQuery,
			CollectionsMarshal.AsSpan(_commandPaletteBuffer),
			placeholder: "输入命令、模块名、剧本或角色名 (↑↓选择 / Enter执行 / Esc关闭)...");

		if (!string.IsNullOrEmpty(activated))
			ExecuteStudioCommand(activated);
	}

	private void ExecuteStudioCommand(string cmdId)
	{
		EmitSfx("button");
		switch (cmdId)
		{
			case "mod:manifest": _studio.ActiveModule = StudioTopModule.ManifestManager; break;
			case "mod:script": _studio.ActiveModule = StudioTopModule.ScriptEditor; break;
			case "mod:characters": _studio.ActiveModule = StudioTopModule.AssetsAndCharacters; _studio.AssetsSubTab = 0; break;
			case "mod:assets": _studio.ActiveModule = StudioTopModule.AssetsAndCharacters; _studio.AssetsSubTab = 1; break;
			case "mod:spine": _studio.ActiveModule = StudioTopModule.AssetsAndCharacters; _studio.AssetsSubTab = 2; break;
			case "mod:map": _studio.ActiveModule = StudioTopModule.NarrativeMap; RebuildFlowchartsOnly(); break;
			case "mod:mods": _studio.ActiveModule = StudioTopModule.ModWorkshop; break;
			case "mod:project": _studio.ActiveModule = StudioTopModule.ProjectSettings; break;
			case "act:code_erk":
				_studio.ActiveModule = StudioTopModule.ScriptEditor;
				if (_studio.CurrentScript is { } curDoc && _studio.ScriptViewMode == 0)
					curDoc.RawSource = StudioScriptAndAssetService.SerializeBlocks(curDoc.Blocks);
				_studio.ScriptViewMode = _studio.ScriptViewMode == 1 ? 0 : 1;
				break;
			case "act:code_erc":
				_studio.ActiveModule = StudioTopModule.AssetsAndCharacters;
				_studio.AssetsSubTab = 0;
				_state.CharacterHubOpen = false;
				_state.WorkspaceMode = 2;
				break;
			case "act:save": SaveActiveStudioModule(); break;
			case "act:reload": HotReloadStudioWorkspace(); break;
			case "act:theme": EgoProThemes.CycleNext(showToast: true, persist: true); break;
			case "act:play_story": HandlePlaytestStoryLive("duel_talk"); break;
			case "act:play_duel": HandlePlaytestInDuelLive("duel_talk"); break;
			default:
				if (cmdId.StartsWith("script:", StringComparison.Ordinal) &&
					int.TryParse(cmdId[7..], out int scIdx) && scIdx >= 0 && scIdx < _studio.Scripts.Count)
				{
					_studio.ActiveModule = StudioTopModule.ScriptEditor;
					_studio.SelectedScriptIdx = scIdx;
					_studio.SelectedBlockIdx = 0;
					RebuildFlowchartsOnly();
				}
				else if (cmdId.StartsWith("chara:", StringComparison.Ordinal))
				{
					_studio.ActiveModule = StudioTopModule.AssetsAndCharacters;
					_studio.AssetsSubTab = 0;
					SelectCharacterByKey(cmdId[6..]);
					_state.CharacterHubOpen = false;
				}
				break;
		}
		QueueRedraw();
	}

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeShortcut(Key.K, ctrl: true, allowWhenLineEditFocused: true))
		{
			_studio.ShowCommandPalette = !_studio.ShowCommandPalette;
			if (_studio.ShowCommandPalette)
			{
				_studio.CommandPaletteQuery = "";
				ReleaseAllNativeLineEditFocus();
			}
			QueueRedraw();
			return;
		}
		if (!Ui.KeyConsumedThisFrame && ConsumeCancelAction(allowWhenLineEditFocused: true))
		{
			handle_back_action();
			return;
		}
		int pageStep = ConsumePageStep();
		if (pageStep != 0 && !_studio.ShowCommandPalette)
		{
			int modCount = Enum.GetValues<StudioTopModule>().Length;
			_studio.ActiveModule = (StudioTopModule)(((int)_studio.ActiveModule + pageStep + modCount) % modCount);
			QueueRedraw();
			return;
		}
		if (ConsumeShortcut(Key.S, ctrl: true, allowWhenLineEditFocused: true))
		{
			SaveActiveStudioModule();
			return;
		}
		if (ConsumeShortcut(Key.F5, allowWhenLineEditFocused: true))
		{
			if (_studio.ActiveModule == StudioTopModule.AssetsAndCharacters && _studio.AssetsSubTab == 0)
				RunCompilerCheck();
			else
				HotReloadStudioWorkspace();
		}
	}

	// =========================================================================
	// Unified Native LineEdit CJK IME Sync (All Modules & Quick Modals)
	// =========================================================================

	private void SyncNativeLineEdits()
	{
		BeginNativeLineEditSync();

		if (!IsVisibleInTree())
		{
			EndNativeLineEditSync();
			return;
		}

		// Priority 1: Active Form Modals
		if (_studio.ShowNewModModal)
		{
			SyncSlotIfVisible("st_nm_id", _studio.NewModIdRect, _studio.NewModId, "my_story_mod", v => _studio.NewModId = v);
			SyncSlotIfVisible("st_nm_nm", _studio.NewModNameRect, _studio.NewModName, "模组显示名", v => _studio.NewModName = v);
			SyncSlotIfVisible("st_nm_au", _studio.NewModAuthorRect, _studio.NewModAuthor, "作者署名", v => _studio.NewModAuthor = v);
			EndNativeLineEditSync();
			return;
		}
		if (_studio.ShowNewScriptModal)
		{
			SyncSlotIfVisible("st_ns_st", _studio.NewScriptStemRect, _studio.NewScriptStem, "chapter_02", v => _studio.NewScriptStem = v);
			SyncSlotIfVisible("st_ns_tt", _studio.NewScriptTitleRect, _studio.NewScriptTitle, "新章节标题", v => _studio.NewScriptTitle = v);
			EndNativeLineEditSync();
			return;
		}
		if (_studio.ShowNewProjectModal)
		{
			SyncSlotIfVisible("st_np_tt", _studio.NewProjTitleRect, _studio.NewProjTitle, "我的星光物语", v => _studio.NewProjTitle = v);
			SyncSlotIfVisible("st_np_au", _studio.NewProjAuthorRect, _studio.NewProjAuthor, "Creator", v => _studio.NewProjAuthor = v);
			SyncSlotIfVisible("st_np_dr", _studio.NewProjDirRect, _studio.NewProjDir, "留空则自动创建在当前工作区旁", v => _studio.NewProjDir = v);
			EndNativeLineEditSync();
			return;
		}
		if (_studio.HasAnyStudioModalOpen)
		{
			EndNativeLineEditSync();
			return;
		}

		// Priority 2: Active Top Module Fields
		switch (_studio.ActiveModule)
		{
			case StudioTopModule.ManifestManager:
				SyncSlotIfVisible("st_mf_nm", _studio.MfNameRect, _studio.ManifestDraft.Name, "清单名称", v => { _studio.ManifestDraft.Name = v; _studio.ManifestDraftDirty = true; });
				SyncSlotIfVisible("st_mf_ds", _studio.MfDescRect, _studio.ManifestDraft.Description, "用途或 Mod 组合说明", v => { _studio.ManifestDraft.Description = v; _studio.ManifestDraftDirty = true; });
				SyncSlotIfVisible("st_mf_rt", _studio.MfRootRect, _studio.ManifestDraft.ProjectRoot, "工程根目录路径", v => { _studio.ManifestDraft.ProjectRoot = v; _studio.ManifestDraftDirty = true; });
				SyncSlotIfVisible("st_mf_en", _studio.MfEntryRect, _studio.ManifestDraft.EntryScript, "scripts/duel_events.erk", v => { _studio.ManifestDraft.EntryScript = v; _studio.ManifestDraftDirty = true; });
				break;

			case StudioTopModule.ScriptEditor:
				SyncScriptInspectorLineEdits();
				break;

			case StudioTopModule.AssetsAndCharacters:
				if (_studio.AssetsSubTab == 0)
					SyncCharacterDatabaseLineEdits();
				break;

			case StudioTopModule.WorldMapEditor:
			{
				StudioWorldMapEditorState wm = _studio.WorldMap;
				if (wm.InspectorTab == 0)
				{
					SyncSlotIfVisible("wm_ci_nm", wm.CityNameRect, wm.CityName, "城市名称", v => { wm.CityName = v; wm.IsDirty = true; });
					SyncSlotIfVisible("wm_ci_sub", wm.CitySubtitleRect, wm.CitySubtitle, "城市副标题", v => { wm.CitySubtitle = v; wm.IsDirty = true; });
					SyncSlotIfVisible("wm_ci_reg", wm.CityRegionRect, wm.CityRegion, "所属星域/区域", v => { wm.CityRegion = v; wm.IsDirty = true; });
					SyncSlotIfVisible("wm_ci_dsc", wm.CityDescRect, wm.CityDesc, "城市风貌描述", v => { wm.CityDesc = v; wm.IsDirty = true; });
				}
				else if (wm.InspectorTab == 1)
				{
					SyncSlotIfVisible("wm_di_nm", wm.DistNameRect, wm.DistName, "片区名称", v => { wm.DistName = v; wm.IsDirty = true; });
					SyncSlotIfVisible("wm_di_sub", wm.DistSubtitleRect, wm.DistSubtitle, "片区副标题", v => { wm.DistSubtitle = v; wm.IsDirty = true; });
				}
				else
				{
					SyncSlotIfVisible("wm_ri_nm", wm.RoomNameRect, wm.RoomName, "房间名称", v => { wm.RoomName = v; wm.IsDirty = true; });
					SyncSlotIfVisible("wm_ri_dsc", wm.RoomDescRect, wm.RoomDesc, "房间环境叙事描述", v => { wm.RoomDesc = v; wm.IsDirty = true; });
				}
				break;
			}

			case StudioTopModule.ModWorkshop:
				if (_studio.CurrentMod is not null)
				{
					SyncSlotIfVisible("st_md_nm", _studio.ModNameRect, _studio.ModDraft.Name, "模组显示名", v => { _studio.ModDraft.Name = v; _studio.ModDraftDirty = true; });
					SyncSlotIfVisible("st_md_ver", _studio.ModVersionRect, _studio.ModDraft.Version, "1.0.0", v => { _studio.ModDraft.Version = v; _studio.ModDraftDirty = true; });
					SyncSlotIfVisible("st_md_au", _studio.ModAuthorRect, _studio.ModDraft.Author, "作者", v => { _studio.ModDraft.Author = v; _studio.ModDraftDirty = true; });
					SyncSlotIfVisible("st_md_ds", _studio.ModDescRect, _studio.ModDraft.Description, "模组简介", v => { _studio.ModDraft.Description = v; _studio.ModDraftDirty = true; });
				}
				break;

			case StudioTopModule.ProjectSettings:
				if (_studio.ProjectSubTab == 0)
				{
					SyncSlotIfVisible("st_pr_tt", _studio.ProjTitleRect, _studio.ProjectDraft.Title, "游戏标题", v => { _studio.ProjectDraft.Title = v; _studio.ProjectDraftDirty = true; });
					SyncSlotIfVisible("st_pr_id", _studio.ProjIdRect, _studio.ProjectDraft.ProjectId, "my_egopro_game", v => { _studio.ProjectDraft.ProjectId = v; _studio.ProjectDraftDirty = true; });
					SyncSlotIfVisible("st_pr_vr", _studio.ProjVersionRect, _studio.ProjectDraft.Version, "0.1.0", v => { _studio.ProjectDraft.Version = v; _studio.ProjectDraftDirty = true; });
					SyncSlotIfVisible("st_pr_au", _studio.ProjAuthorRect, _studio.ProjectDraft.Author, "Creator", v => { _studio.ProjectDraft.Author = v; _studio.ProjectDraftDirty = true; });
					SyncSlotIfVisible("st_pr_ds", _studio.ProjDescRect, _studio.ProjectDraft.Description, "工程简介", v => { _studio.ProjectDraft.Description = v; _studio.ProjectDraftDirty = true; });
					SyncSlotIfVisible("st_pr_en", _studio.ProjEntryRect, _studio.ProjectDraft.EntryKojo, "scripts/duel_events.erk", v => { _studio.ProjectDraft.EntryKojo = v; _studio.ProjectDraftDirty = true; });
				}
				else if (_studio.ProjectSubTab == 2)
				{
					SyncSlotIfVisible("st_dp_out", _studio.DeployOutDirRect, _studio.DeployOutDir, "导出目标目录", v => _studio.DeployOutDir = v);
					SyncSlotIfVisible("st_dp_exe", _studio.DeployExeNameRect, _studio.DeployExeName, "EgoPro", v => _studio.DeployExeName = v);
				}
				break;
		}

		EndNativeLineEditSync();
	}

	private void SyncScriptInspectorLineEdits()
	{
		var doc = _studio.CurrentScript;
		var blk = _studio.CurrentBlock;
		if (doc is null || blk is null)
			return;

		string pfx = $"sc_{_studio.SelectedScriptIdx}_{_studio.SelectedBlockIdx}_{blk.Kind}";
		SyncSlotIfVisible(pfx + "_t", _studio.InspTitleRect, blk.Title, "事件标识...", v => { blk.Title = v; doc.IsDirty = true; });
		SyncSlotIfVisible(pfx + "_s", _studio.InspSpeakerRect, blk.Speaker, "角色 Key...", v => { blk.Speaker = v; doc.IsDirty = true; });
		SyncSlotIfVisible(pfx + "_x", _studio.InspTextRect, blk.Text, "输入文本内容...", v => { blk.Text = v; doc.IsDirty = true; });
		SyncSlotIfVisible(pfx + "_p1", _studio.InspParam1Rect, blk.Param1, "参数 1...", v => { blk.Param1 = v; doc.IsDirty = true; });
		SyncSlotIfVisible(pfx + "_p2", _studio.InspParam2Rect, blk.Param2, "参数 2...", v => { blk.Param2 = v; doc.IsDirty = true; });
		SyncSlotIfVisible(pfx + "_p3", _studio.InspParam3Rect, blk.Param3, "参数 3...", v => { blk.Param3 = v; doc.IsDirty = true; });
	}

	private void SyncCharacterDatabaseLineEdits()
	{
		if (_state.RosterSearchRect.Width > 20f)
		{
			SyncNativeLineEdit(
				"ched_roster_search",
				_state.RosterSearchRect,
				_state.RosterSearch,
				"搜索角色名 / Key...",
				txt =>
				{
					_state.RosterSearch = txt;
					_state.RosterScroll.ResetScroll();
				},
				visible: true,
				fontSize: 12.5f);
		}

		if (!_state.CharacterHubOpen && !_state.IsProfilePreviewMode && _state.WorkspaceMode == 0)
		{
			if (_state.ActiveTabIdx == 0)
			{
				SyncSlotIfVisible("ched_f_key", _state.KeyInputRect, _state.Draft.Key, "例如 starlight_aria", v => { _state.Draft.Key = v.Trim(); _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_name", _state.NameInputRect, _state.Draft.Name, "角色正式显示名", v => { _state.Draft.Name = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_call", _state.CallNameInputRect, _state.Draft.CallName, "可选日常称呼（留空沿用正式名）", v => { _state.Draft.CallName = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_title", _state.TitleInputRect, _state.Draft.Title, "称号或头衔", v => { _state.Draft.Title = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_orig", _state.OriginInputRect, _state.Draft.Origin, "所属篇章、系列或阵营", v => { _state.Draft.Origin = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_color", _state.ColorInputRect, _state.Draft.ColorHex, "#6AE0FF", v => { _state.Draft.ColorHex = v.Trim(); _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_bio", _state.BioInputRect, _state.Draft.Bio, "支持富文本：**加粗** [color=gold]金色[/color] [tag=cyan]标签[/tag]", v => { _state.Draft.Bio = v; _studio.Characters.MarkEdited(); });
			}
			else if (_state.ActiveTabIdx == 4)
			{
				SyncSlotIfVisible("ched_card_search", _state.CardSearchRect, _state.CardSearchKeyword, "输入卡名关键词或卡密数字搜索...", v =>
				{
					_state.CardSearchKeyword = v;
					ExecuteCardSearch();
				});
			}
			else if (_state.ActiveTabIdx == 5)
			{
				SyncSlotIfVisible("ched_rel_key", _state.NewRelationKeyRect, _state.NewRelationTargetKey, "输入目标角色英文 Key...", v => _state.NewRelationTargetKey = v);
				SyncSlotIfVisible("ched_tag_in", _state.NewTagRect, _studio.Characters.NewTagText, "输入新标签名后点击右侧添加...", v => _state.NewTagText = v);
			}
			else if (_state.ActiveTabIdx == 6)
			{
				foreach (var (sk, _, defPlace) in ErcCharacterSchemaCatalog.ScheduleSlots)
				{
					if (_state.ScheduleInputRects.TryGetValue(sk, out EgoRect r) && r.Width > 20f)
					{
						string curVal = _state.Draft.Schedule.GetValueOrDefault(sk, "");
						SyncSlotIfVisible($"ched_sch_{sk}", r, curVal, $"例：{defPlace}", v =>
						{
							if (string.IsNullOrWhiteSpace(v)) _state.Draft.Schedule.Remove(sk);
							else _state.Draft.Schedule[sk] = v.Trim();
							_state.MarkEdited();
						});
					}
				}
			}
		}
	}

	// =========================================================================
	// Spine & Texture Helpers + Native File Dialogs
	// =========================================================================

	private void SyncLiveSpinePreviewForPrimaryCard()
	{
		int targetCode = _state.Draft.PrimaryCardCode;
		if (targetCode == _state.SpinePreviewCardCode)
			return;

		_state.SpinePreviewCardCode = targetCode;
		_state.SpinePreviewInstance = null;
		_state.SpinePreviewDrawer.Instance = null;
		int gen = ++_state.SpineLoadGeneration;

		if (targetCode <= 0)
			return;

		var svc = _bridge?.SpineService;
		if (svc is null)
			return;

		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(targetCode, out NamedCard? nc) && nc is not null)
			alias = nc.Alias;

		svc.RequestByCardId(targetCode, alias, gen, (asset, _) =>
		{
			if (_state.SpineLoadGeneration != gen || asset is null)
				return;

			var inst = asset.CreateInstance();
			string? anim = inst.ResolveDefaultAnimationName();
			if (anim is not null)
				inst.SetAnimation(0, anim, loop: true, mixDuration: 0f);
			_state.SpinePreviewInstance = inst;
			_state.SpinePreviewDrawer.Instance = inst;
			QueueRedraw();
		});
	}

	private void SyncSlotIfVisible(string key, EgoRect rect, string value, string placeholder, Action<string> onChanged)
	{
		if (rect.Width <= 20f || rect.Height <= 10f)
			return;
		SyncNativeLineEdit(key, rect, value, placeholder, onChanged, visible: true, fontSize: 12.6f);
	}

	private CyberDeckBoxCard.CardVisual ResolveCardArtVisual(int code)
	{
		if (code <= 0 || Engine.IsEditorHint())
			return default;

		int cardType = 0;
		int attr = 0;
		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) && nc is not null)
		{
			cardType = nc.Type;
			attr = nc.Attribute;
			alias = nc.Alias;
		}

		ulong texId = _artLoader is not null
			? _artLoader.RequestOrGetTextureId(this, code, alias, cardType, attr, highRes: false)
			: 0UL;
		return new CyberDeckBoxCard.CardVisual(texId, cardType);
	}

	private ulong ResolveSpeakerPortraitTexture(string speakerKey, string expression)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(speakerKey))
			return 0UL;

		string clean = speakerKey.Trim();
		// Check active draft first so unsaved expression edits preview immediately!
		if (MatchesCharacterSpeaker(_state.Draft, clean))
		{
			if (!string.IsNullOrWhiteSpace(expression) &&
				_state.ExpressionPortraitTexIds.TryGetValue(expression, out ulong exTex) && exTex != 0UL)
				return exTex;
			ulong activeTex = _state.ResolveActivePortraitTextureId();
			if (activeTex != 0UL)
				return activeTex;
			if (_state.Draft.PrimaryCardCode > 0)
				return ResolveCardArtVisual(_state.Draft.PrimaryCardCode).TexId;
		}

		ErcCharacterRecord? hit = _state.Roster.FirstOrDefault(r => MatchesCharacterSpeaker(r, clean));
		if (hit is null)
			return 0UL;

		string imgPath = hit.ResolvePortraitPathForExpression(expression);
		if (!string.IsNullOrWhiteSpace(imgPath))
		{
			ulong tex = TryLoadExternalTexture($"st_spk_{hit.Key}_{expression}", imgPath);
			if (tex != 0UL)
				return tex;
		}
		return hit.PrimaryCardCode > 0 ? ResolveCardArtVisual(hit.PrimaryCardCode).TexId : 0UL;
	}

	private static bool MatchesCharacterSpeaker(ErcCharacterRecord c, string speaker)
	{
		if (string.IsNullOrWhiteSpace(c.Key) && string.IsNullOrWhiteSpace(c.Name))
			return false;
		if (string.Equals(c.Key, speaker, StringComparison.OrdinalIgnoreCase) ||
			string.Equals(c.Name, speaker, StringComparison.OrdinalIgnoreCase) ||
			string.Equals(c.CallName, speaker, StringComparison.OrdinalIgnoreCase))
			return true;
		// Allow short speaker alias like "aria" to match "starlight_aria"
		return c.Key.EndsWith("_" + speaker, StringComparison.OrdinalIgnoreCase);
	}

	private void RefreshCustomImageTextures()
	{
		_state.CustomAvatarTexId = TryLoadExternalTexture("ched_custom_avatar", _state.Draft.AvatarPath);
		_state.CustomPortraitTexId = TryLoadExternalTexture("ched_custom_portrait", _state.Draft.PortraitPath);
		_state.ExpressionPortraitTexIds.Clear();
		foreach (var (expr, relPath) in _state.Draft.ExpressionPortraits)
		{
			if (string.IsNullOrWhiteSpace(expr) || string.IsNullOrWhiteSpace(relPath))
				continue;
			ulong tid = TryLoadExternalTexture($"ched_expr_{expr}", relPath);
			if (tid != 0UL)
				_state.ExpressionPortraitTexIds[expr] = tid;
		}
	}

	private ulong TryLoadExternalTexture(string cacheKey, string rawPath)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(rawPath))
			return 0UL;

		string candidate = rawPath.Trim();
		if (!System.IO.Path.IsPathRooted(candidate))
		{
			string? resolved = null;
			if (!string.IsNullOrWhiteSpace(_studio.ActiveProjectRoot))
			{
				string p1 = System.IO.Path.Combine(_studio.ActiveProjectRoot, candidate);
				if (System.IO.File.Exists(p1)) resolved = p1;
			}
			if (resolved is null && _bridge?.Service is { } svc)
			{
				string p2 = System.IO.Path.Combine(svc.CharacterWorkspace.WritableDataRoot, candidate);
				if (System.IO.File.Exists(p2)) resolved = p2;
			}
			if (resolved is null)
				return 0UL;
			candidate = resolved;
		}

		if (!System.IO.File.Exists(candidate))
			return 0UL;

		try
		{
			var img = Image.LoadFromFile(candidate);
			if (img is null || img.IsEmpty())
				return 0UL;
			var tex = ImageTexture.CreateFromImage(img);
			return RegisterTexture(cacheKey + ":" + candidate, tex);
		}
		catch
		{
			return 0UL;
		}
	}

	private void PickExternalDirectoryAsync()
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;

		string startDir = _bridge?.Service?.CharacterWorkspace.WritableDataRoot ?? "";
		DisplayServer.FileDialogShow(
			"选择外部 EraScript 工程根目录或 data/ 目录",
			startDir, "", false, DisplayServer.FileDialogMode.OpenDir, [],
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnPickedExternalDirectory, paths[0]);
			}));
	}

	private void OnPickedExternalDirectory(string dirPath)
	{
		if (_bridge?.Service is not { } svc)
			return;
		svc.CharacterWorkspace.SetCustomDataDirectory(dirPath);
		ReloadCharacterWorkspaceData();
		_studio.ShowToast($"✓ 已切换角色编辑工作区：{svc.CharacterWorkspace.CharactersRoot}");
		QueueRedraw();
	}

	private void PickProjectFolderForManifestAsync()
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;
		string startDir = string.IsNullOrWhiteSpace(_studio.ManifestDraft.ProjectRoot)
			? _studio.ActiveProjectRoot
			: _studio.ManifestDraft.ProjectRoot;
		DisplayServer.FileDialogShow(
			"选择启动清单关联的游戏工程目录",
			startDir, "", false, DisplayServer.FileDialogMode.OpenDir, [],
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnPickedManifestProjectDir, paths[0]);
			}));
	}

	private void OnPickedManifestProjectDir(string dirPath)
	{
		string rel = StudioManifestService.ToPortableRelativePath(dirPath, _studio.ActiveProjectRoot);
		_studio.ManifestDraft.ProjectRoot = rel;
		_studio.ManifestDraftDirty = true;
		_studio.ShowToast($"已绑定清单工程目录（相对路径）：{rel}");
		QueueRedraw();
	}

	private void ExportSelectedManifestAsync()
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;
		string startDir = _bridge?.Workspace?.SavesRoot ?? _studio.ActiveProjectRoot;
		string defName = StudioManifestService.SanitizeFolderKey(_studio.ManifestDraft.Name);
		if (string.IsNullOrWhiteSpace(defName)) defName = "launch_manifest";
		string[] filters = ["*.json ; EgoPro 启动清单 (*.json)"];
		DisplayServer.FileDialogShow(
			"导出启动清单 JSON",
			startDir, defName + ".json", false, DisplayServer.FileDialogMode.SaveFile, filters,
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnExportManifestPicked, paths[0]);
			}));
	}

	private void OnExportManifestPicked(string filePath)
	{
		var (ok, msg) = StudioManifestService.ExportSingleManifest(_studio.ManifestDraft, filePath);
		_studio.ShowToast(msg, isError: !ok);
		QueueRedraw();
	}

	private void ImportModZipFileAsync()
	{
		if (Engine.IsEditorHint() || _bridge is null)
			return;
		_bridge.pick_mod_zip_file_async();
		_studio.ShowToast("请选择要导入的 Mod 压缩包 (.zip)（安卓也可直接放入 /storage/emulated/0/EgoProMobile/mods/）");
	}

	private void ImportManifestFileAsync()
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;
		string startDir = _bridge?.Workspace?.SavesRoot ?? _studio.ActiveProjectRoot;
		string[] filters = ["*.json ; EgoPro 启动清单 (*.json)"];
		DisplayServer.FileDialogShow(
			"导入启动清单 JSON",
			startDir, "", false, DisplayServer.FileDialogMode.OpenFile, filters,
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnImportManifestPicked, paths[0]);
			}));
	}

	private void OnImportManifestPicked(string filePath)
	{
		if (_bridge?.Workspace is not { } ws)
			return;
		var (ok, mf, msg) = StudioManifestService.ImportSingleManifest(filePath);
		if (!ok || mf is null)
		{
			_studio.ShowToast("✖ " + msg, isError: true);
			return;
		}

		int existingIdx = _studio.ManifestStore.Manifests.FindIndex(m => m.Id == mf.Id);
		if (existingIdx >= 0) _studio.ManifestStore.Manifests[existingIdx] = mf;
		else _studio.ManifestStore.Manifests.Add(mf);

		_studio.SelectManifest(mf);
		StudioManifestService.SaveLaunchManifests(ws.SavesRoot, _studio.ManifestStore);
		_studio.ShowToast(msg);
		QueueRedraw();
	}

	private void PickDeployOutputDirAsync()
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;
		string startDir = System.IO.Directory.Exists(_studio.DeployOutDir) ? _studio.DeployOutDir : _studio.ActiveProjectRoot;
		DisplayServer.FileDialogShow(
			"选择绿色游戏包导出目标目录",
			startDir, "", false, DisplayServer.FileDialogMode.OpenDir, [],
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnPickedDeployOutputDir, paths[0]);
			}));
	}

	private void OnPickedDeployOutputDir(string dirPath)
	{
		_studio.DeployOutDir = StudioManifestService.ToPortableRelativePath(dirPath, _studio.ActiveProjectRoot);
		QueueRedraw();
	}

	private void PickCharacterImageAsync(string kind)
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;

		string startDir = _studio.ActiveProjectRoot;
		if (string.IsNullOrWhiteSpace(startDir))
			startDir = _bridge?.Service?.CharacterWorkspace.WritableDataRoot ?? "";
		string[] filters = ["*.png,*.jpg,*.jpeg,*.webp ; 角色图片 (*.png, *.jpg, *.webp)"];
		string dialogTitle = kind == "avatar"
			? "选择角色头像图片"
			: (kind.StartsWith("expr:", StringComparison.OrdinalIgnoreCase)
				? $"选择表情「{kind[5..]}」专属立绘图片"
				: "选择角色默认全身立绘图片");
		DisplayServer.FileDialogShow(
			dialogTitle,
			startDir, "", false, DisplayServer.FileDialogMode.OpenFile, filters,
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0])) return;
				CallDeferred(MethodName.OnPickedCharacterImage, kind, paths[0]);
			}));
	}

	private void OnPickedCharacterImage(string kind, string path)
	{
		string baseRoot = !string.IsNullOrWhiteSpace(_studio.ActiveProjectRoot)
			? _studio.ActiveProjectRoot
			: (_bridge?.Service?.CharacterWorkspace.WritableDataRoot ?? "");
		string portable = StudioManifestService.ToPortableRelativePath(path, baseRoot);

		if (kind == "avatar")
			_state.Draft.AvatarPath = portable;
		else if (kind == "portrait")
			_state.Draft.PortraitPath = portable;
		else if (kind.StartsWith("expr:", StringComparison.OrdinalIgnoreCase))
		{
			string expr = kind[5..].Trim();
			if (!string.IsNullOrWhiteSpace(expr))
			{
				_state.Draft.ExpressionPortraits[expr] = portable;
				if (!_state.Draft.Expressions.Contains(expr, StringComparer.OrdinalIgnoreCase))
					_state.Draft.Expressions.Add(expr);
				_state.ActivePreviewExpression = expr;
			}
		}
		RefreshCustomImageTextures();
		_state.MarkEdited();
		_studio.ShowToast($"✓ 已绑定相对路径图像：{portable}");
		QueueRedraw();
	}

	private void CloseAllStudioModals()
	{
		_studio.ShowCommandPalette = false;
		_studio.ShowNewProjectModal = false;
		_studio.ShowNewScriptModal = false;
		_studio.ShowNewModModal = false;
		_studio.ConfirmDeleteModModal = false;
		_state.ConfirmDeleteModalOpen = false;
		_state.ShowDeckPickerModal = false;
	}

	private void PopulateEditorPreviewSample()
	{
		_studio.ActiveProjectRoot = ".";
		_studio.ActiveProjectDisplayPath = ".";
		_studio.ProjectDraft.Title = "EgoPro 游戏与 Mod 创作工作台";
		_state.WorkspacePathDisplay = "data/characters";
		_state.LoadRecord(new ErcCharacterRecord(), isNewUnsaved: true, markDirty: false);

		var sampleMf = new StudioLaunchManifest
		{
			Id = "preview_default",
			Name = "标准星光物语 · 默认配置",
			Category = "game",
			Description = "编辑器预览模式下的默认启动清单",
			ProjectRoot = ".",
			Pinned = true,
		};
		_studio.ManifestStore.Manifests.Add(sampleMf);
		_studio.ManifestStore.ActiveManifestId = sampleMf.Id;
		_studio.SelectManifest(sampleMf);

		var sampleDoc = StudioScriptAndAssetService.BuildDocument(
			"scripts/prologue.erk",
			"scripts/prologue.erk",
			"core",
			"""
			# 序章 · 星光决斗启程
			@EVENT("prologue")
			@KOJO on_prologue
				aria.excited: 新的决斗篇章就此展开！
				@CHOICE "enter_hall" 「前往决斗馆」
					aria.smile: 太好了，我们出发吧！
					@DO aria.favor += 3
				@CHOICE "check_deck" 「先整理卡组」
					aria.normal: 嗯，做好万全准备也很重要。
				@RETURN true
			""");
		_studio.Scripts.Add(sampleDoc);
		_studio.ScriptFlowchart = StudioScriptAndAssetService.BuildStoryFlowchart(sampleDoc, true);
		_studio.NarrativeMap = StudioScriptAndAssetService.BuildNarrativeMap(_studio.Scripts, true);
	}

	private static ErcCharacterRecord CreateInlineClone(ErcCharacterRecord src, ErcCharacterWorkspaceService ws)
	{
		var c = src.Clone();
		var fresh = ws.CreateNewDraft(src.Category, src.Key + "_copy");
		c.Key = fresh.Key;
		c.Id = fresh.Id;
		c.Name = src.Name + " (副本)";
		c.SourceFilePath = "";
		return c;
	}

	private static void AppendDecksFromSnapshot(
		Godot.Collections.Dictionary cat, string key, List<DuelHudState.DeckItem> dst)
	{
		if (!cat.ContainsKey(key) || cat[key].VariantType != Variant.Type.Array)
			return;
		foreach (Variant v in cat[key].AsGodotArray())
		{
			if (v.VariantType != Variant.Type.Dictionary)
				continue;
			var d = v.AsGodotDictionary();
			string id = d.ContainsKey("id") ? d["id"].AsString() : "";
			string nm = d.ContainsKey("name") ? d["name"].AsString() : id;
			if (!string.IsNullOrWhiteSpace(id))
				dst.Add(new DuelHudState.DeckItem(id, nm));
		}
	}

	private void CloseAndEmit()
	{
		EmitSfx("button");
		close_editor_immediate();
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.CloseRequested);
	}

	private void EmitSfx(string key)
	{
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaySfxRequested, key);
	}
}
