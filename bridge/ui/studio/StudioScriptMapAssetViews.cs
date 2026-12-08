using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Studio;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// LetsGal 风格三大核心创作视图：
/// <list type="bullet">
///   <item><b>剧本（Script Editor）</b>：四栏可视化工作台（章节树 + 彩色积木流卡片 + 实时舞台预览与状态 + 右侧上下文检查器）；</item>
///   <item><b>资产与角色（Assets &amp; Characters）</b>：内嵌完整 RPG Maker/WebGAL <c>.erc</c> 角色数据库 + 资产总览/体积排行/游离文件审计 + Spine 动态图像浏览；</item>
///   <item><b>叙事地图（Narrative Map）</b>：GPU 交互式章节与分支流程图（拖拽平移/滚轮缩放/点击跳回剧本）+ 变量管理表 + 分支索引。</item>
/// </list>
/// </summary>
public static class StudioScriptMapAssetViews
{
	private static readonly string[] ScriptModeLabels = ["卡片积木", ".erk 源码"];
	private static readonly string[] PreviewTabLabels = ["概览", "实时变量", "演出状态"];
	private static readonly string[] FlowchartModeLabels = ["当前剧本细流", "全局章节地图"];
	private static readonly string[] QuickExpressions = ["normal", "smile", "happy", "excited", "blush", "surprised", "angry", "sad", "smug", "serious"];
	private static readonly EgoCodeEditorOptions EraScriptEditorOptions = new()
	{
		Language = EgoSyntaxLanguage.EraScript,
		FontSize = 13f,
		TabSize = 4,
		InsertSpaces = true,
		ShowLineNumbers = true,
		ShowFoldGutter = true,
		ShowIndentGuides = true,
		ShowMinimap = true,
		ShowStatusBar = true,
		HighlightActiveLine = true,
		MatchBrackets = true,
		AutoCloseBrackets = true,
		WordHighlight = true,
	};

	// =========================================================================
	// 1. LetsGal 4-Pane Visual Script & Kojo Editor
	// =========================================================================

