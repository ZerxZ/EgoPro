using EgoGui.Core;
using EgoGui.Spine;
using EgoPro.Backend.Spine;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Interactive BYOD Spine Cut-In &amp; Portrait Preview Gallery built 100% in <see cref="EgoGui"/>.
/// Exercises the full <c>EgoGui.Core -> EgoGui.Spine -> EgoGuiLowLevelDrawer</c> pipeline (PMA, BlendModes,
/// ClippingAttachment, Multi-Page WebP, Two-Color Tint, and exact UI painter's-order sandwiching).
/// </summary>
public static class MainLobbySpineGalleryViews
{
	public sealed class GalleryState
	{
		public string SearchQuery = "";
		public EgoRect SearchBoxRect;
		public readonly EgoClampedScrollState ListScroll = new();
		public readonly EgoClampedScrollState AnimScroll = new();
		public int SelectedIndex = -1;
		public string? ActiveKey;
		public int LoadGeneration;
		public bool IsLoading;
		public string StatusMessage = "从左侧选择任意 Spine 素材开始预览";
		public ISpineSkeletonInstance? ActiveInstance;
		public SpineAssetDescriptor? ActiveDescriptor;
		public bool Loop = true;
		public bool Paused;
		public float TimeScale = 1.0f;
		public EgoSpineFitMode FitMode = EgoSpineFitMode.Contain;
		public float FillRatio = 0.85f;
	}

