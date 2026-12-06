using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 人物角色编辑器（<c>.erc</c>）Godot 4.7 <c>[Tool]</c> EgoGui 宿主控件：
/// 连接 <see cref="ErcCharacterWorkspaceService"/>、<see cref="CardCatalogSearchService"/>、<see cref="AsyncCardArtLoader"/>、
/// 多槽位原生 <see cref="LineEdit"/> CJK 输入法叠层、本地图片/外部目录选择器与 <c>Ctrl+S</c> / <c>F5</c> / <c>Esc</c> 快捷键。
/// </summary>
[Tool]
[GlobalClass]
public partial class CharacterEditorEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void CloseRequestedEventHandler();
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);

	private readonly CharacterEditorState _state = new();
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;

	public override void _Ready()
	{
		CharacterEditorViews.Callbacks cb = BuildCallbacks();
		RenderCallback = ui => CharacterEditorViews.RenderAll(ui, this, _state, in cb);

		if (Engine.IsEditorHint())
		{
			_state.WorkspacePathDisplay = "data/characters (编辑器预览)";
			_state.LoadRecord(new ErcCharacterRecord(), isNewUnsaved: true);
			RequestEditorPreviewRefresh();
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (Visible && _bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				ReloadWorkspaceData();
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_state.SpineLoadGeneration++;
		_state.SpinePreviewInstance = null;
		_state.SpinePreviewDrawer.Instance = null;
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

		_state.ConfirmDeleteModalOpen = false;
		_state.ShowDeckPickerModal = false;
		_state.IsProfilePreviewMode = false;
		ReloadWorkspaceData(preferredCharaKey);
		ExecuteCardSearch();
		Visible = true;
		QueueRedraw();
	}

	public void close_editor_immediate()
	{
		_state.ConfirmDeleteModalOpen = false;
		_state.ShowDeckPickerModal = false;
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		if (_state.ShowDeckPickerModal)
		{
			_state.ShowDeckPickerModal = false;
			return true;
		}
		if (_state.ConfirmDeleteModalOpen)
		{
			_state.ConfirmDeleteModalOpen = false;
			return true;
		}
		if (_state.WorkspaceMode != 0)
		{
			_state.WorkspaceMode = 0;
			return true;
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
			ReloadWorkspaceData(_state.Draft.Key);
			ExecuteCardSearch();
			QueueRedraw();
		}
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, 1.80f);
		QueueRedraw();
	}

	// =========================================================================
	// Internal Actions & Callbacks
	// =========================================================================

	private CharacterEditorViews.Callbacks BuildCallbacks() => new(
		OnClose: CloseAndEmit,
		OnSelectCharacter: key =>
		{
			EmitSfx("button");
			SelectCharacterByKey(key);
		},
		OnCreateNew: category =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc)
			{
				var draft = svc.CharacterWorkspace.CreateNewDraft(category);
				_state.LoadRecord(draft, isNewUnsaved: true, svc.CharacterWorkspace.CustomTalents);
				RefreshCustomImageTextures();
				_state.ShowToast($"已创建新角色草稿：{draft.Key}（点击右上保存写入 .erc）");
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
				RefreshCustomImageTextures();
				_state.ShowToast($"已复制为新草稿：{dup.Key}");
			}
		},
		OnRequestDeleteCurrent: () =>
		{
			EmitSfx("button");
			if (_state.IsNewUnsaved)
			{
				ReloadWorkspaceData();
				_state.ShowToast("已放弃未保存的新角色草稿");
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
				ReloadWorkspaceData();
				_state.ShowToast(msg, isError: !ok);
			}
		},
		OnSaveCurrent: SaveCurrentCharacter,
		OnRunCheck: RunCompilerCheck,
		OnReloadWorkspace: () =>
		{
			EmitSfx("button");
			ReloadWorkspaceData(_state.Draft.Key);
			_state.ShowToast($"✓ 已重新扫描目录，共发现 {_state.Roster.Count} 个 .erc 角色");
		},
		OnPickExternalDirectory: PickExternalDirectoryAsync,
		OnExportTalentSchema: () =>
		{
			EmitSfx("button");
			if (_bridge?.Service is { } svc)
			{
				string path = svc.CharacterWorkspace.ExportTalentSchemaFile();
				_state.ShowToast($"✓ 已导出标准分类特质定义表：{path}");
			}
		},
		OnPickImageFile: PickCharacterImageAsync,
		OnClearImageFile: kind =>
		{
			if (kind == "avatar") _state.Draft.AvatarPath = "";
			else _state.Draft.PortraitPath = "";
			RefreshCustomImageTextures();
			_state.MarkEdited();
		},
		ResolveCardArt: ResolveCardArtVisual,
		LookupCard: code =>
		{
			if (code <= 0 || Engine.IsEditorHint()) return null;
			return _bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) ? nc : null;
		});

	private void ReloadWorkspaceData(string? preferredKey = null)
	{
		if (_bridge?.Service is not { } svc)
			return;

		svc.CharacterWorkspace.ReloadAll();
		_state.WorkspacePathDisplay = svc.CharacterWorkspace.CharactersRoot;
		_state.Roster.Clear();
		_state.Roster.AddRange(svc.CharacterWorkspace.GetAllCharacters());

		// Sync available decks from catalog snapshot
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
			_state.LoadRecord(picked, isNewUnsaved: false, svc.CharacterWorkspace.CustomTalents);
		}
		else
		{
			var fresh = svc.CharacterWorkspace.CreateNewDraft("card_spirit");
			_state.LoadRecord(fresh, isNewUnsaved: true, svc.CharacterWorkspace.CustomTalents);
		}

		RefreshCustomImageTextures();
	}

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
		var res = svc.CharacterWorkspace.SaveCharacter(
			_state.Draft,
			previousKey: _state.IsNewUnsaved ? null : _state.OriginalKey,
			previousFilePath: _state.IsNewUnsaved ? null : _state.OriginalFilePath);

		_state.Diagnostics.Clear();
		_state.Diagnostics.AddRange(res.Diagnostics);

		if (!res.Success)
		{
			EmitSfx("cancel");
			_state.ShowToast("✖ " + res.Message, isError: true);
			QueueRedraw();
			return;
		}

		EmitSfx("button");
		ReloadWorkspaceData(_state.Draft.Key);
		_state.ShowToast("✓ " + res.Message);
		QueueRedraw();
	}

	private void RunCompilerCheck()
	{
		EmitSfx("button");
		var customTalents = _bridge?.Service?.CharacterWorkspace.CustomTalents;
		_state.RefreshLiveSourceAndDiagnostics(customTalents);
		int errs = _state.Diagnostics.Count(static d => d.IsError);
		if (errs == 0)
			_state.ShowToast($"✓ EraCompiler 检查通过（{_state.Draft.Key}.erc · 0 错误，{_state.Diagnostics.Count} 条提示）");
		else
			_state.ShowToast($"✖ 检查发现 {errs} 处错误：{_state.Diagnostics.First(static d => d.IsError).Message}", isError: true);
	}

	private void ExecuteCardSearch()
	{
		if (_bridge?.Service is not { } svc)
			return;
		var res = svc.CardSearch.Search(new CardSearchQuery { Keyword = _state.CardSearchKeyword }, maxResults: 30);
		_state.CardSearchHits.Clear();
		_state.CardSearchHits.AddRange(res.Items);
	}

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeShortcut(Key.Escape, allowWhenLineEditFocused: true))
		{
			handle_back_action();
			return;
		}
		if (ConsumeShortcut(Key.S, ctrl: true, allowWhenLineEditFocused: true))
		{
			SaveCurrentCharacter();
			return;
		}
		if (ConsumeShortcut(Key.F5, allowWhenLineEditFocused: true))
		{
			RunCompilerCheck();
		}
	}

	private void SyncNativeLineEdits()
	{
		BeginNativeLineEditSync();

		if (!IsVisibleInTree() || _state.HasModalOpen)
		{
			EndNativeLineEditSync();
			return;
		}

		// Left Roster Search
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

		if (!_state.IsProfilePreviewMode && _state.WorkspaceMode == 0)
		{
			if (_state.ActiveTabIdx == 0)
			{
				SyncSlotIfVisible("ched_f_key", _state.KeyInputRect, _state.Draft.Key, "例如 starlight_aria", v => { _state.Draft.Key = v.Trim(); _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_name", _state.NameInputRect, _state.Draft.Name, "角色正式显示名", v => { _state.Draft.Name = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_call", _state.CallNameInputRect, _state.Draft.CallName, "可选日常称呼（留空沿用正式名）", v => { _state.Draft.CallName = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_title", _state.TitleInputRect, _state.Draft.Title, "称号或头衔", v => { _state.Draft.Title = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_orig", _state.OriginInputRect, _state.Draft.Origin, "所属篇章、系列或阵营", v => { _state.Draft.Origin = v; _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_color", _state.ColorInputRect, _state.Draft.ColorHex, "#6AE0FF", v => { _state.Draft.ColorHex = v.Trim(); _state.MarkEdited(); });
				SyncSlotIfVisible("ched_f_bio", _state.BioInputRect, _state.Draft.Bio, "支持富文本：**加粗** [color=gold]金色[/color] [tag=cyan]标签[/tag]", v => { _state.Draft.Bio = v; _state.MarkEdited(); });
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
				SyncSlotIfVisible("ched_tag_in", _state.NewTagRect, _state.NewTagText, "输入新标签名后点击右侧添加...", v => _state.NewTagText = v);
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

		EndNativeLineEditSync();
	}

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
		SyncNativeLineEdit(key, rect, value, placeholder, onChanged, visible: true, fontSize: 13f);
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

	private void RefreshCustomImageTextures()
	{
		_state.CustomAvatarTexId = TryLoadExternalTexture("ched_custom_avatar", _state.Draft.AvatarPath);
		_state.CustomPortraitTexId = TryLoadExternalTexture("ched_custom_portrait", _state.Draft.PortraitPath);
	}

	private ulong TryLoadExternalTexture(string cacheKey, string rawPath)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(rawPath))
			return 0UL;

		string candidate = rawPath.Trim();
		if (!System.IO.Path.IsPathRooted(candidate) && _bridge?.Service is { } svc)
			candidate = System.IO.Path.Combine(svc.CharacterWorkspace.WritableDataRoot, candidate);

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
			startDir,
			"",
			false,
			DisplayServer.FileDialogMode.OpenDir,
			[],
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0]))
					return;
				CallDeferred(MethodName.OnPickedExternalDirectory, paths[0]);
			}));
	}

	private void OnPickedExternalDirectory(string dirPath)
	{
		if (_bridge?.Service is not { } svc)
			return;
		svc.CharacterWorkspace.SetCustomDataDirectory(dirPath);
		ReloadWorkspaceData();
		_state.ShowToast($"✓ 已切换角色编辑工作区：{svc.CharacterWorkspace.CharactersRoot}");
		QueueRedraw();
	}

	private void PickCharacterImageAsync(string kind)
	{
		if (Engine.IsEditorHint() || !DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
			return;

		string startDir = _bridge?.Service?.CharacterWorkspace.WritableDataRoot ?? "";
		string[] filters = ["*.png,*.jpg,*.jpeg,*.webp ; 角色图片 (*.png, *.jpg, *.webp)"];
		DisplayServer.FileDialogShow(
			kind == "avatar" ? "选择角色头像图片" : "选择角色全身立绘图片",
			startDir,
			"",
			false,
			DisplayServer.FileDialogMode.OpenFile,
			filters,
			Callable.From<bool, string[], int>((ok, paths, _) =>
			{
				if (!ok || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0]))
					return;
				CallDeferred(MethodName.OnPickedCharacterImage, kind, paths[0]);
			}));
	}

	private void OnPickedCharacterImage(string kind, string path)
	{
		if (kind == "avatar") _state.Draft.AvatarPath = path;
		else _state.Draft.PortraitPath = path;
		RefreshCustomImageTextures();
		_state.MarkEdited();
		QueueRedraw();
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
