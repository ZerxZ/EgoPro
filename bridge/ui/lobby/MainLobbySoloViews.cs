using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 单人模式 / 剧本与挑战组件化视图集（对齐参考图 5 / 图 6 / 图 7 / 图 8 / 图 9）：
/// - <see cref="RenderSoloHub"/>（推荐挑战 + 上次游玩 + 剧情一览 / 训练试手入口）
/// - <see cref="RenderSoloGateList"/>（左侧 3 列传送门方卡网格 + 右侧大图预览、传送门概述与「玩」按钮）
/// - <see cref="RenderSoloGateDetail"/>（横向连线章节节点轨 + 右侧节点详情面板与「登场卡片」入口）
/// - <see cref="RenderFeaturedCardsScreen"/>（登场卡片高清横排/网格展墙 + 点击复用 <see cref="CyberCardDetailPanel"/> 检视）
/// </summary>
public static class MainLobbySoloViews
{
	// =========================================================================
	// Screen 4: Solo Mode Hub (Reference Image 5)
	// =========================================================================

	public static void RenderSoloHub(EgoUi ui, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 24f + s.SafeLeft;
		float padR = 24f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 20f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		using (ui.Div("solo_hub_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "sh_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "sh", ViewText.Get("ui.lobby.main_lobby_solo.solo_hub"), vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					string eraTag = s.HasExternalEraScript
						? ViewText.Format("ui.lobby.main_lobby_solo.solo_hub.era_tag", ("loaded_scripts_count", s.LoadedScriptsCount))
						: ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.era_tag.2");
					ui.Label("sh_era", eraTag).Bold().FontSize(12.5f)
						.Color(s.HasExternalEraScript ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				});

			float contentW = MathF.Min(1260f, usableW);
			float startX = (vpW - contentW) * 0.5f;
			float bodyTop = padT + topBarH + MathF.Max(26f, (vpH - 580f) * 0.34f);

			using (ui.Column("sh_center")
				.Position(EgoPosition.Absolute).Inset(bodyTop, startX).Width(contentW).Gap(22f))
			{
				// Top Row: Left Purple "推荐" Group (2 cards) + Right "上次玩的" Card (Exact Image 5!)
				float recBoxW = MathF.Floor(contentW * 0.65f);
				float lastBoxW = MathF.Max(240f, contentW - recBoxW - 18f);
				const float topBoxH = 264f;

				using (ui.Row("sh_row1").Width(contentW).Height(topBoxH).Gap(18f).Align(EgoAlign.Stretch))
				{
					// Left: Purple-tinted "推荐" Box
					using (ui.Column("sh_rec_box").Size(recBoxW, topBoxH).Pad(14f, 16f).Gap(10f)
						.Bg(CyberTokens.PanelGlass)
						.Border(1.4f, CyberTokens.SilverBorderDim).Radius(10f))
					{
						ui.Label("sh_rec_l", ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_rec_l")).Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);

						float cardW = MathF.Floor((recBoxW - 32f - 12f) * 0.5f);
						float cardH = topBoxH - 60f;
						using (ui.Row("sh_rec_cards").Gap(12f).Align(EgoAlign.Center))
						{
							int count = Math.Min(2, s.SoloGates.Count);
							for (int i = 0; i < count; i++)
							{
								var gate = s.SoloGates[i];
								ulong tex = cb.ResolveCardArt(gate.CoverCardCode).TexId;
								if (CyberLobbyWidgets.BannerFeatureCard(
									ui, $"sh_rec_{i}", gate.Title, gate.ShortSubtitle,
									cardW, cardH, gate.AccentTop, gate.AccentBot,
									artTexId: tex, tag: gate.CategoryTag, hasAlert: gate.HasNewAlert))
								{
									OpenGateDetail(s, i);
								}
							}
						}
					}

					// Right: "上次玩的" Box
					using (ui.Column("sh_last_box").Size(lastBoxW, topBoxH).Pad(14f, 16f).Gap(10f)
						.Bg(CyberTokens.PanelGlass)
						.Border(1.3f, CyberTokens.SilverBorderDim).Radius(10f))
					{
						ui.Label("sh_last_l", ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_last_l")).Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);
						if (s.SoloGates.Count > 0)
						{
							int lastIdx = Math.Clamp(s.LastPlayedSoloGateIdx, 0, s.SoloGates.Count - 1);
							var gate = s.SoloGates[lastIdx];
							ulong tex = cb.ResolveCardArt(gate.CoverCardCode).TexId;
							if (CyberLobbyWidgets.BannerFeatureCard(
								ui, "sh_last_card", gate.Title, gate.ShortSubtitle,
								lastBoxW - 32f, topBoxH - 60f, gate.AccentTop, gate.AccentBot,
								artTexId: tex, tag: ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_last_card")))
							{
								OpenGateDetail(s, lastIdx);
							}
						}
					}
				}

				// Bottom Row: Two Wide Banner Cards ("故事与剧本一览" & "训练和展开试手一览") — Exact Image 5!
				float botW = MathF.Floor((contentW - 18f) * 0.5f);
				const float botH = 148f;
				using (ui.Row("sh_row2").Width(contentW).Height(botH).Gap(18f).Align(EgoAlign.Center))
				{
					int cover0 = s.SoloGates.Count > 0 ? s.SoloGates[0].CoverCardCode : 0;
					if (CyberLobbyWidgets.BannerFeatureCard(
						ui, "sh_all_stories", ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_all_stories"),
						ViewText.Format("ui.lobby.main_lobby_solo.solo_hub.sh_all_stories.2", ("count", s.SoloGates.Count)),
						botW, botH, CyberTokens.LimeTileTop, CyberTokens.LimeTileBot,
						artTexId: cb.ResolveCardArt(cover0).TexId,
						tag: ViewText.Format("ui.lobby.main_lobby_solo.solo_hub.sh_all_stories.3", ("count", s.SoloGates.Count)), hasAlert: s.SoloGates.Any(static g => g.HasNewAlert)))
					{
						s.SoloFilterTag = "all";
						s.SoloGateListScroll.ResetScroll();
						s.NavigateTo(LobbyScreen.SoloGateList);
					}

					int cover1 = s.SoloGates.Count > 1 ? s.SoloGates[1].CoverCardCode : cover0;
					if (CyberLobbyWidgets.BannerFeatureCard(
						ui, "sh_practice_all", ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_practice_all"),
						ViewText.Get("ui.lobby.main_lobby_solo.solo_hub.sh_practice_all.2"),
						botW, botH, CyberTokens.LimeTileTop, CyberTokens.LimeTileBot,
						artTexId: cb.ResolveCardArt(cover1).TexId,
						tag: "SOLITAIRE"))
					{
						cb.NotifyMissionProgress?.Invoke("solo_practice");
						string pid = MainLobbyViews.GetSelectedPlayerDeck(s)?.Id ?? MainLobbyViews.PlayerDeck;
						cb.StartSolitairePractice(pid);
					}
				}
			}
		}
	}

	// =========================================================================
	// Screen 5: 2-Column Story & Challenge Gate List (Reference Image 6)
	// =========================================================================

	public static void RenderSoloGateList(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 20f + s.SafeLeft;
		float padR = 20f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 18f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		var filtered = new List<(int OrigIdx, MainLobbyState.SoloGateItem Gate)>(s.SoloGates.Count);
		for (int i = 0; i < s.SoloGates.Count; i++)
		{
			var g = s.SoloGates[i];
			bool ok = s.SoloFilterTag switch
			{
				"practice" => !g.IsExternalEraScript,
				"erascript" => g.IsExternalEraScript,
				_ => true,
			};
			if (ok) filtered.Add((i, g));
		}

		if (filtered.Count > 0 && !filtered.Any(x => x.OrigIdx == s.SelectedSoloGateIdx))
			s.SelectedSoloGateIdx = filtered[0].OrigIdx;

		using (ui.Div("sgl_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "sgl_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "sgl", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl"), vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					if (CyberPrimitives.OvalPillButton(ui, "sgl_f_all", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl_f_all"), 86f, 34f, activeLime: s.SoloFilterTag == "all", fontSize: 13f))
					{ s.SoloFilterTag = "all"; s.SoloGateListScroll.ResetScroll(); }
					if (CyberPrimitives.OvalPillButton(ui, "sgl_f_pr", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl_f_pr"), 104f, 34f, activeLime: s.SoloFilterTag == "practice", fontSize: 13f))
					{ s.SoloFilterTag = "practice"; s.SoloGateListScroll.ResetScroll(); }
					if (CyberPrimitives.OvalPillButton(ui, "sgl_f_era", "EraScript", 104f, 34f, activeLime: s.SoloFilterTag == "erascript", fontSize: 13f))
					{ s.SoloFilterTag = "erascript"; s.SoloGateListScroll.ResetScroll(); }
				});

			float bodyTop = padT + topBarH + 16f;
			float bodyH = MathF.Max(260f, vpH - bodyTop - padB);
			float leftW = MathF.Floor(usableW * 0.56f);
			float rightW = MathF.Max(280f, usableW - leftW - 22f);
			var cbLocal = cb;

			using (ui.Row("sgl_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(usableW, bodyH).Gap(22f).Align(EgoAlign.Stretch))
			{
				// LEFT: 3-Column Clamped Scrollable Gate Grid (Exact Image 6!)
				using (ui.Column("sgl_left").Size(leftW, bodyH))
				{
					EgoClampedScroll.Render(ui, host, "sgl_scr", s.SoloGateListScroll, leftW, bodyH, (u, cw) =>
					{
						if (filtered.Count == 0)
						{
							u.Label("sgl_empty", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl_empty"))
								.Width(cw - 16f).FontSize(14f).Color(CyberTokens.TextMuted).Pad(18f);
							return;
						}

						int cols = cw >= 620f ? 3 : 2;
						const float gap = 12f;
						float tileW = MathF.Floor((cw - 8f - gap * (cols - 1)) / cols);
						const float tileH = 140f;

						using (u.Grid("sgl_grid", EgoGridTemplate.RepeatFr(cols)).Width(cw - 4f).Gap(gap).Pad(4f, 2f))
						{
							for (int i = 0; i < filtered.Count; i++)
							{
								(int origIdx, var gate) = filtered[i];
								bool isSel = origIdx == s.SelectedSoloGateIdx;
								ulong tex = cbLocal.ResolveCardArt(gate.CoverCardCode).TexId;
								using (u.Key(gate.Id))
								{
									if (CyberLobbyWidgets.BannerFeatureCard(
										u, "sgl_tile", gate.Title, "", tileW, tileH,
										gate.AccentTop, gate.AccentBot, artTexId: tex,
										selected: isSel, tag: gate.CategoryTag, hasAlert: gate.HasNewAlert))
									{
										s.SelectedSoloGateIdx = origIdx;
										s.SoloOverviewScroll.ResetScroll();
									}
								}
							}
						}
					}, wheelStepPx: 54f, allowScroll: !s.HasAnyModalOverlay);
				}

				// RIGHT: Wide Hero Preview + Angled "📖 传送门概述" Card + Giant Acid-Lime "玩" CTA (Exact Image 6!)
				using (ui.Column("sgl_right").Size(rightW, bodyH).Gap(14f).Justify(EgoJustify.SpaceBetween))
				{
					if (s.SoloGates.Count > 0)
					{
						int selIdx = Math.Clamp(s.SelectedSoloGateIdx, 0, s.SoloGates.Count - 1);
						var gate = s.SoloGates[selIdx];

						// Wide Hero Banner
						float heroH = MathF.Min(230f, bodyH * 0.38f);
						ulong coverTex = cb.ResolveCardArt(gate.CoverCardCode).TexId;
						using (ui.Row("sgl_hero").Size(rightW, heroH).Shrink(0f).Pad(16f, 20f).Gap(16f).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgSettingCard).Grad(ui, CyberTokens.LimeSelectedTint, 135f)
							.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
							.Overflow(EgoOverflow.Hidden))
						{
							if (coverTex != 0UL)
							{
								float ah = heroH - 28f;
								float aw = MathF.Floor(ah * 0.70f);
								using (ui.Div("sgl_haf").Size(aw + 6f, ah + 6f).Pad(3f).Shrink(0f)
									.Bg(CyberTokens.BgVoid).Border(1.6f, CyberTokens.LimeBright).Radius(4f))
								{
									ui.Image("sgl_hai", coverTex).Size(aw, ah);
								}
							}
							using (ui.Column("sgl_htxt").Grow(1f).Gap(6f))
							{
								ui.Label("sgl_htag", gate.CategoryTag).Bold().FontSize(12f).Color(CyberTokens.LimeBright);
								ui.Label("sgl_htitle", gate.Title).Bold().FontSize(22f).Color(CyberTokens.TextPrimary);
								ui.Label("sgl_hsub", gate.ShortSubtitle).Width(MathF.Max(120f, rightW - 200f)).FontSize(13f).Color(CyberTokens.TextPrimary);
							}
						}

						// "📖 传送门概述" Angled Tab + Scrollable Description Well
						float overviewH = MathF.Max(140f, bodyH - heroH - 88f);
						using (ui.Column("sgl_ov_box").Size(rightW, overviewH).Pad(0f).Gap(0f)
							.Bg(CyberTokens.BgSettingCard).Border(1.3f, CyberTokens.SilverBorderDim).Radius(6f)
							.Overflow(EgoOverflow.Hidden))
						{
							using (ui.Row("sgl_ov_tab").Width(MathF.Min(240f, rightW * 0.56f)).Height(34f).Pad(0f, 14f).Gap(7f).Shrink(0f)
								.Align(EgoAlign.Center)
								.Bg(CyberTokens.Accent).Chamfer(0f, 16f, 0f, 0f))
							{
								CyberIcons.Render(ui, "sgl_ov_ic", CyberIcon.BookOpen, 15f, CyberTokens.LimeTextDark);
								ui.Label("sgl_ov_tt", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl_ov_tt")).Bold().FontSize(14f).Color(CyberTokens.LimeTextDark);
							}

							using (ui.Column("sgl_ov_body").Grow(1f).Pad(12f, 16f))
							{
								EgoClampedScroll.Render(ui, host, "sgl_ov_scr", s.SoloOverviewScroll, rightW - 32f, overviewH - 58f, (u, cw) =>
								{
									u.Label("sgl_ov_txt", gate.Overview).Width(cw - 4f).FontSize(14.2f).Color(CyberTokens.TextPrimary);
								}, allowScroll: !s.HasAnyModalOverlay);
							}
						}

						// Giant Glowing Acid-Lime "玩" CTA
						if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "sgl_play", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_list.sgl_play"), rightW, 56f, 22f))
							OpenGateDetail(s, selIdx);
					}
				}
			}
		}
	}

	// =========================================================================
	// Screen 6: Chapter Progression Track + Right Slide-Over Detail Panel (Reference Images 7 & 8)
	// =========================================================================

	public static void RenderSoloGateDetail(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		if (s.SoloGates.Count == 0)
		{
			s.NavigateBack();
			return;
		}

		int gIdx = Math.Clamp(s.SelectedSoloGateIdx, 0, s.SoloGates.Count - 1);
		var gate = s.SoloGates[gIdx];
		int nodeIdx = Math.Clamp(s.SelectedChapterNodeIdx, 0, Math.Max(0, gate.Nodes.Count - 1));
		s.SelectedChapterNodeIdx = nodeIdx;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 22f + s.SafeLeft;
		float padR = 22f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		const float topBarH = 56f;

		using (ui.Div("sgd_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "sgd_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "sgd", gate.Title, vpW, padL, padT,
				onBack: () =>
				{
					if (s.SoloNodeDrawerOpen) s.SoloNodeDrawerOpen = false;
					else s.NavigateBack();
				},
				rightExtra: () =>
				{
					int doneCnt = gate.Nodes.Count(static n => n.Completed);
					ui.Label("sgd_prog", ViewText.Format("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_prog", ("done_cnt", doneCnt), ("count", gate.Nodes.Count))).Bold().FontSize(14f).Color(CyberTokens.LimeBright);
					if (CyberPrimitives.OvalPillButton(ui, "sgd_cards", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_cards"), 104f, 34f, borderOverride: CyberTokens.CyanBright, fontSize: 13f))
						OpenFeaturedCards(s, gate);
				});

			// Horizontal Connected Chapter Progression Track (Exact Images 7 & 8!)
			float trackAreaW = s.SoloNodeDrawerOpen ? MathF.Max(260f, vpW * 0.36f) : (vpW - padL - padR);
			float trackY = vpH * 0.42f;
			using (ui.Row("sgd_track")
				.Position(EgoPosition.Absolute).Inset(trackY, padL).Size(trackAreaW, 180f)
				.Justify(s.SoloNodeDrawerOpen ? EgoJustify.Start : EgoJustify.Center)
				.Align(EgoAlign.Center).Gap(0f))
			{
				ulong portrait = s.WorldSaveCatalog?.CurrentSlot is { } current
					? cb.ResolvePlayerPortrait?.Invoke(current.PlayerPortraitId, current.PlayerGender).TexId ?? 0 : 0;
				for (int i = 0; i < gate.Nodes.Count; i++)
				{
					var node = gate.Nodes[i];
					if (s.SoloNodeDrawerOpen && Math.Abs(i - nodeIdx) > 1)
						continue;

					if (i > 0 && (!s.SoloNodeDrawerOpen || i > Math.Max(0, nodeIdx - 1)))
					{
						using (ui.Div($"sgd_conn_{i}").Size(36f, 4f).Shrink(0f)
							.Bg(CyberTokens.LimeBright).Shadow(0f, 0f, 10f, CyberTokens.LimeGlow))
						{ }
					}

					bool sel = i == nodeIdx;
					if (CyberLobbyWidgets.ChapterTimelineNode(
						ui, $"sgd_node_{i}", node.KindLabel, node.Glyph, node.DifficultyStars,
						selected: sel, completed: node.Completed, playerAvatarTexId: portrait))
					{
						s.SelectedChapterNodeIdx = i;
						s.SoloNodeDrawerOpen = true;
					}
				}
			}

			// Bottom hint when drawer is collapsed
			if (!s.SoloNodeDrawerOpen)
			{
				using (ui.Row("sgd_tip")
					.Position(EgoPosition.Absolute).Inset(vpH - 72f - s.SafeBottom, padL).Size(vpW - padL - padR, 42f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					ui.Label("sgd_tipt", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_tipt")).Bold().FontSize(14f).Color(CyberTokens.CyanBright);
				}
			}

			// Right Slide-Over Node Detail Panel (Exact Reference Image 8!)
			if (s.SoloNodeDrawerOpen && gate.Nodes.Count > 0)
			{
				var activeNode = gate.Nodes[nodeIdx];
				float panelW = MathF.Min(vpW * 0.64f, 920f);
				float panelH = vpH - (padT + topBarH + 2f);
				float panelX = vpW - panelW;
				float panelY = padT + topBarH + 2f;

				using (ui.Column("sgd_drawer")
					.Position(EgoPosition.Absolute).Inset(panelY, panelX).Size(panelW, panelH)
					.Pad(0f).Gap(0f)
					.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
					.Border(1.4f, CyberTokens.CyanHairline)
					.Shadow(-14f, 0f, 36f, MainLobbyViews.Shade)
					.CapturePointer())
				{
					// Drawer Header ("剧情 / 练习 / 决斗" + Golden "COMPLETE!!")
					using (ui.Row("sgd_dh").Size(panelW, 52f).Pad(0f, 24f).Shrink(0f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgHeaderBar))
					{
						ui.Label("sgd_dht", $"{activeNode.KindLabel} · {activeNode.Title}").Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
						if (activeNode.Completed)
							ui.Label("sgd_comp", "COMPLETE!!").Bold().FontSize(18f).Color(CyberTokens.Gold);
					}
					CyberPrimitives.CyanGlowDivider(ui, "sgd_ddiv", panelW);

					// Body Split: Left Tall Cover Art + Right Featured Cards Row, Objective Well, Giant Acid-Lime "玩"
					float bodyH = MathF.Max(220f, panelH - 54f);
					float artW = Math.Clamp(panelW * 0.44f, 220f, 360f);
					float artH = MathF.Min(bodyH - 48f, artW * 1.42f);
					float colW = MathF.Max(240f, panelW - artW - 72f);

					using (ui.Row("sgd_dbody").Size(panelW, bodyH).Pad(24f, 26f).Gap(22f).Align(EgoAlign.Stretch))
					{
						// Left Cover Art Frame
						ulong artTex = cb.ResolveCardArt(gate.CoverCardCode).TexId;
						using (ui.Column("sgd_art_col").Width(artW).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
						using (ui.Div("sgd_art_fr").Size(artW, artH).Pad(4f)
							.Bg(CyberTokens.BgSettingCard).Grad(ui, CyberTokens.LimeSelectedTint, 135f)
							.Border(1.6f, CyberTokens.SilverBorder).Radius(6f)
							.Shadow(0f, 10f, 26f, MainLobbyViews.Shade))
						{
							if (artTex != 0UL)
								ui.Image("sgd_art_i", artTex).Size(artW - 8f, artH - 8f);
							else
							{
								using (ui.Column("sgd_art_ph").Size(artW - 8f, artH - 8f)
									.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(8f))
								{
									ui.Label("sgd_aph_g", activeNode.Glyph).Bold().FontSize(60f).Color(CyberTokens.LimeBright);
									ui.Label("sgd_aph_t", gate.Title).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
								}
							}
						}

						// Right Info & Play CTA Column
						using (ui.Column("sgd_info_col").Width(colW).Grow(1f).Justify(EgoJustify.SpaceBetween).Gap(14f))
						{
							using (ui.Column("sgd_info_top").Width(colW).Gap(14f))
							{
								// "登场卡片 >" Row (Opens Reference Image 9 Featured Cards Screen!)
								if (CyberPrimitives.SubmenuRow(ui, "sgd_feat_btn", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_cards"), colW, 48f, rightHint: ViewText.Format("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_feat_btn", ("length", gate.FeaturedCardCodes.Length))))
									OpenFeaturedCards(s, gate);

								// Node Objective & Reward Well
								using (ui.Column("sgd_well").Width(colW).Pad(16f, 18f).Gap(10f)
									.Bg(CyberTokens.PanelGlass)
									.Border(1.2f, CyberTokens.SilverBorderDim).Radius(6f))
								{
									ui.Label("sgd_w_h", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_w_h")).Bold().FontSize(13f).Color(CyberTokens.CyanBright);
									ui.Label("sgd_w_b", activeNode.Summary).Width(colW - 36f).FontSize(14f).Color(CyberTokens.TextPrimary);
									CyberPrimitives.CyanGlowDivider(ui, "sgd_w_d", colW - 36f);
									ui.Label("sgd_w_rh", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_w_rh")).FontSize(12f).Color(CyberTokens.TextMuted);
									ui.Label("sgd_w_rv", activeNode.Completed ? ViewText.Format("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_w_rv", ("reward_label", activeNode.RewardLabel)) : activeNode.RewardLabel)
										.Bold().FontSize(16f).Color(activeNode.Completed ? CyberTokens.LimeBright : CyberTokens.Gold);
								}
							}

							// Bottom Massive Glowing Acid-Lime "玩" CTA
							if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "sgd_play_node", ViewText.Get("ui.lobby.main_lobby_solo.solo_gate_detail.sgd_play_node"), colW, 56f, 22f))
							{
								s.LastPlayedSoloGateIdx = gIdx;
								LaunchSoloNode(s, gate, activeNode, in cb);
							}
						}
					}
				}
			}
		}
	}

	// =========================================================================
	// Screen 7: Featured Cards Gallery (Reference Image 9)
	// =========================================================================

	public static void RenderFeaturedCardsScreen(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 24f + s.SafeLeft;
		float padR = 24f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 18f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		using (ui.Div("fc_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "fc_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "fc", s.FeaturedCardsTitle, vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					if (CyberPrimitives.OvalPillButton(ui, "fc_tog", s.ShowDeckOwnedCount ? ViewText.Get("ui.lobby.main_lobby_solo.featured_cards_screen.fc_tog") : ViewText.Get("ui.lobby.main_lobby_solo.featured_cards_screen.fc_tog.2"), 136f, 34f, activeLime: s.ShowDeckOwnedCount, fontSize: 13f))
						s.ShowDeckOwnedCount = !s.ShowDeckOwnedCount;
				});

			float bodyTop = padT + topBarH + 22f;
			float bodyH = MathF.Max(220f, vpH - bodyTop - padB);
			var cbLocal = cb;

			using (ui.Column("fc_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL).Size(usableW, bodyH))
			{
				EgoClampedScroll.Render(ui, host, "fc_scr", s.FeaturedCardsScroll, usableW, bodyH, (u, cw) =>
				{
					if (s.FeaturedCardCodes.Count == 0)
					{
						u.Label("fc_empty", ViewText.Get("ui.lobby.main_lobby_solo.featured_cards_screen.fc_empty")).FontSize(15f).Color(CyberTokens.TextMuted).Pad(24f);
						return;
					}

					int cols = cw >= 1220f ? 8 : (cw >= 920f ? 6 : (cw >= 640f ? 4 : 3));
					const float gap = 14f;
					float cardW = MathF.Floor((cw - 10f - gap * (cols - 1)) / cols);
					float artH = MathF.Floor(cardW * 1.44f);

					using (u.Grid("fc_grid", EgoGridTemplate.RepeatFr(cols)).Width(cw - 6f).Gap(gap).Pad(6f, 2f))
					{
						for (int i = 0; i < s.FeaturedCardCodes.Count; i++)
						{
							int code = s.FeaturedCardCodes[i];
							NamedCard? nc = cbLocal.LookupCard(code);
							CyberDeckBoxCard.CardVisual vis = cbLocal.ResolveCardArt(code);
							int ctype = nc?.Type ?? vis.CardType;

							using (u.Key(i))
							using (var tile = u.Column("fc_card").Width(cardW).Gap(4f).Align(EgoAlign.Center).Interactive())
							{
								bool hov = tile.Result().Hovered;
								if (s.ShowDeckOwnedCount)
								{
									(string badge, EgoColor bCol) = ResolveCardKindTag(ctype);
									using (u.Row("fc_tag_r").Width(cardW).Justify(EgoJustify.End))
									using (u.Row("fc_tag").Height(20f).Pad(0f, 8f).Align(EgoAlign.Center)
										.Bg(bCol).Radius(3f))
									{
										u.Label("fc_tag_t", badge).Bold().FontSize(11f).Color(EgoColor.White);
									}
								}

								using (u.Div("fc_af").Size(cardW, artH).Pad(2.5f)
									.Bg(CyberTokens.ResolveCardFrameBg(ctype))
									.Border(hov ? 2.4f : 1.5f, hov ? CyberTokens.LimeBright : CyberTokens.ResolveCardFrameBorder(ctype))
									.Radius(4f)
									.Shadow(0f, 6f, hov ? 18f : 10f, hov ? CyberTokens.LimeGlow : EgoColor.FromRgba(0, 0, 0, 170)))
								{
									if (vis.TexId != 0UL)
										u.Image("fc_ai", vis.TexId).Size(cardW - 5f, artH - 5f);
									else
									{
										using (u.Row("fc_ph").Size(cardW - 5f, artH - 5f)
											.Justify(EgoJustify.Center).Align(EgoAlign.Center).Bg(CyberTokens.BgBlackBtn))
										{
											u.Label("fc_phg", "◈").Bold().FontSize(22f).Color(CyberTokens.CyanBright);
										}
									}
								}

								string nm = nc?.Name ?? $"#{code}";
								u.Label("fc_nm", nm.Length > 9 ? nm[..8] + "…" : nm).Bold().FontSize(11.8f)
									.Color(hov ? CyberTokens.LimeBright : CyberTokens.TextPrimary);

								if (tile.Clicked())
								{
									s.InspectedFeaturedCardCode = code;
									s.FeaturedCardDetailScroll.ResetScroll();
								}
							}
						}
					}
				}, wheelStepPx: 54f, allowScroll: !s.HasAnyModalOverlay);
			}
		}

		// Click-to-Inspect Card Detail Lightbox (reuses unified CyberCardDetailPanel!)
		if (s.InspectedFeaturedCardCode > 0)
			RenderFeaturedCardLightbox(ui, host, s, in cb);
	}

	private static void RenderFeaturedCardLightbox(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		int code = s.InspectedFeaturedCardCode;
		NamedCard? nc = cb.LookupCard(code);
		CyberDeckBoxCard.CardVisual vis = cb.ResolveCardArt(code);

		using (var scrim = ui.Div("fcl_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(110).Interactive().CapturePointer())
		{
			if (scrim.Clicked())
				s.InspectedFeaturedCardCode = 0;
		}

		float mw = MathF.Min(420f, vpW - 40f);
		float mh = MathF.Min(600f, vpH - 48f);
		using (ui.Column("fcl_card")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.5f, (vpW - mw) * 0.5f).Size(mw, mh).ZIndex(111)
			.Pad(12f).Gap(8f)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.6f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 40f, MainLobbyViews.Shade)
			.CapturePointer())
		{
			bool isMon = nc is not null && nc.HasType(CardType.Monster);
			bool isLink = nc is not null && nc.HasType(CardType.Link);
			var model = new CyberCardDetailPanel.Model
			{
				CardCode = code,
				Title = nc?.Name ?? $"Card #{code}",
				CardType = nc?.Type ?? vis.CardType,
				Attribute = nc?.Attribute ?? 0,
				Race = nc?.Race ?? 0,
				Level = nc is not null ? (nc.Level & 0xFF) : 0,
				BaseLevel = nc is not null ? (nc.Level & 0xFF) : 0,
				LinkMarker = nc?.LinkMarker ?? 0,
				LScale = nc?.LScale ?? 0,
				RScale = nc?.RScale ?? 0,
				HasStats = isMon,
				AtkDisplay = isMon ? (nc!.Attack < 0 ? "?" : nc.Attack.ToString()) : "",
				DefDisplay = isMon && !isLink ? (nc!.Defense < 0 ? "?" : nc.Defense.ToString()) : "",
				GenderLabel = isMon ? cb.ResolveMonsterGender(code).ToDisplayName() : "",
				Description = nc?.Description ?? ViewText.Get("ui.lobby.main_lobby_solo.featured_card_lightbox.model"),
				ArtTexId = vis.TexId,
				ArtAspect = 0.69f,
			};

			CyberCardDetailPanel.Render(
				ui, "fcl_det", model,
				width: mw - 24f, availHeight: mh - 24f,
				renderHeaderRight: () =>
				{
					if (CyberPrimitives.CircleCloseButton(ui, "fcl_x", 26f))
						s.InspectedFeaturedCardCode = 0;
				},
				hostForWheelScroll: host,
				externalDescScroll: s.FeaturedCardDetailScroll);
		}
		host.ScrollConsumedThisFrame = true;
	}

	private static (string Badge, EgoColor Color) ResolveCardKindTag(int cardType)
	{
		if ((cardType & (int)CardType.Link) != 0) return ("LINK", EgoColor.FromHex("#1976D2"));
		if ((cardType & (int)CardType.Xyz) != 0) return ("XYZ", EgoColor.FromHex("#B88918"));
		if ((cardType & (int)CardType.Synchro) != 0) return ("SYNC", EgoColor.FromHex("#6B7F99"));
		if ((cardType & (int)CardType.Fusion) != 0) return ("FUS", EgoColor.FromHex("#7B3FA8"));
		if ((cardType & (int)CardType.Spell) != 0) return (ViewText.Get("ui.lobby.main_lobby_solo.card_kind_tag"), EgoColor.FromHex("#168772"));
		if ((cardType & (int)CardType.Trap) != 0) return (ViewText.Get("ui.lobby.main_lobby_solo.card_kind_tag.2"), EgoColor.FromHex("#A83276"));
		return (ViewText.Get("ui.lobby.main_lobby_solo.card_kind_tag.3"), EgoColor.FromHex("#B86824"));
	}

	private static void OpenGateDetail(MainLobbyState s, int gateIdx)
	{
		s.SelectedSoloGateIdx = Math.Clamp(gateIdx, 0, Math.Max(0, s.SoloGates.Count - 1));
		s.LastPlayedSoloGateIdx = s.SelectedSoloGateIdx;
		s.SelectedChapterNodeIdx = 0;
		s.SoloNodeDrawerOpen = false;
		s.NavigateTo(LobbyScreen.SoloGateDetail);
	}

	private static void OpenFeaturedCards(MainLobbyState s, MainLobbyState.SoloGateItem gate)
	{
		s.FeaturedCardsTitle = ViewText.Format("ui.lobby.main_lobby_solo.open_featured_cards", ("title", gate.Title));
		s.FeaturedCardCodes.Clear();
		s.FeaturedCardCodes.AddRange(gate.FeaturedCardCodes);
		s.FeaturedCardsScroll.ResetScroll();
		s.InspectedFeaturedCardCode = 0;
		s.NavigateTo(LobbyScreen.FeaturedCards);
	}

	private static void LaunchSoloNode(
		MainLobbyState s, MainLobbyState.SoloGateItem gate, MainLobbyState.SoloNodeItem node, in MainLobbyViews.Callbacks cb)
	{
		string pDeck = !string.IsNullOrWhiteSpace(gate.PlayerDeckId)
			? gate.PlayerDeckId
			: (MainLobbyViews.GetSelectedPlayerDeck(s)?.Id ?? MainLobbyViews.PlayerDeck);
		string bDeck = !string.IsNullOrWhiteSpace(gate.BotDeckId)
			? gate.BotDeckId
			: (MainLobbyViews.GetSelectedBotDeck(s)?.Id ?? MainLobbyViews.BotDeck);

		cb.NotifySoloNodeLaunched?.Invoke(node.Id);

		if (node.NodeKind == "practice")
		{
			cb.StartSolitairePractice(pDeck);
			return;
		}

		bool enableVn = node.NodeKind == "story";
		string modeKey = !string.IsNullOrWhiteSpace(gate.ModeKey)
			? gate.ModeKey
			: (gate.Id == "gate_tag_synergy" ? "tag_2v2" : (gate.Id == "gate_match_bo3" ? "match_bo3" : "single_1v1"));
		cb.StartDuel(modeKey, pDeck, bDeck, pDeck, bDeck, false, enableVn);
	}
}