	public static void Render(
		EgoUi ui,
		EgoGuiCanvasHost host,
		MainLobbyState s,
		SpineAssetCatalog catalog,
		Action<SpineAssetDescriptor> selectDescriptor,
		Func<int, NamedCard?> lookupCard,
		Action goBack,
		Action toggleSubmenu)
	{
		GalleryState g = s.SpineGallery;
		g.SearchBoxRect = default;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = s.SafeLeft + 24f;
		float padR = s.SafeRight + 24f;
		float padT = s.SafeTop + 14f;
		float padB = s.SafeBottom + 16f;
		float availW = MathF.Max(680f, vpW - padL - padR);
		float availH = MathF.Max(420f, vpH - padT - padB);

		using var root = ui.Column("spine_gal_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Pad(padT, padR, padB, padL).Gap(12f)
			.Bg(CyberTokens.BgCyberBot).Grad(ui, CyberTokens.BgCyberTop, 180f);

		// Top Header Bar
		using (ui.Row("sg_header").Width(availW).Height(52f).Gap(12f).Align(EgoAlign.Center))
		{
			using (CyberPrimitives.SectionRibbon(ui, "sg_ribbon", 48f))
			{
				if (CyberPrimitives.CircleBackButton(ui, "sg_back", 38f))
					goBack();
				ui.Label("sg_title", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_title")).Bold().FontSize(20f).Color(EgoColor.White);
			}

			using (ui.Row("sg_count_pill").Height(28f).Pad(0f, 10f).Align(EgoAlign.Center)
				.Bg(CyberTokens.CyanRule.WithAlpha(0.18f)).Border(1f, CyberTokens.CyanRule).Radius(4f))
			{
				ui.Label("sg_count_txt", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_count_txt", ("count", catalog.Count))).Bold().FontSize(12.5f).Color(CyberTokens.CyanBright);
			}

			if (g.ActiveInstance is { } activeInst)
			{
				string verTag = ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.ver_tag", ("runtime_version", activeInst.Asset.RuntimeVersion), ("spine_version", activeInst.Asset.SpineVersion), ("page_count", activeInst.Asset.PageCount))
					+ (activeInst.Asset.AnyPagePremultipliedAlpha ? " · PMA" : " · Straight");
				using (ui.Row("sg_ver_pill").Height(28f).Pad(0f, 10f).Align(EgoAlign.Center)
					.Bg(CyberTokens.LimeSelectedTint).Border(1f, CyberTokens.LimeBright).Radius(4f))
				{
					ui.Label("sg_ver_txt", verTag).Bold().FontSize(12f).Color(CyberTokens.LimeBright);
				}
			}

			using (ui.Div("sg_hdr_spacer").Grow(1f)) { }

			if (CyberLobbyWidgets.TopIconAction(ui, "sg_sub", CyberIcon.Menu, ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_sub"), 68f, active: s.SubmenuOpen))
				toggleSubmenu();
		}

		CyberPrimitives.CyanGlowDivider(ui, "sg_div", availW);

		float bodyH = MathF.Max(300f, availH - 72f);
		float leftW = Math.Clamp(availW * 0.23f, 220f, 290f);
		float rightW = Math.Clamp(availW * 0.22f, 220f, 280f);
		float stageW = MathF.Max(260f, availW - leftW - rightW - 24f);

		// Filter catalog entries
		var filtered = new List<SpineAssetDescriptor>(catalog.Count);
		string q = (g.SearchQuery ?? "").Trim();
		for (int i = 0; i < catalog.Entries.Count; i++)
		{
			SpineAssetDescriptor item = catalog.Entries[i];
			if (q.Length == 0)
			{
				filtered.Add(item);
				continue;
			}
			if (item.Key.Contains(q, StringComparison.OrdinalIgnoreCase))
			{
				filtered.Add(item);
				continue;
			}
			if (item.CardId is { } cid && lookupCard(cid) is { } nc &&
				nc.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
			{
				filtered.Add(item);
			}
		}

		// Auto-select first available entry when entering gallery
		if (g.ActiveKey is null && !g.IsLoading && filtered.Count > 0)
			selectDescriptor(filtered[0]);

		using (ui.Row("sg_body").Width(availW).Height(bodyH).Gap(12f))
		{
			// 1. Left Column: Search + Asset List
			using (ui.Column("sg_left").Width(leftW).Height(bodyH).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(6f))
			{
				ui.Label("sg_list_hdr", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_list_hdr", ("count", filtered.Count), ("count2", catalog.Count))).Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);

				var searchBox = ui.Div("sg_search_slot").Width(leftW - 22f).Height(34f)
					.Bg(CyberTokens.BgInputDark).Border(1.2f, CyberTokens.CyanHairline).Radius(5f);
				g.SearchBoxRect = ui.GetLastRect(searchBox.Id);
				searchBox.Dispose();

				float listH = MathF.Max(140f, bodyH - 86f);
				if (filtered.Count == 0)
				{
					ui.Label("sg_empty", catalog.Count == 0
						? ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_empty")
						: ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_empty.2")).FontSize(12.5f).Color(CyberTokens.TextMuted);
				}
				else
				{
					const float rowH = 38f;
					int visibleCap = Math.Min(filtered.Count, 120);
					EgoClampedScroll.Render(ui, host, "sg_list_scr", g.ListScroll, leftW - 22f, listH, (u, cw) =>
					{
						using (u.Column("sg_list_in").Width(cw).Gap(4f))
						{
							for (int i = 0; i < visibleCap; i++)
							{
								SpineAssetDescriptor item = filtered[i];
								bool sel = string.Equals(item.Key, g.ActiveKey, StringComparison.OrdinalIgnoreCase);
								string displayTitle = item.Key;
								if (item.CardId is { } cid && lookupCard(cid) is { } nc && !string.IsNullOrWhiteSpace(nc.Name))
									displayTitle = $"{nc.Name} ({item.Key})";

								using var row = u.Row($"sg_item_{i}").Width(cw).Height(rowH).Pad(0f, 10f).Align(EgoAlign.Center)
									.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgSubmenuRow)
									.Border(sel ? 1.5f : 1f, sel ? CyberTokens.LimeBright : CyberTokens.CyanHairline)
									.Radius(4f).Interactive();

								u.Label($"sg_it_{i}", displayTitle).FontSize(12.5f).Bold(sel)
									.Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary)
									.Ellipsis().MaxLines(1);

								if (row.Clicked())
									selectDescriptor(item);
							}
						}
					});
				}
			}

			// 2. Center Stage: Background UI -> Live EgoGui ui.Spine(...) -> Foreground Controls!
			using (ui.Div("sg_stage_wrap").Width(stageW).Height(bodyH).Overflow(EgoOverflow.Hidden)
				.Bg(CyberTokens.BgSteelBot)
				.Border(1.5f, CyberTokens.CyanRule).Radius(8f))
			{
				// Stage background subtle framing stripes (BEHIND Spine)
				using (ui.Div("sg_stage_bg_top")
					.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(stageW, 40f)
					.Bg(CyberTokens.BgHeaderBar)) { }

				// LIVE SPINE MESH WIDGET (exact painter's order sandwiched inside EgoGui!)
				if (g.ActiveInstance is { } inst)
				{
					var opts = new EgoSpineDrawOptions(
						FitMode: g.FitMode,
						FillRatio: g.FillRatio,
						ManualScale: 1.0f,
						ManualOffset: EgoVec2.Zero,
						Tint: EgoColor.White,
						FlipY: true);

					float spineW = MathF.Max(64f, stageW - 24f);
					float spineH = MathF.Max(64f, bodyH - 104f);
					using (ui.Div("sg_spine_box").Position(EgoPosition.Absolute).Inset(40f, 12f).Size(spineW, spineH))
					{
						ui.Spine("sg_live_spine", inst, opts).Size(spineW, spineH);
					}
				}
				else
				{
					using (ui.Column("sg_stage_empty")
						.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(stageW, bodyH)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center))
					{
						ui.Label("sg_stage_msg", g.IsLoading ? ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_stage_msg") : g.StatusMessage)
							.Bold().FontSize(15f).Color(CyberTokens.CyanBright);
					}
				}

				// Foreground Top Status Overlay (IN FRONT OF Spine — proves strict painter's order!)
				using (ui.Row("sg_stage_top_hud")
					.Position(EgoPosition.Absolute).Inset(8f, 14f).Size(stageW - 28f, 26f).Align(EgoAlign.Center).Gap(10f))
				{
					string label = g.ActiveDescriptor is { } ad
						? (ad.CardId is { } cid && lookupCard(cid) is { } nc ? $"{nc.Name}  [{ad.Key}]" : ad.Key)
						: ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.label");
					ui.Label("sg_hud_name", label).Bold().FontSize(14f).Color(CyberTokens.TextPrimary);
					using (ui.Div("sg_hud_sp").Grow(1f)) { }
					if (g.ActiveInstance is { } instHud)
					{
						ui.Label("sg_hud_time", $"{instHud.CurrentAnimation ?? "-"}  {instHud.TrackTime:0.00}s / {instHud.AnimationDuration:0.00}s")
							.FontSize(12.5f).Color(CyberTokens.CyanBright);
					}
				}

				// Foreground Bottom Transport Controls Bar (IN FRONT OF Spine!)
				float btnW = MathF.Floor((stageW - 24f - 20f - 6f * 6f) / 7f);
				using (ui.Row("sg_transport")
					.Position(EgoPosition.Absolute).Inset(bodyH - 54f, 12f).Size(stageW - 24f, 44f).Pad(0f, 10f).Gap(6f)
					.Align(EgoAlign.Center)
					.Bg(CyberTokens.PanelGlass).Border(1.2f, CyberTokens.CyanHairline).Radius(6f))
				{
					if (TransportBtn(ui, "sg_prev", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_prev"), btnW, false) && filtered.Count > 1)
					{
						int curIdx = filtered.FindIndex(d => string.Equals(d.Key, g.ActiveKey, StringComparison.OrdinalIgnoreCase));
						int nextIdx = curIdx <= 0 ? filtered.Count - 1 : curIdx - 1;
						selectDescriptor(filtered[nextIdx]);
					}
					if (TransportBtn(ui, "sg_play", g.Paused ? ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_play") : ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_play.2"), btnW, !g.Paused))
						g.Paused = !g.Paused;
					if (TransportBtn(ui, "sg_replay", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_replay"), btnW, false) && g.ActiveInstance is { } instR)
					{
						string? anim = instR.CurrentAnimation ?? instR.ResolveDefaultAnimationName();
						if (anim is not null)
							instR.SetAnimation(0, anim, g.Loop, 0f);
						g.Paused = false;
					}
					if (TransportBtn(ui, "sg_loop", g.Loop ? ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_loop") : ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_loop.2"), btnW, g.Loop))
					{
						g.Loop = !g.Loop;
						if (g.ActiveInstance is { } instL)
						{
							string? anim = instL.CurrentAnimation ?? instL.ResolveDefaultAnimationName();
							if (anim is not null)
								instL.SetAnimation(0, anim, g.Loop, 0f);
						}
					}
					if (TransportBtn(ui, "sg_spd", $"{g.TimeScale:0.##}x", btnW, MathF.Abs(g.TimeScale - 1f) > 0.01f))
					{
						g.TimeScale = g.TimeScale switch
						{
							< 0.6f => 1.0f,
							< 1.2f => 1.5f,
							< 1.8f => 2.0f,
							_ => 0.5f,
						};
					}
					if (TransportBtn(ui, "sg_fit", g.FitMode == EgoSpineFitMode.Contain ? ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_fit") : ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_fit.2"), btnW, g.FitMode == EgoSpineFitMode.Cover))
					{
						g.FitMode = g.FitMode == EgoSpineFitMode.Contain ? EgoSpineFitMode.Cover : EgoSpineFitMode.Contain;
					}
					if (TransportBtn(ui, "sg_next", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_next"), btnW, false) && filtered.Count > 1)
					{
						int curIdx = filtered.FindIndex(d => string.Equals(d.Key, g.ActiveKey, StringComparison.OrdinalIgnoreCase));
						int nextIdx = (curIdx + 1) % filtered.Count;
						selectDescriptor(filtered[nextIdx]);
					}
				}
			}

			// 3. Right Inspector: Skeleton Metadata + Animations + Skins
			using (ui.Column("sg_right").Width(rightW).Height(bodyH).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(6f))
			{
				ui.Label("sg_ins_hdr", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_ins_hdr")).Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);

				if (g.ActiveInstance is { } instInfo)
				{
					EgoRect b = instInfo.Asset.SetupBounds;
					ui.Label("sg_meta_1", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_meta_1", ("spine_version", instInfo.Asset.SpineVersion), ("runtime_version", instInfo.Asset.RuntimeVersion))).FontSize(12f).Color(CyberTokens.TextPrimary);
					ui.Label("sg_meta_2", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_meta_2", ("page_count", instInfo.Asset.PageCount), ("value", $"{(instInfo.Asset.AnyPagePremultipliedAlpha ? "是" : "否")}"))).FontSize(12f).Color(CyberTokens.TextMuted);
					ui.Label("sg_meta_3", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_meta_3", ("width", $"{b.Width:0}"), ("height", $"{b.Height:0}"))).FontSize(12f).Color(CyberTokens.TextMuted);

					CyberPrimitives.CyanGlowDivider(ui, "sg_r_div1", rightW - 22f);
					ui.Label("sg_anim_hdr", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_anim_hdr", ("count", instInfo.Asset.AnimationNames.Count))).Bold().FontSize(12.5f).Color(CyberTokens.Gold);

					for (int i = 0; i < Math.Min(instInfo.Asset.AnimationNames.Count, 12); i++)
					{
						string animName = instInfo.Asset.AnimationNames[i];
						bool active = string.Equals(animName, instInfo.CurrentAnimation, StringComparison.Ordinal);
						using var btn = ui.Row($"sg_anim_{i}").Width(rightW - 22f).Height(32f).Pad(0f, 8f).Align(EgoAlign.Center)
							.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgSubmenuRow)
							.Border(active ? 1.4f : 1f, active ? CyberTokens.LimeBright : CyberTokens.CyanHairline)
							.Radius(4f).Interactive();
						ui.Label($"sg_an_t_{i}", animName).FontSize(12f).Bold(active)
							.Color(active ? CyberTokens.LimeBright : CyberTokens.TextPrimary)
							.Ellipsis().MaxLines(1);
						if (btn.Clicked())
						{
							instInfo.SetAnimation(0, animName, g.Loop, 0.12f);
							g.Paused = false;
						}
					}

					if (instInfo.Asset.SkinNames.Count > 1)
					{
						CyberPrimitives.CyanGlowDivider(ui, "sg_r_div2", rightW - 22f);
						ui.Label("sg_skin_hdr", ViewText.Format("ui.lobby.main_lobby_spine_gallery.render.sg_skin_hdr", ("count", instInfo.Asset.SkinNames.Count))).Bold().FontSize(12.5f).Color(CyberTokens.Violet);
						for (int i = 0; i < Math.Min(instInfo.Asset.SkinNames.Count, 6); i++)
						{
							string skinName = instInfo.Asset.SkinNames[i];
							using var sbtn = ui.Row($"sg_skin_{i}").Width(rightW - 22f).Height(30f).Pad(0f, 8f).Align(EgoAlign.Center)
								.Bg(CyberTokens.BgSubmenuRow).Border(1f, CyberTokens.CyanHairline).Radius(4f).Interactive();
							ui.Label($"sg_sk_t_{i}", skinName).FontSize(12f).Color(CyberTokens.TextPrimary);
							if (sbtn.Clicked())
								instInfo.SetSkin(skinName);
						}
					}
				}
				else
				{
					ui.Label("sg_meta_none", ViewText.Get("ui.lobby.main_lobby_spine_gallery.render.sg_meta_none")).FontSize(12.5f).Color(CyberTokens.TextMuted);
				}
			}
		}
	}

	private static bool TransportBtn(EgoUi ui, string id, string text, float width, bool active)
	{
		using var btn = ui.Row(id).Width(width).Height(38f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(1.2f, active ? CyberTokens.LimeBright : CyberTokens.CyanHairline)
			.Radius(4f).Interactive();
		ui.Label($"{id}_t", text).Bold(active).FontSize(11.5f).Color(active ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
		return btn.Clicked();
	}
}