	public static void RenderScriptEditorModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		bool compact,
		in StudioShellViews.Callbacks cb)
	{
		float chListW = compact ? 168f : 196f;
		float previewW = compact ? 0f : Math.Clamp(width * 0.28f, 270f, 360f);
		float inspW = compact ? 248f : 272f;
		float gapTotal = compact ? 16f : 24f;
		float timelineW = MathF.Max(260f, width - chListW - previewW - inspW - gapTotal);
		var cbLocal = cb;

		using (ui.Row("sc_root").Size(width, height).Gap(8f).Align(EgoAlign.Stretch))
		{
			// Pane 1: Chapter / Script Tree
			using (ui.Column("sc_ch_col").Size(chListW, height).Pad(8f).Gap(6f)
				.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				float iw = chListW - 16f;
				using (ui.Row("sc_ch_h").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("sc_ch_t", $"剧本 ({st.Scripts.Count})").Bold().FontSize(13f).Color(CyberTokens.CyanBright);
					if (CyberPrimitives.OvalPillButton(ui, "sc_new", "+ 新建", 58f, 24f, activeLime: true, fontSize: 10.6f))
						st.ShowNewScriptModal = true;
				}

				float scrH = MathF.Max(120f, height - 48f);
				EgoClampedScroll.Render(ui, host, "sc_ch_scr", st.ScriptListScroll, iw, scrH, (u, cw) =>
				{
					using (u.Column("sc_ch_items").Width(cw).Gap(5f))
					{
						if (st.Scripts.Count == 0)
						{
							u.Label("sc_emp", "scripts/ 目录暂无剧本。点右上「+ 新建」快速生成首个章节。")
								.FontSize(11.4f).Color(CyberTokens.TextMuted);
							return;
						}

						for (int i = 0; i < st.Scripts.Count; i++)
						{
							var doc = st.Scripts[i];
							bool sel = i == st.SelectedScriptIdx;
							int idxCopy = i;

							using (u.Key(doc.FilePath))
							using (var item = u.Column("__ch").Width(cw - 4f).Pad(7f, 8f).Gap(3f)
								.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
								.HoverBg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCardHover)
								.Border(sel ? 1.4f : 1f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
								.Radius(5f).Interactive())
							{
								u.Label("__cn", $"{i + 1:00}  {doc.Title}{(doc.IsDirty ? " *" : "")}")
									.Bold(sel).FontSize(12f)
									.Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);

								using (u.Row("__cm").Gap(5f).Align(EgoAlign.Center))
								{
									u.Label("__cb", $"{doc.Blocks.Count} 块").FontSize(10.2f).Color(CyberTokens.TextMuted);
									if (doc.BranchCount > 0)
										u.Label("__cbr", $"⑂ {doc.BranchCount}").Bold().FontSize(10.2f).Color(CyberTokens.Violet);
									if (doc.OwnerScope != "core")
										u.Label("__csc", doc.OwnerScope).FontSize(9.8f).Color(CyberTokens.Gold).Ellipsis().MaxLines(1);
								}

								if (item.Clicked())
								{
									st.SelectedScriptIdx = idxCopy;
									st.SelectedBlockIdx = 0;
									st.PreviewPlaying = false;
									st.PreviewLastBlockIdx = -1;
									st.PreviewTypewriterChars = 999f;
									st.BlockTimelineScroll.ResetScroll();
									st.ScriptCodeEditor.ScrollY = st.ScriptCodeEditor.TargetScrollY = 0f;
									st.ScriptCodeEditor.ScrollX = st.ScriptCodeEditor.TargetScrollX = 0f;
									st.ScriptCodeEditor.CaretOffset = st.ScriptCodeEditor.SelectionAnchor = 0;
									cbLocal.OnRebuildFlowcharts();
								}
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}

			// Pane 2: Center Visual Block Timeline (LetsGal Colored Command Cards!)
			using (ui.Column("sc_tl_col").Size(timelineW, height).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				float iw = timelineW - 20f;
				var doc = st.CurrentScript;

				// Timeline Top Action Bar (Mode Switcher + Relative Path + Flowchart Jump + Save)
				using (ui.Row("sc_tl_hdr").Width(iw).Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					int vm = st.ScriptViewMode;
					if (EgoSegmentedControl.Render(ui, "sc_vm", ScriptModeLabels, ref vm, height: 28f, accentOverride: CyberTokens.CyanBright))
					{
						if (doc is not null)
						{
							if (vm == 1 && st.ScriptViewMode == 0)
							{
								doc.RawSource = StudioScriptAndAssetService.SerializeBlocks(doc.Blocks);
								st.ScriptCodeEditor.ScrollY = st.ScriptCodeEditor.TargetScrollY = 0f;
							}
							else if (vm == 0 && st.ScriptViewMode == 1)
							{
								doc.Blocks = StudioScriptAndAssetService.ParseBlocks(doc.RawSource);
								st.SelectedBlockIdx = doc.Blocks.Count > 0 ? Math.Clamp(st.SelectedBlockIdx, 0, doc.Blocks.Count - 1) : 0;
								cb.OnRebuildFlowcharts();
							}
						}
						st.ScriptViewMode = vm;
					}

					if (doc is not null)
					{
						using (ui.Row("sc_tl_sv").Grow(1f).MinWidth(0f).Gap(6f).Justify(EgoJustify.End).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
						{
							ui.Label("sc_fn", doc.RelativePath).Grow(1f).MinWidth(0f).FontSize(10.8f).Color(CyberTokens.TextMuted).Ellipsis().MaxLines(1);
							if (st.ScriptViewMode == 1 &&
								CyberPrimitives.OvalPillButton(ui, "sc_sync_blk", "同步积木", 76f, 28f, borderOverride: CyberTokens.LimeBright, fontSize: 10.8f))
							{
								doc.Blocks = StudioScriptAndAssetService.ParseBlocks(doc.RawSource);
								st.SelectedBlockIdx = doc.Blocks.Count > 0 ? Math.Clamp(st.SelectedBlockIdx, 0, doc.Blocks.Count - 1) : 0;
								cb.OnRebuildFlowcharts();
								st.Characters.ShowToast($"✓ 已从代码同步 {doc.Blocks.Count} 个剧本积木并刷新流程图");
							}
							if (CyberPrimitives.OvalPillButton(ui, "sc_to_flow", "流程图", 72f, 28f, borderOverride: CyberTokens.Violet, fontSize: 11f, icon: CyberIcon.Sparkles))
							{
								if (st.ScriptViewMode == 1)
									doc.Blocks = StudioScriptAndAssetService.ParseBlocks(doc.RawSource);
								st.FlowchartViewMode = 0;
								st.NarrativeSubTab = 0;
								cb.OnRebuildFlowcharts();
								st.ActiveModule = StudioTopModule.NarrativeMap;
							}
							if (CyberPrimitives.OvalPillButton(ui, "sc_save_doc", "保存剧本", 92f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.2f, icon: CyberIcon.Save))
								cb.OnSaveCurrentScript();
						}
					}
				}

				// Quick Insert Block Ribbon (LetsGal-style one-click command insertion!)
				if (doc is not null && st.ScriptViewMode == 0)
				{
					using (ui.Row("sc_ins_bar").Width(iw).Wrap().Gap(5f).Align(EgoAlign.Center)
						.Pad(5f, 7f).Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
					{
						ui.Label("sc_ins_l", "+ 插入:").Bold().FontSize(10.8f).Color(CyberTokens.TextMuted);
						RenderInsertBlockChip(ui, "in_dlg", "对话", CyberTokens.CyanBright, () => InsertBlockAfterSelected(st, StudioBlockKind.Dialogue, cbLocal));
						RenderInsertBlockChip(ui, "in_sp", "Spine", CyberTokens.LimeBright, () => InsertBlockAfterSelected(st, StudioBlockKind.SpineCue, cbLocal));
						RenderInsertBlockChip(ui, "in_bg", "场景", CyberTokens.Mint, () => InsertBlockAfterSelected(st, StudioBlockKind.SceneBg, cbLocal));
						RenderInsertBlockChip(ui, "in_bgm", "音乐", EgoColor.FromHex("#FF85B3"), () => InsertBlockAfterSelected(st, StudioBlockKind.Audio, cbLocal));
						RenderInsertBlockChip(ui, "in_if", "条件", EgoColor.FromHex("#F59E0B"), () => InsertBlockAfterSelected(st, StudioBlockKind.Condition, cbLocal));
						RenderInsertBlockChip(ui, "in_ch", "分支", CyberTokens.Violet, () => InsertBlockAfterSelected(st, StudioBlockKind.Choice, cbLocal));
						RenderInsertBlockChip(ui, "in_dl", "决斗", CyberTokens.Gold, () => InsertBlockAfterSelected(st, StudioBlockKind.DuelTrigger, cbLocal));
						RenderInsertBlockChip(ui, "in_vr", "变量", CyberTokens.CyanRule, () => InsertBlockAfterSelected(st, StudioBlockKind.Variable, cbLocal));
						RenderInsertBlockChip(ui, "in_fl", "返回/跳转", EgoColor.FromHex("#14B8A6"), () => InsertBlockAfterSelected(st, StudioBlockKind.FlowControl, cbLocal));
					}
				}

				float listH = MathF.Max(140f, height - (st.ScriptViewMode == 0 ? 104f : 62f));
				if (doc is null)
				{
					ui.Label("sc_nodoc", "请先在左侧新建或选择一个 .erk / .ers 剧本文件。").FontSize(13f).Color(CyberTokens.TextMuted);
				}
				else if (st.ScriptViewMode == 1)
				{
					string src = doc.RawSource ?? "";
					if (EgoCodeEditor.Render(ui, "sc_code_ed", st.ScriptCodeEditor, ref src, iw, listH, EraScriptEditorOptions))
					{
						doc.RawSource = src;
						doc.IsDirty = true;
					}
				}
				else
				{
					EgoClampedScroll.Render(ui, host, "sc_blk_scr", st.BlockTimelineScroll, iw, listH, (u, cw) =>
					{
						using (u.Column("sc_blks").Width(cw).Gap(6f))
						{
							for (int i = 0; i < doc.Blocks.Count; i++)
							{
								var blk = doc.Blocks[i];
								bool sel = i == st.SelectedBlockIdx;
								int idxCopy = i;
								(string tag, EgoColor col, string summary, string rightMeta) = DescribeBlock(blk);

								using (u.Key(blk.Id))
								using (var card = u.Row("__bc").Width(cw - 4f).MinHeight(46f).Pad(7f, 10f).Gap(8f).Align(EgoAlign.Center)
									.Bg(sel ? col.WithAlpha(0.16f) : CyberTokens.BgSettingCard)
									.HoverBg(sel ? col.WithAlpha(0.20f) : CyberTokens.BgSettingCardHover)
									.Border(sel ? 1.6f : 1f, sel ? col : CyberTokens.SilverBorderDim)
									.Radius(6f).Interactive())
								{
									// Numbered gutter (1, 2, 3...)
									u.Label("__num", (i + 1).ToString()).Bold(sel).Width(22f).FontSize(11.4f)
										.Color(sel ? col : CyberTokens.TextMuted);

									// Colored Command Kind Badge
									using (u.Row("__tg").Height(22f).Pad(0f, 7f).Shrink(0f).Align(EgoAlign.Center)
										.Bg(col.WithAlpha(0.20f)).Border(1f, col).Radius(4f))
									{
										u.Label("__tgt", tag).Bold().FontSize(10.6f).Color(col).NoWrap();
									}

									// Block Summary Text
									u.Label("__sm", summary).FontSize(12.2f).Color(CyberTokens.TextPrimary)
										.Grow(1f).Ellipsis().MaxLines(2);

									if (!string.IsNullOrEmpty(rightMeta))
									{
										using (u.Row("__rm").Height(20f).Pad(0f, 6f).Shrink(0f).Align(EgoAlign.Center)
											.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
										{
											u.Label("__rmt", rightMeta).FontSize(10f).Color(CyberTokens.TextMuted).NoWrap();
										}
									}

									if (sel)
									{
										using (u.Row("__ops").Gap(3f).Shrink(0f))
										{
											if (idxCopy > 0 && StudioShellViews.SmallGlyphBtn(u, "__bup", "▲", 20f, 22f))
											{
												(doc.Blocks[idxCopy - 1], doc.Blocks[idxCopy]) = (doc.Blocks[idxCopy], doc.Blocks[idxCopy - 1]);
												st.SelectedBlockIdx = idxCopy - 1;
												doc.IsDirty = true;
											}
											if (idxCopy < doc.Blocks.Count - 1 && StudioShellViews.SmallGlyphBtn(u, "__bdn", "▼", 20f, 22f))
											{
												(doc.Blocks[idxCopy + 1], doc.Blocks[idxCopy]) = (doc.Blocks[idxCopy], doc.Blocks[idxCopy + 1]);
												st.SelectedBlockIdx = idxCopy + 1;
												doc.IsDirty = true;
											}
											if (StudioShellViews.SmallGlyphBtn(u, "__bdel", "✕", 20f, 22f))
											{
												doc.Blocks.RemoveAt(idxCopy);
												st.SelectedBlockIdx = Math.Clamp(st.SelectedBlockIdx, 0, Math.Max(0, doc.Blocks.Count - 1));
												doc.IsDirty = true;
											}
										}
									}

									if (card.Clicked())
										st.SelectedBlockIdx = idxCopy;
								}
							}
						}
					}, allowScroll: !st.HasAnyStudioModalOpen);
				}
			}

			// Pane 3: Live Interactive VN Stage Preview + Overview / Variables / State
			if (!compact && previewW > 0f)
			{
				RenderScriptLivePreviewPane(ui, st, previewW, height, in cbLocal);
			}

			// Pane 4: Contextual Property Inspector (LetsGal Far-Right!)
			RenderScriptBlockInspectorPane(ui, host, st, inspW, height);
		}
	}

	private static void RenderScriptLivePreviewPane(
		EgoUi ui,
		StudioWorkbenchState st,
		float width,
		float height,
		in StudioShellViews.Callbacks cb)
	{
		var doc = st.CurrentScript;
		var blk = st.CurrentBlock;
		float iw = width - 20f;
		float stageH = Math.Clamp(iw * 0.68f, 198f, 256f);

		// Cinema stage fixed high-contrast palette (legible in BOTH Light Ivory & Dark themes!)
		EgoColor stageTop = EgoColor.FromHex("#131C31");
		EgoColor stageBot = EgoColor.FromHex("#070B16");
		EgoColor stageText = EgoColor.FromHex("#F1F5F9");
		EgoColor stageSpeakerCol = EgoColor.FromHex("#A3E635");
		EgoColor stageAccent = EgoColor.FromHex("#38BDF8");
		EgoColor stageGold = EgoColor.FromHex("#FBBF24");
		EgoColor stageMint = EgoColor.FromHex("#6EE7B7");

		using (ui.Column("sc_pv_col").Size(width, height).Pad(10f).Gap(8f)
			.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
		{
			// Transport Controls Header: Play/Pause + Replay + Prev/Next
			using (ui.Row("sc_pv_hdr").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("sc_pv_t", st.PreviewPlaying ? "● 正在播放剧情" : "实时舞台预览")
					.Bold().FontSize(12.2f)
					.Color(st.PreviewPlaying ? CyberTokens.LimeBright : CyberTokens.CyanBright).NoWrap();

				using (ui.Row("sc_pv_nav").Gap(4f).Align(EgoAlign.Center))
				{
					if (doc is not null)
					{
						string playLbl = st.PreviewPlaying ? "⏸ 暂停" : "▶ 播放";
						if (CyberPrimitives.OvalPillButton(ui, "pv_play_tog", playLbl, 68f, 24f, activeLime: st.PreviewPlaying,
							borderOverride: st.PreviewPlaying ? CyberTokens.LimeBright : CyberTokens.CyanBright, fontSize: 10.6f))
						{
							st.PreviewPlaying = !st.PreviewPlaying;
							if (st.PreviewPlaying)
							{
								st.PreviewTypewriterChars = 0f;
								st.PreviewAutoAdvanceTimer = 0f;
								st.PreviewLastBlockIdx = st.SelectedBlockIdx;
								ApplyPreviewBlockSideEffect(st, blk);
							}
						}
						if (StudioShellViews.SmallGlyphBtn(ui, "pv_replay", "↺", 24f, 24f))
							RestartCurrentEventPreview(st);
						if (StudioShellViews.SmallGlyphBtn(ui, "pv_prev", "◀", 24f, 24f))
						{
							st.PreviewPlaying = false;
							st.SelectedBlockIdx = Math.Max(0, st.SelectedBlockIdx - 1);
							st.PreviewTypewriterChars = 999f;
						}
						if (StudioShellViews.SmallGlyphBtn(ui, "pv_next", "▶", 24f, 24f))
							AdvancePreviewStep(st, manualClick: true);
					}
				}
			}

			// Live Playable 16:10 Mini VN Stage
			string activeScene = FindLatestParamUpTo(doc, st.SelectedBlockIdx, StudioBlockKind.SceneBg, "星光决斗大厅");
			string activeBgm = FindLatestParamUpTo(doc, st.SelectedBlockIdx, StudioBlockKind.Audio, "未设定 BGM");
			string activeSpeaker = FindLatestSpeakerUpTo(doc, st.SelectedBlockIdx, "player");
			string activeExpr = FindLatestExpressionUpTo(doc, st.SelectedBlockIdx, "normal");
			ulong portraitTex = cb.ResolveSpeakerPortrait(activeSpeaker, activeExpr);

			using (var stage = ui.Div("sc_stage").Size(iw, stageH).Shrink(0f)
				.Bg(stageTop).Grad(ui, stageBot, 135f)
				.Border(1.3f, st.PreviewPlaying ? CyberTokens.LimeBright : stageAccent)
				.Radius(6f).Overflow(EgoOverflow.Hidden).Interactive())
			{
				// Top-left Scene Tag
				using (ui.Row("pv_sc_tag").Position(EgoPosition.Absolute).Inset(7f, 7f)
					.MaxWidth(iw - 14f).Height(20f).Pad(0f, 8f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(6, 12, 24, 215)).Border(1f, stageAccent.WithAlpha(0.55f)).Radius(4f).Overflow(EgoOverflow.Hidden))
				{
					ui.Label("pv_sc_tt", $"场景：{activeScene}").FontSize(9.8f).Color(stageMint).Ellipsis().MaxLines(1);
				}

				// Character Expression Portrait / Stylized Actor Badge on Stage Center-Right
				float dlgH = 82f;
				float actorAreaH = MathF.Max(60f, stageH - dlgH - 32f);
				if (blk?.Kind is not (StudioBlockKind.Choice or StudioBlockKind.DuelTrigger))
				{
					if (portraitTex != 0UL)
					{
						float pH = MathF.Min(actorAreaH + 14f, stageH * 0.62f);
						float pW = MathF.Min(pH * 0.85f, iw * 0.48f);
						using (ui.Div("pv_actor_img").Position(EgoPosition.Absolute)
							.Inset(28f, (iw - pW) * 0.5f).Size(pW, pH)
							.Radius(6f).Border(1f, stageAccent.WithAlpha(0.45f)).Overflow(EgoOverflow.Hidden))
						{
							ui.Image("pv_act_tex", portraitTex).Size(pW, pH);
						}
					}
					else if (!string.IsNullOrWhiteSpace(activeSpeaker))
					{
						float badgeW = MathF.Min(150f, iw - 28f);
						using (ui.Row("pv_actor_sil").Position(EgoPosition.Absolute)
							.Inset(34f + MathF.Max(0f, (actorAreaH - 44f) * 0.35f), (iw - badgeW) * 0.5f)
							.Size(badgeW, 42f).Pad(0f, 10f).Gap(8f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(18, 30, 54, 210)).Border(1f, stageAccent.WithAlpha(0.6f)).Radius(21f))
						{
							CyberIcons.Render(ui, "pv_act_ic", CyberIcon.UserRound, 18f, stageSpeakerCol);
							using (ui.Column("pv_act_tx").Gap(1f))
							{
								ui.Label("pv_act_nm", activeSpeaker).Bold().FontSize(11f).Color(stageText).NoWrap();
								ui.Label("pv_act_ex", $"表情 · {activeExpr}").FontSize(9.4f).Color(stageGold).NoWrap();
							}
						}
					}
				}

				// Floating Side-Effect Pill (e.g. "+4 aria.favor")
				if (!string.IsNullOrWhiteSpace(st.PreviewLastActionNote))
				{
					using (ui.Row("pv_act_note").Position(EgoPosition.Absolute).Inset(7f, MathF.Max(8f, iw - 122f))
						.MaxWidth(114f).Height(20f).Pad(0f, 7f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(20, 83, 45, 225)).Border(1f, stageSpeakerCol).Radius(999f).Overflow(EgoOverflow.Hidden))
					{
						ui.Label("pv_an_t", st.PreviewLastActionNote).Bold().FontSize(9.6f).Color(stageSpeakerCol).Ellipsis().MaxLines(1);
					}
				}

				// Interactive Choice Overlay (Clickable right on stage!)
				if (doc is not null && blk is not null && blk.Kind == StudioBlockKind.Choice)
				{
					var opts = StudioScriptAndAssetService.CollectEraChoiceGroup(doc.Blocks, st.SelectedBlockIdx);
					using (ui.Column("pv_opts").Position(EgoPosition.Absolute).Inset(34f, 12f)
						.Size(iw - 24f, stageH - 42f).Gap(5f).Overflow(EgoOverflow.Hidden))
					{
						string prompt = string.Equals(blk.Param2, "era", StringComparison.OrdinalIgnoreCase)
							? "请选择剧情分支（点击立即试播）："
							: TruncateSingleLine(InterpolatePreviewVars(blk.Text, st), 30);
						ui.Label("pv_op_p", prompt).Width(iw - 24f).Bold().FontSize(10.8f).Color(stageGold).Ellipsis().MaxLines(1);

						for (int o = 0; o < Math.Min(opts.Count, 4); o++)
						{
							var opt = opts[o];
							using (ui.Key(o))
							using (var optBtn = ui.Row("__pvo").Width(iw - 24f).Height(28f).Shrink(0f).Pad(0f, 10f).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(38, 28, 72, 232))
								.HoverBg(EgoColor.FromRgba(76, 48, 138, 244))
								.Border(1.1f, CyberTokens.Violet).Radius(5f).Overflow(EgoOverflow.Hidden).Interactive())
							{
								ui.Label("__pvot", $"{(char)('A' + o)}. {opt.Label}")
									.Width(iw - 44f).FontSize(10.6f).Color(stageText).Ellipsis().MaxLines(1);
								if (optBtn.Clicked())
								{
									st.PreviewChoiceReturnBlock = opt.NextSiblingOrEndBlockIndex;
									st.SelectedBlockIdx = Math.Clamp(opt.FirstBodyBlockIndex, 0, Math.Max(0, doc.Blocks.Count - 1));
									st.PreviewLastBlockIdx = st.SelectedBlockIdx;
									st.PreviewTypewriterChars = 0f;
									st.PreviewAutoAdvanceTimer = 0f;
									st.PreviewLastActionNote = $"选:{opt.Id}";
									st.PreviewPlaying = true;
									ApplyPreviewBlockSideEffect(st, st.CurrentBlock);
								}
							}
						}
					}
				}
				else if (blk is not null && blk.Kind == StudioBlockKind.DuelTrigger)
				{
					using (ui.Column("pv_dl").Position(EgoPosition.Absolute).Inset(stageH * 0.28f, 12f)
						.Width(iw - 24f).Align(EgoAlign.Center).Gap(6f))
					{
						ui.Label("pv_dl_t", "⚔ DUEL START ⚔").Bold().FontSize(16f).Color(stageGold);
						ui.Label("pv_dl_s", $"对手：{blk.Param1} · 卡组：{blk.Param2}")
							.Width(iw - 24f).FontSize(10.8f).Color(stageAccent).Ellipsis().MaxLines(1);
						ui.Label("pv_dl_h", "点击舞台继续演练后续剧情").FontSize(9.8f).Color(stageText.WithAlpha(0.75f));
					}
				}
				else
				{
					// Bottom Cinema VN Dialogue Box (strictly clipped, high-contrast light-on-dark!)
					string fullLine = blk?.Kind == StudioBlockKind.Dialogue
						? InterpolatePreviewVars(blk.Text, st)
						: (blk?.Kind == StudioBlockKind.FlowControl
							? FindLatestDialogueTextUpTo(doc, st.SelectedBlockIdx, st, "✓ 本段演出已到达终点（点击下方按钮进入实机体验）")
							: (blk is not null ? $"[{DescribeBlock(blk).Tag}] {DescribeBlock(blk).Summary}" : "点击上方「▶ 播放」或下方按钮进入实机剧情/决斗体验。"));

					int showChars = st.PreviewPlaying && blk?.Kind == StudioBlockKind.Dialogue
						? Math.Clamp((int)st.PreviewTypewriterChars, 0, fullLine.Length)
						: fullLine.Length;
					string shownLine = showChars < fullLine.Length ? fullLine[..showChars] : fullLine;
					string safeLine = TruncateSingleLine(shownLine, 58);

					using (ui.Column("pv_dlg_box").Position(EgoPosition.Absolute).Inset(stageH - dlgH - 6f, 7f)
						.Size(iw - 14f, dlgH).Pad(6f, 10f).Gap(3f)
						.Bg(EgoColor.FromRgba(8, 14, 26, 236)).Border(1.1f, stageAccent).Radius(5f).Overflow(EgoOverflow.Hidden))
					{
						using (ui.Row("pv_dh").Width(iw - 34f).Height(16f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
						{
							ui.Label("pv_sp", activeSpeaker).Bold().FontSize(11f).Color(stageSpeakerCol).NoWrap();
							string rightHint = blk?.Kind == StudioBlockKind.Dialogue
								? $"表情：{blk.Expression}"
								: (blk?.Kind == StudioBlockKind.FlowControl ? "✓ 本段结束" : (st.PreviewPlaying ? "点击快进 ▶" : "点击舞台步进"));
							ui.Label("pv_ex", rightHint).FontSize(9.6f)
								.Color(blk?.Kind == StudioBlockKind.FlowControl ? stageMint : stageGold).NoWrap();
						}

						using (ui.Div("pv_rt_clip").Size(iw - 34f, dlgH - 30f).Overflow(EgoOverflow.Hidden))
						{
							EgoRichText.Render(ui, "pv_rt", safeLine, iw - 34f, out _, baseFontSize: 10.8f, defaultColor: stageText);
						}
					}
				}

				// Smooth Scene Transition Fade Overlay
				if (st.PreviewFadeAlpha > 0.02f)
				{
					byte a = (byte)Math.Clamp((int)(st.PreviewFadeAlpha * 235f), 0, 235);
					using (ui.Div("pv_fade").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(iw, stageH)
						.Bg(EgoColor.FromRgba(4, 8, 18, a))) { }
				}

				// Clicking anywhere on stage (except choice buttons) completes typewriter or advances playback
				if (stage.Clicked() && blk?.Kind != StudioBlockKind.Choice)
					AdvancePreviewStep(st, manualClick: true);
			}

			// Real In-Game Live Playtest Bar: Full-Screen Story Mode & Real 3D Duel Board!
			string activeEvent = FindActiveEventName(doc, st.SelectedBlockIdx);
			using (ui.Column("pv_live_bar").Width(iw).Pad(7f, 8f).Gap(5f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.LimeBright.WithAlpha(0.55f)).Radius(6f))
			{
				ui.Label("pv_live_lbl", $"实机效果直测 · @EVENT(\"{activeEvent}\")")
					.Width(iw - 16f).Bold().FontSize(10.6f).Color(CyberTokens.LimeBright).Ellipsis().MaxLines(1);

				float halfBtnW = MathF.Max(100f, (iw - 22f) * 0.5f);
				using (ui.Row("pv_live_btns").Width(iw - 16f).Gap(6f))
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "pv_real_vn", "剧情模式实机", halfBtnW, 30f, primary: true, fontSize: 11f, icon: CyberIcon.Play))
						cb.OnPlaytestStoryLive(activeEvent);
					if (CyberPrimitives.OvalPillButton(ui, "pv_real_dl", "决斗盘实测", halfBtnW, 30f, borderOverride: CyberTokens.Gold, fontSize: 11f, icon: CyberIcon.Swords))
						cb.OnPlaytestInDuelLive(activeEvent);
				}
			}

			// Preview Bottom Tabs (概览 / 实时变量 / 演出状态)
			int ptab = st.PreviewTabIdx;
			if (EgoSegmentedControl.Render(ui, "pv_tabs", PreviewTabLabels, ref ptab, height: 28f, accentOverride: CyberTokens.CyanBright))
				st.PreviewTabIdx = ptab;

			using (ui.Column("pv_meta_box").Width(iw).Grow(1f).Pad(8f, 10f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard).Border(1f, CyberTokens.SilverBorderDim).Radius(5f).Overflow(EgoOverflow.Hidden))
			{
				if (st.PreviewTabIdx == 0)
				{
					var rows = new EgoKeyValueTable.RowItem[]
					{
						new("章节", doc?.Title ?? "无", CyberTokens.CyanBright),
						new("定位块", doc is not null ? $"{st.SelectedBlockIdx + 1} / {doc.Blocks.Count}" : "0 / 0", CyberTokens.LimeBright),
						new("出场角色", doc is not null && doc.Speakers.Count > 0 ? string.Join("、", doc.Speakers) : "未指定", CyberTokens.Gold),
						new("交互分支", (doc?.BranchCount ?? 0).ToString(), CyberTokens.Violet),
					};
					EgoKeyValueTable.Render(ui, "pv_ov_tbl", "项", "状态", rows, iw - 20f, maxBodyHeight: 150f, minVisibleRows: 4);
				}
				else if (st.PreviewTabIdx == 1)
				{
					// Quick LP condition tester for @IF duel.self_lp <= 3500 branches!
					double curLp = st.PreviewSimVars.GetValueOrDefault("duel.self_lp", 4200);
					using (ui.Row("pv_lp_test").Width(iw - 20f).Gap(6f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.OvalPillButton(ui, "pv_lp_hi", "满血 LP 8000", (iw - 26f) * 0.5f, 24f, activeLime: curLp > 3500, fontSize: 10.2f))
							st.PreviewSimVars["duel.self_lp"] = 8000;
						if (CyberPrimitives.OvalPillButton(ui, "pv_lp_lo", "危机 LP 2800", (iw - 26f) * 0.5f, 24f, activeLime: curLp <= 3500, fontSize: 10.2f))
							st.PreviewSimVars["duel.self_lp"] = 2800;
					}

					var vRows = st.PreviewSimVars.Take(6)
						.Select(static kv => new EgoKeyValueTable.RowItem(kv.Key, kv.Value.ToString("0.#"), CyberTokens.CyanBright))
						.ToArray();
					EgoKeyValueTable.Render(ui, "pv_v_tbl", "试播变量", "当前值", vRows, iw - 20f, maxBodyHeight: 140f, minVisibleRows: 4);
				}
				else
				{
					var sRows = new EgoKeyValueTable.RowItem[]
					{
						new("当前场景", activeScene, CyberTokens.Mint),
						new("当前 BGM", activeBgm, EgoColor.FromHex("#FF85B3")),
						new("活跃角色", $"{activeSpeaker} ({activeExpr})", CyberTokens.LimeBright),
						new("立绘图像", portraitTex != 0UL ? "已绑定表情立绘" : "占位立绘 (可去角色库绑定)", CyberTokens.CyanBright),
					};
					EgoKeyValueTable.Render(ui, "pv_st_tbl", "轨道", "演出状态", sRows, iw - 20f, maxBodyHeight: 150f, minVisibleRows: 4);
				}
			}
		}
	}

	private static void RenderScriptBlockInspectorPane(EgoUi ui, EgoGuiCanvasHost host, StudioWorkbenchState st, float width, float height)
	{
		var doc = st.CurrentScript;
		var blk = st.CurrentBlock;
		float iw = width - 20f;

		using (ui.Column("sc_insp_col").Size(width, height).Pad(10f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
		{
			ui.Label("sc_in_h", "检查器 · 属性面板").Bold().FontSize(13f).Color(CyberTokens.CyanBright);
			using (ui.Div("sc_in_sep").Width(iw).Height(1f).Bg(CyberTokens.CyanHairline)) { }

			EgoClampedScroll.Render(ui, host, "sc_insp_scr", st.InspectorScroll, iw, height - 52f, (u, cw) =>
			{
				float inW = MathF.Max(160f, cw - 6f);
				if (doc is null || blk is null)
				{
					u.Label("sc_in_none", "选中中间时间轴上的任意积木块，即可在此直观修改其参数与台词。").FontSize(12f).Color(CyberTokens.TextMuted);
					return;
				}

				(string tag, EgoColor col, _, _) = DescribeBlock(blk);
				using (u.Column("sc_in_body").Width(inW).Gap(8f))
				{
					using (u.Row("sc_in_badge").Width(inW).Height(28f).Pad(0f, 10f).Align(EgoAlign.Center)
						.Bg(col.WithAlpha(0.18f)).Border(1f, col).Radius(5f))
					{
						u.Label("sc_in_bt", $"当前积木：{tag}").Bold().FontSize(12f).Color(col);
					}

					switch (blk.Kind)
					{
						case StudioBlockKind.Dialogue:
							st.InspSpeakerRect = StudioShellViews.RenderStudioInputSlot(u, "in_spk", "说话角色 Key (speaker)", blk.Speaker, inW);
							u.Label("in_exl", "表情差分 (expr)").Bold().FontSize(11.2f).Color(CyberTokens.TextMuted);
							using (u.Row("in_exs").Width(inW).Wrap().Gap(4f))
							{
								foreach (string ex in QuickExpressions)
								{
									if (CyberPrimitives.OvalPillButton(u, $"iex_{ex}", ex, 58f, 24f, activeLime: blk.Expression == ex, fontSize: 10.4f))
									{
										blk.Expression = ex;
										doc.IsDirty = true;
									}
								}
							}
							st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_txt", "对白内容（支持 **加粗** / [color=gold]）", blk.Text, inW);
							break;

						case StudioBlockKind.SpineCue:
							u.Label("in_sdl", "舞台位置 (side)").Bold().FontSize(11.2f).Color(CyberTokens.TextMuted);
							using (u.Row("in_sds").Width(inW).Gap(6f))
							{
								foreach (string sd in new[] { "left", "right", "side" })
								{
									if (CyberPrimitives.OvalPillButton(u, $"isd_{sd}", sd, 66f, 26f, activeLime: blk.Param1 == sd, fontSize: 11f))
									{
										blk.Param1 = sd;
										doc.IsDirty = true;
									}
								}
							}
							st.InspParam2Rect = StudioShellViews.RenderStudioInputSlot(u, "in_sp_k", "Spine 素材 Key（留空自动按角色）", blk.Param2, inW);
							st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_sp_b", "Track 0 基础待机动作", blk.Text, inW);
							st.InspParam3Rect = StudioShellViews.RenderStudioInputSlot(u, "in_sp_g", "Track 2 一次性手势动作（可选）", blk.Param3, inW);
							break;

						case StudioBlockKind.SceneBg:
							st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_sc_n", "场景 / 背景名称", blk.Param1, inW);
							st.InspParam2Rect = StudioShellViews.RenderStudioInputSlot(u, "in_sc_t", "转场效果 (fade / cut / slide)", blk.Param2, inW);
							st.InspParam3Rect = StudioShellViews.RenderStudioInputSlot(u, "in_sc_m", "时长 (ms)", blk.Param3, inW);
							break;

						case StudioBlockKind.Audio:
							st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_au_f", "音频文件路径 (bgm/*.ogg)", blk.Param1, inW);
							st.InspParam2Rect = StudioShellViews.RenderStudioInputSlot(u, "in_au_v", "音量 (0–100)", blk.Param2, inW);
							st.InspParam3Rect = StudioShellViews.RenderStudioInputSlot(u, "in_au_l", "循环播放 (true / false)", blk.Param3, inW);
							break;

						case StudioBlockKind.Choice:
							if (string.Equals(blk.Param2, "era", StringComparison.OrdinalIgnoreCase))
							{
								st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_ch_id", "分支选项标识 (id，如 encourage)", blk.Param1, inW);
								st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_ch_lb", "玩家看到的选项台词", blk.Text, inW);
							}
							else
							{
								st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_ch_p", "选项提示标题", blk.Text, inW);
								st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_ch_o", "选项列表（用 | 分隔，如 接受|拒绝）", blk.Param1, inW);
							}
							break;

						case StudioBlockKind.Condition:
							u.Label("in_cnd_l", "条件类型").Bold().FontSize(11.2f).Color(CyberTokens.TextMuted);
							using (u.Row("in_cnd_ops").Width(inW).Gap(6f))
							{
								foreach (string op in new[] { "IF", "ELIF", "ELSE" })
								{
									if (CyberPrimitives.OvalPillButton(u, $"icnd_{op}", "@" + op, 64f, 26f, activeLime: string.Equals(blk.Param1, op, StringComparison.OrdinalIgnoreCase), fontSize: 11f))
									{
										blk.Param1 = op;
										doc.IsDirty = true;
									}
								}
							}
							if (!string.Equals(blk.Param1, "ELSE", StringComparison.OrdinalIgnoreCase))
								st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_cnd_e", "条件表达式 (如 duel.self_lp <= 3500)", blk.Text, inW);
							break;

						case StudioBlockKind.FlowControl:
							u.Label("in_flw_l", "流控指令").Bold().FontSize(11.2f).Color(CyberTokens.TextMuted);
							using (u.Row("in_flw_ops").Width(inW).Gap(6f))
							{
								foreach (string fk in new[] { "RETURN", "GOTO", "CALL" })
								{
									if (CyberPrimitives.OvalPillButton(u, $"iflw_{fk}", "@" + fk, 70f, 26f, activeLime: string.Equals(blk.Param1, fk, StringComparison.OrdinalIgnoreCase), fontSize: 10.6f))
									{
										blk.Param1 = fk;
										doc.IsDirty = true;
									}
								}
							}
							st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_flw_a", "返回值或跳转目标事件名", blk.Text, inW);
							break;

						case StudioBlockKind.DuelTrigger:
							st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_dl_o", "对手角色 Key", blk.Param1, inW);
							st.InspParam2Rect = StudioShellViews.RenderStudioInputSlot(u, "in_dl_d", "对手卡组 ID", blk.Param2, inW);
							st.InspParam3Rect = StudioShellViews.RenderStudioInputSlot(u, "in_dl_m", "决斗模式 (single_1v1 / tag_2v2)", blk.Param3, inW);
							break;

						case StudioBlockKind.Variable:
							st.InspParam1Rect = StudioShellViews.RenderStudioInputSlot(u, "in_vr_k", "变量名 (如 aria.favor)", blk.Param1, inW);
							st.InspParam2Rect = StudioShellViews.RenderStudioInputSlot(u, "in_vr_o", "运算符 (= / += / -=)", blk.Param2, inW);
							st.InspParam3Rect = StudioShellViews.RenderStudioInputSlot(u, "in_vr_v", "目标值", blk.Param3, inW);
							break;

						case StudioBlockKind.EventHeader:
							st.InspTitleRect = StudioShellViews.RenderStudioInputSlot(u, "in_ev_t", "事件 / 口上入口标识", blk.Title, inW);
							break;

						default:
							st.InspTextRect = StudioShellViews.RenderStudioInputSlot(u, "in_raw_t", "文本 / EraScript 原文", blk.Text, inW);
							break;
					}

					// Duplicate block helper
					if (CyberPrimitives.OvalPillButton(u, "in_dup_b", "复制此积木到下方", inW, 30f, borderOverride: CyberTokens.CyanHairline, fontSize: 11.4f))
					{
						doc.Blocks.Insert(st.SelectedBlockIdx + 1, blk.Clone());
						st.SelectedBlockIdx++;
						doc.IsDirty = true;
					}
				}
			}, allowScroll: !st.HasAnyStudioModalOpen);
		}
	}

	// =========================================================================
	// 2. Module 2: Assets & Characters Hub (完整 .erc 角色库 + LetsGal 资产总览 + Spine 浏览)
	// =========================================================================

	public static void RenderAssetsAndCharactersModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		bool compact,
		in StudioShellViews.Callbacks cb)
	{
		float subRailW = compact ? 114f : 148f;
		float contentW = MathF.Max(300f, width - subRailW - 10f);
		var cbLocal = cb;

		using (ui.Row("as_root").Size(width, height).Gap(10f).Align(EgoAlign.Stretch))
		{
			// Left Sub-Navigation Rail (LetsGal Screenshot #4!)
			using (ui.Column("as_rail").Size(subRailW, height).Pad(8f, 8f).Gap(6f)
				.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("as_rt1", "游戏数据").Bold().FontSize(11.4f).Color(CyberTokens.TextMuted);
				StudioShellViews.RenderCategoryRailBtn(ui, "as_t0", "角色数据库", st.Characters.Roster.Count,
					st.AssetsSubTab == 0, CyberTokens.LimeBright, subRailW - 18f, () => st.AssetsSubTab = 0);

				using (ui.Div("as_sep").Width(subRailW - 18f).Height(1f).Bg(CyberTokens.CyanHairline)) { }
				ui.Label("as_rt2", "资源管理").Bold().FontSize(11.4f).Color(CyberTokens.TextMuted);

				StudioShellViews.RenderCategoryRailBtn(ui, "as_t1", "资产总览", st.AssetReport.TotalFiles,
					st.AssetsSubTab == 1, CyberTokens.CyanBright, subRailW - 18f, () => st.AssetsSubTab = 1);

				int spineCnt = cb.GetSpineCatalog().Count;
				StudioShellViews.RenderCategoryRailBtn(ui, "as_t2", "Spine 动态图", spineCnt,
					st.AssetsSubTab == 2, CyberTokens.Violet, subRailW - 18f, () => st.AssetsSubTab = 2);
			}

			// Right Active Content Area
			if (st.AssetsSubTab == 0)
			{
				var charaCb = cb.CharaCallbacks;
				CharacterEditorViews.RenderEmbeddedWorkspace(ui, host, st.Characters, contentW, height, in charaCb);
			}
			else if (st.AssetsSubTab == 1)
			{
				RenderAssetOverviewDashboard(ui, host, st, contentW, height);
			}
			else
			{
				RenderSpineAssetBrowser(ui, host, st, contentW, height, in cbLocal);
			}
		}
	}

	private static void RenderAssetOverviewDashboard(EgoUi ui, EgoGuiCanvasHost host, StudioWorkbenchState st, float width, float height)
	{
		var rep = st.AssetReport;
		float iw = width - 24f;

		using (ui.Column("aov_col").Size(width, height).Pad(12f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
		{
			EgoClampedScroll.Render(ui, host, "aov_scr", st.AssetOverviewScroll, iw, height - 24f, (u, cw) =>
			{
				float cardW = MathF.Max(260f, cw - 6f);
				using (u.Column("aov_in").Width(cardW).Gap(12f))
				{
					// Top KPI + Category Stats + Top 5 Largest Files (LetsGal Screenshot #4!)
					float thirdW = (cardW - 20f) / 3f;
					using (u.Row("aov_top3").Width(cardW).Gap(10f).Align(EgoAlign.Stretch))
					{
						using (EgoPropertyCard.Begin(u, "aov_kpi", "项目资源总览", thirdW, CyberTokens.CyanBright))
						{
							u.Label("aov_sz", StudioScriptAndAssetService.FormatBytes(rep.TotalBytes)).Bold().FontSize(22f).Color(CyberTokens.CyanBright);
							u.Label("aov_cnt", $"共 {rep.TotalFiles} 项资源 · 已引用 {rep.ReferencedFiles} · 游离 {rep.OrphanFiles}")
								.FontSize(11.4f).Color(rep.OrphanFiles > 0 ? CyberTokens.Gold : CyberTokens.LimeBright);
						}

						using (EgoPropertyCard.Begin(u, "aov_cat", "按类型分布", thirdW, CyberTokens.Mint))
						{
							var cRows = rep.CategoryStats
								.OrderByDescending(static kv => kv.Value.Bytes)
								.Take(5)
								.Select(static kv => new EgoKeyValueTable.RowItem(
									kv.Key, $"{kv.Value.Count} 项 · {StudioScriptAndAssetService.FormatBytes(kv.Value.Bytes)}", CyberTokens.CyanBright))
								.ToArray();
							EgoKeyValueTable.Render(u, "aov_ctbl", "分类", "数量 / 体积", cRows, thirdW - 28f, maxBodyHeight: 136f, minVisibleRows: 4);
						}

						using (EgoPropertyCard.Begin(u, "aov_top5", "Top 5 体积排行", thirdW, CyberTokens.Gold))
						{
							var tRows = rep.TopLargest
								.Select(static x => new EgoKeyValueTable.RowItem(
									x.FileName, StudioScriptAndAssetService.FormatBytes(x.SizeBytes), CyberTokens.Gold))
								.ToArray();
							EgoKeyValueTable.Render(u, "aov_ttbl", "文件", "大小", tRows, thirdW - 28f, maxBodyHeight: 136f, minVisibleRows: 4);
						}
					}

					// Filter Ribbon (All / Referenced / Orphan + Asset Category)
					using (u.Row("aov_flt").Width(cardW).Wrap().Gap(6f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.OvalPillButton(u, "af_all", $"全部 ({rep.TotalFiles})", 86f, 26f, activeLime: st.AssetRefFilter == "all", fontSize: 11f))
							st.AssetRefFilter = "all";
						if (CyberPrimitives.OvalPillButton(u, "af_ref", $"已引用 ({rep.ReferencedFiles})", 94f, 26f, activeLime: st.AssetRefFilter == "ref", fontSize: 11f))
							st.AssetRefFilter = "ref";
						if (CyberPrimitives.OvalPillButton(u, "af_orp", $"游离文件 ({rep.OrphanFiles})", 102f, 26f, activeLime: st.AssetRefFilter == "orphan", fontSize: 11f))
							st.AssetRefFilter = "orphan";
					}

					var shown = rep.AllItems
						.Where(x => st.AssetRefFilter == "all" || (st.AssetRefFilter == "ref" ? x.ReferenceCount > 0 : x.ReferenceCount == 0))
						.Take(80)
						.Select(static x => new EgoKeyValueTable.RowItem(
							$"[{x.Category}] {x.FileName}",
							$"{x.RelativePath}  ({StudioScriptAndAssetService.FormatBytes(x.SizeBytes)} · {(x.ReferenceCount > 0 ? "已引用" : "游离")})",
							x.ReferenceCount > 0 ? CyberTokens.CyanBright : CyberTokens.Gold))
						.ToArray();

					using (EgoPropertyCard.Begin(u, "aov_list", "资源清单与引用审计", cardW, CyberTokens.CyanBright))
					{
						EgoKeyValueTable.Render(u, "aov_ltbl", "资源名", "相对路径 / 体积 / 引用状态", shown, cardW - 28f, maxBodyHeight: 340f, minVisibleRows: 6);
					}
				}
			}, allowScroll: !st.HasAnyStudioModalOpen);
		}
	}

	private static void RenderSpineAssetBrowser(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		in StudioShellViews.Callbacks cb)
	{
		var catalog = cb.GetSpineCatalog();
		float listW = Math.Clamp(width * 0.38f, 240f, 340f);
		float prevW = MathF.Max(260f, width - listW - 10f);
		var cbLocal = cb;

		using (ui.Row("spb_root").Size(width, height).Gap(10f).Align(EgoAlign.Stretch))
		{
			using (ui.Column("spb_l").Size(listW, height).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSteelTop).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("spb_lt", $"已索引 Spine 素材 ({catalog.Count})").Bold().FontSize(13.2f).Color(CyberTokens.Violet);
				EgoClampedScroll.Render(ui, host, "spb_scr", st.SpineBrowserScroll, listW - 20f, height - 54f, (u, cw) =>
				{
					using (u.Column("spb_rows").Width(cw).Gap(4f))
					{
						int maxShow = Math.Min(catalog.Count, 120);
						for (int i = 0; i < maxShow; i++)
						{
							var item = catalog[i];
							bool sel = string.Equals(item.Key, st.SelectedSpineBrowserKey, StringComparison.OrdinalIgnoreCase);
							using (u.Key(item.Key))
							using (var r = u.Row("__sr").Width(cw - 4f).Height(32f).Pad(0f, 8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
								.Bg(sel ? CyberTokens.LimeSelectedTint : ((i & 1) == 0 ? CyberTokens.BgSettingCard : CyberTokens.BgSubmenuRow))
								.Border(1f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim).Radius(4f).Interactive())
							{
								u.Label("__sk", item.Key).Bold(sel).FontSize(11.8f).Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
								u.Label("__ss", item.SourceKind).FontSize(10f).Color(CyberTokens.TextMuted);
								if (r.Clicked())
									cbLocal.OnSelectSpineBrowserKey(item.Key);
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}

			using (ui.Column("spb_r").Size(prevW, height).Pad(14f).Gap(10f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.Violet).Radius(7f))
			{
				ui.Label("spb_rt", string.IsNullOrEmpty(st.SelectedSpineBrowserKey) ? "Spine 实时动态预览" : $"实时预览 · {st.SelectedSpineBrowserKey}")
					.Bold().FontSize(14f).Color(CyberTokens.Violet);

				float slotS = MathF.Min(prevW - 36f, height - 96f);
				EgoAssetPreviewSlot.Render(
					ui, "spb_slot", "", 0UL, slotS, slotS,
					emptyGlyph: "✦",
					badgeText: st.SpineBrowserInstance is not null ? "SPINE LIVE" : "点击左侧选择",
					accentOverride: CyberTokens.Violet,
					customContentDrawer: st.SpineBrowserInstance is not null ? st.SpineBrowserDrawer : null);
			}
		}
	}

	// =========================================================================
	// 3. Module 3: Story Flowchart (剧情流程图), Variables & Branch Index
	// =========================================================================

	public static void RenderNarrativeMapModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		in StudioShellViews.Callbacks cb)
	{
		const float railW = 144f;
		float bodyW = MathF.Max(280f, width - railW - 10f);
		var cbLocal = cb;

		var activeMap = st.FlowchartViewMode == 0 ? st.ScriptFlowchart : st.NarrativeMap;

		using (ui.Row("nm_root").Size(width, height).Gap(10f).Align(EgoAlign.Stretch))
		{
			using (ui.Column("nm_rail").Size(railW, height).Pad(8f).Gap(6f)
				.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("nm_rt", "剧情与逻辑").Bold().FontSize(11.6f).Color(CyberTokens.TextMuted);
				StudioShellViews.RenderCategoryRailBtn(ui, "nm_t0", "剧情流程图", activeMap.Nodes.Count,
					st.NarrativeSubTab == 0, CyberTokens.CyanBright, railW - 18f, () => st.NarrativeSubTab = 0);
				StudioShellViews.RenderCategoryRailBtn(ui, "nm_t1", "变量管理", st.Variables.Count,
					st.NarrativeSubTab == 1, CyberTokens.LimeBright, railW - 18f, () => st.NarrativeSubTab = 1);
				StudioShellViews.RenderCategoryRailBtn(ui, "nm_t2", "分支索引", activeMap.BranchIndex.Count,
					st.NarrativeSubTab == 2, CyberTokens.Violet, railW - 18f, () => st.NarrativeSubTab = 2);

				if (st.NarrativeSubTab == 0 && st.Scripts.Count > 0)
				{
					using (ui.Div("nm_sp").Width(railW - 18f).Height(1f).Bg(CyberTokens.CyanHairline)) { }
					ui.Label("nm_scl", "快速切换剧本").Bold().FontSize(10.8f).Color(CyberTokens.TextMuted);
					for (int i = 0; i < Math.Min(st.Scripts.Count, 8); i++)
					{
						var doc = st.Scripts[i];
						bool sel = i == st.SelectedScriptIdx && st.FlowchartViewMode == 0;
						int idxCopy = i;
						StudioShellViews.RenderCategoryRailBtn(ui, $"nm_sc_{i}", doc.Title, doc.Blocks.Count, sel,
							CyberTokens.Mint, railW - 18f, () =>
							{
								st.SelectedScriptIdx = idxCopy;
								st.FlowchartViewMode = 0;
								st.SelectedMapNodeId = "";
								st.MapPanX = 24f;
								st.MapPanY = 24f;
								cbLocal.OnRebuildFlowcharts();
							});
					}
				}
			}

			if (st.NarrativeSubTab == 0)
				RenderInteractiveNarrativeGraph(ui, host, st, bodyW, height, in cbLocal);
			else if (st.NarrativeSubTab == 1)
				RenderVariableManagerView(ui, host, st, bodyW, height);
			else
				RenderBranchIndexView(ui, host, st, bodyW, height);
		}
	}

	private sealed class NarrativeGraphEdgesDrawer : IEgoCustomDrawer
	{
		public StudioNarrativeMap? Map;
		public float PanX;
		public float PanY;
		public float Zoom = 1f;
		public bool Horizontal = true;
		public bool IsLightTheme;

		public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
		{
			// Adaptive blueprint dot/line grid (clean in both Light Ivory & Dark themes)
			float step = MathF.Max(22f, 40f * Zoom);
			EgoColor gridCol = IsLightTheme
				? EgoColor.FromRgba(100, 116, 139, (byte)(42 * opacity))
				: EgoColor.FromRgba(90, 125, 175, (byte)(38 * opacity));

			float offX = ((PanX % step) + step) % step;
			float offY = ((PanY % step) + step) % step;
			for (float x = r.X + offX; x < r.Right; x += step)
				drawBuffer.AddLine(new EgoVec2(x, r.Y), new EgoVec2(x, r.Bottom), 1f, gridCol, zIndex);
			for (float y = r.Y + offY; y < r.Bottom; y += step)
				drawBuffer.AddLine(new EgoVec2(r.X, y), new EgoVec2(r.Right, y), 1f, gridCol, zIndex);

			if (Map is null) return;
			var nodeLookup = new Dictionary<string, StudioMapNode>(Map.Nodes.Count);
			foreach (var n in Map.Nodes) nodeLookup[n.Id] = n;

			float nodeW = 196f * Zoom;
			float nodeH = 74f * Zoom;

			foreach (var e in Map.Edges)
			{
				if (!nodeLookup.TryGetValue(e.FromId, out var a) || !nodeLookup.TryGetValue(e.ToId, out var b))
					continue;

				EgoVec2 p0, p1, c1, c2;
				if (Horizontal)
				{
					p0 = new EgoVec2(r.X + PanX + a.X * Zoom + nodeW, r.Y + PanY + a.Y * Zoom + nodeH * 0.5f);
					p1 = new EgoVec2(r.X + PanX + b.X * Zoom, r.Y + PanY + b.Y * Zoom + nodeH * 0.5f);
					float span = MathF.Max(34f * Zoom, MathF.Abs(p1.X - p0.X) * 0.48f);
					c1 = new EgoVec2(p0.X + span, p0.Y);
					c2 = new EgoVec2(p1.X - span, p1.Y);
				}
				else
				{
					p0 = new EgoVec2(r.X + PanX + a.X * Zoom + nodeW * 0.5f, r.Y + PanY + a.Y * Zoom + nodeH);
					p1 = new EgoVec2(r.X + PanX + b.X * Zoom + nodeW * 0.5f, r.Y + PanY + b.Y * Zoom);
					float span = MathF.Max(30f * Zoom, MathF.Abs(p1.Y - p0.Y) * 0.48f);
					c1 = new EgoVec2(p0.X, p0.Y + span);
					c2 = new EgoVec2(p1.X, p1.Y - span);
				}

				EgoColor lineCol = e.Kind switch
				{
					"branch" => EgoColor.FromHex("#8B5CF6").WithAlpha(opacity),
					"cond_true" => EgoColor.FromHex("#10B981").WithAlpha(opacity),
					"cond_false" => EgoColor.FromHex("#F59E0B").WithAlpha(opacity),
					"duel" => EgoColor.FromHex("#EAB308").WithAlpha(opacity),
					"jump" => EgoColor.FromHex("#14B8A6").WithAlpha(opacity),
					_ => (IsLightTheme ? EgoColor.FromHex("#2563EB") : EgoColor.FromHex("#38BDF8")).WithAlpha(opacity),
				};

				// Smooth cubic Bezier curve tessellated into 14 crisp segments
				const int segs = 14;
				EgoVec2 prev = p0;
				float thick = Math.Clamp(2.1f * Zoom, 1.4f, 3.0f);
				for (int s = 1; s <= segs; s++)
				{
					float t = s / (float)segs;
					float u = 1f - t;
					float x = u * u * u * p0.X + 3f * u * u * t * c1.X + 3f * u * t * t * c2.X + t * t * t * p1.X;
					float y = u * u * u * p0.Y + 3f * u * u * t * c1.Y + 3f * u * t * t * c2.Y + t * t * t * p1.Y;
					EgoVec2 cur = new(x, y);
					drawBuffer.AddLine(prev, cur, thick, lineCol, zIndex);
					prev = cur;
				}

				// Directional arrowhead at target port
				float dx = p1.X - c2.X;
				float dy = p1.Y - c2.Y;
				float len = MathF.Sqrt(dx * dx + dy * dy);
				if (len > 0.01f)
				{
					float ux = dx / len;
					float uy = dy / len;
					float arrowLen = Math.Clamp(9f * Zoom, 6f, 13f);
					float arrowW = arrowLen * 0.52f;
					EgoVec2 leftWing = new(p1.X - ux * arrowLen - uy * arrowW, p1.Y - uy * arrowLen + ux * arrowW);
					EgoVec2 rightWing = new(p1.X - ux * arrowLen + uy * arrowW, p1.Y - uy * arrowLen - ux * arrowW);
					drawBuffer.AddLine(p1, leftWing, thick, lineCol, zIndex);
					drawBuffer.AddLine(p1, rightWing, thick, lineCol, zIndex);
				}

				// Source & Target Port Dots
				float dotR = Math.Clamp(3.5f * Zoom, 2.5f, 5f);
				drawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(p0.X - dotR, p0.Y - dotR, dotR * 2f, dotR * 2f),
					FillColor = lineCol,
					Radius = EgoCornerRadii.All(dotR),
					ZIndex = zIndex + 1,
				});
			}
		}
	}

	private static void RenderInteractiveNarrativeGraph(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		in StudioShellViews.Callbacks cb)
	{
		var map = st.FlowchartViewMode == 0 ? st.ScriptFlowchart : st.NarrativeMap;
		var cbLocal = cb;
		bool showInspector = width >= 780f;
		float inspW = showInspector ? 252f : 0f;
		float canvasW = showInspector ? MathF.Max(320f, width - inspW - 10f) : width;

		using (ui.Column("ng_wrap").Size(width, height).Gap(6f))
		{
			// Top Flowchart Control Bar (Mode + Layout Direction + Zoom + Fit)
			using (ui.Row("ng_hdr").Size(width, 38f).Pad(0f, 10f).Gap(8f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgSteelDeep).Border(1f, CyberTokens.CyanHairline).Radius(6f))
			{
				using (ui.Row("ng_hl").Gap(8f).Align(EgoAlign.Center))
				{
					int fm = st.FlowchartViewMode;
					if (EgoSegmentedControl.Render(ui, "ng_fm", FlowchartModeLabels, ref fm, height: 26f, accentOverride: CyberTokens.CyanBright))
					{
						st.FlowchartViewMode = fm;
						st.SelectedMapNodeId = "";
						st.MapPanX = 24f;
						st.MapPanY = 24f;
						cb.OnRebuildFlowcharts();
					}

					string dirLbl = st.FlowchartHorizontal ? "排版：横向 →" : "排版：纵向 ↓";
					if (CyberPrimitives.OvalPillButton(ui, "ng_dir", dirLbl, 104f, 26f, borderOverride: CyberTokens.Mint, fontSize: 10.8f))
					{
						st.FlowchartHorizontal = !st.FlowchartHorizontal;
						st.MapPanX = 24f;
						st.MapPanY = 24f;
						cb.OnRebuildFlowcharts();
					}

					ui.Label("ng_cnt", $"{map.Nodes.Count} 节点 · {map.Edges.Count} 连线 · {map.BranchIndex.Count} 分支")
						.FontSize(11f).Color(CyberTokens.TextMuted).NoWrap();
				}

				using (ui.Row("ng_zm").Gap(5f).Align(EgoAlign.Center))
				{
					if (StudioShellViews.SmallGlyphBtn(ui, "ng_zm_m", "−", 24f, 24f)) st.MapZoom = Math.Clamp(st.MapZoom - 0.12f, 0.45f, 1.55f);
					ui.Label("ng_zm_v", $"{(int)MathF.Round(st.MapZoom * 100f)}%").Bold().FontSize(11f).Color(CyberTokens.CyanBright).NoWrap();
					if (StudioShellViews.SmallGlyphBtn(ui, "ng_zm_p", "+", 24f, 24f)) st.MapZoom = Math.Clamp(st.MapZoom + 0.12f, 0.45f, 1.55f);
					if (CyberPrimitives.OvalPillButton(ui, "ng_fit", "全览适配", 76f, 24f, borderOverride: CyberTokens.CyanRule, fontSize: 10.6f))
						FitFlowchartToViewport(st, map, canvasW, MathF.Max(180f, height - 44f));
				}
			}

			float canvasH = MathF.Max(180f, height - 44f);
			using (ui.Row("ng_split").Size(width, canvasH).Gap(10f).Align(EgoAlign.Stretch))
			{
				// Left: Interactive Pan/Zoom Story Flowchart Canvas
				using (var canvas = ui.Div("ng_canvas").Size(canvasW, canvasH)
					.Bg(CyberTokens.BgVoid).Border(1.2f, CyberTokens.CyanHairline).Radius(7f)
					.Overflow(EgoOverflow.Hidden).Interactive())
				{
					var drawerBox = ui.UseManagedState<NarrativeGraphEdgesDrawer?>(null);
					drawerBox.Value ??= new NarrativeGraphEdgesDrawer();
					drawerBox.Value.Map = map;
					drawerBox.Value.PanX = st.MapPanX;
					drawerBox.Value.PanY = st.MapPanY;
					drawerBox.Value.Zoom = st.MapZoom;
					drawerBox.Value.Horizontal = st.FlowchartHorizontal;
					drawerBox.Value.IsLightTheme = EgoProThemes.Current.IsLight;

					var cRect = ui.GetLastRect(canvas.Id);
					if (!cRect.IsEmpty && cRect.Contains(ui.Input.PointerPos))
					{
						if (ui.Input.PointerPressed)
						{
							st.MapDragging = true;
							st.MapDragLastPos = ui.Input.PointerPos;
						}
						if (MathF.Abs(ui.Input.ScrollDelta.Y) > 0.01f)
						{
							float deltaZ = ui.Input.ScrollDelta.Y > 0 ? 0.08f : -0.08f;
							st.MapZoom = Math.Clamp(st.MapZoom + deltaZ, 0.45f, 1.55f);
						}
					}
					if (st.MapDragging)
					{
						if (ui.Input.PointerDown)
						{
							st.MapPanX += ui.Input.PointerPos.X - st.MapDragLastPos.X;
							st.MapPanY += ui.Input.PointerPos.Y - st.MapDragLastPos.Y;
							st.MapDragLastPos = ui.Input.PointerPos;
						}
						else
						{
							st.MapDragging = false;
						}
					}

					ui.CustomDraw("ng_edges", drawerBox.Value).Size(canvasW, canvasH);

					// Flowchart Interactive Node Cards
					float nodeW = 196f * st.MapZoom;
					float nodeH = 74f * st.MapZoom;
					foreach (var node in map.Nodes)
					{
						float nx = st.MapPanX + node.X * st.MapZoom;
						float ny = st.MapPanY + node.Y * st.MapZoom;
						if (nx + nodeW < -40f || ny + nodeH < -40f || nx > canvasW + 40f || ny > canvasH + 40f)
							continue;

						bool isSel = node.Id == st.SelectedMapNodeId;
						(string kindLbl, EgoColor nCol) = DescribeFlowNodeKind(node.Kind);

						using (ui.Key(node.Id))
						using (var card = ui.Column("__nd").Position(EgoPosition.Absolute).Inset(ny, nx).Size(nodeW, nodeH)
							.Pad(6f, 9f).Gap(3f)
							.Bg(isSel ? nCol.WithAlpha(0.18f) : CyberTokens.BgSettingCard)
							.HoverBg(CyberTokens.BgSettingCardHover)
							.Border(isSel ? 2f : 1.3f, nCol).Radius(7f).Overflow(EgoOverflow.Hidden).Interactive())
						{
							// Colored top accent bar + Kind pill
							using (ui.Row("__nh").Width(nodeW - 20f).Height(16f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
							{
								ui.Label("__k", kindLbl).Bold().FontSize(Math.Clamp(9.6f * st.MapZoom, 8.2f, 11.5f)).Color(nCol).NoWrap();
								ui.Label("__bi", $"#{node.BlockIndex + 1}").FontSize(Math.Clamp(9f * st.MapZoom, 8f, 10.5f)).Color(CyberTokens.TextMuted).NoWrap();
							}
							ui.Label("__t", node.Title).Width(nodeW - 20f).Bold()
								.FontSize(Math.Clamp(11.8f * st.MapZoom, 9.5f, 13.5f)).Color(CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
							ui.Label("__s", node.Subtitle).Width(nodeW - 20f)
								.FontSize(Math.Clamp(9.8f * st.MapZoom, 8.2f, 11.5f)).Color(CyberTokens.TextMuted).Ellipsis().MaxLines(1);

							if (card.Clicked())
							{
								st.SelectedMapNodeId = node.Id;
								st.MapDragging = false;
							}
						}
					}

					// Theme-Adaptive Floating Legend Box (top-right)
					using (ui.Column("ng_leg").Position(EgoPosition.Absolute).Inset(10f, MathF.Max(10f, canvasW - 146f))
						.Width(136f).Pad(7f, 9f).Gap(3f)
						.Bg(CyberTokens.BgHeaderBar.WithAlpha(0.92f)).Border(1f, CyberTokens.CyanHairline).Radius(6f))
					{
						ui.Label("ng_lt", "流程图图例").Bold().FontSize(10.2f).Color(CyberTokens.TextMuted);
						ui.Label("ng_l0", "● 入口 / 章节").FontSize(9.8f).Color(EgoColor.FromHex("#F43F5E"));
						ui.Label("ng_l1", "● 对话 / 演出").FontSize(9.8f).Color(EgoColor.FromHex("#0EA5E9"));
						ui.Label("ng_l2", "◇ 条件 @IF/@ELSE").FontSize(9.8f).Color(EgoColor.FromHex("#F59E0B"));
						ui.Label("ng_l3", "⑂ 互动分支 @CHOICE").FontSize(9.8f).Color(EgoColor.FromHex("#8B5CF6"));
						ui.Label("ng_l4", "⚔ 立体决斗 / 结束").FontSize(9.8f).Color(EgoColor.FromHex("#14B8A6"));
					}
				}

				// Right: Selected Flowchart Node Inspector & Jump/Play Controls
				if (showInspector)
				{
					var selNode = map.Nodes.FirstOrDefault(n => n.Id == st.SelectedMapNodeId) ?? map.Nodes.FirstOrDefault();
					using (ui.Column("ng_insp").Size(inspW, canvasH).Pad(10f).Gap(8f)
						.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
					{
						ui.Label("ng_in_t", "节点详情检查器").Bold().FontSize(13f).Color(CyberTokens.CyanBright);
						using (ui.Div("ng_in_sep").Width(inspW - 20f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

						if (selNode is null)
						{
							ui.Label("ng_in_emp", "当前剧本尚无流程节点。可在「剧本」页添加事件、对话与分支后查看。").Width(inspW - 20f).FontSize(11.6f).Color(CyberTokens.TextMuted);
						}
						else
						{
							float inW = inspW - 20f;
							(string kLbl, EgoColor kCol) = DescribeFlowNodeKind(selNode.Kind);
							var outEdges = map.Edges.Where(e => e.FromId == selNode.Id).ToList();

							EgoClampedScroll.Render(ui, host, "ng_in_scr", st.MapInspectorScroll, inW, canvasH - 54f, (u, cw) =>
							{
								float fw = MathF.Max(160f, cw - 6f);
								using (u.Column("ng_in_b").Width(fw).Gap(8f))
								{
									using (u.Row("ng_in_bg").Width(fw).Height(26f).Pad(0f, 9f).Align(EgoAlign.Center)
										.Bg(kCol.WithAlpha(0.18f)).Border(1f, kCol).Radius(5f))
									{
										u.Label("ng_in_bgt", kLbl).Bold().FontSize(11.4f).Color(kCol);
									}

									u.Label("ng_in_nm", selNode.Title).Width(fw).Bold().FontSize(13.2f).Color(CyberTokens.TextPrimary);
									u.Label("ng_in_sb", selNode.Subtitle).Width(fw).FontSize(11.2f).Color(CyberTokens.TextMuted);

									var metaRows = new EgoKeyValueTable.RowItem[]
									{
										new("定位块", $"第 {selNode.BlockIndex + 1} 块 (含 {selNode.BlockCount} 项)", CyberTokens.CyanBright),
										new("出场角色", selNode.Speakers.Count > 0 ? string.Join("、", selNode.Speakers) : "—", CyberTokens.LimeBright),
										new("下游分支", $"{outEdges.Count} 条连线", CyberTokens.Violet),
									};
									EgoKeyValueTable.Render(u, "ng_in_mt", "属性", "值", metaRows, fw, maxBodyHeight: 130f, minVisibleRows: 3);

									if (CyberPrimitives.ChamferSlashButton(u, "ng_go_ed", "✎ 定位到剧本编辑", fw, 34f, primary: true, fontSize: 12f))
										JumpToScriptBlock(st, selNode.ScriptPath, selNode.BlockIndex, startPlaying: false);

									if (CyberPrimitives.OvalPillButton(u, "ng_go_pl", "▶ 编辑器小窗试播", fw, 30f, borderOverride: CyberTokens.CyanBright, fontSize: 11.4f))
										JumpToScriptBlock(st, selNode.ScriptPath, selNode.BlockIndex, startPlaying: true);

									var nodeDoc = st.Scripts.FirstOrDefault(d => string.Equals(d.FilePath, selNode.ScriptPath, StringComparison.OrdinalIgnoreCase));
									string nodeEv = FindActiveEventName(nodeDoc, selNode.BlockIndex);
									if (CyberPrimitives.OvalPillButton(u, "ng_go_rvn", $"🎭 实机剧情模式 ({nodeEv})", fw, 32f, activeLime: true, fontSize: 11.2f))
										cbLocal.OnPlaytestStoryLive(nodeEv);
									if (CyberPrimitives.OvalPillButton(u, "ng_go_rdl", "⚔ 进 3D 决斗盘实测", fw, 32f, borderOverride: CyberTokens.Gold, fontSize: 11.2f, icon: CyberIcon.Swords))
										cbLocal.OnPlaytestInDuelLive(nodeEv);

									if (outEdges.Count > 0)
									{
										u.Label("ng_out_h", "下游连接节点（点击跳转聚焦）：").Bold().FontSize(11f).Color(CyberTokens.TextMuted);
										for (int oe = 0; oe < outEdges.Count; oe++)
										{
											var ed = outEdges[oe];
											var target = map.Nodes.FirstOrDefault(n => n.Id == ed.ToId);
											if (target is null) continue;
											string eTxt = string.IsNullOrEmpty(ed.Label) ? $"→ {target.Title}" : $"[{ed.Label}] → {target.Title}";
											if (CyberPrimitives.OvalPillButton(u, $"ng_oe_{oe}", eTxt, fw, 26f, fontSize: 10.6f))
												st.SelectedMapNodeId = target.Id;
										}
									}
								}
							}, allowScroll: !st.HasAnyStudioModalOpen);
						}
					}
				}
			}
		}
	}

	private static void RenderVariableManagerView(EgoUi ui, EgoGuiCanvasHost host, StudioWorkbenchState st, float width, float height)
	{
		float iw = width - 24f;
		using (ui.Column("vm_col").Size(width, height).Pad(12f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
		{
			using (ui.Row("vm_hdr").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("vm_t", "变量管理 · 集中管理脚本、角色与系统变量").Bold().FontSize(14f).Color(CyberTokens.LimeBright);
				using (ui.Row("vm_flts").Gap(5f))
				{
					foreach (string sc in new[] { "all", "系统变量", "角色变量", "项目变量" })
					{
						string lbl = sc == "all" ? "全部" : sc;
						if (CyberPrimitives.OvalPillButton(ui, $"vf_{sc}", lbl, 74f, 26f, activeLime: st.VariableScopeFilter == sc, fontSize: 11f))
							st.VariableScopeFilter = sc;
					}
				}
			}

			var rows = st.Variables
				.Where(v => st.VariableScopeFilter == "all" || v.Scope == st.VariableScopeFilter)
				.Select(static v => new EgoKeyValueTable.RowItem(
					$"{v.DisplayName} ({v.Key})",
					$"[{v.ValueType}] · {v.Scope} · {v.Retention} · 默认：{v.DefaultValue} · 引用 {v.ReferenceCount}",
					v.Scope == "系统变量" ? CyberTokens.CyanBright : (v.Scope == "角色变量" ? CyberTokens.Gold : CyberTokens.LimeBright)))
				.ToArray();

			EgoClampedScroll.Render(ui, host, "vm_scr", st.VariableTableScroll, iw, height - 66f, (u, cw) =>
			{
				EgoKeyValueTable.Render(u, "vm_tbl", "变量名 / Key", "类型 · 作用域 · 保留范围 · 默认值", rows, cw - 6f, maxBodyHeight: 520f, minVisibleRows: 8);
			}, allowScroll: !st.HasAnyStudioModalOpen);
		}
	}

	private static void RenderBranchIndexView(EgoUi ui, EgoGuiCanvasHost host, StudioWorkbenchState st, float width, float height)
	{
		float iw = width - 24f;
		using (ui.Column("bi_col").Size(width, height).Pad(12f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
		{
			ui.Label("bi_t", $"分支索引 · 共 {st.NarrativeMap.BranchIndex.Count} 处互动分支（点击立即跳转至对应剧本积木）")
				.Bold().FontSize(14f).Color(CyberTokens.Violet);

			EgoClampedScroll.Render(ui, host, "bi_scr", st.BranchIndexScroll, iw, height - 58f, (u, cw) =>
			{
				using (u.Column("bi_list").Width(cw).Gap(8f))
				{
					if (st.NarrativeMap.BranchIndex.Count == 0)
					{
						u.Label("bi_emp", "当前剧本中尚无 @CHOICE 分支积木。可在「剧本」标签中点击「+ 分支选项」插入。")
							.FontSize(12.2f).Color(CyberTokens.TextMuted);
						return;
					}

					for (int i = 0; i < st.NarrativeMap.BranchIndex.Count; i++)
					{
						var br = st.NarrativeMap.BranchIndex[i];
						using (u.Key(i))
						using (var row = u.Column("__br").Width(cw - 6f).Pad(10f, 12f).Gap(5f)
							.Bg(CyberTokens.BgBlackBtn).HoverBg(CyberTokens.BgSettingCardHover)
							.Border(1.1f, CyberTokens.Violet).Radius(6f).Interactive())
						{
							using (u.Row("__brh").Width(cw - 30f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
							{
								u.Label("__brt", $"CH  {br.ChapterTitle}  ▸  BR  {br.PromptText}").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
								u.Label("__brc", $"{br.OptionLabels.Count} 选项 ↗").Bold().FontSize(11.2f).Color(CyberTokens.Violet);
							}
							u.Label("__bro", string.Join("   |   ", br.OptionLabels.Select((o, idx) => $"{(char)('A' + idx)}. {o}")))
								.FontSize(11.4f).Color(CyberTokens.CyanBright);

							if (row.Clicked())
								JumpToScriptBlock(st, br.ScriptPath, br.BlockIndex);
						}
					}
				}
			}, allowScroll: !st.HasAnyStudioModalOpen);
		}
	}

	// =========================================================================
	// Interactive Live VN Preview Playback Engine (called from Host _Process!)
	// =========================================================================

	public static bool TickLiveStoryPreview(StudioWorkbenchState st, float dt)
	{
		bool needsRedraw = false;
		if (st.PreviewFadeAlpha > 0f)
		{
			st.PreviewFadeAlpha = MathF.Max(0f, st.PreviewFadeAlpha - dt * 2.2f);
			needsRedraw = true;
		}

		if (!st.PreviewPlaying || st.ActiveModule != StudioTopModule.ScriptEditor)
			return needsRedraw;

		var doc = st.CurrentScript;
		var blk = st.CurrentBlock;
		if (doc is null || blk is null)
		{
			st.PreviewPlaying = false;
			return needsRedraw;
		}

		// Pause cleanly on interactive @CHOICE so user can click Option A / B / C on stage!
		if (blk.Kind == StudioBlockKind.Choice)
			return needsRedraw;

		string fullText = blk.Kind == StudioBlockKind.Dialogue
			? InterpolatePreviewVars(blk.Text, st)
			: DescribeBlock(blk).Summary;

		if (st.PreviewTypewriterChars < fullText.Length)
		{
			st.PreviewTypewriterChars = MathF.Min(fullText.Length, st.PreviewTypewriterChars + dt * 32f);
			return true;
		}

		float holdSec = blk.Kind switch
		{
			StudioBlockKind.Dialogue => 1.75f,
			StudioBlockKind.DuelTrigger => 2.1f,
			StudioBlockKind.SceneBg => 0.9f,
			_ => 0.45f,
		};
		st.PreviewAutoAdvanceTimer += dt;
		if (st.PreviewAutoAdvanceTimer >= holdSec)
		{
			AdvancePreviewStep(st, manualClick: false);
			return true;
		}

		return needsRedraw;
	}

	private static void AdvancePreviewStep(StudioWorkbenchState st, bool manualClick)
	{
		var doc = st.CurrentScript;
		var cur = st.CurrentBlock;
		if (doc is null || doc.Blocks.Count == 0)
			return;

		// On manual click while typewriter is still revealing, finish current line first!
		if (manualClick && cur is not null && cur.Kind == StudioBlockKind.Dialogue)
		{
			string full = InterpolatePreviewVars(cur.Text, st);
			if (st.PreviewTypewriterChars < full.Length - 0.5f)
			{
				st.PreviewTypewriterChars = full.Length;
				return;
			}
		}

		int next = st.SelectedBlockIdx + 1;

		// If exiting an @IF/@ELSE block or chosen @CHOICE branch, skip sibling branches cleanly!
		if (cur is not null && next < doc.Blocks.Count)
		{
			if (st.PreviewChoiceReturnBlock > 0 &&
				doc.Blocks[next].Kind == StudioBlockKind.Choice &&
				string.Equals(doc.Blocks[next].Param2, "era", StringComparison.OrdinalIgnoreCase))
			{
				next = st.PreviewChoiceReturnBlock;
				st.PreviewChoiceReturnBlock = -1;
			}
			else if (cur.Kind == StudioBlockKind.Condition && string.Equals(cur.Param1, "IF", StringComparison.OrdinalIgnoreCase))
			{
				bool condTrue = EvaluateSimplePreviewCondition(cur.Text, st);
				st.PreviewLastActionNote = condTrue ? "IF:成立" : "IF:跳过";
				if (!condTrue)
				{
					int ifIndent = CountIndent(cur.Indent);
					while (next < doc.Blocks.Count && CountIndent(doc.Blocks[next].Indent) > ifIndent)
						next++;
					if (next < doc.Blocks.Count && doc.Blocks[next].Kind == StudioBlockKind.Condition &&
						string.Equals(doc.Blocks[next].Param1, "ELSE", StringComparison.OrdinalIgnoreCase))
						next++; // enter @ELSE body directly!
				}
			}
			else if (doc.Blocks[next].Kind == StudioBlockKind.Condition &&
					 string.Equals(doc.Blocks[next].Param1, "ELSE", StringComparison.OrdinalIgnoreCase))
			{
				// We just finished the True branch -> skip @ELSE body!
				int elseIndent = CountIndent(doc.Blocks[next].Indent);
				next++;
				while (next < doc.Blocks.Count && CountIndent(doc.Blocks[next].Indent) > elseIndent)
					next++;
			}
		}

		// Stop playback cleanly on @RETURN
		if (cur?.Kind == StudioBlockKind.FlowControl &&
			string.Equals(cur.Param1, "RETURN", StringComparison.OrdinalIgnoreCase))
		{
			st.PreviewPlaying = false;
			st.PreviewLastActionNote = "本段剧情播放完毕";
			return;
		}

		// Skip pure comment lines during auto-play
		while (next < doc.Blocks.Count && doc.Blocks[next].Kind is StudioBlockKind.Comment or StudioBlockKind.RawCode)
			next++;

		if (next >= doc.Blocks.Count)
		{
			st.PreviewPlaying = false;
			st.PreviewLastActionNote = "已到达剧本末尾";
			return;
		}

		st.SelectedBlockIdx = next;
		st.PreviewLastBlockIdx = next;
		st.PreviewTypewriterChars = 0f;
		st.PreviewAutoAdvanceTimer = 0f;
		ApplyPreviewBlockSideEffect(st, doc.Blocks[next]);
	}

	private static void RestartCurrentEventPreview(StudioWorkbenchState st)
	{
		var doc = st.CurrentScript;
		if (doc is null || doc.Blocks.Count == 0)
			return;

		// Walk back to the enclosing @EVENT header
		int idx = Math.Clamp(st.SelectedBlockIdx, 0, doc.Blocks.Count - 1);
		while (idx > 0 && doc.Blocks[idx].Kind != StudioBlockKind.EventHeader)
			idx--;

		st.SelectedBlockIdx = idx;
		st.PreviewChoiceReturnBlock = -1;
		st.PreviewTypewriterChars = 0f;
		st.PreviewAutoAdvanceTimer = 0f;
		st.PreviewFadeAlpha = 0.85f;
		st.PreviewLastActionNote = "重新播放本段";
		st.PreviewPlaying = true;
		ApplyPreviewBlockSideEffect(st, doc.Blocks[idx]);
	}

	private static void ApplyPreviewBlockSideEffect(StudioWorkbenchState st, StudioScriptBlock? blk)
	{
		if (blk is null) return;
		if (blk.Kind is StudioBlockKind.SceneBg or StudioBlockKind.EventHeader)
			st.PreviewFadeAlpha = 0.72f;
		else if (blk.Kind == StudioBlockKind.Variable && !string.IsNullOrWhiteSpace(blk.Param1))
		{
			if (double.TryParse(blk.Param3, out double rhs))
			{
				double cur = st.PreviewSimVars.GetValueOrDefault(blk.Param1, 0);
				double nextVal = blk.Param2 switch
				{
					"+=" => cur + rhs,
					"-=" => cur - rhs,
					"*=" => cur * rhs,
					"/=" => Math.Abs(rhs) > 0.0001 ? cur / rhs : cur,
					_ => rhs,
				};
				st.PreviewSimVars[blk.Param1] = nextVal;
				st.PreviewLastActionNote = $"{blk.Param1} {blk.Param2} {blk.Param3}";
			}
		}
	}

	private static bool EvaluateSimplePreviewCondition(string expr, StudioWorkbenchState st)
	{
		if (string.IsNullOrWhiteSpace(expr)) return true;
		string[] ops = ["<=", ">=", "==", "!=", "<", ">"];
		foreach (string op in ops)
		{
			int pos = expr.IndexOf(op, StringComparison.Ordinal);
			if (pos <= 0) continue;
			string lhsKey = expr[..pos].Trim();
			string rhsRaw = expr[(pos + op.Length)..].Trim();
			if (double.TryParse(rhsRaw, out double rhs))
			{
				double lhs = st.PreviewSimVars.GetValueOrDefault(lhsKey, 4000);
				return op switch
				{
					"<=" => lhs <= rhs,
					">=" => lhs >= rhs,
					"==" => Math.Abs(lhs - rhs) < 0.001,
					"!=" => Math.Abs(lhs - rhs) >= 0.001,
					"<" => lhs < rhs,
					">" => lhs > rhs,
					_ => true,
				};
			}
		}
		return true;
	}

	private static string InterpolatePreviewVars(string text, StudioWorkbenchState st)
	{
		if (string.IsNullOrEmpty(text) || !text.Contains("${", StringComparison.Ordinal))
			return text;
		string res = text;
		foreach (var (k, v) in st.PreviewSimVars)
			res = res.Replace("${" + k + "}", v.ToString("0.#"), StringComparison.OrdinalIgnoreCase);
		res = res.Replace("${duel.phase}", "Main1", StringComparison.OrdinalIgnoreCase);
		res = res.Replace("${player.name}", EraGenderRules.DefaultPlayerName, StringComparison.OrdinalIgnoreCase);
		return res;
	}

	private static void FitFlowchartToViewport(StudioWorkbenchState st, StudioNarrativeMap map, float viewW, float viewH)
	{
		if (map.Nodes.Count == 0)
		{
			st.MapPanX = 24f;
			st.MapPanY = 24f;
			st.MapZoom = 0.95f;
			return;
		}
		float minX = map.Nodes.Min(static n => n.X);
		float minY = map.Nodes.Min(static n => n.Y);
		float maxX = map.Nodes.Max(static n => n.X) + 210f;
		float maxY = map.Nodes.Max(static n => n.Y) + 90f;
		float contentW = MathF.Max(220f, maxX - minX);
		float contentH = MathF.Max(120f, maxY - minY);
		float z = Math.Clamp(MathF.Min((viewW - 48f) / contentW, (viewH - 48f) / contentH), 0.45f, 1.15f);
		st.MapZoom = z;
		st.MapPanX = 24f - minX * z;
		st.MapPanY = 24f - minY * z;
	}

	private static (string Label, EgoColor Color) DescribeFlowNodeKind(string kind) => kind switch
	{
		"chapter" => ("CHAPTER · 章节", EgoColor.FromHex("#F43F5E")),
		"event" => ("⚡ EVENT · 入口", EgoColor.FromHex("#F43F5E")),
		"dialogue" => ("💬 剧情演出", EgoColor.FromHex("#0EA5E9")),
		"condition" => ("◇ 条件分支", EgoColor.FromHex("#F59E0B")),
		"branch" => ("⑂ 互动选项", EgoColor.FromHex("#8B5CF6")),
		"duel" => ("⚔ 立体决斗", EgoColor.FromHex("#EAB308")),
		"variable" => ("⚙ 变量变更", EgoColor.FromHex("#10B981")),
		_ => ("⏹ 节点终点", EgoColor.FromHex("#14B8A6")),
	};

	// =========================================================================
	// Helpers
	// =========================================================================

	private static void RenderInsertBlockChip(EgoUi ui, string id, string label, EgoColor col, Action onClick)
	{
		using var chip = ui.Row(id).Height(24f).Pad(0f, 8f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(col.WithAlpha(0.16f)).HoverBg(col.WithAlpha(0.28f))
			.Border(1f, col).Radius(4f).Interactive();
		ui.Label($"{id}_l", label).Bold().FontSize(10.6f).Color(col).NoWrap();
		if (chip.Clicked())
			onClick();
	}

	private static void InsertBlockAfterSelected(StudioWorkbenchState st, StudioBlockKind kind, StudioShellViews.Callbacks cb)
	{
		var doc = st.CurrentScript;
		if (doc is null) return;

		var blk = kind switch
		{
			StudioBlockKind.Dialogue => new StudioScriptBlock { Kind = kind, Speaker = "aria", Expression = "smile", Text = "新的一句台词……", Param1 = "dot", Indent = "\t" },
			StudioBlockKind.SpineCue => new StudioScriptBlock { Kind = kind, Title = "Spine 动态立绘", Param1 = "left", Param2 = "", Text = "idle", Expression = "happy", Param3 = "", Indent = "\t" },
			StudioBlockKind.SceneBg => new StudioScriptBlock { Kind = kind, Title = "场景切换", Param1 = "星光咖啡馆", Param2 = "fade", Param3 = "600", Indent = "\t" },
			StudioBlockKind.Audio => new StudioScriptBlock { Kind = kind, Title = "背景音乐 BGM", Param1 = "bgm/theme.ogg", Param2 = "80", Param3 = "true", Indent = "\t" },
			StudioBlockKind.Condition => new StudioScriptBlock { Kind = kind, Title = "条件分支", Param1 = "IF", Text = "duel.self_lp <= 3500", Indent = "\t" },
			StudioBlockKind.Choice => new StudioScriptBlock { Kind = kind, Title = "交互选项", Param1 = "opt_a", Text = "「相信你的卡组，继续前进！」", Param2 = "era", Indent = "\t" },
			StudioBlockKind.DuelTrigger => new StudioScriptBlock { Kind = kind, Title = "触发立体决斗", Param1 = "leon", Param2 = "builtin:vanguard_leon", Param3 = "single_1v1", Indent = "\t" },
			StudioBlockKind.Variable => new StudioScriptBlock { Kind = kind, Title = "DO", Param1 = "aria.favor", Param2 = "+=", Param3 = "5", Indent = "\t" },
			StudioBlockKind.FlowControl => new StudioScriptBlock { Kind = kind, Title = "结束返回", Param1 = "RETURN", Text = "true", Indent = "\t" },
			_ => new StudioScriptBlock { Kind = kind, Title = "注释", Text = "新增备注" },
		};

		int insertAt = doc.Blocks.Count == 0 ? 0 : Math.Clamp(st.SelectedBlockIdx + 1, 0, doc.Blocks.Count);
		doc.Blocks.Insert(insertAt, blk);
		st.SelectedBlockIdx = insertAt;
		doc.IsDirty = true;
		cb.OnRebuildFlowcharts();
	}

	private static (string Tag, EgoColor Color, string Summary, string RightMeta) DescribeBlock(StudioScriptBlock b) => b.Kind switch
	{
		StudioBlockKind.EventHeader => ("入口", EgoColor.FromHex("#F43F5E"), $"@{b.Param1} \"{b.Title}\"", b.Param1),
		StudioBlockKind.SceneBg => ("场景", CyberTokens.Mint, b.Param1, $"{b.Param2} {b.Param3}ms"),
		StudioBlockKind.Audio => ("音乐", EgoColor.FromHex("#FF85B3"), b.Param1, $"Vol {b.Param2}%"),
		StudioBlockKind.Dialogue => ("对话", CyberTokens.CyanBright, $"{b.Speaker}：{b.Text}", b.Expression),
		StudioBlockKind.SpineCue => ("Spine", CyberTokens.LimeBright, $"{b.Param1} 槽位 · {(string.IsNullOrEmpty(b.Param2) ? "角色默认" : b.Param2)} · {b.Text}", b.Expression),
		StudioBlockKind.Choice when string.Equals(b.Param2, "era", StringComparison.OrdinalIgnoreCase) => ("分支", CyberTokens.Violet, $"{b.Text}  ({b.Param1})", "CHOICE"),
		StudioBlockKind.Choice => ("选项", CyberTokens.Violet, $"{b.Text}  [{b.Param1}]", "BRANCH"),
		StudioBlockKind.Condition => ("条件", EgoColor.FromHex("#F59E0B"), string.Equals(b.Param1, "ELSE", StringComparison.OrdinalIgnoreCase) ? "@ELSE" : $"@{b.Param1} {b.Text}", b.Param1),
		StudioBlockKind.FlowControl => ("流控", EgoColor.FromHex("#14B8A6"), $"@{b.Param1} {b.Text}", b.Param1),
		StudioBlockKind.DuelTrigger => ("决斗", CyberTokens.Gold, $"vs {b.Param1}  ({b.Param2})", b.Param3),
		StudioBlockKind.Variable => ("变量", CyberTokens.CyanRule, $"{b.Param1} {b.Param2} {b.Param3}", string.IsNullOrWhiteSpace(b.Title) ? "SET" : b.Title),
		StudioBlockKind.Comment => ("笔记", CyberTokens.TextMuted, b.Text, ""),
		_ => ("代码", CyberTokens.SilverBorder, b.Text, "ERS"),
	};

	private static string FindLatestParamUpTo(StudioScriptDocument? doc, int maxIdx, StudioBlockKind kind, string fallback)
	{
		if (doc is null || doc.Blocks.Count == 0) return fallback;
		int limit = Math.Clamp(maxIdx, 0, doc.Blocks.Count - 1);
		for (int i = limit; i >= 0; i--)
		{
			if (doc.Blocks[i].Kind == kind && !string.IsNullOrWhiteSpace(doc.Blocks[i].Param1))
				return doc.Blocks[i].Param1;
		}
		return fallback;
	}

	private static string FindActiveEventName(StudioScriptDocument? doc, int blockIdx)
	{
		if (doc is null || doc.Blocks.Count == 0)
			return "duel_talk";
		int limit = Math.Clamp(blockIdx, 0, doc.Blocks.Count - 1);
		for (int i = limit; i >= 0; i--)
		{
			if (doc.Blocks[i].Kind == StudioBlockKind.EventHeader &&
				string.Equals(doc.Blocks[i].Param1, "EVENT", StringComparison.OrdinalIgnoreCase) &&
				!string.IsNullOrWhiteSpace(doc.Blocks[i].Title))
				return doc.Blocks[i].Title;
		}
		var firstEv = doc.Blocks.FirstOrDefault(static b =>
			b.Kind == StudioBlockKind.EventHeader &&
			string.Equals(b.Param1, "EVENT", StringComparison.OrdinalIgnoreCase) &&
			!string.IsNullOrWhiteSpace(b.Title));
		return firstEv?.Title ?? "duel_talk";
	}

	private static string FindLatestDialogueTextUpTo(StudioScriptDocument? doc, int maxIdx, StudioWorkbenchState st, string fallback)
	{
		if (doc is null || doc.Blocks.Count == 0) return fallback;
		int limit = Math.Clamp(maxIdx, 0, doc.Blocks.Count - 1);
		for (int i = limit; i >= 0; i--)
		{
			if (doc.Blocks[i].Kind == StudioBlockKind.Dialogue && !string.IsNullOrWhiteSpace(doc.Blocks[i].Text))
				return InterpolatePreviewVars(doc.Blocks[i].Text, st);
		}
		return fallback;
	}

	private static string FindLatestSpeakerUpTo(StudioScriptDocument? doc, int maxIdx, string fallback)
	{
		if (doc is null || doc.Blocks.Count == 0) return fallback;
		int limit = Math.Clamp(maxIdx, 0, doc.Blocks.Count - 1);
		for (int i = limit; i >= 0; i--)
		{
			if (doc.Blocks[i].Kind == StudioBlockKind.Dialogue && !string.IsNullOrWhiteSpace(doc.Blocks[i].Speaker))
				return doc.Blocks[i].Speaker;
		}
		return fallback;
	}

	private static string FindLatestExpressionUpTo(StudioScriptDocument? doc, int maxIdx, string fallback)
	{
		if (doc is null || doc.Blocks.Count == 0) return fallback;
		int limit = Math.Clamp(maxIdx, 0, doc.Blocks.Count - 1);
		for (int i = limit; i >= 0; i--)
		{
			if (doc.Blocks[i].Kind is StudioBlockKind.Dialogue or StudioBlockKind.SpineCue && !string.IsNullOrWhiteSpace(doc.Blocks[i].Expression))
				return doc.Blocks[i].Expression;
		}
		return fallback;
	}

	private static string TruncateSingleLine(string text, int maxChars)
	{
		if (string.IsNullOrEmpty(text)) return "";
		string clean = text.Replace("\r", "", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
		return clean.Length > maxChars ? clean[..maxChars] + "…" : clean;
	}

	private static int CountIndent(string? indent)
	{
		if (string.IsNullOrEmpty(indent)) return 0;
		int w = 0;
		foreach (char c in indent) w += c == '\t' ? 4 : 1;
		return w;
	}

	private static void JumpToScriptBlock(StudioWorkbenchState st, string scriptPath, int blockIdx, bool startPlaying = false)
	{
		int found = st.Scripts.FindIndex(d => string.Equals(d.FilePath, scriptPath, StringComparison.OrdinalIgnoreCase));
		if (found >= 0)
		{
			st.SelectedScriptIdx = found;
			st.SelectedBlockIdx = Math.Clamp(blockIdx, 0, Math.Max(0, st.Scripts[found].Blocks.Count - 1));
			st.ScriptViewMode = 0;
			st.ActiveModule = StudioTopModule.ScriptEditor;
			st.PreviewPlaying = startPlaying;
			st.PreviewTypewriterChars = startPlaying ? 0f : 999f;
			st.PreviewAutoAdvanceTimer = 0f;
			st.PreviewChoiceReturnBlock = -1;
			if (startPlaying)
				ApplyPreviewBlockSideEffect(st, st.CurrentBlock);
		}
	}
}
