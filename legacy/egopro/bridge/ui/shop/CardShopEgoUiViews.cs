using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Full-Screen Flagship Card Shop &amp; Upgrade Blueprint Stage (<see cref="EgoGui"/>, shared theme palette,
/// zero popup modal frame, zero emoji icons, full procedural + BYOD card rendering):
/// <list type="number">
///   <item><b>营业展厅 &amp; 收银台</b>: Glass display cases with live card faces, hot-trend tags &amp; 1-click repricing alongside live animated customer checkout;</item>
///   <item><b>拆包鉴赏台</b>: Tactile foil booster pack wrappers (1-pack &amp; 5-pack bulk pull) + full-art foil reveal showcase;</item>
///   <item><b>藏卡金库 &amp; 行情</b>: Rarity/hot-trend filterable visual card vault + 1-click surplus N/R recycling;</item>
///   <item><b>店铺升级 &amp; 装潢蓝图</b>: Lv.1–Lv.5 architectural expansion roadmap, 2×2 interior facility upgrade blueprints, direct in-shop staff assignment, and signboard rename.</item>
/// </list>
/// </summary>
public static class CardShopEgoUiViews
{
	public readonly struct Callbacks
	{
		public required Action ToggleOpen { get; init; }
		public required Action AutoStockShelves { get; init; }
		public required Action<int> RemoveShelf { get; init; }
		public required Action<int, int> RepriceShelf { get; init; }
		public required Action<string, int> BuyPackBatch { get; init; }
		public required Action RestockBoxes { get; init; }
		public required Action<string, int> AdjustPackQuota { get; init; }
		public required Action RecycleSurplus { get; init; }
		public required Action<int, int, string, int> ListCard { get; init; }
		public required Action<string, string, string> ServeCustomer { get; init; }
		public required Action UpgradeTier { get; init; }
		public required Action<string> UpgradeFacility { get; init; }
		public required Action<string> ToggleStaff { get; init; }
		public required Action RenameShop { get; init; }
		public required Action ReturnToHomeShopDistrict { get; init; }
		public required Action Close { get; init; }
		public required Func<int, int, int, ulong> ResolveCardArt { get; init; }
	}

	public static void Render(EgoUi ui, CardShopEgoUiState state, in Callbacks cb)
	{
		EgoVec2 vp = ui.Input.ViewportSize;
		EgoEdges safe = ui.Input.SafeArea;
		float vpW = MathF.Max(360f, vp.X);
		float vpH = MathF.Max(360f, vp.Y);

		// Reset native LineEdit rect unless Upgrade tab renders it this frame
		state.RenameInputRect = default;

		// 1. Full-Screen Dedicated Architectural Backdrop (NOT a popup modal!)
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = CyberTokens.BgCyberTop,
			GradientEndColor = CyberTokens.BgCyberBot,
			GradientAngleDeg = 135f,
			ZIndex = 10,
		});
		DrawAtmosphericRibbons(ui, vpW, vpH);

		float padL = 20f + safe.Left;
		float padR = 20f + safe.Right;
		float padT = 10f + safe.Top;
		float padB = 14f + safe.Bottom;
		float contentW = MathF.Min(1560f, MathF.Max(320f, vpW - padL - padR));
		float contentX = padL + (vpW - padL - padR - contentW) * 0.5f;

		// 2. Top Flagship Shop Command Bar
		const float headerH = 62f;
		var headerRect = new EgoRect(contentX, padT, contentW, headerH);
		RenderTopCommandHeader(ui, state, headerRect, in cb);

		// 3. 4-Destination Primary Navigation Sub-Bar
		const float navH = 44f;
		var navRect = new EgoRect(contentX, headerRect.Bottom + 10f, contentW, navH);
		RenderNavigationTabs(ui, state, navRect);

		// 4. Active Full-Screen Workspace Body
		float bodyY = navRect.Bottom + 12f;
		var bodyRect = new EgoRect(contentX, bodyY, contentW, MathF.Max(220f, vpH - bodyY - padB));

		switch (state.ActiveTab)
		{
			case 0:
				RenderShowroomAndCounterView(ui, state, bodyRect, in cb);
				break;
			case 1:
				RenderPackOpeningStageView(ui, state, bodyRect, in cb);
				break;
			case 2:
				RenderCardVaultAndMarketView(ui, state, bodyRect, in cb);
				break;
			default:
				RenderUpgradeAndBlueprintView(ui, state, bodyRect, in cb);
				break;
		}
	}

	private static void DrawAtmosphericRibbons(EgoUi ui, float vpW, float vpH)
	{
		EgoProThemePalette th = CyberTokens.Theme;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(vpW * 0.22f, 0f, vpW * 0.46f, vpH),
			FillColor = th.Ribbon1Start,
			GradientEndColor = th.Ribbon1End,
			GradientAngleDeg = 140f,
			Chamfer = new EgoCornerRadii(vpW * 0.12f, 0f, vpW * 0.12f, 0f),
			ZIndex = 11,
		});
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, 3f),
			FillColor = th.TopGlowStart,
			GradientEndColor = th.TopGlowEnd,
			GradientAngleDeg = 0f,
			ZIndex = 12,
		});
	}

	// =========================================================================
	// Top Shop Command Header & 4-Destination Navigation Bar
	// =========================================================================

	private static void RenderTopCommandHeader(EgoUi ui, CardShopEgoUiState state, EgoRect r, in Callbacks cb)
	{
		DrawSurfacePanel(ui, r, CyberTokens.BgHeaderBar, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 14f, zIndex: 20);

		float cy = r.Y + r.Height * 0.5f;
		float lx = r.X + 16f;

		// Keep the shop name and icon together, leaving room for the two actions on the right.
		float titleW = Math.Clamp(r.Width - 338f, 60f, 308f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(lx - 6f, r.Y + 4f, titleW, r.Height - 8f),
			FillColor = MainLobbyViews.Navy,
			Chamfer = new EgoCornerRadii(0f, 0f, 18f, 0f),
			Radius = EgoCornerRadii.All(7f),
			ZIndex = 21,
		});
		EgoColor sky = MainLobbyViews.Sky;
		var emblem = new EgoRect(lx, cy - 20f, 40f, 40f);
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = emblem,
			FillColor = sky.WithAlpha(0.18f),
			BorderColor = sky,
			BorderWidth = 1.5f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 22,
		});
		ui.DrawBuffer.AddImage(new EgoRect(emblem.X + 9f, emblem.Y + 9f, 22f, 22f), CyberIcons.PackTextureId(CyberIcon.Store, sky), EgoColor.White, zIndex: 23);
		lx += 50f;

		// Shop Name + Level Pill
		ui.DrawBuffer.AddText(new EgoRect(lx, r.Y + 10f, MathF.Max(0f, titleW - 68f), 22f), ui.TextArena.Alloc(state.ShopName), 18.0f, EgoColor.White, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(lx, r.Y + 34f, MathF.Max(0f, titleW - 76f), 16f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header", ("tier_title", state.TierTitle), ("playable_card_pool_count", state.PlayableCardPoolCount))), 11.2f, sky, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
		lx += 268f;

		// Daily Market Hot Trend Ticker Pill (visible on medium/wide viewports)
		if (r.Width >= 1080f)
		{
			float trendW = MathF.Min(330f, r.Right - lx - 606f);
			if (trendW >= 180f)
			{
				var trendPill = new EgoRect(lx, cy - 19f, trendW, 38f);
				EgoColor trendCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = trendPill,
					FillColor = trendCol.WithAlpha(0.12f),
					BorderColor = trendCol.WithAlpha(0.55f),
					BorderWidth = 1.1f,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = 22,
				});
				ui.DrawBuffer.AddImage(new EgoRect(trendPill.X + 10f, cy - 9f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.TrendingUp, trendCol), EgoColor.White, zIndex: 23);
				ui.DrawBuffer.AddText(new EgoRect(trendPill.X + 34f, trendPill.Y + 4f, trendPill.Width - 42f, 15f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header.true", ("market_trend_title", state.MarketTrendTitle))), 11.4f, trendCol, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
				ui.DrawBuffer.AddText(new EgoRect(trendPill.X + 34f, trendPill.Y + 20f, trendPill.Width - 42f, 14f), ui.TextArena.Alloc(state.MarketTrendDetail), 10.4f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
			}
		}

		// Right Cluster: Return Button + Business Open/Close Switch + Reputation KPI + Coins KPI
		float rx = r.Right - 14f;

		var closeRect = new EgoRect(rx - 108f, cy - 18f, 108f, 36f);
		if (DrawActionPill(ui, "shp_hdr_close", closeRect, ViewText.Get("ui.shop.card_shop_ego_ui.top_command_header.shp_hdr_close"), CyberIcon.ArrowLeft, CyberTokens.SilverBorder, filled: false, zIndex: 23))
		{
			cb.Close();
			return;
		}
		rx = closeRect.X - 10f;

		EgoColor openCol = state.IsOpen ? CyberTokens.Mint : CyberTokens.Accent;
		string openLabel = state.IsOpen
			? ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header.open_label", ("count", state.Customers.Count), ("max_customers", state.MaxCustomers))
			: ViewText.Get("ui.shop.card_shop_ego_ui.top_command_header.open_label.2");
		var openRect = new EgoRect(rx - 168f, cy - 19f, 168f, 38f);
		if (DrawActionPill(ui, "shp_hdr_open", openRect, openLabel, state.IsOpen ? CyberIcon.Pause : CyberIcon.Play, openCol, filled: true, zIndex: 23))
		{
			cb.ToggleOpen();
		}
		rx = openRect.X - 12f;

		// Reputation & Sales KPI
		if (rx - lx >= 136f)
		{
			var repBox = new EgoRect(rx - 128f, cy - 19f, 128f, 38f);
			DrawHeaderKpiTile(ui, repBox, CyberIcon.Award, CyberTokens.ReadableAccent(CyberTokens.CyanBright), ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header.2", ("reputation", state.Reputation)), ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header.3", ("total_sales", state.TotalSales)));
			rx = repBox.X - 10f;
		}

		// Starlight DP Coins KPI
		if (rx - lx >= 146f)
		{
			var coinBox = new EgoRect(rx - 146f, cy - 19f, 146f, 38f);
			DrawHeaderKpiTile(ui, coinBox, CyberIcon.Coins, gold, $"{state.Coins} DP", ViewText.Format("ui.shop.card_shop_ego_ui.top_command_header.4", ("today_revenue", state.TodayRevenue)));
		}
	}

	private static void DrawHeaderKpiTile(EgoUi ui, EgoRect box, CyberIcon icon, EgoColor accent, string primary, string secondary)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = accent.WithAlpha(0.45f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 22,
		});
		ui.DrawBuffer.AddImage(new EgoRect(box.X + 10f, box.Y + 10f, 18f, 18f), CyberIcons.PackTextureId(icon, accent), EgoColor.White, zIndex: 23);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 34f, box.Y + 4f, box.Width - 40f, 16f), ui.TextArena.Alloc(primary), 12.6f, accent, bold: true, monospace: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 34f, box.Y + 20f, box.Width - 40f, 14f), ui.TextArena.Alloc(secondary), 10.2f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
	}

	private static void RenderNavigationTabs(EgoUi ui, CardShopEgoUiState state, EgoRect r)
	{
		bool compact = r.Width < 1220f;
		ReadOnlySpan<(string Label, string Badge, CyberIcon Icon)> tabs =
		[
			(compact ? ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs") : ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.2"), ViewText.Format("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.3", ("occupied_shelf_count", state.OccupiedShelfCount), ("shelf_capacity", state.ShelfCapacity)), CyberIcon.Store),
			(compact ? ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.4") : ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.5"), ViewText.Format("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.6", ("packs_opened", state.PacksOpened)), CyberIcon.Package),
			(compact ? ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.7") : ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.8"), ViewText.Format("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.9", ("count", state.Inventory.Count)), CyberIcon.Layers),
			(compact ? ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.10") : ViewText.Get("ui.shop.card_shop_ego_ui.navigation_tabs.tabs.11"), $"Lv.{state.ShopLevel}/{state.MaxShopLevel}", CyberIcon.Sparkles),
		];

		float gap = 10f;
		float tabW = (r.Width - gap * 3f) / 4f;

		for (int i = 0; i < tabs.Length; i++)
		{
			(string label, string badge, CyberIcon icon) = tabs[i];
			var tabR = new EgoRect(r.X + i * (tabW + gap), r.Y, tabW, r.Height);
			bool active = state.ActiveTab == i;
			bool hov = tabR.Contains(ui.Input.PointerPos);
			EgoColor accent = CyberTokens.ReadableAccent(active ? CyberTokens.Accent : CyberTokens.CyanBright);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tabR,
				FillColor = active ? CyberTokens.Accent : (hov ? CyberTokens.BgSubmenuRowHover : CyberTokens.BgSubmenuRow),
				Chamfer = new EgoCornerRadii(0f, 0f, 12f, 0f),
				BorderColor = active ? accent : (hov ? CyberTokens.SilverBorder : CyberTokens.SilverBorderDim),
				BorderWidth = active ? 1.8f : 1.1f,
				Radius = EgoCornerRadii.All(11f),
				ZIndex = 20,
			});

			EgoColor fg = active ? CyberTokens.TextOnAccent : (hov ? accent : CyberTokens.TextPrimary);
			ui.DrawBuffer.AddImage(new EgoRect(tabR.X + 14f, tabR.Y + 12f, 20f, 20f), CyberIcons.PackTextureId(icon, fg), EgoColor.White, zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(tabR.X + 40f, tabR.Y + 12f, tabR.Width - 122f, 20f), ui.TextArena.Alloc(label), 13.6f, fg, bold: active, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

			var badgeR = new EgoRect(tabR.Right - 78f, tabR.Y + 10f, 66f, 24f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = badgeR,
				FillColor = active ? CyberTokens.TextOnAccent.WithAlpha(0.20f) : CyberTokens.RecessedTrackBg,
				Radius = EgoCornerRadii.All(7f),
				ZIndex = 21,
			});
			ui.DrawBuffer.AddText(badgeR, ui.TextArena.Alloc(badge), 10.6f, active ? fg : CyberTokens.TextMuted, bold: true, textAlign: EgoAlign.Center, maxLines: 1, zIndex: 22);

			if (hov && ui.TryConsumePointerRelease(true))
				state.ActiveTab = i;
		}
	}

	// =========================================================================
	// View 0: 营业展厅 & 收银台 (Glass Display Showcases + Live Customer Counter)
	// =========================================================================

	private static void RenderShowroomAndCounterView(EgoUi ui, CardShopEgoUiState state, EgoRect area, in Callbacks cb)
	{
		float leftW = MathF.Floor(area.Width * 0.58f);
		var leftPanel = new EgoRect(area.X, area.Y, leftW, area.Height);
		var rightPanel = new EgoRect(leftPanel.Right + 14f, area.Y, area.Width - leftW - 14f, area.Height);

		// ── LEFT: GLASS DISPLAY SHOWCASES ──
		DrawSurfacePanel(ui, leftPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		ui.DrawBuffer.AddImage(new EgoRect(leftPanel.X + 18f, leftPanel.Y + 15f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Gem, CyberTokens.ReadableAccent(CyberTokens.Gold)), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(leftPanel.X + 44f, leftPanel.Y + 14f, leftPanel.Width - 320f, 22f), ui.TextArena.Alloc(leftPanel.Width < 480f ? ViewText.Get("ui.shop.card_shop_ego_ui.showroom_and_counter_view.true") : ViewText.Format("ui.shop.card_shop_ego_ui.showroom_and_counter_view.true.2", ("occupied_shelf_count", state.OccupiedShelfCount), ("shelf_capacity", state.ShelfCapacity))), 15.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, zIndex: 22);

		if (DrawActionPill(ui, "shw_auto_stock", new EgoRect(leftPanel.Right - 270f, leftPanel.Y + 11f, 132f, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.showroom_and_counter_view.shw_auto_stock"), CyberIcon.Sparkles, CyberTokens.ReadableAccent(CyberTokens.Accent), filled: true, zIndex: 23))
			cb.AutoStockShelves();

		if (DrawActionPill(ui, "shw_goto_packs", new EgoRect(leftPanel.Right - 130f, leftPanel.Y + 11f, 114f, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.showroom_and_counter_view.shw_goto_packs"), CyberIcon.Package, CyberTokens.ReadableAccent(CyberTokens.CyanBright), filled: false, zIndex: 23))
			state.ActiveTab = 1;

		var shelfScrollArea = new EgoRect(leftPanel.X + 16f, leftPanel.Y + 52f, leftPanel.Width - 32f, leftPanel.Height - 66f);
		int cols = shelfScrollArea.Width >= 760f ? 2 : (shelfScrollArea.Width >= 460f ? 2 : 1);
		const float gap = 12f;
		float cardW = (shelfScrollArea.Width - (cols - 1) * gap) / cols;
		const float cardH = 166f;
		int rows = (state.Shelves.Count + cols - 1) / Math.Max(1, cols);
		float maxShelfScroll = MathF.Max(0f, rows * (cardH + gap) - gap - shelfScrollArea.Height);
		HandleWheelScroll(ui, shelfScrollArea, ref state.ShelfScroll, maxShelfScroll);

		ui.DrawBuffer.PushClip(shelfScrollArea);
		for (int i = 0; i < state.Shelves.Count; i++)
		{
			CardShopEgoUiState.ShelfSlotVm slot = state.Shelves[i];
			int r = i / cols;
			int c = i % cols;
			var box = new EgoRect(shelfScrollArea.X + c * (cardW + gap), shelfScrollArea.Y + r * (cardH + gap) - state.ShelfScroll, cardW, cardH);
			if (box.Bottom < shelfScrollArea.Y || box.Y > shelfScrollArea.Bottom)
				continue;

			RenderGlassShowcaseSlot(ui, state, slot, box, shelfScrollArea, in cb);
		}
		ui.DrawBuffer.PopClip();

		// ── RIGHT: LIVE CUSTOMER CHECKOUT COUNTER ──
		DrawSurfacePanel(ui, rightPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		EgoColor statusCol = state.IsOpen
			? CyberTokens.ReadableAccent(CyberTokens.Mint)
			: CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddImage(new EgoRect(rightPanel.X + 18f, rightPanel.Y + 15f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Users, statusCol), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(rightPanel.X + 44f, rightPanel.Y + 14f, rightPanel.Width - 210f, 22f), ui.TextArena.Alloc(rightPanel.Width < 345f ? ViewText.Get("ui.shop.card_shop_ego_ui.showroom_and_counter_view.true.3") : ViewText.Format("ui.shop.card_shop_ego_ui.showroom_and_counter_view.true.4", ("count", state.Customers.Count), ("max_customers", state.MaxCustomers))), 15.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, zIndex: 22);

		// Staff Shift Pill
		var staffTag = new EgoRect(rightPanel.Right - 156f, rightPanel.Y + 12f, 140f, 28f);
		if (DrawActionPill(ui, "shw_staff_pill", staffTag, ViewText.Format("ui.shop.card_shop_ego_ui.showroom_and_counter_view.shw_staff_pill", ("assigned_staff_count", state.AssignedStaffCount), ("max_staff", state.MaxStaff)), CyberIcon.UserRound, CyberTokens.ReadableAccent(CyberTokens.Violet), filled: false, zIndex: 23))
		{
			state.ActiveTab = 3; // Jump to Upgrade & Staff roster!
		}

		var custArea = new EgoRect(rightPanel.X + 16f, rightPanel.Y + 52f, rightPanel.Width - 32f, rightPanel.Height - 66f);
		if (state.Customers.Count == 0)
		{
			RenderEmptyCounterNotice(ui, state, custArea, in cb);
		}
		else
		{
			const float custH = 178f;
			const float cGap = 12f;
			float maxCustScroll = MathF.Max(0f, state.Customers.Count * (custH + cGap) - cGap - custArea.Height);
			HandleWheelScroll(ui, custArea, ref state.CustomerScroll, maxCustScroll);

			ui.DrawBuffer.PushClip(custArea);
			for (int i = 0; i < state.Customers.Count; i++)
			{
				CardShopEgoUiState.CustomerVm cust = state.Customers[i];
				var cBox = new EgoRect(custArea.X, custArea.Y + i * (custH + cGap) - state.CustomerScroll, custArea.Width, custH);
				if (cBox.Bottom < custArea.Y || cBox.Y > custArea.Bottom)
					continue;
				RenderCustomerCheckoutCard(ui, cust, cBox, custArea, in cb);
			}
			ui.DrawBuffer.PopClip();
		}
	}

	private static void RenderGlassShowcaseSlot(
		EgoUi ui,
		CardShopEgoUiState state,
		CardShopEgoUiState.ShelfSlotVm slot,
		EgoRect box,
		EgoRect clipArea,
		in Callbacks cb)
	{
		if (!slot.Occupied)
		{
			bool hov = clipArea.Contains(ui.Input.PointerPos) && box.Contains(ui.Input.PointerPos);
			EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = box,
				FillColor = hov ? CyberTokens.BgSubmenuRowHover : CyberTokens.BgInputDark.WithAlpha(0.55f),
				BorderColor = hov ? accent : CyberTokens.SilverBorderDim,
				BorderWidth = hov ? 1.6f : 1.0f,
				Radius = EgoCornerRadii.All(13f),
				ZIndex = 21,
			});
			ui.DrawBuffer.AddImage(new EgoRect(box.X + (box.Width - 26f) * 0.5f, box.Y + 46f, 26f, 26f), CyberIcons.PackTextureId(CyberIcon.Plus, hov ? accent : CyberTokens.TextMuted), EgoColor.White, zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 80f, box.Width - 24f, 20f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.glass_showcase_slot.true", ("value", slot.SlotIndex + 1))), 13.4f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 102f, box.Width - 24f, 18f), ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.glass_showcase_slot")), 11.2f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, zIndex: 22);

			if (hov && ui.TryConsumePointerRelease(true))
			{
				state.SelectedTargetShelf = slot.SlotIndex;
				state.ActiveTab = 2;
			}
			return;
		}

		EgoColor rarCol = ResolveRarityColor(slot.Rarity);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgSettingCard,
			BorderColor = rarCol.WithAlpha(0.62f),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(13f),
			ZIndex = 21,
		});

		// Left Full Card Face Preview (74 x 108)
		var cardRect = new EgoRect(box.X + 12f, box.Y + 12f, 74f, 108f);
		ulong art = cb.ResolveCardArt(slot.CardCode, slot.CardType, slot.Attribute);
		DrawProceduralShopCard(ui, cardRect, slot.Name, slot.Rarity, slot.CardType, slot.Attribute, slot.Attack, slot.Defense, art, zIndex: 22);

		float infoX = cardRect.Right + 12f;
		float infoW = MathF.Max(80f, box.Right - infoX - 12f);

		// Top Row: Slot Badge + Rarity Pill + Hot Trend Tag
		DrawSmallTag(ui, new EgoRect(infoX, box.Y + 12f, 44f, 20f), ViewText.Format("ui.shop.card_shop_ego_ui.glass_showcase_slot.2", ("value", slot.SlotIndex + 1)), CyberTokens.TextMuted, CyberTokens.RecessedTrackBg, zIndex: 22);
		DrawSmallTag(ui, new EgoRect(infoX + 48f, box.Y + 12f, 66f, 20f), slot.Rarity, rarCol, rarCol.WithAlpha(0.16f), zIndex: 22);
		if (slot.IsHotTrend)
		{
			EgoColor hotCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
			DrawSmallTag(ui, new EgoRect(infoX + 118f, box.Y + 12f, 62f, 20f), ViewText.Get("ui.shop.card_shop_ego_ui.glass_showcase_slot.3"), hotCol, hotCol.WithAlpha(0.18f), zIndex: 22);
		}

		// Card Name
		ui.DrawBuffer.AddText(new EgoRect(infoX, box.Y + 38f, infoW, 22f), ui.TextArena.Alloc(slot.Name), 14.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		// Market Price vs Asking Price Delta
		int diffPct = slot.MarketPrice > 0 ? (int)MathF.Round((slot.AskPrice - slot.MarketPrice) * 100f / slot.MarketPrice) : 0;
		string deltaTag = diffPct > 0 ? $"+{diffPct}%" : $"{diffPct}%";
		ui.DrawBuffer.AddText(new EgoRect(infoX, box.Y + 63f, infoW, 17f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.glass_showcase_slot.4", ("market_price", slot.MarketPrice))), 11.4f, CyberTokens.TextMuted, maxLines: 1, zIndex: 22);

		EgoColor priceCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddText(new EgoRect(infoX, box.Y + 83f, infoW, 20f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.glass_showcase_slot.true.2", ("ask_price", slot.AskPrice), ("delta_tag", deltaTag))), 13.0f, priceCol, bold: true, monospace: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		// 快捷调价沿用后端计算的有效报价。
		float btnY = box.Bottom - 34f;
		float btnGap = 6f;
		float btnW = (box.Width - 24f - btnGap * 3f) / 4f;

		if (DrawMicroButton(ui, new EgoRect(box.X + 12f, btnY, btnW, 24f), (slot.PriceDown - slot.AskPrice).ToString("+0;-0;0"), CyberTokens.TextPrimary, clipArea) && slot.PriceDown != slot.AskPrice)
			cb.RepriceShelf(slot.SlotIndex, slot.PriceDown);

		if (DrawMicroButton(ui, new EgoRect(box.X + 12f + (btnW + btnGap), btnY, btnW, 24f), ViewText.Get("ui.shop.card_shop_ego_ui.glass_showcase_slot.5"), CyberTokens.ReadableAccent(CyberTokens.CyanBright), clipArea))
			cb.RepriceShelf(slot.SlotIndex, slot.MarketPrice);

		if (DrawMicroButton(ui, new EgoRect(box.X + 12f + 2 * (btnW + btnGap), btnY, btnW, 24f), (slot.PriceUp - slot.AskPrice).ToString("+0;-0;0"), priceCol, clipArea) && slot.PriceUp != slot.AskPrice)
			cb.RepriceShelf(slot.SlotIndex, slot.PriceUp);

		if (DrawMicroButton(ui, new EgoRect(box.X + 12f + 3 * (btnW + btnGap), btnY, btnW, 24f), ViewText.Get("ui.shop.card_shop_ego_ui.glass_showcase_slot.6"), CyberTokens.ReadableAccent(CyberTokens.Danger), clipArea))
			cb.RemoveShelf(slot.SlotIndex);
	}

	private static void RenderEmptyCounterNotice(EgoUi ui, CardShopEgoUiState state, EgoRect area, in Callbacks cb)
	{
		var card = new EgoRect(area.X + 12f, area.Y + MathF.Max(16f, (area.Height - 230f) * 0.40f), area.Width - 24f, 230f);
		DrawSurfacePanel(ui, card, CyberTokens.BgSettingCard, CyberTokens.BgInputDark, CyberTokens.SilverBorderDim, 14f, zIndex: 21);

		CyberIcon ic = !state.IsOpen ? CyberIcon.Store : (state.OccupiedShelfCount == 0 ? CyberIcon.Layers : CyberIcon.Clock);
		EgoColor col = CyberTokens.Accent;

		var crest = new EgoRect(card.X + (card.Width - 52f) * 0.5f, card.Y + 22f, 52f, 52f);
		ui.DrawBuffer.AddOrbitalRing(crest, EgoOrbitalRingMode.SolidCircle, col.WithAlpha(0.16f), EgoColor.Transparent, col, 0.48f, 2f, zIndex: 22);
		ui.DrawBuffer.AddImage(new EgoRect(crest.X + 13f, crest.Y + 13f, 26f, 26f), CyberIcons.PackTextureId(ic, col), EgoColor.White, zIndex: 23);

		string title = !state.IsOpen
			? ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.title")
			: (state.OccupiedShelfCount == 0 ? ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.title.2") : ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.title.3"));
		string desc = !state.IsOpen
			? ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.desc")
			: (state.OccupiedShelfCount == 0
				? ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.desc.2")
				: ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.desc.3"));

		ui.DrawBuffer.AddText(new EgoRect(card.X + 20f, card.Y + 86f, card.Width - 40f, 24f), ui.TextArena.Alloc(title), 16.0f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(card.X + 24f, card.Y + 114f, card.Width - 48f, 46f), ui.TextArena.Alloc(desc), 12.0f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		if (!state.IsOpen)
		{
			var btn = new EgoRect(card.X + (card.Width - 190f) * 0.5f, card.Bottom - 54f, 190f, 38f);
			if (DrawActionPill(ui, "shw_empty_open", btn, ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.shw_empty_open"), CyberIcon.Play, col, filled: true, zIndex: 23))
				cb.ToggleOpen();
		}
		else if (state.OccupiedShelfCount == 0)
		{
			var btn = new EgoRect(card.X + (card.Width - 190f) * 0.5f, card.Bottom - 54f, 190f, 38f);
			if (DrawActionPill(ui, "shw_empty_stock", btn, ViewText.Get("ui.shop.card_shop_ego_ui.empty_counter_notice.shw_empty_stock"), CyberIcon.Sparkles, col, filled: true, zIndex: 23))
				cb.AutoStockShelves();
		}
	}

	private static void RenderCustomerCheckoutCard(
		EgoUi ui,
		CardShopEgoUiState.CustomerVm cust,
		EgoRect box,
		EgoRect clipArea,
		in Callbacks cb)
	{
		EgoColor archCol = CyberTokens.ReadableAccent(EgoColor.FromHex(cust.AccentHex));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgSettingCard,
			BorderColor = archCol.WithAlpha(0.65f),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(13f),
			ZIndex = 21,
		});

		// Top Row: Avatar Crest + Customer Name + Archetype Badge + Live Patience Bar
		var avatar = new EgoRect(box.X + 14f, box.Y + 12f, 36f, 36f);
		ui.DrawBuffer.AddOrbitalRing(avatar, EgoOrbitalRingMode.SolidCircle, archCol.WithAlpha(0.20f), EgoColor.Transparent, archCol, 0.48f, 1.5f, zIndex: 22);
		ui.DrawBuffer.AddImage(new EgoRect(avatar.X + 8f, avatar.Y + 8f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.UserRound, archCol), EgoColor.White, zIndex: 23);

		ui.DrawBuffer.AddText(new EgoRect(avatar.Right + 10f, box.Y + 11f, 160f, 20f), ui.TextArena.Alloc(cust.Name), 14.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
		DrawSmallTag(ui, new EgoRect(avatar.Right + 10f, box.Y + 32f, 86f, 18f), cust.ArchetypeLabel, archCol, archCol.WithAlpha(0.16f), zIndex: 22);

		// Live Patience Progress Meter
		float pat = Math.Clamp(cust.Patience, 0f, 1f);
		EgoColor patCol = pat > 0.52f
			? CyberTokens.ReadableAccent(CyberTokens.Mint)
			: (pat > 0.25f ? CyberTokens.ReadableAccent(CyberTokens.Gold) : CyberTokens.ReadableAccent(CyberTokens.Danger));
		ui.DrawBuffer.AddText(new EgoRect(box.Right - 134f, box.Y + 11f, 120f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.customer_checkout_card.true", ("value", (int)MathF.Round(pat * 100f)))), 10.8f, patCol, bold: true, textAlign: EgoAlign.End, zIndex: 22);
		var patTrack = new EgoRect(box.Right - 134f, box.Y + 31f, 120f, 7f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = patTrack, FillColor = CyberTokens.RecessedTrackBg, Radius = EgoCornerRadii.All(3.5f), ZIndex = 22 });
		if (pat > 0.01f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(patTrack.X, patTrack.Y, patTrack.Width * pat, patTrack.Height), FillColor = patCol, Radius = EgoCornerRadii.All(3.5f), ZIndex = 23 });

		// Middle Speech & Target Card Row
		var speechBox = new EgoRect(box.X + 14f, box.Y + 56f, box.Width - 28f, 48f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = speechBox,
			FillColor = CyberTokens.BgInputDark,
			Radius = EgoCornerRadii.All(9f),
			ZIndex = 22,
		});
		EgoColor rarCol = ResolveRarityColor(cust.Rarity);
		ui.DrawBuffer.AddText(new EgoRect(speechBox.X + 10f, speechBox.Y + 5f, speechBox.Width - 20f, 17f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.customer_checkout_card.true.2", ("value", cust.TargetSlotIndex + 1), ("rarity", cust.Rarity), ("card_name", cust.CardName), ("ask_price", cust.AskPrice))), 11.6f, rarCol, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
		ui.DrawBuffer.AddText(new EgoRect(speechBox.X + 10f, speechBox.Y + 25f, speechBox.Width - 20f, 17f), ui.TextArena.Alloc($"「{cust.Speech}」"), 11.4f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);

		// Price Offer & 4 Checkout Action Buttons
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 14f, box.Y + 111f, box.Width - 28f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.customer_checkout_card.true.3", ("offer_price", cust.OfferPrice), ("market_price", cust.MarketPrice))), 12.4f, gold, bold: true, maxLines: 1, zIndex: 22);

		float btnY = box.Bottom - 40f;
		float gap = 7f;
		float wAccept = (box.Width - 28f - gap * 3f) * 0.27f;
		float wHaggle = (box.Width - 28f - gap * 3f) * 0.24f;
		float wDuel = (box.Width - 28f - gap * 3f) * 0.31f;
		float wRefuse = (box.Width - 28f - gap * 3f) * 0.18f;
		float bx = box.X + 14f;

		if (DrawClippedActionButton(ui, new EgoRect(bx, btnY, wAccept, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.customer_checkout_card.true.4"), CyberIcon.Check, CyberTokens.Accent, filled: true, clipArea))
			cb.ServeCustomer(cust.CustomerId, "accept", cust.Name);
		bx += wAccept + gap;

		if (DrawClippedActionButton(ui, new EgoRect(bx, btnY, wHaggle, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.customer_checkout_card.false"), CyberIcon.TrendingUp, gold, filled: false, clipArea))
			cb.ServeCustomer(cust.CustomerId, "haggle", cust.Name);
		bx += wHaggle + gap;

		if (DrawClippedActionButton(ui, new EgoRect(bx, btnY, wDuel, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.customer_checkout_card.false.2"), CyberIcon.Swords, CyberTokens.ReadableAccent(EgoColor.FromHex("#EC4899")), filled: false, clipArea))
			cb.ServeCustomer(cust.CustomerId, "duel", cust.Name);
		bx += wDuel + gap;

		if (DrawClippedActionButton(ui, new EgoRect(bx, btnY, wRefuse, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.customer_checkout_card.false.3"), CyberIcon.X, CyberTokens.TextMuted, filled: false, clipArea))
			cb.ServeCustomer(cust.CustomerId, "refuse", cust.Name);
	}

	// =========================================================================
	// View 1: 拆包鉴赏台 (Tactile Foil Booster Packs + 1/5-Pack Reveal Stage)
	// =========================================================================

	private static void RenderPackOpeningStageView(EgoUi ui, CardShopEgoUiState state, EgoRect area, in Callbacks cb)
	{
		float topH = Math.Clamp(area.Height * 0.45f, 224f, 268f);
		var packRack = new EgoRect(area.X, area.Y, area.Width, topH);
		var revealStage = new EgoRect(area.X, packRack.Bottom + 12f, area.Width, MathF.Max(180f, area.Bottom - packRack.Bottom - 12f));

		// ── TOP: FOIL BOOSTER PACK WHOLESALE RACK ──
		DrawSurfacePanel(ui, packRack, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);
		ui.DrawBuffer.AddImage(new EgoRect(packRack.X + 18f, packRack.Y + 14f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Package, CyberTokens.ReadableAccent(CyberTokens.Gold)), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(packRack.X + 44f, packRack.Y + 13f, packRack.Width - 280f, 22f), ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view.true")), 14.8f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		if (DrawActionPill(ui, "pck_restock_all", new EgoRect(packRack.Right - 196f, packRack.Y + 10f, 180f, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view.pck_restock_all"), CyberIcon.RefreshCw, CyberTokens.ReadableAccent(CyberTokens.CyanBright), filled: false, zIndex: 23))
			cb.RestockBoxes();

		int pCount = Math.Max(1, state.Packs.Count);
		float pGap = 14f;
		float pCardW = (packRack.Width - 32f - (pCount - 1) * pGap) / pCount;
		float pCardH = packRack.Height - 58f;

		for (int i = 0; i < state.Packs.Count; i++)
		{
			CardShopEgoUiState.PackVm pack = state.Packs[i];
			var pBox = new EgoRect(packRack.X + 16f + i * (pCardW + pGap), packRack.Y + 46f, pCardW, pCardH);
			RenderFoilBoosterPackCard(ui, state, pack, pBox, in cb);
		}

		// ── BOTTOM: 5-CARD / MULTI-CARD FOIL REVEAL SHOWCASE ──
		DrawSurfacePanel(ui, revealStage, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);
		ui.DrawBuffer.AddImage(new EgoRect(revealStage.X + 18f, revealStage.Y + 14f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Sparkles, CyberTokens.ReadableAccent(CyberTokens.Accent)), EgoColor.White, zIndex: 22);

		string revTitle = state.LastPulledCards.Count > 0
			? ViewText.Format("ui.shop.card_shop_ego_ui.pack_opening_stage_view.rev_title", ("count", state.LastPulledCards.Count), ("last_pull_total_valuation", state.LastPullTotalValuation))
			: ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view.rev_title.2");
		ui.DrawBuffer.AddText(new EgoRect(revealStage.X + 44f, revealStage.Y + 13f, revealStage.Width - 360f, 22f), ui.TextArena.Alloc(revTitle), 14.8f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		if (!string.IsNullOrEmpty(state.LastPullSpiritBanner))
		{
			EgoColor spCol = CyberTokens.ReadableAccent(EgoColor.FromHex("#E879F9"));
			DrawSmallTag(ui, new EgoRect(revealStage.Right - 430f, revealStage.Y + 13f, 246f, 24f), state.LastPullSpiritBanner, spCol, spCol.WithAlpha(0.16f), zIndex: 23);
		}

		if (DrawActionPill(ui, "rev_auto_shelf", new EgoRect(revealStage.Right - 172f, revealStage.Y + 10f, 156f, 30f), ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view.rev_auto_shelf"), CyberIcon.Store, CyberTokens.ReadableAccent(CyberTokens.Gold), filled: true, zIndex: 23))
		{
			cb.AutoStockShelves();
			state.ActiveTab = 0;
		}

		var stageInner = new EgoRect(revealStage.X + 16f, revealStage.Y + 48f, revealStage.Width - 32f, revealStage.Height - 60f);
		if (state.LastPulledCards.Count == 0)
		{
			ui.DrawBuffer.AddText(stageInner, ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view")), 13.5f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, zIndex: 22);
			return;
		}

		// Responsive card gallery (5 large cards centered for 1-pack pull, or scrollable grid for 5-pack bulk pull!)
		int cols = state.LastPulledCards.Count <= 5
			? state.LastPulledCards.Count
			: Math.Clamp((int)(stageInner.Width / 146f), 5, 8);
		float cGap = 14f;
		float cellW = state.LastPulledCards.Count <= 5
			? MathF.Min(178f, (stageInner.Width - (cols - 1) * cGap) / cols)
			: (stageInner.Width - (cols - 1) * cGap) / cols;
		float cellH = MathF.Min(212f, MathF.Max(164f, stageInner.Height - 6f));
		int rows = (state.LastPulledCards.Count + cols - 1) / cols;
		float totalGridW = cols * cellW + (cols - 1) * cGap;
		float startX = stageInner.X + MathF.Max(0f, (stageInner.Width - totalGridW) * 0.5f);
		float maxScroll = MathF.Max(0f, rows * (cellH + cGap) - cGap - stageInner.Height);
		HandleWheelScroll(ui, stageInner, ref state.PullShowcaseScroll, maxScroll);

		ui.DrawBuffer.PushClip(stageInner);
		for (int i = 0; i < state.LastPulledCards.Count; i++)
		{
			CardShopEgoUiState.PulledCardVm c = state.LastPulledCards[i];
			int r = i / cols;
			int col = i % cols;
			var cell = new EgoRect(startX + col * (cellW + cGap), stageInner.Y + r * (cellH + cGap) - state.PullShowcaseScroll, cellW, cellH);
			if (cell.Bottom < stageInner.Y || cell.Y > stageInner.Bottom)
				continue;

			EgoColor rarCol = ResolveRarityColor(c.Rarity);
			bool highRare = c.Rarity is "SER" or "UR" or "SR";
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cell,
				FillColor = highRare ? rarCol.WithAlpha(0.11f) : CyberTokens.BgSettingCard,
				BorderColor = rarCol,
				BorderWidth = c.Rarity is "SER" or "UR" ? 2.2f : 1.3f,
				Radius = EgoCornerRadii.All(12f),
				ZIndex = 21,
			});

			float artH = MathF.Min(cell.Height - 78f, (cell.Width - 28f) / CyberProceduralCardRenderer.StandardAspect);
			float artW = artH * CyberProceduralCardRenderer.StandardAspect;
			var cardRect = new EgoRect(cell.X + (cell.Width - artW) * 0.5f, cell.Y + 29f, artW, artH);
			ulong art = cb.ResolveCardArt(c.CardCode, c.CardType, c.Attribute);
			DrawProceduralShopCard(ui, cardRect, c.Name, c.Rarity, c.CardType, c.Attribute, c.Attack, c.Defense, art, zIndex: 22);

			DrawSmallTag(ui, new EgoRect(cell.X + 8f, cell.Y + 7f, 44f, 18f), c.Rarity, rarCol, rarCol.WithAlpha(0.18f), zIndex: 25);
			if (c.IsHotTrend)
			{
				EgoColor hotCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
				DrawSmallTag(ui, new EgoRect(cell.Right - 56f, cell.Y + 7f, 48f, 18f), ViewText.Get("ui.shop.card_shop_ego_ui.pack_opening_stage_view.2"), hotCol, hotCol.WithAlpha(0.18f), zIndex: 25);
			}

			ui.DrawBuffer.AddText(new EgoRect(cell.X + 8f, cardRect.Bottom + 5f, cell.Width - 16f, 18f), ui.TextArena.Alloc(c.Name), 11.8f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 23);
			ui.DrawBuffer.AddText(new EgoRect(cell.X + 8f, cardRect.Bottom + 23f, cell.Width - 16f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.pack_opening_stage_view.true.2", ("market_price", c.MarketPrice))), 11.0f, CyberTokens.ReadableAccent(CyberTokens.Gold), bold: true, monospace: true, textAlign: EgoAlign.Center, zIndex: 23);
		}
		ui.DrawBuffer.PopClip();
	}

	private static void RenderFoilBoosterPackCard(
		EgoUi ui,
		CardShopEgoUiState state,
		CardShopEgoUiState.PackVm pack,
		EgoRect box,
		in Callbacks cb)
	{
		EgoColor accent = CyberTokens.ReadableAccent(EgoColor.FromHex(pack.AccentHex));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgSettingCard,
			GradientEndColor = CyberTokens.BgInputDark,
			GradientAngleDeg = 135f,
			BorderColor = accent.WithAlpha(0.72f),
			BorderWidth = 1.6f,
			Radius = EgoCornerRadii.All(13f),
			ZIndex = 21,
		});

		// Foil Wrapper Top Crimp Strip
		var crimp = new EgoRect(box.X + 2f, box.Y + 2f, box.Width - 4f, 8f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = crimp, FillColor = accent.WithAlpha(0.32f), Radius = new EgoCornerRadii(11f, 11f, 0f, 0f), ZIndex = 22 });

		// Pack Emblem + Title + Min Rarity Badge
		var medal = new EgoRect(box.X + 12f, box.Y + 16f, 38f, 38f);
		ui.DrawBuffer.AddOrbitalRing(medal, EgoOrbitalRingMode.SolidCircle, accent.WithAlpha(0.18f), EgoColor.Transparent, accent, 0.48f, 1.6f, zIndex: 22);
		ui.DrawBuffer.AddImage(new EgoRect(medal.X + 9f, medal.Y + 9f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Package, accent), EgoColor.White, zIndex: 23);

		ui.DrawBuffer.AddText(new EgoRect(medal.Right + 10f, box.Y + 15f, box.Width - 68f, 20f), ui.TextArena.Alloc(pack.Name), 14.0f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(medal.Right + 10f, box.Y + 36f, box.Width - 68f, 16f), ui.TextArena.Alloc(pack.Subtitle), 10.6f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		// Box Stock Progress Bar + Daily Quota Stepper (- / +)
		float stockRatio = pack.RestockQuota > 0 ? Math.Clamp(pack.BoxStock / (float)pack.RestockQuota, 0f, 1f) : 0f;
		ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 62f, box.Width - 88f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.foil_booster_pack_card.true", ("box_stock", pack.BoxStock), ("restock_quota", pack.RestockQuota))), 11.0f, pack.BoxStock > 0 ? CyberTokens.TextPrimary : CyberTokens.ReadableAccent(CyberTokens.Danger), bold: true, zIndex: 22);

		// Quota - / + micro buttons
		if (DrawMicroButton(ui, new EgoRect(box.Right - 64f, box.Y + 60f, 24f, 20f), "-", CyberTokens.TextMuted, box))
			cb.AdjustPackQuota(pack.Id, -1);
		if (DrawMicroButton(ui, new EgoRect(box.Right - 36f, box.Y + 60f, 24f, 20f), "+", accent, box))
			cb.AdjustPackQuota(pack.Id, 1);

		var track = new EgoRect(box.X + 12f, box.Y + 84f, box.Width - 24f, 6f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = track, FillColor = CyberTokens.RecessedTrackBg, Radius = EgoCornerRadii.All(3f), ZIndex = 22 });
		if (stockRatio > 0.01f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(track.X, track.Y, track.Width * stockRatio, track.Height), FillColor = accent, Radius = EgoCornerRadii.All(3f), ZIndex = 23 });

		if (pack.Cost < pack.BaseCost)
		{
			EgoColor discCol = CyberTokens.ReadableAccent(CyberTokens.Mint);
			ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 95f, box.Width - 24f, 15f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.foil_booster_pack_card.true.2", ("cost", pack.Cost), ("base_cost", pack.BaseCost))), 10.2f, discCol, bold: true, zIndex: 22);
		}

		// 商品售价、库存和可负担的批量报价来自同一后端快照。
		float btnY = box.Bottom - 38f;
		float halfW = (box.Width - 30f) * 0.5f;
		bool canOne = pack.CanOpen;
		bool canBatch = pack.BatchCount > 1;

		if (DrawActionPill(ui, $"pck_1_{pack.Id}", new EgoRect(box.X + 12f, btnY, halfW, 28f), ViewText.Format("ui.shop.card_shop_ego_ui.foil_booster_pack_card", ("cost", pack.Cost)), CyberIcon.Package, accent, filled: canOne, enabled: canOne, zIndex: 23))
			cb.BuyPackBatch(pack.Id, 1);

		string batchLabel = canBatch
			? ViewText.Format("ui.shop.card_shop_ego_ui.foil_booster_pack_card.false", ("display_batch", pack.BatchCount), ("value", pack.BatchCost))
			: ViewText.Get("ui.shop.card_shop_ego_ui.batch_unavailable");
		if (DrawActionPill(ui, $"pck_5_{pack.Id}", new EgoRect(box.X + 18f + halfW, btnY, halfW, 28f), batchLabel, CyberIcon.Sparkles, CyberTokens.ReadableAccent(CyberTokens.Gold), filled: false, enabled: canBatch, zIndex: 23))
			cb.BuyPackBatch(pack.Id, pack.BatchCount);
	}

	// =========================================================================
	// View 2: 藏卡金库 & 行情 (Filterable Card Vault + 1-Click Surplus Recycle)
	// =========================================================================

	private static void RenderCardVaultAndMarketView(EgoUi ui, CardShopEgoUiState state, EgoRect area, in Callbacks cb)
	{
		DrawSurfacePanel(ui, area, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		// Top Filter & Bulk Action Toolbar
		float fx = area.X + 16f;
		float fy = area.Y + 12f;

		ReadOnlySpan<string> rarFilters = [ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.rar_filters"), "SER", "UR", "SR", "R", "N"];
		for (int i = 0; i < rarFilters.Length; i++)
		{
			var pill = new EgoRect(fx, fy, 52f, 28f);
			bool act = state.VaultRarityFilter == i;
			EgoColor col = i == 0 ? CyberTokens.ReadableAccent(CyberTokens.Accent) : ResolveRarityColor(rarFilters[i]);
			if (DrawFilterChip(ui, pill, rarFilters[i], act, col))
			{
				state.VaultRarityFilter = i;
				state.InventoryScroll = 0f;
			}
			fx += 58f;
		}

		// Hot Trend Filter Chip
		var hotChip = new EgoRect(fx + 4f, fy, 98f, 28f);
		if (DrawFilterChip(ui, hotChip, ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view"), state.VaultOnlyHotTrend, CyberTokens.ReadableAccent(CyberTokens.Gold)))
		{
			state.VaultOnlyHotTrend = !state.VaultOnlyHotTrend;
			state.InventoryScroll = 0f;
		}
		fx = hotChip.Right + 10f;

		// Sort Mode Toggle
		string sortLabel = state.VaultSortMode switch { 1 => ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.sort_label"), 2 => ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.sort_label.2"), _ => ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.sort_label.3") };
		var sortChip = new EgoRect(fx, fy, 108f, 28f);
		if (DrawFilterChip(ui, sortChip, sortLabel, false, CyberTokens.ReadableAccent(CyberTokens.CyanBright)))
		{
			state.VaultSortMode = (state.VaultSortMode + 1) % 3;
		}
		fx = sortChip.Right + 10f;

		// Target Shelf Slot Selector
		string targetLabel = state.SelectedTargetShelf < 0 ? ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.target_label") : ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.target_label.2", ("value", state.SelectedTargetShelf + 1));
		if (fx + 132f < area.Right - 240f)
		{
			var shelfChip = new EgoRect(fx, fy, 132f, 28f);
			if (DrawFilterChip(ui, shelfChip, targetLabel, state.SelectedTargetShelf >= 0, CyberTokens.ReadableAccent(CyberTokens.Violet)))
			{
				state.SelectedTargetShelf = state.SelectedTargetShelf + 1 >= state.ShelfCapacity ? -1 : state.SelectedTargetShelf + 1;
			}
		}

		// Right Bulk Recycle Surplus N/R Button
		bool canRecycle = state.RecyclableSurplusCount > 0;
		string recTxt = canRecycle ? ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.rec_txt", ("recyclable_surplus_count", state.RecyclableSurplusCount)) : ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.rec_txt.2");
		if (DrawActionPill(ui, "vlt_recycle", new EgoRect(area.Right - 210f, fy - 1f, 194f, 30f), recTxt, CyberIcon.Coins, CyberTokens.ReadableAccent(CyberTokens.Gold), filled: canRecycle, enabled: canRecycle, zIndex: 23))
		{
			cb.RecycleSurplus();
		}

		// Filter & Sort Inventory
		var filtered = new List<CardShopEgoUiState.InventoryItemVm>(state.Inventory.Count);
		string wantRarity = state.VaultRarityFilter switch { 1 => "SER", 2 => "UR", 3 => "SR", 4 => "R", 5 => "N", _ => "" };
		for (int i = 0; i < state.Inventory.Count; i++)
		{
			CardShopEgoUiState.InventoryItemVm item = state.Inventory[i];
			if (!string.IsNullOrEmpty(wantRarity) && !string.Equals(item.Rarity, wantRarity, StringComparison.OrdinalIgnoreCase))
				continue;
			if (state.VaultOnlyHotTrend && !item.IsHotTrend)
				continue;
			filtered.Add(item);
		}

		if (state.VaultSortMode == 0)
			filtered.Sort(static (a, b) => b.MarketPrice.CompareTo(a.MarketPrice));
		else if (state.VaultSortMode == 2)
			filtered.Sort(static (a, b) => b.Quantity.CompareTo(a.Quantity));

		var gridArea = new EgoRect(area.X + 16f, area.Y + 52f, area.Width - 32f, area.Height - 66f);
		if (filtered.Count == 0)
		{
			ui.DrawBuffer.AddText(gridArea, ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.2")), 13.6f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, zIndex: 22);
			return;
		}

		int cols = Math.Clamp((int)(gridArea.Width / 276f), 2, 5);
		const float gap = 12f;
		float cellW = (gridArea.Width - (cols - 1) * gap) / cols;
		const float cellH = 148f;
		int rows = (filtered.Count + cols - 1) / cols;
		float maxScroll = MathF.Max(0f, rows * (cellH + gap) - gap - gridArea.Height);
		HandleWheelScroll(ui, gridArea, ref state.InventoryScroll, maxScroll);

		int targetSlot = state.ResolveTargetShelfForListing();

		ui.DrawBuffer.PushClip(gridArea);
		for (int i = 0; i < filtered.Count; i++)
		{
			CardShopEgoUiState.InventoryItemVm item = filtered[i];
			int r = i / cols;
			int c = i % cols;
			var box = new EgoRect(gridArea.X + c * (cellW + gap), gridArea.Y + r * (cellH + gap) - state.InventoryScroll, cellW, cellH);
			if (box.Bottom < gridArea.Y || box.Y > gridArea.Bottom)
				continue;

			EgoColor rarCol = ResolveRarityColor(item.Rarity);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = box,
				FillColor = CyberTokens.BgSettingCard,
				BorderColor = rarCol.WithAlpha(0.55f),
				BorderWidth = 1.2f,
				Radius = EgoCornerRadii.All(12f),
				ZIndex = 21,
			});

			var cardRect = new EgoRect(box.X + 10f, box.Y + 10f, 66f, 96f);
			ulong art = cb.ResolveCardArt(item.CardCode, item.CardType, item.Attribute);
			DrawProceduralShopCard(ui, cardRect, item.Name, item.Rarity, item.CardType, item.Attribute, item.Attack, item.Defense, art, zIndex: 22);

			float ix = cardRect.Right + 10f;
			float iw = MathF.Max(60f, box.Right - ix - 10f);

			DrawSmallTag(ui, new EgoRect(ix, box.Y + 10f, 44f, 18f), item.Rarity, rarCol, rarCol.WithAlpha(0.16f), zIndex: 22);
			DrawSmallTag(ui, new EgoRect(ix + 48f, box.Y + 10f, 42f, 18f), $"×{item.Quantity}", CyberTokens.TextPrimary, CyberTokens.RecessedTrackBg, zIndex: 22);
			if (item.IsHotTrend)
			{
				EgoColor hotCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
				DrawSmallTag(ui, new EgoRect(ix + 94f, box.Y + 10f, 52f, 18f), ViewText.Get("ui.shop.card_shop_ego_ui.card_vault_and_market_view.3"), hotCol, hotCol.WithAlpha(0.18f), zIndex: 22);
			}

			ui.DrawBuffer.AddText(new EgoRect(ix, box.Y + 34f, iw, 20f), ui.TextArena.Alloc(item.Name), 13.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(ix, box.Y + 58f, iw, 18f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.true", ("market_price", item.MarketPrice))), 12.0f, CyberTokens.ReadableAccent(CyberTokens.Gold), bold: true, monospace: true, zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(ix, box.Y + 78f, iw, 15f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.4", ("value", targetSlot + 1))), 10.4f, CyberTokens.TextMuted, zIndex: 22);

			float btnY = box.Bottom - 32f;
			float halfW = (box.Width - 26f) * 0.5f;
			int premiumPrice = item.PremiumPrice;

			if (DrawMicroButton(ui, new EgoRect(box.X + 10f, btnY, halfW, 24f), ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.5", ("market_price", item.ListingPrice)), CyberTokens.ReadableAccent(CyberTokens.CyanBright), gridArea))
				cb.ListCard(targetSlot, item.CardCode, item.Rarity, item.ListingPrice);

			if (DrawMicroButton(ui, new EgoRect(box.X + 16f + halfW, btnY, halfW, 24f), ViewText.Format("ui.shop.card_shop_ego_ui.card_vault_and_market_view.6", ("premium_price", premiumPrice)), CyberTokens.ReadableAccent(CyberTokens.Gold), gridArea))
				cb.ListCard(targetSlot, item.CardCode, item.Rarity, premiumPrice);
		}
		ui.DrawBuffer.PopClip();
	}

	// =========================================================================
	// View 3: 店铺升级 & 装潢蓝图 (5-Tier Roadmap + 2x2 Facilities + Staff Roster)
	// =========================================================================

	private static void RenderUpgradeAndBlueprintView(EgoUi ui, CardShopEgoUiState state, EgoRect area, in Callbacks cb)
	{
		// ── TOP SECTION: LV.1 ~ LV.5 ARCHITECTURAL EXPANSION ROADMAP ──
		float topH = Math.Clamp(area.Height * 0.36f, 198f, 236f);
		var tierPanel = new EgoRect(area.X, area.Y, area.Width, topH);
		DrawSurfacePanel(ui, tierPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddImage(new EgoRect(tierPanel.X + 18f, tierPanel.Y + 14f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Crown, gold), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(tierPanel.X + 44f, tierPanel.Y + 13f, tierPanel.Width - 360f, 22f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.true", ("tier_title", state.TierTitle))), 15.2f, CyberTokens.TextPrimary, bold: true, maxLines: 1, zIndex: 22);

		if (state.HasNextTier)
		{
			bool canUpgrade = state.Coins >= state.NextTierCost && state.Reputation >= state.NextTierRep;
			string upgLabel = ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.upg_label", ("value", state.ShopLevel + 1), ("next_tier_cost", state.NextTierCost), ("next_tier_rep", state.NextTierRep));
			if (DrawActionPill(ui, "upg_tier_cta", new EgoRect(tierPanel.Right - 310f, tierPanel.Y + 10f, 294f, 32f), upgLabel, CyberIcon.ArrowUp, gold, filled: canUpgrade, enabled: canUpgrade, zIndex: 23))
			{
				cb.UpgradeTier();
			}
		}
		else
		{
			DrawSmallTag(ui, new EgoRect(tierPanel.Right - 186f, tierPanel.Y + 13f, 170f, 26f), ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view"), gold, gold.WithAlpha(0.18f), zIndex: 23);
		}

		// 5-Stage Milestone Cards
		int tCount = Math.Max(1, state.Tiers.Count);
		float tGap = 12f;
		float tCardW = (tierPanel.Width - 32f - (tCount - 1) * tGap) / tCount;
		float tCardH = tierPanel.Height - 58f;

		for (int i = 0; i < state.Tiers.Count; i++)
		{
			CardShopEgoUiState.ShopTierVm tier = state.Tiers[i];
			var tBox = new EgoRect(tierPanel.X + 16f + i * (tCardW + tGap), tierPanel.Y + 48f, tCardW, tCardH);
			bool isNext = tier.Level == state.ShopLevel + 1;
			EgoColor tAccent = tier.IsCurrent
				? gold
				: (tier.IsUnlocked ? CyberTokens.ReadableAccent(CyberTokens.Mint) : (isNext ? CyberTokens.ReadableAccent(CyberTokens.CyanBright) : CyberTokens.SilverBorderDim));

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tBox,
				FillColor = tier.IsCurrent ? gold.WithAlpha(0.12f) : CyberTokens.BgSettingCard,
				BorderColor = tAccent,
				BorderWidth = tier.IsCurrent || isNext ? 1.8f : 1.0f,
				Radius = EgoCornerRadii.All(12f),
				ZIndex = 21,
			});

			string statusBadge = tier.IsCurrent ? ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.status_badge") : (tier.IsUnlocked ? ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.status_badge.2") : (isNext ? ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.status_badge.3") : ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.status_badge.4")));
			DrawSmallTag(ui, new EgoRect(tBox.X + 10f, tBox.Y + 10f, 68f, 18f), statusBadge, tAccent, tAccent.WithAlpha(0.16f), zIndex: 22);
			ui.DrawBuffer.AddText(new EgoRect(tBox.X + 10f, tBox.Y + 34f, tBox.Width - 20f, 20f), ui.TextArena.Alloc(tier.Title), 13.4f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

			string metrics = ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.metrics", ("shelf_capacity", tier.ShelfCapacity), ("max_customers", tier.MaxCustomers), ("price_tolerance_pct", tier.PriceTolerancePct));
			ui.DrawBuffer.AddText(new EgoRect(tBox.X + 10f, tBox.Y + 58f, tBox.Width - 20f, 17f), ui.TextArena.Alloc(metrics), 11.2f, tAccent, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

			if (isNext)
			{
				// Show dual progress meters for Coins & Reputation!
				float coinPct = tier.UpgradeCost > 0 ? Math.Clamp(state.Coins / (float)tier.UpgradeCost, 0f, 1f) : 1f;
				float repPct = tier.RequiredRep > 0 ? Math.Clamp(state.Reputation / (float)tier.RequiredRep, 0f, 1f) : 1f;
				DrawMiniRequirementBar(ui, new EgoRect(tBox.X + 10f, tBox.Bottom - 46f, tBox.Width - 20f, 16f), ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.2", ("coins", state.Coins), ("upgrade_cost", tier.UpgradeCost)), coinPct, gold);
				DrawMiniRequirementBar(ui, new EgoRect(tBox.X + 10f, tBox.Bottom - 24f, tBox.Width - 20f, 16f), ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.3", ("reputation", state.Reputation), ("required_rep", tier.RequiredRep)), repPct, CyberTokens.ReadableAccent(CyberTokens.CyanBright));
			}
			else
			{
				string reqNote = tier.UpgradeCost > 0 ? ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.req_note", ("upgrade_cost", tier.UpgradeCost), ("required_rep", tier.RequiredRep)) : tier.Perk;
				ui.DrawBuffer.AddText(new EgoRect(tBox.X + 10f, tBox.Y + 80f, tBox.Width - 20f, tBox.Height - 88f), ui.TextArena.Alloc(tier.IsUnlocked ? tier.Perk : reqNote), 10.6f, CyberTokens.TextMuted, maxLines: 3, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
			}
		}

		// ── BOTTOM SECTION: LEFT 58% INTERIOR FACILITY BLUEPRINTS + RIGHT 42% STAFF ROSTER & SIGNBOARD ──
		float botY = tierPanel.Bottom + 12f;
		float botH = MathF.Max(200f, area.Bottom - botY);
		float leftW = MathF.Floor(area.Width * 0.58f);
		var facPanel = new EgoRect(area.X, botY, leftW, botH);
		var rightCol = new EgoRect(facPanel.Right + 14f, botY, area.Width - leftW - 14f, botH);

		// 1. 2×2 Interior Facility Blueprint Cards
		DrawSurfacePanel(ui, facPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);
		ui.DrawBuffer.AddImage(new EgoRect(facPanel.X + 18f, facPanel.Y + 14f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Settings, CyberTokens.ReadableAccent(CyberTokens.CyanBright)), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(facPanel.X + 44f, facPanel.Y + 13f, facPanel.Width - 60f, 22f), ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.true.2")), 15.0f, CyberTokens.TextPrimary, bold: true, maxLines: 1, zIndex: 22);

		var facGrid = new EgoRect(facPanel.X + 16f, facPanel.Y + 46f, facPanel.Width - 32f, facPanel.Height - 60f);
		int fCols = 2;
		float fGap = 12f;
		float fCardW = (facGrid.Width - fGap) / 2f;
		float fCardH = MathF.Max(96f, (facGrid.Height - fGap) * 0.5f);

		for (int i = 0; i < state.Facilities.Count && i < 4; i++)
		{
			CardShopEgoUiState.ShopFacilityVm fac = state.Facilities[i];
			int r = i / fCols;
			int c = i % fCols;
			var fBox = new EgoRect(facGrid.X + c * (fCardW + fGap), facGrid.Y + r * (fCardH + fGap), fCardW, fCardH);
			RenderFacilityBlueprintCard(ui, state, fac, fBox, in cb);
		}

		// 2. Right Column: Signboard Rename + Direct Staff Assignment Roster
		const float signH = 104f;
		var signPanel = new EgoRect(rightCol.X, rightCol.Y, rightCol.Width, signH);
		DrawSurfacePanel(ui, signPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		ui.DrawBuffer.AddImage(new EgoRect(signPanel.X + 16f, signPanel.Y + 13f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Pencil, gold), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(signPanel.X + 40f, signPanel.Y + 12f, signPanel.Width - 200f, 20f), ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.true.3")), 14.2f, CyberTokens.TextPrimary, bold: true, zIndex: 22);

		if (DrawActionPill(ui, "upg_go_home", new EgoRect(signPanel.Right - 148f, signPanel.Y + 9f, 134f, 28f), ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.upg_go_home"), CyberIcon.Home, CyberTokens.ReadableAccent(CyberTokens.CyanBright), filled: false, zIndex: 23))
		{
			cb.Close();
			cb.ReturnToHomeShopDistrict();
			return;
		}

		var inputRect = new EgoRect(signPanel.X + 16f, signPanel.Y + 48f, signPanel.Width - 134f, 38f);
		state.RenameInputRect = inputRect;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = inputRect,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = CyberTokens.CyanRule,
			BorderWidth = 1.2f,
			Radius = EgoCornerRadii.All(9f),
			ZIndex = 22,
		});

		if (DrawActionPill(ui, "upg_btn_rename", new EgoRect(inputRect.Right + 10f, inputRect.Y, 92f, 38f), ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.upg_btn_rename"), CyberIcon.Check, gold, filled: true, zIndex: 23))
			cb.RenameShop();

		// Staff Roster Assignment Panel
		var staffPanel = new EgoRect(rightCol.X, signPanel.Bottom + 12f, rightCol.Width, MathF.Max(120f, rightCol.Bottom - signPanel.Bottom - 12f));
		DrawSurfacePanel(ui, staffPanel, CyberTokens.BgModalTop, CyberTokens.BgModalBot, CyberTokens.SilverBorderDim, 16f, zIndex: 20);

		EgoColor stCol = CyberTokens.ReadableAccent(CyberTokens.Violet);
		ui.DrawBuffer.AddImage(new EgoRect(staffPanel.X + 16f, staffPanel.Y + 13f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Users, stCol), EgoColor.White, zIndex: 22);
		ui.DrawBuffer.AddText(new EgoRect(staffPanel.X + 40f, staffPanel.Y + 12f, staffPanel.Width - 56f, 20f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.true.4", ("assigned_staff_count", state.AssignedStaffCount), ("max_staff", state.MaxStaff), ("value", state.AssignedStaffCount * 11), ("value2", state.AssignedStaffCount * 6))), 13.8f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		var staffListArea = new EgoRect(staffPanel.X + 14f, staffPanel.Y + 42f, staffPanel.Width - 28f, staffPanel.Height - 54f);
		if (state.StaffCandidates.Count == 0)
		{
			ui.DrawBuffer.AddText(staffListArea, ui.TextArena.Alloc(ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.4")), 12.0f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 3, zIndex: 22);
		}
		else
		{
			const float rowH = 54f;
			const float rGap = 8f;
			float maxStScroll = MathF.Max(0f, state.StaffCandidates.Count * (rowH + rGap) - rGap - staffListArea.Height);
			HandleWheelScroll(ui, staffListArea, ref state.StaffScroll, maxStScroll);

			ui.DrawBuffer.PushClip(staffListArea);
			for (int i = 0; i < state.StaffCandidates.Count; i++)
			{
				CardShopEgoUiState.StaffCandidateVm sc = state.StaffCandidates[i];
				var rowR = new EgoRect(staffListArea.X, staffListArea.Y + i * (rowH + rGap) - state.StaffScroll, staffListArea.Width, rowH);
				if (rowR.Bottom < staffListArea.Y || rowR.Y > staffListArea.Bottom)
					continue;

				EgoColor cAcc = CyberTokens.ReadableAccent(EgoColor.FromHex(sc.AccentHex));
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = rowR,
					FillColor = sc.AssignedToShop ? cAcc.WithAlpha(0.14f) : CyberTokens.BgSettingCard,
					BorderColor = sc.AssignedToShop ? cAcc : CyberTokens.SilverBorderDim,
					BorderWidth = sc.AssignedToShop ? 1.5f : 1.0f,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = 21,
				});

				var orb = new EgoRect(rowR.X + 10f, rowR.Y + 10f, 34f, 34f);
				ui.DrawBuffer.AddOrbitalRing(orb, EgoOrbitalRingMode.SolidCircle, cAcc.WithAlpha(0.22f), EgoColor.Transparent, cAcc, 0.48f, 1.4f, zIndex: 22);
				ui.DrawBuffer.AddImage(new EgoRect(orb.X + 8f, orb.Y + 8f, 18f, 18f), CyberIcons.PackTextureId(sc.IsCardSpirit ? CyberIcon.Sparkles : CyberIcon.UserRound, cAcc), EgoColor.White, zIndex: 23);

				int dailyIncome = 55 + Math.Clamp(sc.Favorability / 10, 0, 75);
				ui.DrawBuffer.AddText(new EgoRect(orb.Right + 10f, rowR.Y + 8f, rowR.Width - 168f, 18f), ui.TextArena.Alloc($"{sc.Name} {(sc.IsCardSpirit ? "[卡灵]" : "[伙伴]")}"), 12.8f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
				ui.DrawBuffer.AddText(new EgoRect(orb.Right + 10f, rowR.Y + 28f, rowR.Width - 168f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.5", ("favorability", sc.Favorability), ("daily_income", dailyIncome))), 10.8f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

				bool canAssign = sc.AssignedToShop || state.AssignedStaffCount < state.MaxStaff;
				string btnTxt = sc.AssignedToShop ? ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.btn_txt") : ViewText.Get("ui.shop.card_shop_ego_ui.upgrade_and_blueprint_view.btn_txt.2");
				if (DrawClippedActionButton(ui, new EgoRect(rowR.Right - 96f, rowR.Y + 12f, 84f, 30f), btnTxt, sc.AssignedToShop ? CyberIcon.X : CyberIcon.Check, sc.AssignedToShop ? CyberTokens.TextMuted : cAcc, filled: !sc.AssignedToShop && canAssign, staffListArea, enabled: canAssign))
				{
					cb.ToggleStaff(sc.NpcId);
				}
			}
			ui.DrawBuffer.PopClip();
		}
	}

	private static void RenderFacilityBlueprintCard(
		EgoUi ui,
		CardShopEgoUiState state,
		CardShopEgoUiState.ShopFacilityVm fac,
		EgoRect box,
		in Callbacks cb)
	{
		EgoColor accent = CyberTokens.ReadableAccent(EgoColor.FromHex(fac.AccentHex));
		bool maxed = fac.Level >= fac.MaxLevel;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgSettingCard,
			BorderColor = maxed ? accent : (fac.IsUnlocked ? accent.WithAlpha(0.55f) : CyberTokens.SilverBorderDim),
			BorderWidth = maxed ? 1.8f : 1.2f,
			Radius = EgoCornerRadii.All(13f),
			ZIndex = 21,
		});

		CyberIcon icon = CyberIcons.ResolveByKey(fac.IconKey, CyberIcon.Sparkles);
		var medal = new EgoRect(box.X + 14f, box.Y + 14f, 40f, 40f);
		ui.DrawBuffer.AddOrbitalRing(medal, EgoOrbitalRingMode.SolidCircle, accent.WithAlpha(0.18f), EgoColor.Transparent, accent, 0.48f, 1.6f, zIndex: 22);
		ui.DrawBuffer.AddImage(new EgoRect(medal.X + 10f, medal.Y + 10f, 20f, 20f), CyberIcons.PackTextureId(icon, accent), EgoColor.White, zIndex: 23);

		ui.DrawBuffer.AddText(new EgoRect(medal.Right + 10f, box.Y + 12f, box.Width - 134f, 20f), ui.TextArena.Alloc(fac.Name), 14.0f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);
		DrawSmallTag(ui, new EgoRect(medal.Right + 10f, box.Y + 34f, 68f, 18f), fac.Category, accent, accent.WithAlpha(0.16f), zIndex: 22);

		// Level Pip Segments (Lv.0 .. Lv.3)
		float pipW = 16f;
		float pipStartX = box.Right - 14f - fac.MaxLevel * (pipW + 4f);
		for (int p = 0; p < fac.MaxLevel; p++)
		{
			var pipR = new EgoRect(pipStartX + p * (pipW + 4f), box.Y + 16f, pipW, 8f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = pipR,
				FillColor = p < fac.Level ? accent : CyberTokens.RecessedTrackBg,
				Radius = EgoCornerRadii.All(3f),
				ZIndex = 22,
			});
		}
		ui.DrawBuffer.AddText(new EgoRect(pipStartX - 10f, box.Y + 28f, fac.MaxLevel * 20f + 10f, 16f), ui.TextArena.Alloc($"Lv.{fac.Level}/{fac.MaxLevel}"), 10.6f, accent, bold: true, monospace: true, textAlign: EgoAlign.End, zIndex: 22);

		ui.DrawBuffer.AddText(new EgoRect(box.X + 14f, box.Y + 58f, box.Width - 28f, 30f), ui.TextArena.Alloc(fac.Subtitle), 11.0f, CyberTokens.TextMuted, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		// Bottom Bonus Label + Upgrade CTA
		ui.DrawBuffer.AddText(new EgoRect(box.X + 14f, box.Bottom - 34f, box.Width - 166f, 22f), ui.TextArena.Alloc(ViewText.Format("ui.shop.card_shop_ego_ui.facility_blueprint_card.true", ("current_bonus_label", fac.CurrentBonusLabel))), 11.6f, accent, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 22);

		var btnR = new EgoRect(box.Right - 144f, box.Bottom - 39f, 130f, 28f);
		if (!fac.IsUnlocked)
		{
			DrawActionPill(ui, $"fac_lk_{fac.Id}", btnR, ViewText.Format("ui.shop.card_shop_ego_ui.facility_blueprint_card.false", ("unlock_shop_level", fac.UnlockShopLevel)), CyberIcon.Lock, CyberTokens.TextMuted, filled: false, enabled: false, zIndex: 23);
		}
		else if (maxed)
		{
			DrawActionPill(ui, $"fac_mx_{fac.Id}", btnR, ViewText.Get("ui.shop.card_shop_ego_ui.facility_blueprint_card.false.2"), CyberIcon.Check, accent, filled: false, enabled: false, zIndex: 23);
		}
		else
		{
			bool canAfford = state.Coins >= fac.NextCost;
			if (DrawActionPill(ui, $"fac_up_{fac.Id}", btnR, ViewText.Format("ui.shop.card_shop_ego_ui.facility_blueprint_card", ("next_cost", fac.NextCost)), CyberIcon.ArrowUp, accent, filled: canAfford, enabled: canAfford, zIndex: 23))
			{
				cb.UpgradeFacility(fac.Id);
			}
		}
	}

	private static void DrawMiniRequirementBar(EgoUi ui, EgoRect rect, string label, float ratio, EgoColor accent)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = rect, FillColor = CyberTokens.RecessedTrackBg, Radius = EgoCornerRadii.All(5f), ZIndex = 22 });
		if (ratio > 0.01f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(rect.X, rect.Y, rect.Width * ratio, rect.Height), FillColor = accent.WithAlpha(0.32f), Radius = EgoCornerRadii.All(5f), ZIndex = 23 });
		ui.DrawBuffer.AddText(new EgoRect(rect.X + 6f, rect.Y + 1f, rect.Width - 12f, 14f), ui.TextArena.Alloc(label), 9.8f, CyberTokens.TextPrimary, bold: true, monospace: true, maxLines: 1, zIndex: 24);
	}

	// =========================================================================
	// Shared Procedural Card Face & Reusable Controls
	// =========================================================================

	private static void DrawProceduralShopCard(
		EgoUi ui,
		EgoRect rect,
		string name,
		string rarity,
		int cardType,
		int attribute,
		int atk,
		int def,
		ulong artTex,
		int zIndex)
	{
		CyberProceduralCardRenderer.CardFramePalette pal = CyberProceduralCardRenderer.ResolveFramePalette(cardType == 0 ? 0x21 : cardType);
		(string attrGlyph, EgoColor attrBg, EgoColor attrRim) = CyberTokens.ResolveAttributeVisual(cardType == 0 ? 0x21 : cardType, attribute == 0 ? 0x10 : attribute);
		EgoColor outerRim = rarity is "SER" or "UR" ? ResolveRarityColor(rarity) : pal.TrimBright;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = pal.BodyTop,
			GradientEndColor = pal.BodyBot,
			GradientAngleDeg = 90f,
			BorderColor = outerRim,
			BorderWidth = rarity is "SER" or "UR" ? 2.0f : 1.4f,
			Radius = EgoCornerRadii.All(5f),
			ZIndex = zIndex,
		});

		var nameBar = new EgoRect(rect.X + 4f, rect.Y + 4f, rect.Width - 8f, 13f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = nameBar, FillColor = pal.NameplateBg, Radius = EgoCornerRadii.All(2.5f), ZIndex = zIndex + 1 });
		ui.DrawBuffer.AddText(new EgoRect(nameBar.X + 3f, nameBar.Y + 1f, nameBar.Width - 15f, 11f), ui.TextArena.Alloc(name), 7.4f, pal.NameplateText, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: zIndex + 2);

		var attrOrb = new EgoRect(nameBar.Right - 12f, nameBar.Y + 1.5f, 10f, 10f);
		ui.DrawBuffer.AddOrbitalRing(attrOrb, EgoOrbitalRingMode.SolidCircle, attrBg, EgoColor.Transparent, attrRim, 0.48f, 1f, zIndex: zIndex + 2);
		ui.DrawBuffer.AddText(attrOrb, ui.TextArena.Alloc(attrGlyph), 6.2f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: zIndex + 3);

		float artSide = MathF.Max(20f, rect.Width - 12f);
		var artRect = new EgoRect(rect.X + 6f, nameBar.Bottom + 4f, artSide, artSide);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = artRect,
			FillColor = EgoColor.FromHex("#121A26"),
			BorderColor = pal.AccentRule,
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(2.5f),
			ZIndex = zIndex + 1,
		});

		byte foilByte = rarity switch { "SER" => 3, "UR" => 2, "SR" => 1, _ => 0 };
		if (artTex != 0UL)
		{
			ui.DrawBuffer.AddImage(artRect, artTex, EgoColor.White, EgoCornerRadii.All(2f), zIndex: zIndex + 2, foilRarity: foilByte);
		}
		else
		{
			ui.DrawBuffer.AddOrbitalRing(
				new EgoRect(artRect.X + artSide * 0.22f, artRect.Y + artSide * 0.22f, artSide * 0.56f, artSide * 0.56f),
				EgoOrbitalRingMode.OrbitalDashed,
				outerRim.WithAlpha(0.80f), EgoColor.Transparent, EgoColor.Transparent, 0.46f, 1.8f, zIndex: zIndex + 2);
		}

		float boxTop = artRect.Bottom + 4f;
		float boxH = MathF.Max(12f, rect.Bottom - boxTop - 4f);
		var loreBox = new EgoRect(rect.X + 4f, boxTop, rect.Width - 8f, boxH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = loreBox, FillColor = EgoColor.FromRgba(244, 239, 228, 228), Radius = EgoCornerRadii.All(2.5f), ZIndex = zIndex + 1 });
		if ((cardType & 0x1) != 0 || atk > 0)
		{
			ui.DrawBuffer.AddText(new EgoRect(loreBox.X + 2f, loreBox.Bottom - 10f, loreBox.Width - 4f, 9f), ui.TextArena.Alloc($"{atk}/{def}"), 6.6f, EgoColor.FromHex("#1E293B"), bold: true, monospace: true, textAlign: EgoAlign.End, maxLines: 1, zIndex: zIndex + 2);
		}
	}

	private static EgoColor ResolveRarityColor(string rarity)
	{
		EgoColor raw = (rarity ?? "N").ToUpperInvariant() switch
		{
			"SER" => EgoColor.FromHex("#F472B6"),
			"UR" => EgoColor.FromHex("#FBBF24"),
			"SR" => EgoColor.FromHex("#C084FC"),
			"R" => EgoColor.FromHex("#38BDF8"),
			_ => EgoColor.FromHex("#94A3B8"),
		};
		return CyberTokens.ReadableAccent(raw);
	}

	private static void DrawSurfacePanel(EgoUi ui, EgoRect rect, EgoColor top, EgoColor bot, EgoColor border, float radius, int zIndex)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = top,
			GradientEndColor = bot,
			GradientAngleDeg = 125f,
			BorderColor = border,
			BorderWidth = 1.2f,
			Radius = EgoCornerRadii.All(radius),
			ZIndex = zIndex,
		});
	}

	private static void DrawSmallTag(EgoUi ui, EgoRect rect, string text, EgoColor fg, EgoColor bg, int zIndex)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = bg,
			BorderColor = fg.WithAlpha(0.35f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(5f),
			ZIndex = zIndex,
		});
		ui.DrawBuffer.AddText(rect, ui.TextArena.Alloc(text), 10.0f, fg, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: zIndex + 1);
	}

	private static bool DrawFilterChip(EgoUi ui, EgoRect rect, string label, bool active, EgoColor accent)
	{
		bool hov = rect.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = active ? accent.WithAlpha(0.20f) : (hov ? CyberTokens.BgSubmenuRowHover : CyberTokens.BgInputDark),
			BorderColor = active ? accent : CyberTokens.SilverBorderDim,
			BorderWidth = active ? 1.5f : 1.0f,
			Radius = EgoCornerRadii.All(8f),
			ZIndex = 22,
		});
		ui.DrawBuffer.AddText(rect, ui.TextArena.Alloc(label), 11.4f, active ? accent : CyberTokens.TextPrimary, bold: active, textAlign: EgoAlign.Center, maxLines: 1, zIndex: 23);
		return hov && ui.TryConsumePointerRelease(true);
	}

	private static bool DrawMicroButton(EgoUi ui, EgoRect rect, string label, EgoColor accent, EgoRect clipBounds)
	{
		bool hov = clipBounds.Contains(ui.Input.PointerPos) && rect.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov ? accent.WithAlpha(0.22f) : CyberTokens.BgBlackBtn,
			BorderColor = hov ? accent : accent.WithAlpha(0.45f),
			BorderWidth = 1.0f,
			Radius = EgoCornerRadii.All(6f),
			ZIndex = 23,
		});
		ui.DrawBuffer.AddText(rect, ui.TextArena.Alloc(label), 10.6f, hov ? accent : CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 24);
		return hov && ui.TryConsumePointerRelease(true);
	}

	private static bool DrawClippedActionButton(
		EgoUi ui,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor accent,
		bool filled,
		EgoRect clipBounds,
		bool enabled = true)
	{
		bool hov = enabled && clipBounds.Contains(ui.Input.PointerPos) && rect.Contains(ui.Input.PointerPos);
		EgoColor fill = !enabled
			? CyberTokens.RecessedTrackBg
			: filled
				? (hov ? accent : accent.WithAlpha(0.88f))
				: (hov ? accent.WithAlpha(0.20f) : CyberTokens.BgBlackBtn);
		EgoColor fg = !enabled
			? CyberTokens.TextDim
			: filled
				? EgoColor.White
				: accent;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = fill,
			BorderColor = enabled ? accent : CyberTokens.SilverBorderDim,
			BorderWidth = filled ? 1.5f : 1.1f,
			Radius = EgoCornerRadii.All(8f),
			ZIndex = 23,
		});
		ui.DrawBuffer.AddImage(new EgoRect(rect.X + 7f, rect.Y + (rect.Height - 14f) * 0.5f, 14f, 14f), CyberIcons.PackTextureId(icon, fg), EgoColor.White, zIndex: 24);
		ui.DrawBuffer.AddText(new EgoRect(rect.X + 23f, rect.Y + (rect.Height - 16f) * 0.5f, rect.Width - 27f, 16f), ui.TextArena.Alloc(label), 11.0f, fg, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 24);
		return hov && ui.TryConsumePointerRelease(true);
	}

	private static bool DrawActionPill(
		EgoUi ui,
		string id,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor accent,
		bool filled,
		bool enabled = true,
		int zIndex = 23)
	{
		bool hov = enabled && rect.Contains(ui.Input.PointerPos);
		EgoColor fill = !enabled
			? CyberTokens.RecessedTrackBg
			: filled
				? (hov ? accent : accent.WithAlpha(0.88f))
				: (hov ? accent.WithAlpha(0.18f) : CyberTokens.BgBlackBtn);
		EgoColor fg = !enabled
			? CyberTokens.TextDim
			: filled
				? (Luminance(accent) > 0.62f ? EgoColor.FromHex("#111827") : EgoColor.White)
				: CyberTokens.TextPrimary;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = fill,
			BorderColor = enabled ? accent : CyberTokens.SilverBorderDim,
			BorderWidth = filled ? 1.5f : 1.1f,
			Radius = EgoCornerRadii.All(9f),
			ZIndex = zIndex,
		});
		ui.DrawBuffer.AddImage(new EgoRect(rect.X + 10f, rect.Y + (rect.Height - 16f) * 0.5f, 16f, 16f), CyberIcons.PackTextureId(icon, filled ? fg : (enabled ? accent : CyberTokens.TextDim)), EgoColor.White, zIndex: zIndex + 1);
		ui.DrawBuffer.AddText(new EgoRect(rect.X + 28f, rect.Y + (rect.Height - 18f) * 0.5f, rect.Width - 34f, 18f), ui.TextArena.Alloc(label), 12.0f, fg, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: zIndex + 1);
		return hov && ui.TryConsumePointerRelease(true);
	}

	private static float Luminance(EgoColor c) =>
		(0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;

	private static void HandleWheelScroll(EgoUi ui, EgoRect area, ref float scroll, float maxScroll)
	{
		if (area.Contains(ui.Input.PointerPos) && MathF.Abs(ui.Input.ScrollDelta.Y) > 0.001f)
			scroll = Math.Clamp(scroll - ui.Input.ScrollDelta.Y * 46f, 0f, maxScroll);
		scroll = Math.Clamp(scroll, 0f, maxScroll);
	}
}
