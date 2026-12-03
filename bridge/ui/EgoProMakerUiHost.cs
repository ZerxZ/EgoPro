using System.IO.Compression;
using System.Text;
using System.Text.Json;
using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Designer;
using EgoGui.Diagrams;
using EgoGui.Widgets;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Unified <see cref="Control"/> RPG Maker-style EgoProMaker Studio powered 100% by independent <c>C:\RiderProject\EgoGui</c>:
/// <list type="bullet">
///   <item>标准外置 5 目录工程浏览与快捷创建：<c>scripts/</c>（EraScript）、<c>data/</c>（数据）、<c>localization/</c>（多语种含 <c>.zip</c>）、<c>package/</c>（<c>.pck</c>）、<c>mods/</c>（模组）；</item>
///   <item>实时热重载机制（<see cref="ExternalProjectHotReloader"/> + <c>F5</c> 手动热载 + 开关切换）；</item>
///   <item>类 RPG Maker「数据库与规则」视图：玩家身份与四性别、怪兽默认无性别与 <c>monster_genders.json</c> 实时覆写、多语种实时预览与一键打包 <c>.zip</c> 语言包、<c>.pck</c> 与 Mod 概览；</item>
///   <item>嵌入式 <see cref="EgoDesignerView"/>（可视化拼 UI）、<see cref="EgoUmlDiagramEngine"/>（实时 UML）、一键试玩与开放绿包发布。</item>
/// </list>
/// </summary>
[Tool]
[GlobalClass]
public partial class EgoProMakerUiHost : EgoGuiCanvasHost
{
	private sealed record FileEntry(string FullPath, string RelPath, string Ext, string Bucket);

	private static readonly HashSet<string> s_supportedExts = new(StringComparer.OrdinalIgnoreCase)
	{
		"erc", "erk", "ers", "lua", "puml", "uml", "egox", "uxml", "html", "ess", "css",
		"json", "po", "csv", "tsv", "zip", "pck", "md", "txt",
	};

	private static readonly string[] s_previewLocaleKeys =
	[
		"role.player",
		"gender.male",
		"gender.female",
		"gender.futanari",
		"gender.genderless",
		"rule.monster_default_gender",
		"ui.start_duel",
		"duel.welcome",
	];

	private readonly EgoDockSpace _dock;
	private readonly EgoDockNode _centerTabsNode;
	private readonly EgoDesignerDocument _designerDoc = new();
	private readonly EgoDesignerView _designerView;
	private readonly EgoLiveDevTools _devTools = new();

	private BackendBridge? _bridge;
	private string _projectRoot = "";
	private string _projectTitle = "EgoPro 启动器与外部工程工作台";
	private string _resolutionSource = "godot_project";
	private bool _hotReloadEnabled = true;
	private int _hotReloadCount;
	private string _activeLocale = "zh-CN";
	private string _playerGender = "male";
	private string _statusMessage = "EgoProMaker Studio 就绪 · scripts/ data/ localization/(.zip) package/(.pck) mods/ · F5 热载 · F12 DevTools";

	private string _filterBucket = "all";
	private readonly List<FileEntry> _files = [];
	private int _scriptsCount;
	private int _dataCount;
	private int _locCount;
	private int _locZipCount;
	private int _locEntriesCount;
	private int _packageCount;
	private int _modsCount;

	private string _currentFilePath = "";
	private string _currentRelPath = "";
	private string[] _currentFileLines = Array.Empty<string>();
	private EgoUmlDiagram _cachedUml = new();

	private bool _showDeployModal;
	private bool _showNewProjectModal;
	private string _deploySummary = "所有 scripts/、data/、localization/（含 .zip）、package/（.pck）与 mods/ 按开放目录规范发布，严格零科乐美素材且仅供学习与免费游玩。";
	private string _newProjectSummary = "一键按类 RPG Maker 标准创建外部独立游戏工程（scripts/ + data/ + localization/ 含中英日示例 + package/ + mods/ + egopro.project.json）。";

	public EgoProMakerUiHost()
	{
		_designerDoc.Blueprint.Name = "DuelHudDraft";
		var row = _designerDoc.AddFromPalette("row");
		_designerDoc.SetSelectedStyle("chamfer", "0 12 0 0");
		_designerDoc.AddFromPalette("span", "星芒决斗 HUD");
		_designerDoc.AddFromPalette("progress");
		_designerDoc.AddFromPalette("button", "发动效果", onClick: "triggerEffect");
		_designerDoc.SelectNode(row);

		_designerView = new EgoDesignerView(_designerDoc);
		_designerView.OnExportRequested = ExportDesignerCode;

		var leftPane = EgoDockNode.CreateTabs(new EgoDockPane("files", "工程目录 (5区)", canClose: false));
		_centerTabsNode = EgoDockNode.CreateTabs(
			new EgoDockPane("database", "数据库与规则 (RPGMaker)", canClose: false),
			new EgoDockPane("viewer", "脚本 / 数据 / ZIP 预览", canClose: false),
			new EgoDockPane("designer", "可视化拼 UI (Designer)", canClose: false),
			new EgoDockPane("uml", "实时 UML 画布", canClose: false));

		_dock = new EgoDockSpace(EgoDockNode.Split(EgoDockNodeKind.SplitHorizontal, 0.25f, leftPane, _centerTabsNode));
	}

