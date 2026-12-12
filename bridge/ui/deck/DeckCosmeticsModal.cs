using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡片灯箱与卡组饰品/封面展台弹窗（#pickup 3 卡扇形展台 + #case/#protector/#field/#mate）。
/// </summary>
public static class DeckCosmeticsModal
{
	public static void RenderCardExpandLightbox(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		NamedCard? card = s.InspectedCardCode > 0 ? cb.LookupCard(s.InspectedCardCode) : null;
		if (card is null)
		{
			s.CardExpandOpen = false;
			return;
		}

		ulong artTex = cb.RequestArtTexture(card.Id, card.Alias, card.Type, card.Attribute, true);
		float artAspect = 1f;
		if (host.TryGetRegisteredTexture(artTex, out Godot.Texture2D? regTex) && regTex is not null && regTex.GetHeight() > 0)
			artAspect = (float)regTex.GetWidth() / regTex.GetHeight();

		int limit = s.Session?.GetCardLimit(card.Id) ?? 3;
		int copies = s.Session?.CountEquivalentCopies(card.Id) ?? 0;
		int genesysPts = cb.ResolveGenesysPoints?.Invoke(card.Id, card.Alias) ?? 0;
		IReadOnlyList<string> sets = cb.ResolveSetcodes(card.Setcode);
		EraGender gender = cb.ResolveMonsterGender(card.Id);
		bool isMonster = card.HasType(CardType.Monster);

		bool canPrev = s.CanHistoryBack || TryFindAdjacentCatalogCode(s, card.Id, -1) > 0;
		bool canNext = s.CanHistoryForward || TryFindAdjacentCatalogCode(s, card.Id, +1) > 0;

		var model = new CyberCardLightbox.Model(
			Code: card.Id,
			Alias: card.Alias,
			Name: card.Name,
			Description: card.Description,
			CardType: card.Type,
			Attribute: card.Attribute,
			Race: card.Race,
			Level: card.Level,
			BaseLevel: card.Level,
			Attack: card.Attack,
			Defense: card.Defense,
			LinkMarker: card.LinkMarker,
			LScale: card.LScale,
			RScale: card.RScale,
			Ot: card.Ot,
			ArtTextureId: artTex,
			ArtAspect: artAspect,
			BanlistLimit: limit,
			GenesysPoints: genesysPts,
			GenderLabel: isMonster ? gender.ToDisplayName() : "",
			ArchetypeNames: sets,
			CanPrev: canPrev,
			CanNext: canNext,
			CompositeMode: s.CardExpandCompositeMode,
			ContextRightHint: ViewText.Format("ui.deck.deck_cosmetics_modal.card_expand_lightbox.model", ("copies", copies), ("limit", limit)),
			CopiesInDeck: copies,
			ShowDeckActions: !s.IsChangeSideMode,
			IsBookmarked: cb.IsCardBookmarked(card.Id),
			IsPickupCover: s.Session?.IsPickupCard(card.Id) ?? false,
			IsReadOnlyDeck: s.Session?.IsEditable != true,
			SafeLeft: s.SafeLeft,
			SafeTop: s.SafeTop,
			SafeRight: s.SafeRight,
			SafeBottom: s.SafeBottom,
			BaseZIndex: 88,
			FoilRarity: (byte)(cb.ResolveCardRarity?.Invoke(card.Id) ?? CardFoilRarity.Normal));

		var lightCb = new CyberCardLightbox.Callbacks
		{
			Close = () => s.CardExpandOpen = false,
			ToggleCardRarity = cb.ToggleCardRarity is not null
				? tier => cb.ToggleCardRarity(card.Id, (CardFoilRarity)tier)
				: null,
			NavigatePrev = () =>
			{
				if (s.CanHistoryBack)
				{
					s.HistoryBack();
					s.CardExpandDescScroll.ResetScroll();
				}
				else
				{
					int adj = TryFindAdjacentCatalogCode(s, card.Id, -1);
					if (adj > 0)
					{
						s.InspectCard(adj);
						s.CardExpandDescScroll.ResetScroll();
					}
				}
			},
			NavigateNext = () =>
			{
				if (s.CanHistoryForward)
				{
					s.HistoryForward();
					s.CardExpandDescScroll.ResetScroll();
				}
				else
				{
					int adj = TryFindAdjacentCatalogCode(s, card.Id, +1);
					if (adj > 0)
					{
						s.InspectCard(adj);
						s.CardExpandDescScroll.ResetScroll();
					}
				}
			},
			ToggleCompositeMode = () => s.CardExpandCompositeMode = !s.CardExpandCompositeMode,
			SaveCardImage = () => cb.SaveCardImage?.Invoke(card, artTex, artAspect, s.CardExpandCompositeMode),
			QuickSearchArchetype = !s.IsChangeSideMode ? cb.QuickSearchArchetype : null,
			ShowRelatedCards = !s.IsChangeSideMode ? () => cb.ShowRelatedCards(card.Id) : null,
			ToggleBookmark = !s.IsChangeSideMode ? () => cb.ToggleBookmark(card.Id, null) : null,
			TogglePickupCover = (!s.IsChangeSideMode && s.Session?.IsEditable == true) ? () => cb.TogglePickupCard(card.Id) : null,
			AddCopy = !s.IsChangeSideMode ? () => cb.AddCard(card.Id, DeckZoneKind.Main, -1) : null,
			RemoveCopy = !s.IsChangeSideMode ? () => RemoveOneMatchingCopy(s, cb, card.Id) : null,
		};

		CyberCardLightbox.Render(ui, host, s.CardExpandDescScroll, in model, in lightCb);
	}

	private static int TryFindAdjacentCatalogCode(DeckEditorState s, int currentCode, int delta)
	{
		IReadOnlyList<CardCatalogEntry> list = s.SearchResult.Items;
		if (list.Count < 2)
			return 0;
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Card.Id == currentCode)
			{
				int nextIdx = i + delta;
				if (nextIdx >= 0 && nextIdx < list.Count)
					return list[nextIdx].Card.Id;
				return 0;
			}
		}
		return 0;
	}

	private static void RemoveOneMatchingCopy(DeckEditorState s, DeckEditorViews.Callbacks cb, int code)
	{
		DeckEditSession? sess = s.Session;
		if (sess is null)
			return;
		int idx = FindIndexInZone(sess.Main, code);
		if (idx >= 0) { cb.RemoveCard(DeckZoneKind.Main, idx); return; }
		idx = FindIndexInZone(sess.Extra, code);
		if (idx >= 0) { cb.RemoveCard(DeckZoneKind.Extra, idx); return; }
		idx = FindIndexInZone(sess.Side, code);
		if (idx >= 0) cb.RemoveCard(DeckZoneKind.Side, idx);
	}

	private static int FindIndexInZone(IReadOnlyList<int> zone, int code)
	{
		for (int i = zone.Count - 1; i >= 0; i--)
		{
			if (zone[i] == code)
				return i;
		}
		return -1;
	}

	// =========================================================================
	// Master-Style "饰品变更" Modal
	// =========================================================================

	public static void RenderCosmeticsModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		DeckEditSession? sess = s.Session;
		DeckCosmeticsCatalog? catalog = cb.GetCosmeticsCatalog();
		if (sess is null || catalog is null)
		{
			s.CosmeticsModalOpen = false;
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 56f, 360f, 940f);
		float modalH = Math.Clamp(vpH - 48f, 420f, 720f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

		using (ui.Div("co_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.CosmeticsModalOpen = false;
		}

		DeckExtendedMetadata meta = sess.Metadata;
		CosmeticPresetOption curCase = catalog.ResolveCase(meta.CaseId);
		EgoColor caseAccent = EgoColor.FromHex(curCase.AccentHex);

		using (ui.Column("co_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(18f).Gap(10f).ZIndex(80)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 36f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			float innerW = modalW - 36f;

			using (ui.Row("co_hdr").Width(innerW).Height(40f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("co_ttl", ViewText.Format("ui.deck.deck_cosmetics_modal.cosmetics_modal.co_ttl", ("deck_name", sess.DeckName))).Bold().FontSize(18.5f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "co_close", 34f))
					s.CosmeticsModalOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "co_div", innerW);

			// Top Banner: 3-Card #pickup Stepped Fan Showcase
			using (ui.Row("co_fan_box").Width(innerW).Height(164f).Shrink(0f).Pad(10f, 16f).Gap(16f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba((byte)(caseAccent.R / 6), (byte)(caseAccent.G / 6), (byte)(caseAccent.B / 6), 236))
				.Border(1.4f, caseAccent).Chamfer(10f, 10f, 10f, 10f))
			{
				int[] pickups = meta.PickupCodes;
				int[] visualOrder = [1, 0, 2];
				using (ui.Row("co_fan_cards").Height(144f).Shrink(0f).Gap(10f).Align(EgoAlign.End))
				{
					for (int vi = 0; vi < visualOrder.Length; vi++)
					{
						int slotIdx = visualOrder[vi];
						bool isCenter = slotIdx == 0;
						float cw = isCenter ? 84f : 72f;
						float ch = MathF.Floor(cw * 1.44f);
						int code = slotIdx < pickups.Length ? pickups[slotIdx] : 0;

						using (ui.Key(slotIdx))
						using (ui.Column("co_pk_col").Width(cw).Height(isCenter ? 144f : 130f)
							.Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(3f))
						{
							if (code > 0)
							{
								NamedCard? nc = cb.LookupCard(code);
								ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, nc?.Type ?? 0, nc?.Attribute ?? 0, true);
								using var clk = ui.Div("co_pk_clk").Size(cw, ch).Interactive();
								DeckEditorViews.RenderArtCardBox(
									ui, "co_pk_art", cw, ch, tex,
									DuelHudPrompts.GetCardFrameBg(nc?.Type ?? 0),
									isCenter ? DeckEditorTheme.LimeBright : caseAccent,
									3, -1, -1, borderW: isCenter ? 2.2f : 1.5f, topRightTag: "★");
								if (clk.Clicked())
									cb.TogglePickupCard(code);
							}
							else
							{
								using (ui.Row("co_pk_emp").Size(cw, ch).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.SilverBorderDim).Radius(4f))
									ui.Label("co_pk_et", ViewText.Format("ui.deck.deck_cosmetics_modal.cosmetics_modal.co_pk_et", ("value", slotIdx + 1))).FontSize(12f).Color(DeckEditorTheme.TextMuted);
							}
						}
					}
				}

				using (ui.Column("co_fan_info").Grow(1f).Gap(6f))
				{
					ui.Label("cfi_1", ViewText.Format("ui.deck.deck_cosmetics_modal.cosmetics_modal.cfi_1", ("name", curCase.Name))).Bold().FontSize(15.5f).Color(caseAccent);
					ui.Label("cfi_2", ViewText.Format("ui.deck.deck_cosmetics_modal.cosmetics_modal.cfi_2", ("name", catalog.ResolveProtector(meta.ProtectorId).Name), ("name2", catalog.ResolveField(meta.FieldId).Name)))
						.FontSize(13.5f).Color(DeckEditorTheme.TextPrimary);
					ui.Label("cfi_3", ViewText.Format("ui.deck.deck_cosmetics_modal.cosmetics_modal.cfi_3", ("name", catalog.ResolveMate(meta.MateId).Name))).FontSize(13f).Color(DeckEditorTheme.TextMuted);
					ui.Label("cfi_4", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.cfi_4"))
						.Width(MathF.Max(180f, innerW - 290f)).FontSize(12f).Color(DeckEditorTheme.TextMuted);
				}
			}

			// Scrollable 4-Category Preset Grid
			float scH = MathF.Max(160f, modalH - 298f);
			EgoClampedScroll.Render(ui, host, "co_scroll", s.CosmeticsScroll, innerW, scH, (u, cw) =>
			{
				using (u.Column("co_body").Width(cw).Shrink(0f).Gap(12f))
				{
					RenderOptionSection(u, "case", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.case"), catalog.Cases, meta.CaseId, cw, id =>
						cb.ApplyCosmetics(id, meta.ProtectorId, meta.FieldId, meta.MateId));

					RenderOptionSection(u, "prot", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.prot"), catalog.Protectors, meta.ProtectorId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, id, meta.FieldId, meta.MateId));

					RenderOptionSection(u, "fld", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.fld"), catalog.Fields, meta.FieldId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, meta.ProtectorId, id, meta.MateId));

					RenderOptionSection(u, "mate", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.mate"), catalog.Mates, meta.MateId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, meta.ProtectorId, meta.FieldId, id));
				}
			});

			using (ui.Row("co_ft").Width(innerW).Justify(EgoJustify.Center))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "co_done", ViewText.Get("ui.deck.deck_cosmetics_modal.cosmetics_modal.co_done"), 220f, 40f, primary: true, fontSize: 14.5f))
					s.CosmeticsModalOpen = false;
			}
		}
	}

	private static void RenderOptionSection(
		EgoUi ui,
		string key,
		string title,
		IReadOnlyList<CosmeticPresetOption> options,
		int selectedId,
		float width,
		Action<int> onSelect)
	{
		ui.Label($"cos_h_{key}", title).Bold().FontSize(14f).Color(DeckEditorTheme.CyanBright);
		using (ui.Row($"cos_r_{key}").Width(width).Wrap().Gap(8f))
		{
			for (int i = 0; i < options.Count; i++)
			{
				CosmeticPresetOption opt = options[i];
				bool active = opt.Id == selectedId;
				EgoColor accent = EgoColor.FromHex(opt.AccentHex);
				using (ui.Key(i))
				using (var btn = ui.Row($"cos_{key}").Height(38f).Pad(0f, 12f).Gap(8f)
					.Align(EgoAlign.Center)
					.Bg(active ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
					.Border(active ? 2f : 1.1f, active ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
					.Radius(5f).Interactive())
				{
					using (ui.Div($"csw_{key}").Size(14f, 14f).Bg(accent).Border(1f, EgoColor.White).Radius(3f)) { }
					ui.Label($"clb_{key}", opt.Name).Bold().FontSize(13f)
						.Color(active ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
					if (btn.Clicked())
						onSelect(opt.Id);
				}
			}
		}
	}
}