	public override void _Ready()
	{
		if (!Engine.IsEditorHint())
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge is not null)
				_bridge.SystemEventEmitted += OnBridgeSystemEvent;
		}

		SyncWorkspace();
		RenderCallback = ui =>
		{
			_devTools.Profiler.BeginSample();
			RenderMakerStudio(ui);
			_devTools.RenderOverlay(ui, ui);
			_devTools.Profiler.EndSample(ui);
		};
		base._Ready();
	}

	public override void _ExitTree()
	{
		if (_bridge is not null)
		{
			_bridge.SystemEventEmitted -= OnBridgeSystemEvent;
			_bridge = null;
		}
		base._ExitTree();
	}

	public override void _Input(InputEvent @event)
	{
		if (Engine.IsEditorHint()) return;
		if (@event is InputEventKey key && key.Pressed && !key.Echo)
		{
			if (key.Keycode == Key.F12)
			{
				_devTools.IsOpen = !_devTools.IsOpen;
				return;
			}
			if (key.Keycode == Key.F5)
			{
				TriggerManualHotReload();
				return;
			}
		}
		base._Input(@event);
	}

	/// <summary>
	/// 供场景脚本或验证工具切换中部工作区页签（<c>database</c> / <c>viewer</c> / <c>designer</c> / <c>uml</c>）。
	/// </summary>
	public void select_center_tab(string paneId)
	{
		for (int i = 0; i < _centerTabsNode.Tabs.Count; i++)
		{
			if (_centerTabsNode.Tabs[i].Id.Equals(paneId, StringComparison.OrdinalIgnoreCase))
			{
				_centerTabsNode.ActiveTabIndex = i;
				break;
			}
		}
	}

	private void OnBridgeSystemEvent(string eventType, Godot.Collections.Dictionary payload)
	{
		if (eventType == "project_hot_reloaded")
		{
			bool ok = payload.ContainsKey("success") && payload["success"].AsBool();
			int count = payload.ContainsKey("reload_count") ? payload["reload_count"].AsInt32() : _hotReloadCount;
			_hotReloadCount = count;
			RefreshWorkspaceStats();
			RefreshFiles(keepStatus: true);
			if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
				ReloadCurrentFileLines();

			_statusMessage = ok
				? $"✦ 热重载 #{count} 成功：脚本 {_scriptsCount} · 数据 {_dataCount} · 本地化 {_locCount}({_locZipCount} zip) · 包 {_packageCount} · Mod {_modsCount}"
				: $"热重载失败（已安全回滚旧脚本）：{(payload.ContainsKey("error") ? payload["error"].AsString() : "")}";
		}
		else if (eventType == "locale_changed")
		{
			if (payload.ContainsKey("locale"))
				_activeLocale = payload["locale"].AsString();
			_statusMessage = $"✦ 活跃本地化语言已切换为：{_activeLocale}";
		}
		else if (eventType == "player_profile_changed")
		{
			if (payload.ContainsKey("player_gender"))
				_playerGender = payload["player_gender"].AsString();
		}
		else if (eventType == "external_data_changed" || eventType == "external_data_error")
		{
			RefreshWorkspaceStats();
			_statusMessage = payload.ContainsKey("message") ? payload["message"].AsString() : "外部素材挂载状态已更新";
		}
	}

	private void RenderMakerStudio(EgoUi ui)
	{
		using (ui.Column("maker_root").WidthPct(100f).HeightPct(100f).Bg(EgoColor.FromHex("#0D121C")))
		{
			RenderTopToolbar(ui);
			_dock.Render(ui, "maker_dock", RenderDockPane);

			// Bottom Status Bar
			using (ui.Row("maker_status").Height(28f).Shrink(0f).Pad(4f, 12f).Gap(10f).Align(EgoAlign.Center)
				.Bg(EgoColor.FromHex("#131B2A")).Border(1f, EgoColor.FromHex("#24334F")))
			{
				ui.Label("st", _statusMessage).FontSize(12f).Color(EgoColor.FromHex("#B8C9E8")).Grow(1f);
				ui.Label("meta", $"热载:{(_hotReloadEnabled ? "ON" : "OFF")} (#{_hotReloadCount}) · 语言:{_activeLocale} · {_projectRoot}")
					.FontSize(12f).Color(EgoColor.FromHex("#7B91B8")).Shrink(0f);
			}
		}

		if (_showNewProjectModal)
			RenderNewProjectModal(ui);
		if (_showDeployModal)
			RenderDeployModal(ui);
	}

	private void RenderTopToolbar(EgoUi ui)
	{
		using (ui.Row("maker_bar").Height(48f).Shrink(0f).Pad(6f, 12f).Gap(7f).Align(EgoAlign.Center)
			.Bg(EgoColor.FromHex("#162033")).Border(1f, EgoColor.FromHex("#2F4368")))
		{
			ui.Label("maker_brand", $"✦ EgoProMaker · {_projectTitle}")
				.Bold().FontSize(16f).Color(EgoColor.FromHex("#F2CA6B")).Shrink(0f);

			if (ui.Button("new_proj", "+ 新建外部工程")
				.Bg(EgoColor.FromHex("#294269")).Border(1f, EgoColor.FromHex("#4EA8DE")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
			{
				_showNewProjectModal = !_showNewProjectModal;
				_showDeployModal = false;
			}

			EgoColor hrBg = _hotReloadEnabled ? EgoColor.FromHex("#1D5C48") : EgoColor.FromHex("#3A3F4D");
			EgoColor hrBd = _hotReloadEnabled ? EgoColor.FromHex("#3CD099") : EgoColor.FromHex("#6B768C");
			if (ui.Button("toggle_hr", _hotReloadEnabled ? "热重载: ON" : "热重载: OFF")
				.Bg(hrBg).Border(1f, hrBd).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
			{
				_hotReloadEnabled = !_hotReloadEnabled;
				_bridge?.set_hot_reload_enabled(_hotReloadEnabled);
				_statusMessage = _hotReloadEnabled ? "已开启自动热重载监听（scripts/ data/ localization/ package/ mods/）" : "已暂停自动热重载（仍可按 F5 手动热载）";
			}

			if (ui.Button("reload_now", "立即热载 (F5)")
				.Bg(EgoColor.FromHex("#273957")).Border(1f, EgoColor.FromHex("#5A7BB0")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
				TriggerManualHotReload();

			if (ui.Button("refresh", "刷新目录")
				.Bg(EgoColor.FromHex("#222F47")).Border(1f, EgoColor.FromHex("#445D88")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
			{
				RefreshWorkspaceStats();
				RefreshFiles();
			}

			if (ui.Button("playtest", "▶ 试玩决斗")
				.Bg(EgoColor.FromHex("#2563EB")).Border(1f, EgoColor.FromHex("#7CB0FF")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
				LaunchPlaytest();

			if (ui.Button("deploy", "开放绿包发布")
				.Bg(EgoColor.FromHex("#1E7F74")).Border(1f, EgoColor.FromHex("#52D6C5")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
			{
				_showDeployModal = !_showDeployModal;
				_showNewProjectModal = false;
			}

			ui.Div("sp").Grow(1f).Dispose();

			if (ui.Button("locale_cycle", $"语言: {_activeLocale}")
				.Bg(EgoColor.FromHex("#342A54")).Border(1f, EgoColor.FromHex("#8F7AE6")).FontSize(13f).Pad(6f).Shrink(0f).Clicked())
				CycleLocale();

			if (ui.Button("devtools", _devTools.IsOpen ? "关 DevTools" : "DevTools (F12)")
				.Bg(EgoColor.FromHex("#222F47")).Border(1f, EgoColor.FromHex("#4A638E")).FontSize(12f).Pad(6f).Shrink(0f).Clicked())
				_devTools.IsOpen = !_devTools.IsOpen;
		}
	}

	private void RenderDockPane(EgoUi ui, string paneId)
	{
		switch (paneId)
		{
			case "files": RenderFileBrowser(ui); break;
			case "database": RenderDatabasePane(ui); break;
			case "viewer": RenderFileViewer(ui); break;
			case "designer": _designerView.Render(ui); break;
			case "uml": EgoUmlDiagramEngine.Render(ui, "maker_uml", _cachedUml); break;
		}
	}

	private void RenderFileBrowser(EgoUi ui)
	{
		using (ui.Column("fb_root").WidthPct(100f).HeightPct(100f).Gap(6f).Pad(6f))
		{
			// 5-Folder Partition Filter Tabs
			using (ui.Row("bucket_filters").Wrap().Gap(4f).Shrink(0f))
			{
				RenderBucketTab(ui, "all", $"全部({_files.Count})");
				RenderBucketTab(ui, "scripts", $"scripts({_scriptsCount})");
				RenderBucketTab(ui, "data", $"data({_dataCount})");
				RenderBucketTab(ui, "localization", $"localization({_locCount})");
				RenderBucketTab(ui, "package", $"package({_packageCount})");
				RenderBucketTab(ui, "mods", $"mods({_modsCount})");
			}

			// RPG Maker Quick-Create Actions
			using (ui.Row("quick_create").Wrap().Gap(4f).Shrink(0f))
			{
				if (ui.Button("qc_erk", "+ 脚本").Bg(EgoColor.FromHex("#223B5C")).Border(1f, EgoColor.FromHex("#4EA8DE")).FontSize(12f).Pad(5f).Clicked())
					QuickCreateStarterScript();
				if (ui.Button("qc_data", "+ 数据").Bg(EgoColor.FromHex("#2B3B2B")).Border(1f, EgoColor.FromHex("#65B86A")).FontSize(12f).Pad(5f).Clicked())
					QuickCreateStarterData();
				if (ui.Button("qc_loc", "+ 中英日翻译").Bg(EgoColor.FromHex("#3B2B54")).Border(1f, EgoColor.FromHex("#9D7CE8")).FontSize(12f).Pad(5f).Clicked())
					QuickCreateStarterLocalization();
				if (ui.Button("qc_mod", "+ 模组").Bg(EgoColor.FromHex("#4A3520")).Border(1f, EgoColor.FromHex("#E9A84C")).FontSize(12f).Pad(5f).Clicked())
					QuickCreateSampleMod();
			}

			var filtered = _filterBucket == "all"
				? _files
				: _files.Where(f => f.Bucket.Equals(_filterBucket, StringComparison.OrdinalIgnoreCase)).ToList();

			if (filtered.Count == 0)
			{
				using (ui.Column("empty_hint").Pad(10f).Gap(6f).Bg(EgoColor.FromHex("#141D2E")).Border(1f, EgoColor.FromHex("#283956")).Radius(6f))
				{
					ui.Label("eh1", $"当前分类 [{_filterBucket}] 暂无文件").Bold().FontSize(13f).Color(EgoColor.FromHex("#D6E2F5"));
					ui.Label("eh2", "点击上方「+ 新建外部工程」或「+ 脚本 / + 数据 / + 中英日翻译 / + 模组」即可一键生成。").FontSize(12f).Color(EgoColor.FromHex("#8FA4C7"));
				}
				return;
			}

			EgoVirtualList.Render(ui, "file_vlist", filtered.Count, 30f, 640f, (filtered, this), static (u, idx, st) =>
			{
				var item = st.filtered[idx];
				string tag = item.Bucket switch
				{
					"scripts" => "[SCR]",
					"data" => "[DAT]",
					"localization" => item.Ext.Equals("zip", StringComparison.OrdinalIgnoreCase) ? "[ZIP]" : "[LOC]",
					"package" => "[PCK]",
					"mods" => "[MOD]",
					_ => "[OLD]",
				};
				var btn = u.Button("f", $"{tag} {item.RelPath}").FontSize(12f).Pad(4f).Grow(1f);
				if (string.Equals(st.Item2._currentFilePath, item.FullPath, StringComparison.OrdinalIgnoreCase))
					btn.Bg(EgoColor.FromHex("#265380")).Border(1f, EgoColor.FromHex("#67C1F5"));
				if (btn.Clicked())
					st.Item2.OpenFile(item);
			});
		}
	}

	private void RenderBucketTab(EgoUi ui, string bucket, string label)
	{
		bool active = _filterBucket == bucket;
		var btn = ui.Button("bk_" + bucket, label).FontSize(12f).Pad(5f);
		if (active)
			btn.Bg(EgoColor.FromHex("#2D6EA8")).Border(1f, EgoColor.FromHex("#74C7FF"));
		else
			btn.Bg(EgoColor.FromHex("#1A2438")).Border(1f, EgoColor.FromHex("#314466"));
		if (btn.Clicked())
			_filterBucket = bucket;
	}

	private void RenderDatabasePane(EgoUi ui)
	{
		using (ui.Scroll("db_scroll").WidthPct(100f).HeightPct(100f).Pad(12f))
		using (ui.Column("db_col").WidthPct(100f).Gap(12f))
		{
			// Card 1: 5-Folder External Architecture Overview
			using (ui.Column("db_arch").Pad(12f).Gap(8f)
				.Bg(EgoColor.FromHex("#151F30")).Border(1f, EgoColor.FromHex("#2F456B")).Radius(8f))
			{
				ui.Label("arch_t", "◆ 类 RPG Maker 外部工程目录规范与热重载总览")
					.Bold().FontSize(15f).Color(EgoColor.FromHex("#F2CA6B"));
				using (ui.Row("arch_pills").Wrap().Gap(8f))
				{
					RenderStatPill(ui, "p_scr", "scripts/", $"EraScript 脚本 ({_scriptsCount})", "#204266", "#5CB8FF");
					RenderStatPill(ui, "p_dat", "data/", $"游戏数据 ({_dataCount})", "#204A38", "#4CD99B");
					RenderStatPill(ui, "p_loc", "localization/", $"本地化 {_locCount} 源 / {_locZipCount} zip ({_locEntriesCount} 词条)", "#3B2860", "#B08CFF");
					RenderStatPill(ui, "p_pck", "package/", $"资源包 .pck ({_packageCount})", "#4C3522", "#F2AE52");
					RenderStatPill(ui, "p_mod", "mods/", $"开放模组 ({_modsCount})", "#4A273B", "#F279A6");
				}
				ui.Label("arch_sub", $"当前工作区来源：{_resolutionSource} · 保存 scripts/ data/ localization/(含 .zip) mods/ 后自动防抖热载（热载计数 #{_hotReloadCount}），失败自动回滚不中断游玩。")
					.FontSize(12f).Color(EgoColor.FromHex("#9CB1D4"));
			}

			// Card 2: Player Identity & 4-Gender + Monster Gender Override Database
			using (ui.Column("db_gender").Pad(12f).Gap(8f)
				.Bg(EgoColor.FromHex("#151F30")).Border(1f, EgoColor.FromHex("#2F456B")).Radius(8f))
			{
				ui.Label("gen_t", "◆ 角色数据库 · 玩家身份与统一四性别规范")
					.Bold().FontSize(15f).Color(EgoColor.FromHex("#74C7FF"));
				ui.Label("gen_rule", "铁律：玩家永远是独立「玩家」（非任何固定 NPC）；统一支持四性别：男性 / 女性 / 扶她 / 无性别；默认全部怪兽均为「无性别」。")
					.FontSize(13f).Color(EgoColor.FromHex("#D6E4F8"));

				using (ui.Row("player_gen_row").Wrap().Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("pg_lbl", "当前玩家性别：").Bold().FontSize(13f).Color(EgoColor.FromHex("#F2CA6B"));
					foreach (EraGender g in EraGenderRules.AllGenders)
					{
						string key = g.ToKey();
						bool sel = _playerGender.Equals(key, StringComparison.OrdinalIgnoreCase);
						var b = ui.Button("pg_" + key, $"{g.ToDisplayName()} ({key})").FontSize(12f).Pad(6f);
						if (sel) b.Bg(EgoColor.FromHex("#2A6CA8")).Border(1f, EgoColor.FromHex("#79CEFF"));
						else b.Bg(EgoColor.FromHex("#1D2940")).Border(1f, EgoColor.FromHex("#394E73"));
						if (b.Clicked())
						{
							_playerGender = key;
							_bridge?.set_player_gender(key);
							_statusMessage = $"玩家性别已设为：{g.ToDisplayName()} ({key})";
						}
					}
				}

				IReadOnlyDictionary<int, EraGender> overrides = _bridge?.Service?.MonsterGenders.SnapshotOverrides()
					?? new Dictionary<int, EraGender>();
				using (ui.Row("mg_hdr").Wrap().Gap(8f).Align(EgoAlign.Center))
				{
					ui.Label("mg_lbl", $"data/monster_genders.json 怪兽覆写表（当前 {overrides.Count} 条，未列出均默认「无性别」）：")
						.FontSize(13f).Color(EgoColor.FromHex("#C5D6F0"));
					if (ui.Button("mg_add_sample", "+ 写入示例覆写 (90000101 -> 女性)")
						.Bg(EgoColor.FromHex("#244E3D")).Border(1f, EgoColor.FromHex("#4ED49E")).FontSize(12f).Pad(5f).Clicked())
						WriteSampleMonsterGenderOverride(90000101, EraGender.Female);
					if (ui.Button("mg_reset_all", "清空覆写（全怪兽默认无性别）")
						.Bg(EgoColor.FromHex("#4B2A32")).Border(1f, EgoColor.FromHex("#DE6B83")).FontSize(12f).Pad(5f).Clicked())
						ResetMonsterGenderOverrides();
				}

				if (overrides.Count > 0)
				{
					using (ui.Row("mg_list").Wrap().Gap(6f))
					{
						foreach (KeyValuePair<int, EraGender> kv in overrides.OrderBy(static k => k.Key).Take(12))
						{
							using (ui.Row($"mgo_{kv.Key}").Pad(4f, 8f).Bg(EgoColor.FromHex("#1D2A42")).Border(1f, EgoColor.FromHex("#3B5580")).Radius(4f))
								ui.Label("t", $"#{kv.Key} -> {kv.Value.ToDisplayName()} ({kv.Value.ToKey()})").FontSize(12f).Color(EgoColor.FromHex("#E6EFFC"));
						}
					}
				}
			}

			// Card 3: Localization & .zip Language Pack Manager
			using (ui.Column("db_loc").Pad(12f).Gap(8f)
				.Bg(EgoColor.FromHex("#151F30")).Border(1f, EgoColor.FromHex("#4B3A7A")).Radius(8f))
			{
				ui.Label("loc_t", "◆ 本地化中心（localization/ · 支持英语 en-US / 日语 ja-JP / 多语种 CSV / PO / ParaTranz JSON 与 .zip 免解压语言包）")
					.Bold().FontSize(15f).Color(EgoColor.FromHex("#C8A8FF"));

				IReadOnlyList<string> locales = _bridge?.Service?.Localization.GetAvailableLocales()
					?? ["zh-CN", "en-US", "ja-JP"];
				using (ui.Row("loc_switch").Wrap().Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("ls_lbl", "切换预览语种：").Bold().FontSize(13f).Color(EgoColor.FromHex("#F2CA6B"));
					foreach (string loc in locales)
					{
						bool sel = _activeLocale.Equals(loc, StringComparison.OrdinalIgnoreCase);
						var lb = ui.Button("loc_" + loc, loc).FontSize(12f).Pad(6f);
						if (sel) lb.Bg(EgoColor.FromHex("#5B3EA8")).Border(1f, EgoColor.FromHex("#C8A8FF"));
						else lb.Bg(EgoColor.FromHex("#1D2640")).Border(1f, EgoColor.FromHex("#3F4D75"));
						if (lb.Clicked())
						{
							_activeLocale = _bridge is not null ? _bridge.set_locale(loc) : loc;
							_statusMessage = $"当前本地化语言已切换为：{_activeLocale}";
						}
					}

					if (ui.Button("pack_cur_zip", $"打包 {_activeLocale} 为 .zip")
						.Bg(EgoColor.FromHex("#2E5C4E")).Border(1f, EgoColor.FromHex("#5AE0B6")).FontSize(12f).Pad(6f).Clicked())
						ExportLocalizationZip(_activeLocale);

					if (ui.Button("pack_all_zip", "打包全语种 .zip")
						.Bg(EgoColor.FromHex("#294B6B")).Border(1f, EgoColor.FromHex("#65B8FF")).FontSize(12f).Pad(6f).Clicked())
						ExportLocalizationZip("all");
				}

				// Loaded sources (loose + .zip)
				LocalizationSnapshot locSnap = _bridge?.Service?.Localization.Snapshot ?? LocalizationSnapshot.Empty;
				if (locSnap.Sources.Count > 0)
				{
					using (ui.Row("loc_srcs").Wrap().Gap(6f))
					{
						foreach (LocalizationSourceInfo src in locSnap.Sources.Take(10))
						{
							string badge = src.Kind == "zip" ? "ZIP" : src.Kind.ToUpperInvariant();
							string locJoin = src.Locales.Count > 0 ? string.Join(",", src.Locales) : "-";
							using (ui.Row("ls_" + src.DisplayPath).Pad(4f, 8f)
								.Bg(src.Kind == "zip" ? EgoColor.FromHex("#2F234F") : EgoColor.FromHex("#1C283E"))
								.Border(1f, src.Kind == "zip" ? EgoColor.FromHex("#A78BFA") : EgoColor.FromHex("#3A5078")).Radius(4f))
							{
								ui.Label("t", $"[{badge}] {src.DisplayPath} ({locJoin} · {src.EntryCount}条)")
									.FontSize(12f).Color(EgoColor.FromHex("#E6ECFA"));
							}
						}
					}
				}
				else
				{
					ui.Label("loc_empty", "尚未在 localization/ 检测到翻译文件，点击左侧「+ 中英日翻译」可立即生成中/英/日三语标准示例。")
						.FontSize(12f).Color(EgoColor.FromHex("#9CB1D4"));
				}

				// Live Translation Preview Matrix
				using (ui.Column("loc_preview").Pad(8f).Gap(4f).Bg(EgoColor.FromHex("#101724")).Border(1f, EgoColor.FromHex("#273754")).Radius(6f))
				{
					ui.Label("lp_hdr", $"实时翻译预览（当前语种：{_activeLocale} · EraScript 用法：${{tr(\"key\", \"默认\")}}）")
						.Bold().FontSize(12f).Color(EgoColor.FromHex("#A5C2ED"));
					foreach (string key in s_previewLocaleKeys)
					{
						string val = _bridge?.Service?.Translate(key, "(未定义，使用回退)") ?? key;
						using (ui.Row("lpr_" + key).Gap(8f))
						{
							ui.Label("k", key).Width(210f).FontSize(12f).Color(EgoColor.FromHex("#7FA0D1")).Shrink(0f);
							ui.Label("v", val).FontSize(12f).Color(EgoColor.FromHex("#EAF2FF")).Grow(1f);
						}
					}
				}
			}

			// Card 4: Package (.pck), Mods, BYOD MDPro3/YGOPro Mount & Compliance Notice
			using (ui.Column("db_pkg_mod").Pad(12f).Gap(8f)
				.Bg(EgoColor.FromHex("#151F30")).Border(1f, EgoColor.FromHex("#2F456B")).Radius(8f))
			{
				ui.Label("pm_t", "◆ BYOD 外部素材（MDPro3 / YGOPro / .ypk）· 资源包（package/*.pck）· 模组（mods/）")
					.Bold().FontSize(15f).Color(EgoColor.FromHex("#F2AE52"));

				DuelBackendService? liveSvc = _bridge?.Service;
				bool hasExt = liveSvc?.Mount.HasExternalData ?? false;
				string extDesc = hasExt
					? $"BYOD 已挂载：{liveSvc!.Mount.DetectedClientKind} · {liveSvc.Mount.MountedRoot}（共 {liveSvc.NamedCards.GetAllCards().Count} 张卡 · 扩展包 {liveSvc.Mount.ScriptArchives.Count} · 卡图目录 {liveSvc.Mount.ArtDirectories.Count}）"
					: "BYOD 未挂载：当前使用内置 100% 原创星光卡包（点击下方可选择本机 MDPro3 / YGOPro 目录或导入 .ypk，自动保存至 saves/launcher_settings.json）";
				ui.Label("pm_ext", extDesc).FontSize(13f).Color(hasExt ? EgoColor.FromHex("#79E6B8") : EgoColor.FromHex("#D6E4F8"));

				using (ui.Row("pm_ext_btns").Wrap().Gap(6f))
				{
					if (ui.Button("mk_pick_ext", "选择 MDPro3 / YGOPro 目录...")
						.Bg(EgoColor.FromHex("#1D4E89")).Border(1f, EgoColor.FromHex("#74C7FF")).FontSize(12f).Pad(6f).Clicked())
						_bridge?.pick_external_data_folder_async();
					if (ui.Button("mk_pick_ypk", "导入 .ypk / .zip 卡包...")
						.Bg(EgoColor.FromHex("#1D5C54")).Border(1f, EgoColor.FromHex("#5AE0C8")).FontSize(12f).Pad(6f).Clicked())
						_bridge?.pick_external_archive_file_async();
					if (hasExt && ui.Button("mk_clear_ext", "恢复内置原创")
						.Bg(EgoColor.FromHex("#4B2A32")).Border(1f, EgoColor.FromHex("#E07A8C")).FontSize(12f).Pad(6f).Clicked())
						_bridge?.clear_external_data_root();
				}

				int mountedPck = _bridge?.MountedPackages.Count ?? 0;
				ui.Label("pm_pck", $"package/ 发现 .pck 资源包：{_packageCount} 个（运行时已挂载：{mountedPck} 个）；mods/ 发现模组目录：{_modsCount} 个。")
					.FontSize(12.5f).Color(EgoColor.FromHex("#C5D6F0"));
				ui.Label("pm_notice", EraGenderRules.LauncherComplianceNotice)
					.FontSize(12f).Color(EgoColor.FromHex("#A6C9B8"));
			}
		}
	}

	private static void RenderStatPill(EgoUi ui, string id, string folder, string desc, string bgHex, string borderHex)
	{
		using (ui.Column(id).Pad(6f, 10f).Gap(2f).Bg(EgoColor.FromHex(bgHex)).Border(1f, EgoColor.FromHex(borderHex)).Radius(6f))
		{
			ui.Label("f", folder).Bold().FontSize(13f).Color(EgoColor.FromHex(borderHex));
			ui.Label("d", desc).FontSize(12f).Color(EgoColor.FromHex("#EDF4FF"));
		}
	}

	private void RenderFileViewer(EgoUi ui)
	{
		using (ui.Column("fv_root").WidthPct(100f).HeightPct(100f).Gap(6f).Pad(8f))
		{
			using (ui.Row("fv_hdr").Gap(8f).Align(EgoAlign.Center).Shrink(0f))
			{
				ui.Label("cur_file", string.IsNullOrEmpty(_currentRelPath)
						? "点击左侧任意 scripts/ data/ localization/(.zip) package/ mods/ 文件查看内容"
						: $"◆ {_currentRelPath} ({_currentFileLines.Length} 行)")
					.Bold().FontSize(14f).Color(EgoColor.FromHex("#F2CA6B")).Grow(1f);

				if (!string.IsNullOrEmpty(_currentFilePath) &&
					ui.Button("fv_reload", "重新读取 & 热载 (F5)")
						.Bg(EgoColor.FromHex("#244266")).Border(1f, EgoColor.FromHex("#5CB8FF")).FontSize(12f).Pad(5f).Shrink(0f).Clicked())
				{
					ReloadCurrentFileLines();
					TriggerManualHotReload();
				}
			}

			EgoVirtualList.Render(ui, "code_view_vlist", _currentFileLines.Length, 20f, 640f, _currentFileLines, static (u, idx, lines) =>
			{
				u.Label("ln", $"{idx + 1,4} | ").Width(54f).FontSize(13f).Color(EgoColor.FromHex("#6F85AD")).Shrink(0f);
				u.Label("txt", lines[idx]).FontSize(13f).Color(EgoColor.FromHex("#E6EEFC")).Grow(1f);
			});
		}
	}

	private void RenderNewProjectModal(EgoUi ui)
	{
		float vpW = ui.Input.ViewportSize.X;
		string suggestedDir = Path.Combine(_projectRoot, "dist", "SampleExternalGame");
		using (ui.Column("new_proj_modal")
			.Position(EgoPosition.Fixed).Inset(100f, (vpW - 560f) * 0.5f).Width(560f).Pad(18f).Gap(10f).ZIndex(96)
			.Bg(EgoColor.FromRgba(16, 24, 40, 250)).Border(1.5f, EgoColor.FromHex("#4EA8DE")).Radius(10f).Shadow(0f, 14f, 30f).CapturePointer())
		{
			ui.Label("np_hdr", "✦ 新建外部 EgoPro 游戏工程（类 RPG Maker 脚手架）").Bold().FontSize(17f).Color(EgoColor.FromHex("#F2CA6B"));
			ui.Label("np_desc", _newProjectSummary).FontSize(13f).Color(EgoColor.FromHex("#D6E4F8"));
			ui.Label("np_dir", $"目标工程目录：{suggestedDir}").FontSize(12f).Color(EgoColor.FromHex("#8FA9D4"));
			ui.Label("np_tree", "将自动创建：scripts/ (EraScript) · data/ (monster_genders.json) · localization/ (中/英/日示例) · package/ (.pck) · mods/ · egopro.project.json")
				.FontSize(12f).Color(EgoColor.FromHex("#79D4B0"));
			using (ui.Row("np_btns").Gap(8f).Justify(EgoJustify.End))
			{
				if (ui.Button("run_np", "一键生成并切换到该外部工程")
					.Bg(EgoColor.FromHex("#2563EB")).Border(1f, EgoColor.FromHex("#7CB0FF")).FontSize(13f).Pad(8f).Clicked())
				{
					if (_bridge is not null)
					{
						Godot.Collections.Dictionary res = _bridge.create_external_project(suggestedDir, "我的外部 EraScript 工程", "Creator", switchToProject: true);
						bool ok = res.ContainsKey("success") && res["success"].AsBool();
						_newProjectSummary = ok ? $"已创建并加载外部工程：{suggestedDir}" : $"创建失败：{(res.ContainsKey("message") ? res["message"].AsString() : "")}";
						if (ok)
						{
							SyncWorkspace();
							_showNewProjectModal = false;
						}
					}
					else
					{
						EgoProWorkspaceLocator.CreateExternalProjectScaffold(suggestedDir, "我的外部 EraScript 工程", "Creator");
						_projectRoot = suggestedDir;
						RefreshFiles();
						_showNewProjectModal = false;
					}
				}
				if (ui.Button("close_np", "关闭").Bg(EgoColor.FromHex("#26344E")).Border(1f, EgoColor.FromHex("#4E658C")).FontSize(13f).Pad(8f).Clicked())
					_showNewProjectModal = false;
			}
		}
	}

	private void RenderDeployModal(EgoUi ui)
	{
		float vpW = ui.Input.ViewportSize.X;
		using (ui.Column("deploy_modal")
			.Position(EgoPosition.Fixed).Inset(100f, (vpW - 560f) * 0.5f).Width(560f).Pad(18f).Gap(10f).ZIndex(95)
			.Bg(EgoColor.FromRgba(16, 24, 40, 250)).Border(1.5f, EgoColor.FromHex("#2A9D8F")).Radius(10f).Shadow(0f, 14f, 30f).CapturePointer())
		{
			ui.Label("dep_hdr", "◆ Emuera / RPGMaker 开放绿包发布（5 目录外置规范）").Bold().FontSize(17f).Color(EgoColor.FromHex("#F2CA6B"));
			ui.Label("dep_desc", _deploySummary).FontSize(13f).Color(EgoColor.FromHex("#D6E4F8"));
			ui.Label("dep_note", "自动打包 scripts/ · data/ · localization/(含 .zip) · package/(.pck) · mods/，自动过滤 cards.cdb / .ypk / pics/，附带非商业学习声明。").FontSize(12f).Color(EgoColor.FromHex("#8FA9D4"));
			using (ui.Row("dep_btns").Gap(8f).Justify(EgoJustify.End))
			{
				if (ui.Button("run_dep", "立即导出到 dist/EgoPro_Release")
					.Bg(EgoColor.FromHex("#1E7F74")).Border(1f, EgoColor.FromHex("#52D6C5")).FontSize(13f).Pad(8f).Clicked())
				{
					string outDir = Path.Combine(_projectRoot, "dist", "EgoPro_Release");
					var res = GameDeployService.DeployGame(new DeployGameOptions(
						SourceProjectRoot: _projectRoot,
						OutputDirectory: outDir,
						GameTitle: _projectTitle,
						Version: "0.2.0",
						Author: "Creator",
						ExecutableBaseName: "EgoPro",
						IncludeModsFolder: true,
						IncludeByodPlaceholder: true));
					_deploySummary = res.Summary;
					_statusMessage = res.Summary;
				}
				if (ui.Button("close_dep", "关闭").Bg(EgoColor.FromHex("#26344E")).Border(1f, EgoColor.FromHex("#4E658C")).FontSize(13f).Pad(8f).Clicked())
					_showDeployModal = false;
			}
		}
	}

	private void SyncWorkspace()
	{
		if (_bridge?.Workspace is not null)
		{
			EgoProWorkspaceLocator ws = _bridge.Workspace;
			_projectRoot = ws.GameRoot;
			_projectTitle = ws.Manifest.Title;
			_resolutionSource = ws.ResolutionSource;
			RefreshWorkspaceStats();
		}
		else
		{
			_projectRoot = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
			EgoProProjectManifest manifest = EgoProWorkspaceLocator.LoadManifestOrDefault(_projectRoot);
			_projectTitle = manifest.Title;
			_resolutionSource = "editor_preview";
		}

		RefreshFiles();
	}

	private void RefreshWorkspaceStats()
	{
		if (_bridge?.Service is null)
			return;
		DuelBackendService svc = _bridge.Service;
		_hotReloadEnabled = svc.IsHotReloadEnabled;
		_hotReloadCount = svc.HotReloadCount;
		_activeLocale = svc.ActiveLocale;
		_playerGender = svc.PlayerProfile.Gender.ToKey();
		_locCount = svc.Localization.LoadedSourceCount;
		_locZipCount = svc.Localization.ZipPackCount;
		_locEntriesCount = svc.Localization.TotalEntryCount;
	}

	private void RefreshFiles(bool keepStatus = false)
	{
		_files.Clear();
		_scriptsCount = 0;
		_dataCount = 0;
		_packageCount = 0;
		_modsCount = 0;
		int scannedLoc = 0;

		void ScanBucket(string bucket, string dirPath)
		{
			if (!Directory.Exists(dirPath)) return;
			foreach (string file in Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories))
			{
				string ext = Path.GetExtension(file).TrimStart('.');
				if (!s_supportedExts.Contains(ext)) continue;
				string rel = Path.GetRelativePath(_projectRoot, file).Replace('\\', '/');
				_files.Add(new FileEntry(file, rel, ext, bucket));
				switch (bucket)
				{
					case "scripts": _scriptsCount++; break;
					case "data": _dataCount++; break;
					case "localization": scannedLoc++; break;
					case "package": if (ext.Equals("pck", StringComparison.OrdinalIgnoreCase)) _packageCount++; break;
				}
			}
		}

		ScanBucket("scripts", Path.Combine(_projectRoot, "scripts"));
		ScanBucket("data", Path.Combine(_projectRoot, "data"));
		ScanBucket("localization", Path.Combine(_projectRoot, "localization"));
		ScanBucket("package", Path.Combine(_projectRoot, "package"));

		string modsDir = Path.Combine(_projectRoot, "mods");
		if (Directory.Exists(modsDir))
		{
			_modsCount = Directory.EnumerateDirectories(modsDir).Count();
			ScanBucket("mods", modsDir);
		}

		// 兼容旧版 content/ 工程文件
		ScanBucket("content", Path.Combine(_projectRoot, "content"));

		if (_bridge?.Service is null)
			_locCount = scannedLoc;
		else
			RefreshWorkspaceStats();

		_files.Sort((a, b) => string.Compare(a.RelPath, b.RelPath, StringComparison.OrdinalIgnoreCase));
		if (!keepStatus)
			_statusMessage = $"已扫描 {_files.Count} 个工程文件（scripts:{_scriptsCount} · data:{_dataCount} · localization:{_locCount} · pck:{_packageCount} · mods:{_modsCount}）";
	}

	private void OpenFile(FileEntry entry)
	{
		_currentFilePath = entry.FullPath;
		_currentRelPath = entry.RelPath;
		ReloadCurrentFileLines();
		select_center_tab("viewer");
		_statusMessage = $"已打开 {entry.RelPath}";
	}

	private void ReloadCurrentFileLines()
	{
		if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_currentFileLines = Array.Empty<string>();
			return;
		}

		string ext = Path.GetExtension(_currentFilePath).TrimStart('.');
		if (ext.Equals("zip", StringComparison.OrdinalIgnoreCase))
		{
			var lines = new List<string> { $"=== ZIP 本地化语言包清单：{_currentRelPath} ===" };
			try
			{
				using ZipArchive arc = ZipFile.OpenRead(_currentFilePath);
				lines.Add($"总条目数：{arc.Entries.Count}");
				lines.Add("");
				foreach (ZipArchiveEntry e in arc.Entries.OrderBy(static x => x.FullName, StringComparer.OrdinalIgnoreCase))
					lines.Add($"  - {e.FullName}  ({e.Length} bytes)");
			}
			catch (Exception ex)
			{
				lines.Add($"读取 ZIP 失败：{ex.Message}");
			}
			_currentFileLines = lines.ToArray();
			return;
		}

		if (ext.Equals("pck", StringComparison.OrdinalIgnoreCase))
		{
			long size = new FileInfo(_currentFilePath).Length;
			_currentFileLines =
			[
				$"=== Godot 资源包（package/.pck）：{_currentRelPath} ===",
				$"文件大小：{size:N0} bytes",
				"运行时由 BackendBridge 通过 ProjectSettings.LoadResourcePack 自动按字母顺序挂载。",
			];
			return;
		}

		string text = File.ReadAllText(_currentFilePath, Encoding.UTF8);
		_currentFileLines = text.Replace("\r\n", "\n").Split('\n');

		if (ext.Equals("puml", StringComparison.OrdinalIgnoreCase) || ext.Equals("uml", StringComparison.OrdinalIgnoreCase))
			_cachedUml = EgoUmlDiagramEngine.ParsePlantUml(text);
		else if (ext.Equals("erk", StringComparison.OrdinalIgnoreCase))
			_cachedUml = EgoUmlDiagramEngine.FromEraKojo(text, _currentRelPath);
		else if (ext.Equals("erc", StringComparison.OrdinalIgnoreCase))
			_cachedUml = EgoUmlDiagramEngine.FromEraConfig(text, _currentRelPath);
		else if (ext.Equals("egox", StringComparison.OrdinalIgnoreCase) || ext.Equals("uxml", StringComparison.OrdinalIgnoreCase) || ext.Equals("html", StringComparison.OrdinalIgnoreCase))
			_designerDoc.LoadFromEgox(text);
	}

	private void TriggerManualHotReload()
	{
		if (_bridge is null)
		{
			RefreshFiles();
			_statusMessage = "编辑器预览模式：已刷新目录列表。";
			return;
		}

		Godot.Collections.Dictionary res = _bridge.reload_external_project();
		bool ok = res.ContainsKey("success") && res["success"].AsBool();
		RefreshWorkspaceStats();
		RefreshFiles(keepStatus: true);
		if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
			ReloadCurrentFileLines();

		_statusMessage = ok
			? $"✦ 手动热载完成 (#{_hotReloadCount})：脚本 {_scriptsCount} · 数据 {_dataCount} · 本地化 {_locCount}({_locZipCount} zip) · 包 {_packageCount} · Mod {_modsCount}"
			: $"热载失败（已回滚旧脚本）：{(res.ContainsKey("error") ? res["error"].AsString() : "")}";
	}

	private void CycleLocale()
	{
		IReadOnlyList<string> locales = _bridge?.Service?.Localization.GetAvailableLocales()
			?? ["zh-CN", "en-US", "ja-JP"];
		int idx = 0;
		for (int i = 0; i < locales.Count; i++)
		{
			if (locales[i].Equals(_activeLocale, StringComparison.OrdinalIgnoreCase))
			{
				idx = (i + 1) % locales.Count;
				break;
			}
		}

		string next = locales[idx];
		_activeLocale = _bridge is not null ? _bridge.set_locale(next) : next;
		_statusMessage = $"当前本地化语言已切换为：{_activeLocale}";
	}

	private void ExportLocalizationZip(string locale)
	{
		string locDir = Path.Combine(_projectRoot, "localization");
		string outZip = Path.Combine(locDir, $"{(locale == "all" ? "all-locales" : ExternalLocalizationManager.NormalizeLocale(locale))}-pack.zip");
		(bool ok, _, _, string msg) = ExternalLocalizationManager.ExportLocaleToZip(locDir, locale, outZip);
		_statusMessage = ok ? $"✦ {msg}" : msg;
		if (ok)
			TriggerManualHotReload();
	}

	private void WriteSampleMonsterGenderOverride(int cardCode, EraGender gender)
	{
		string dataDir = Path.Combine(_projectRoot, "data");
		Directory.CreateDirectory(dataDir);
		string path = Path.Combine(dataDir, "monster_genders.json");

		var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (File.Exists(path))
		{
			try
			{
				using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
				if (doc.RootElement.TryGetProperty("overrides", out JsonElement ov) && ov.ValueKind == JsonValueKind.Object)
				{
					foreach (JsonProperty p in ov.EnumerateObject())
					{
						if (p.Value.ValueKind == JsonValueKind.String)
							overrides[p.Name] = p.Value.GetString() ?? "genderless";
					}
				}
			}
			catch
			{
			}
		}

		overrides[cardCode.ToString()] = gender.ToKey();
		string json = JsonSerializer.Serialize(new Dictionary<string, object?>
		{
			["default_monster_gender"] = "genderless",
			["supported_genders"] = new[] { "male", "female", "futanari", "genderless" },
			["overrides"] = overrides,
		}, new JsonSerializerOptions { WriteIndented = true });
		File.WriteAllText(path, json, Encoding.UTF8);
		_statusMessage = $"已更新 data/monster_genders.json (#{cardCode} -> {gender.ToDisplayName()}) 并触发热重载";
		TriggerManualHotReload();
	}

	private void ResetMonsterGenderOverrides()
	{
		string dataDir = Path.Combine(_projectRoot, "data");
		Directory.CreateDirectory(dataDir);
		string path = Path.Combine(dataDir, "monster_genders.json");
		File.WriteAllText(path,
			"{\r\n" +
			"  \"default_monster_gender\": \"genderless\",\r\n" +
			"  \"supported_genders\": [\"male\", \"female\", \"futanari\", \"genderless\"],\r\n" +
			"  \"overrides\": {}\r\n" +
			"}\r\n",
			Encoding.UTF8);
		_statusMessage = "已清空 data/monster_genders.json 覆写（全部怪兽恢复默认「无性别」）并触发热重载";
		TriggerManualHotReload();
	}

	private void QuickCreateStarterScript()
	{
		string dir = Path.Combine(_projectRoot, "scripts");
		Directory.CreateDirectory(dir);
		string path = Path.Combine(dir, "custom_event.erk");
		if (!File.Exists(path))
		{
			File.WriteAllText(path,
				"// 新建 EraScript 事件脚本（保存自动热重载）\r\n" +
				"@EVENT(\"duel_talk\")\r\n" +
				"@KOJO on_custom_talk\r\n" +
				"\tplayer.normal: ${tr(\"duel.welcome\", \"欢迎来到自定义外部脚本！\")}（玩家性别：${player.gender_label}）\r\n" +
				"\t@RETURN true\r\n",
				Encoding.UTF8);
		}
		_filterBucket = "scripts";
		TriggerManualHotReload();
		OpenFile(new FileEntry(path, "scripts/custom_event.erk", "erk", "scripts"));
	}

	private void QuickCreateStarterData()
	{
		string dir = Path.Combine(_projectRoot, "data");
		Directory.CreateDirectory(dir);
		string path = Path.Combine(dir, "monster_genders.json");
		if (!File.Exists(path))
			ResetMonsterGenderOverrides();
		_filterBucket = "data";
		RefreshFiles();
		OpenFile(new FileEntry(path, "data/monster_genders.json", "json", "data"));
	}

	private void QuickCreateStarterLocalization()
	{
		string dir = Path.Combine(_projectRoot, "localization");
		EgoProWorkspaceLocator.WriteStarterLocalizationFiles(dir);
		_filterBucket = "localization";
		TriggerManualHotReload();
		string readme = Path.Combine(dir, "README_LOCALIZATION.md");
		if (File.Exists(readme))
			OpenFile(new FileEntry(readme, "localization/README_LOCALIZATION.md", "md", "localization"));
	}

	private void QuickCreateSampleMod()
	{
		string modRoot = Path.Combine(_projectRoot, "mods", "sample_mod");
		Directory.CreateDirectory(Path.Combine(modRoot, "scripts"));
		Directory.CreateDirectory(Path.Combine(modRoot, "data"));
		Directory.CreateDirectory(Path.Combine(modRoot, "localization", "en-US"));
		Directory.CreateDirectory(Path.Combine(modRoot, "package"));

		string modJson = Path.Combine(modRoot, "localization", "en-US", "mod_override.json");
		if (!File.Exists(modJson))
		{
			File.WriteAllText(modJson,
				"{\r\n" +
				"  \"duel.welcome\": \"Sample Mod Active! External localization override ready.\"\r\n" +
				"}\r\n",
				Encoding.UTF8);
		}
		_filterBucket = "mods";
		TriggerManualHotReload();
		OpenFile(new FileEntry(modJson, "mods/sample_mod/localization/en-US/mod_override.json", "json", "mods"));
	}

	private void ExportDesignerCode(EgoCodegenTarget target, string code)
	{
		string ext = target switch
		{
			EgoCodegenTarget.EraScript => ".gen.ers",
			EgoCodegenTarget.Lua => ".gen.lua",
			EgoCodegenTarget.Luau => ".gen.luau",
			EgoCodegenTarget.Egox => ".egox",
			_ => ".g.cs",
		};
		string outDir = Path.Combine(_projectRoot, "scripts", "ui_generated");
		Directory.CreateDirectory(outDir);
		string outPath = Path.Combine(outDir, $"{_designerDoc.Blueprint.Name}{ext}");
		File.WriteAllText(outPath, code, Encoding.UTF8);
		_statusMessage = $"已导出 {target} -> scripts/ui_generated/{_designerDoc.Blueprint.Name}{ext}";
		TriggerManualHotReload();
	}

	private void LaunchPlaytest()
	{
		GetTree().Root.SetMeta("egopro_playtest_from_maker", true);
		GetTree().ChangeSceneToFile("res://frontend/duel/duel_stage.tscn");
	}
}
