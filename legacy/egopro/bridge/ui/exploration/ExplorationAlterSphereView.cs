using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Pure 2D EgoGui <b>EgoAlterSphere 虚空星域自由改图</b> 视图（严格遵循零 3D/Voxel、UI 零规则重算逻辑铁律）：
/// <list type="bullet">
///   <item>支持鼠标拖拽平移/互换/覆盖放置 与 点击选定-点击落位双交互，实时展示同属性正交共鸣连线与 6+ 组跨场地反应边缘徽章；</item>
///   <item>悬停目标格时调用后端无副作用 <c>PreviewOperation</c> 展示连锁预览、增减反应、吸引角色变化与经济差值；</item>
///   <item>内置 SLG 经营（领产出/繁荣）、Gal 互动（交谈/送礼/联合值班）、轻度 RPG 探索、手牌抹杀/次元融合/重铸/保底补给，以及携带场地规则修正包直入决斗。</item>
/// </list>
/// </summary>
public static class ExplorationAlterSphereView
{
	public readonly struct Callbacks
	{
		public required Func<string?, int?, int?, int, int, AlterSphereHoverPreview> PreviewOperation { get; init; }
		public required Action<string, int, int> PlaceFromHand { get; init; }
		public required Action<int, int, int, int> MoveOrSwap { get; init; }
		public required Action<int, int, bool> RetrieveToStash { get; init; }
		public required Action<string, int, int, bool> OverwriteWithCard { get; init; }
		public required Action<int, int, bool> ToggleTileLock { get; init; }
		public required Action<string, bool> ToggleHandPin { get; init; }
		public required Action AdvanceCycle { get; init; }
		public required Action<int, int> CollectPendingYield { get; init; }
		public required Action CollectAllPendingYields { get; init; }
		public required Action HandDestructionMulligan { get; init; }
		public required Action<int, int> TryDimensionalMerge { get; init; }
		public required Action<string> LowCostReforgeTile { get; init; }
		public required Action<int, int> BanishRecycleTile { get; init; }
		public required Action ClaimEmergencySupplyRescue { get; init; }
		public required Action<int, int, string, AlterSphereGalActionKind> InteractWithCharacter { get; init; }
		public required Action<int, int, string?> ExploreTileNode { get; init; }
		public required Action<int, int, string?> LaunchTileDuel { get; init; }
		public Action<AlterSphereManagementMode>? SetManagementMode { get; init; }
		public Action<int, int, string>? CompleteBondCommission { get; init; }
		public Action<long>? RepayDebtFromWallet { get; init; }
		public Action? OpenMonthlyCollectionEvent { get; init; }
		public Action<string>? PlaySfx { get; init; }
	}

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		float vpW,
		float vpH,
		in Callbacks cb)
	{
		AlterSphereSnapshot? snap = state.AlterSphereSnapshot;
		if (snap is null)
			return;

		float p = state.AlterSphereOverlayProgress;
		const int zBase = 320;

		// Fullscreen dim backdrop
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.84f * p),
			ZIndex = zBase,
		});

		float mw = MathF.Min(1260f, vpW - 22f);
		float mh = MathF.Min(760f, vpH - 22f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			borderWidth: 1.4f, frostStrength: 0.16f, opacity: p, zIndex: zBase + 2);

		bool confirmOpen = state.AlterSpherePendingConfirm is not null;
		bool blocked = confirmOpen;

		// ---------------------------------------------------------------------
		// 1. Header Bar + Optional Management Mode Switch + 200M DP Multi-Route Debt Strip
		// ---------------------------------------------------------------------
		var headerRect = new EgoRect(modal.X + 16f, modal.Y + 10f, modal.Width - 32f, 64f);
		float headerInfoW = MathF.Max(220f, headerRect.Width - 504f);
		string title = ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.title", ("day", snap.Day), ("time_slot_label", snap.TimeSlotLabel), ("cycle_index", snap.CycleIndex), ("reconstruction_level", snap.ReconstructionLevel));
		ui.DrawBuffer.AddText(
			new EgoRect(headerRect.X, headerRect.Y + 2f, headerInfoW, 20f),
			ui.TextArena.Alloc(title), 13.8f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		string statsLine = ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.stats_line", ("management_mode_label", snap.ManagementModeLabel), ("total_prosperity", snap.TotalProsperity), ("total_projected_dp_yield", snap.TotalProjectedDpYield), ("total_pending_dp_yield", snap.TotalPendingDpYield), ("active_weather_cycle_label", snap.ActiveWeatherCycleLabel))
			+ (snap.SupportGraceStacks > 0 ? ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.stats_line.2", ("support_grace_stacks", snap.SupportGraceStacks)) : "");
		ui.DrawBuffer.AddText(
			new EgoRect(headerRect.X, headerRect.Y + 22f, headerInfoW, 17f),
			ui.TextArena.Alloc(statsLine), 10.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p),
			textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		// Multi-Route 200M DP Debt Progress Strip (SLG可选 · 打牌赏金 / 探索淘金 / Gal羁绊委托并行)
		AlterSphereDebtLedgerSnapshot? ledger = snap.DebtLedger;
		if (ledger is not null)
		{
			var barR = new EgoRect(headerRect.X, headerRect.Y + 42f, headerInfoW, 18f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = barR,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.76f * p),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.60f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = zBase + 3,
			});
			float fillW = MathF.Max(ledger.ProgressRatio > 0 ? 8f : 0f, (float)(barR.Width * ledger.ProgressRatio));
			if (fillW > 0f)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(barR.X + 1f, barR.Y + 1f, MathF.Min(barR.Width - 2f, fillW), barR.Height - 2f),
					FillColor = (ledger.IsDebtCleared ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.ElectricCyan).WithAlpha(0.38f * p),
					Radius = EgoCornerRadii.All(8f),
					ZIndex = zBase + 4,
				});
			}
			string collectionHint = ledger.IsDebtCleared
				? ""
				: (ledger.MonthlyBillDuePending
					? ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.collection_hint", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(ledger.MonthlyMinimumDueDp)))
					: ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.collection_hint.2", ("days_until_collection", ledger.DaysUntilCollection), ("value", $"{(ledger.AccruedInterestDp > 0 ? $"(滚息{AlterSphereFormatters.FormatCompactDp(ledger.AccruedInterestDp)})" : "")}")));
			string debtText = ledger.IsDebtCleared
				? ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.debt_text", ("primary_route_label", ledger.PrimaryRouteLabel))
				: ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.debt_text.2", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(ledger.RemainingDebtDp)), ("value", $"{ledger.ProgressRatio * 100.0:0.##}"), ("collection_hint", collectionHint), ("format_compact_dp2", AlterSphereFormatters.FormatCompactDp(ledger.PaidViaDuelBountyDp)), ("format_compact_dp3", AlterSphereFormatters.FormatCompactDp(ledger.PaidViaExplorationDp)), ("format_compact_dp4", AlterSphereFormatters.FormatCompactDp(ledger.PaidViaBondCommissionDp)), ("format_compact_dp5", AlterSphereFormatters.FormatCompactDp(ledger.PaidViaManagementDp)));
			ui.DrawBuffer.AddText(
				new EgoRect(barR.X + 8f, barR.Y + 2f, barR.Width - 16f, 15f),
				ui.TextArena.Alloc(debtText), 9.9f,
				ledger.IsDebtCleared ? EgoOrbitalPalette.EmeraldGlow : (ledger.MonthlyBillDuePending ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.SoftCyan),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 5);
		}

		float hrx = headerRect.Right;
		float hbtnY = headerRect.Y + 14f;
		const float hbtnH = 30f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_close"),
			new EgoRect(hrx - 66f, hbtnY, 66f, hbtnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.render"),
			CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright),
			EgoOrbitalPalette.BorderDim, blocked, zIndex: zBase + 6))
		{
			state.AlterSphereOverlayOpen = false;
			return;
		}
		hrx -= 72f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_cycle"),
			new EgoRect(hrx - 92f, hbtnY, 92f, hbtnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.2"),
			CyberIcons.PackTextureId(CyberIcon.RefreshCw, EgoOrbitalPalette.ElectricCyan),
			EgoOrbitalPalette.ElectricCyan, blocked, zIndex: zBase + 6))
		{
			cb.AdvanceCycle();
		}
		hrx -= 98f;

		if (ledger is { MonthlyBillDuePending: true } && cb.OpenMonthlyCollectionEvent is not null)
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_monthly_bill"),
				new EgoRect(hrx - 92f, hbtnY, 92f, hbtnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.3"),
				CyberIcons.PackTextureId(CyberIcon.Flame, EgoOrbitalPalette.RoseOrbit),
				EgoOrbitalPalette.RoseOrbit, blocked, zIndex: zBase + 6))
			{
				cb.OpenMonthlyCollectionEvent();
				return;
			}
			hrx -= 98f;
		}
		else if (cb.RepayDebtFromWallet is not null)
		{
			bool canRepay = worldSnap.DpCoins > 0 && ledger is { IsDebtCleared: false };
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_repay_wallet"),
				new EgoRect(hrx - 92f, hbtnY, 92f, hbtnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.4"),
				CyberIcons.PackTextureId(CyberIcon.Coins, canRepay ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted),
				canRepay ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.BorderDim,
				blocked || !canRepay, zIndex: zBase + 6))
			{
				cb.RepayDebtFromWallet(0);
			}
			hrx -= 98f;
		}

		if (cb.SetManagementMode is not null)
		{
			EgoColor modeCol = snap.ManagementMode switch
			{
				AlterSphereManagementMode.HandsOffAuto => EgoOrbitalPalette.EmeraldGlow,
				AlterSphereManagementMode.ActiveTycoon => EgoOrbitalPalette.ChampagneGold,
				_ => EgoOrbitalPalette.SoftCyan,
			};
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_mgmt_mode"),
				new EgoRect(hrx - 104f, hbtnY, 104f, hbtnH), snap.ManagementModeLabel,
				CyberIcons.PackTextureId(CyberIcon.Settings, modeCol),
				modeCol, blocked, zIndex: zBase + 6))
			{
				AlterSphereManagementMode nextMode = snap.ManagementMode switch
				{
					AlterSphereManagementMode.OptionalStandard => AlterSphereManagementMode.HandsOffAuto,
					AlterSphereManagementMode.HandsOffAuto => AlterSphereManagementMode.ActiveTycoon,
					_ => AlterSphereManagementMode.OptionalStandard,
				};
				cb.SetManagementMode(nextMode);
			}
			hrx -= 110f;
		}

		bool hasAnyPending = snap.TotalPendingDpYield > 0 || snap.TotalPendingRepYield > 0;
		string collectLabel = hasAnyPending ? ViewText.Format("ui.exploration.exploration_alter_sphere_view.render.collect_label", ("total_pending_dp_yield", snap.TotalPendingDpYield)) : (snap.ManagementMode == AlterSphereManagementMode.HandsOffAuto ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.collect_label.2") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.collect_label.3"));
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_collect_all"),
			new EgoRect(hrx - 110f, hbtnY, 110f, hbtnH), collectLabel,
			CyberIcons.PackTextureId(CyberIcon.Coins, hasAnyPending ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted),
			hasAnyPending ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim,
			blocked || !hasAnyPending, zIndex: zBase + 6))
		{
			cb.CollectAllPendingYields();
		}

		// Divider
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(modal.X + 16f, headerRect.Bottom + 4f, modal.Width - 32f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			ZIndex = zBase + 3,
		});

		// ---------------------------------------------------------------------
		// 2. Main Split Body (Left: 2D Grid, Right: Inspector & Chain Preview)
		//    + Bottom Dock (Hand Cards + Evolution / Anti-Softlock Actions)
		// ---------------------------------------------------------------------
		float dockH = 122f;
		float bodyTop = headerRect.Bottom + 10f;
		float bodyH = MathF.Max(220f, modal.Bottom - dockH - bodyTop - 10f);
		float leftW = MathF.Floor((modal.Width - 44f) * 0.56f);
		float rightW = (modal.Width - 44f) - leftW - 12f;

		var gridPanel = new EgoRect(modal.X + 16f, bodyTop, leftW, bodyH);
		var inspectorPanel = new EgoRect(gridPanel.Right + 12f, bodyTop, rightW, bodyH);
		var dockPanel = new EgoRect(modal.X + 16f, gridPanel.Bottom + 8f, modal.Width - 32f, dockH - 8f);

		// Track whether we have an active placement/move source (either click-selected or actively dragging)
		string? activeHandId = state.AlterSphereDragging
			? (state.AlterSphereDragIsHand ? state.AlterSphereDragHandInstanceId : null)
			: (!string.IsNullOrEmpty(state.AlterSphereSelectedHandInstanceId) ? state.AlterSphereSelectedHandInstanceId : null);
		int? activeFromX = state.AlterSphereDragging
			? (!state.AlterSphereDragIsHand ? state.AlterSphereDragFromX : null)
			: (state.AlterSphereMovingFromGrid ? state.AlterSphereMoveFromX : null);
		int? activeFromY = state.AlterSphereDragging
			? (!state.AlterSphereDragIsHand ? state.AlterSphereDragFromY : null)
			: (state.AlterSphereMovingFromGrid ? state.AlterSphereMoveFromY : null);
		bool hasActiveOpSource = !string.IsNullOrEmpty(activeHandId) || (activeFromX.HasValue && activeFromY.HasValue);

		AlterSphereHoverPreview? liveHoverPreview = null;
		int hoveredCellX = -1;
		int hoveredCellY = -1;

		RenderVoidGrid(
			ui, state, snap, gridPanel, blocked, p, zBase + 4,
			activeHandId, activeFromX, activeFromY, hasActiveOpSource,
			in cb, out hoveredCellX, out hoveredCellY, out liveHoverPreview);

		RenderRightInspector(
			ui, state, snap, worldSnap, inspectorPanel, blocked, p, zBase + 4,
			liveHoverPreview, hoveredCellX, hoveredCellY, in cb);

		RenderBottomHandDock(
			ui, state, snap, dockPanel, blocked, p, zBase + 4, in cb);

		// Render Drag Ghost Floating Chip under cursor while dragging!
		if (state.AlterSphereDragging && !blocked)
		{
			if (ui.Input.PointerDown)
			{
				string dragTitle = state.AlterSphereDragIsHand
					? (snap.HandCards.FirstOrDefault(c => c.InstanceId == state.AlterSphereDragHandInstanceId)?.Name ?? ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.drag_title"))
					: (snap.Cells.FirstOrDefault(c => c.X == state.AlterSphereDragFromX && c.Y == state.AlterSphereDragFromY)?.TileName ?? ViewText.Get("ui.exploration.exploration_alter_sphere_view.render.drag_title.2"));
				var ghostR = new EgoRect(ui.Input.PointerPos.X - 66f, ui.Input.PointerPos.Y - 22f, 132f, 40f);
				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, ghostR, 10f,
					EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.95f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.95f),
					EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.ElectricCyan, 1.5f, 0f, zIndex: zBase + 40);
				ui.DrawBuffer.AddText(
					new EgoRect(ghostR.X + 8f, ghostR.Y + 11f, ghostR.Width - 16f, 18f),
					ui.TextArena.Alloc($"✦ {dragTitle}"), 11.6f, EgoOrbitalPalette.ChampagneGold,
					bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 42);
			}
			else
			{
				// Released outside grid cells -> cancel drag cleanly
				state.AlterSphereDragging = false;
			}
		}

		// ---------------------------------------------------------------------
		// 3. Pending-Yield Confirmation Sub-Modal (H5 Error Prevention)
		// ---------------------------------------------------------------------
		if (state.AlterSpherePendingConfirm is { } confirm)
		{
			RenderPendingYieldConfirmModal(ui, state, confirm, modal, zBase + 50, in cb);
		}
	}

	private static void RenderVoidGrid(
		EgoUi ui,
		ExplorationEgoUiState state,
		AlterSphereSnapshot snap,
		EgoRect panel,
		bool blocked,
		float opacity,
		int zBase,
		string? activeHandId,
		int? activeFromX,
		int? activeFromY,
		bool hasActiveOpSource,
		in Callbacks cb,
		out int hoveredX,
		out int hoveredY,
		out AlterSphereHoverPreview? hoverPreview)
	{
		hoveredX = -1;
		hoveredY = -1;
		hoverPreview = null;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, panel, 14f,
			EgoOrbitalPalette.ObsidianPill.WithAlpha(0.75f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.86f),
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, 1.0f, 0f, opacity: opacity, zIndex: zBase);

		// Sub-header tip line inside grid panel
		string hint = hasActiveOpSource
			? (!string.IsNullOrEmpty(activeHandId)
				? ViewText.Get("ui.exploration.exploration_alter_sphere_view.void_grid.hint")
				: ViewText.Format("ui.exploration.exploration_alter_sphere_view.void_grid.hint.2", ("active_from_x", activeFromX), ("active_from_y", activeFromY)))
			: ViewText.Get("ui.exploration.exploration_alter_sphere_view.void_grid.hint.3");
		ui.DrawBuffer.AddText(
			new EgoRect(panel.X + 12f, panel.Y + 8f, panel.Width - 24f, 18f),
			ui.TextArena.Alloc(hint), 10.8f,
			hasActiveOpSource ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.SoftCyan,
			bold: hasActiveOpSource, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 2);

		if (!blocked && ui.Input.RightPointerReleased)
		{
			state.AlterSphereSelectedHandInstanceId = "";
			state.AlterSphereMovingFromGrid = false;
			state.AlterSphereDragging = false;
			state.AlterSphereLastPreviewKey = "";
			state.AlterSphereCachedPreview = null;
		}

		int cols = Math.Max(2, snap.Width);
		int rows = Math.Max(2, snap.Height);
		float innerPad = 12f;
		float gap = 10f;
		float availW = panel.Width - innerPad * 2f;
		float availH = panel.Height - 32f - innerPad;
		float cellW = MathF.Floor((availW - gap * (cols - 1)) / cols);
		float cellH = MathF.Floor((availH - gap * (rows - 1)) / rows);
		float gridTotalW = cellW * cols + gap * (cols - 1);
		float gridTotalH = cellH * rows + gap * (rows - 1);
		float startX = panel.X + (panel.Width - gridTotalW) * 0.5f;
		float startY = panel.Y + 30f + (availH - gridTotalH) * 0.5f;

		EgoRect GetCellRect(int gx, int gy) =>
			new(startX + gx * (cellW + gap), startY + gy * (cellH + gap), cellW, cellH);

		// Lookup cells by coordinate
		var cellMap = new Dictionary<(int, int), AlterSphereCellSnapshot>(snap.Cells.Count);
		foreach (AlterSphereCellSnapshot c in snap.Cells)
			cellMap[(c.X, c.Y)] = c;

		// 1) Draw Orthogonal Same-Attribute Resonance Connectors under cards
		foreach (AlterSphereResonanceGroup grp in snap.ResonanceGroups)
		{
			EgoColor attrCol = EgoColor.FromHex(AlterSphereFormatters.GetAttributeHex(grp.Attribute), EgoOrbitalPalette.ElectricCyan);
			var grpSet = new HashSet<(int, int)>(grp.Cells);
			float thick = grp.Tier == AlterSphereResonanceTier.Domain ? 6f : 3.5f;
			foreach (var (cx, cy) in grp.Cells)
			{
				EgoRect rA = GetCellRect(cx, cy);
				if (grpSet.Contains((cx + 1, cy)))
				{
					EgoRect rB = GetCellRect(cx + 1, cy);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(rA.Right - 2f, rA.Center.Y - thick * 0.5f, (rB.X - rA.Right) + 4f, thick),
						FillColor = attrCol.WithAlpha(grp.Tier == AlterSphereResonanceTier.Domain ? 0.90f : 0.62f),
						Radius = EgoCornerRadii.All(thick * 0.5f),
						ZIndex = zBase + 3,
					});
				}
				if (grpSet.Contains((cx, cy + 1)))
				{
					EgoRect rB = GetCellRect(cx, cy + 1);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(rA.Center.X - thick * 0.5f, rA.Bottom - 2f, thick, (rB.Y - rA.Bottom) + 4f),
						FillColor = attrCol.WithAlpha(grp.Tier == AlterSphereResonanceTier.Domain ? 0.90f : 0.62f),
						Radius = EgoCornerRadii.All(thick * 0.5f),
						ZIndex = zBase + 3,
					});
				}
			}
		}

		// 2) Draw Interactive Grid Cells
		for (int y = 0; y < rows; y++)
		{
			for (int x = 0; x < cols; x++)
			{
				EgoRect r = GetCellRect(x, y);
				cellMap.TryGetValue((x, y), out AlterSphereCellSnapshot? cell);
				bool hasTile = cell is { HasTile: true };
				bool isSelected = state.AlterSphereSelectedX == x && state.AlterSphereSelectedY == y;
				bool isMoveOrigin = activeFromX == x && activeFromY == y;
				bool hov = !blocked && r.Contains(ui.Input.PointerPos);

				if (hov)
				{
					hoveredX = x;
					hoveredY = y;
					if (hasActiveOpSource)
					{
						string previewKey = $"{snap.Revision}|{activeHandId ?? ""}|{activeFromX?.ToString() ?? ""}|{activeFromY?.ToString() ?? ""}|{x},{y}";
						if (!string.Equals(state.AlterSphereLastPreviewKey, previewKey, StringComparison.Ordinal))
						{
							state.AlterSphereLastPreviewKey = previewKey;
							state.AlterSphereCachedPreview = cb.PreviewOperation(activeHandId, activeFromX, activeFromY, x, y);
						}
						hoverPreview = state.AlterSphereCachedPreview;
					}
				}

				EgoColor tileAccent = hasTile
					? EgoColor.FromHex(cell!.AccentHex, EgoOrbitalPalette.ElectricCyan)
					: EgoOrbitalPalette.BorderDim;

				EgoColor borderCol = tileAccent.WithAlpha(hasTile ? 0.65f : 0.35f);
				float borderW = 1.1f;

				if (hov && hasActiveOpSource && hoverPreview is not null)
				{
					borderCol = hoverPreview.IsValid ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
					borderW = 2.2f;
				}
				else if (isMoveOrigin)
				{
					borderCol = EgoOrbitalPalette.ChampagneGold;
					borderW = 2.2f;
				}
				else if (isSelected)
				{
					borderCol = EgoOrbitalPalette.ElectricCyan;
					borderW = 2.0f;
				}
				else if (hov)
				{
					borderCol = tileAccent;
					borderW = 1.6f;
				}

				EgoColor fillTop = hasTile
					? EgoColor.Lerp(EgoOrbitalPalette.ObsidianTop, tileAccent, cell!.ResonanceTier == AlterSphereResonanceTier.Domain ? 0.24f : 0.14f)
					: EgoOrbitalPalette.CanvasVoid.WithAlpha(0.65f);
				EgoColor fillBot = hasTile
					? EgoOrbitalPalette.ObsidianBot
					: EgoOrbitalPalette.ObsidianBot.WithAlpha(0.50f);

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = r,
					FillColor = fillTop,
					GradientEndColor = fillBot,
					GradientAngleDeg = 135f,
					BorderColor = borderCol,
					BorderWidth = borderW,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = zBase + 5,
				});

				// Coordinate watermark
				ui.DrawBuffer.AddText(
					new EgoRect(r.X + 6f, r.Y + 4f, 34f, 13f),
					ui.TextArena.Alloc($"{x},{y}"), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(0.75f),
					monospace: true, maxLines: 1, zIndex: zBase + 6);

				if (hasTile && cell is not null)
				{
					// Top-right attribute + level badge
					string attrLbl = $"{AlterSphereFormatters.GetAttributeLabel(cell.Attribute)} Lv.{cell.Level}";
					EgoColor attrCol = EgoColor.FromHex(AlterSphereFormatters.GetAttributeHex(cell.Attribute), EgoOrbitalPalette.ChampagneGold);
					ui.DrawBuffer.AddText(
						new EgoRect(r.Right - 58f, r.Y + 4f, 52f, 14f),
						ui.TextArena.Alloc(attrLbl), 9.6f, attrCol,
						bold: true, textAlign: EgoAlign.End, maxLines: 1, zIndex: zBase + 6);

					// Tile Title
					string titlePrefix = cell.IsLocked ? "🔒 " : (cell.IsDimensionalMerged ? "✦ " : "");
					ui.DrawBuffer.AddText(
						new EgoRect(r.X + 7f, r.Y + 20f, r.Width - 14f, 18f),
						ui.TextArena.Alloc($"{titlePrefix}{cell.TileName}"), 11.4f, EgoOrbitalPalette.TextBright,
						bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);

					// Resonance / Reaction pills
					string statusTag = cell.ResonanceTier == AlterSphereResonanceTier.Domain
						? ViewText.Format("ui.exploration.exploration_alter_sphere_view.void_grid.status_tag", ("resonance_cluster_size", cell.ResonanceClusterSize))
						: cell.ResonanceTier == AlterSphereResonanceTier.Initial
							? ViewText.Format("ui.exploration.exploration_alter_sphere_view.void_grid.status_tag.2", ("resonance_cluster_size", cell.ResonanceClusterSize))
							: cell.TileSubtitle;
					ui.DrawBuffer.AddText(
						new EgoRect(r.X + 7f, r.Y + 39f, r.Width - 14f, 15f),
						ui.TextArena.Alloc(statusTag), 9.8f,
						cell.ResonanceTier != AlterSphereResonanceTier.None ? attrCol : EgoOrbitalPalette.TextMuted,
						textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);

					// Economy & Pending Yield line
					string econTxt = cell.PendingYieldDp > 0
						? ViewText.Format("ui.exploration.exploration_alter_sphere_view.void_grid.econ_txt", ("projected_dp_yield", cell.ProjectedDpYield), ("pending_yield_dp", cell.PendingYieldDp))
						: ViewText.Format("ui.exploration.exploration_alter_sphere_view.void_grid.econ_txt.2", ("projected_dp_yield", cell.ProjectedDpYield), ("projected_prosperity", cell.ProjectedProsperity));
					ui.DrawBuffer.AddText(
						new EgoRect(r.X + 7f, r.Y + 56f, r.Width - 14f, 15f),
						ui.TextArena.Alloc(econTxt), 9.8f,
						cell.PendingYieldDp > 0 ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.SoftCyan,
						monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);

					// Bottom chips: reactions + attracted NPCs
					float chipY = r.Bottom - 20f;
					string botInfo = "";
					if (cell.ActiveReactions.Count > 0)
						botInfo = $"⚡{cell.ActiveReactions[0].Name}" + (cell.ActiveReactions.Count > 1 ? $"+{cell.ActiveReactions.Count - 1}" : "");
					else if (cell.AttractedCharacters.Count > 0)
						botInfo = $"👤 {cell.AttractedCharacters[0].DisplayName}";
					if (!string.IsNullOrEmpty(botInfo))
					{
						ui.DrawBuffer.AddText(
							new EgoRect(r.X + 7f, chipY, r.Width - 14f, 15f),
							ui.TextArena.Alloc(botInfo), 9.6f,
							cell.ActiveReactions.Count > 0 ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.EmeraldGlow,
							bold: cell.ActiveReactions.Count > 0, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);
					}
				}
				else
				{
					string emptyTxt = hov && hasActiveOpSource ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.void_grid.empty_txt") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.void_grid.empty_txt.2");
					ui.DrawBuffer.AddText(
						new EgoRect(r.X + 6f, r.Center.Y - 8f, r.Width - 12f, 16f),
						ui.TextArena.Alloc(emptyTxt), 10.6f,
						hov && hasActiveOpSource ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted.WithAlpha(0.55f),
						textAlign: EgoAlign.Center, maxLines: 1, zIndex: zBase + 6);
				}

				// Pointer Drag Start on placed unlocked tile
				if (hov && !blocked && ui.Input.PointerPressed && hasTile && !cell!.IsLocked && !hasActiveOpSource)
				{
					state.AlterSphereDragStartPos = ui.Input.PointerPos;
					state.AlterSphereDragIsHand = false;
					state.AlterSphereDragFromX = x;
					state.AlterSphereDragFromY = y;
				}
				if (!blocked && ui.Input.PointerDown && !state.AlterSphereDragging && !state.AlterSphereDragIsHand &&
				    state.AlterSphereDragFromX == x && state.AlterSphereDragFromY == y)
				{
					float dx = ui.Input.PointerPos.X - state.AlterSphereDragStartPos.X;
					float dy = ui.Input.PointerPos.Y - state.AlterSphereDragStartPos.Y;
					if (dx * dx + dy * dy >= 64f)
						state.AlterSphereDragging = true;
				}

				// Pointer Drop or Click Release on Cell (x, y)
				if (hov && !blocked && ui.TryConsumePointerRelease())
				{
					if (state.AlterSphereDragging)
					{
						state.AlterSphereDragging = false;
						if (state.AlterSphereDragIsHand && !string.IsNullOrEmpty(state.AlterSphereDragHandInstanceId))
						{
							if (hasTile)
								cb.OverwriteWithCard(state.AlterSphereDragHandInstanceId, x, y, false);
							else
								cb.PlaceFromHand(state.AlterSphereDragHandInstanceId, x, y);
							state.AlterSphereSelectedHandInstanceId = "";
						}
						else if (!state.AlterSphereDragIsHand && state.AlterSphereDragFromX >= 0 &&
						         (state.AlterSphereDragFromX != x || state.AlterSphereDragFromY != y))
						{
							cb.MoveOrSwap(state.AlterSphereDragFromX, state.AlterSphereDragFromY, x, y);
						}
						state.AlterSphereDragFromX = -1;
						state.AlterSphereDragFromY = -1;
						state.AlterSphereSelectedX = x;
						state.AlterSphereSelectedY = y;
					}
					else if (!string.IsNullOrEmpty(state.AlterSphereSelectedHandInstanceId))
					{
						string hId = state.AlterSphereSelectedHandInstanceId;
						if (hasTile)
							cb.OverwriteWithCard(hId, x, y, false);
						else
							cb.PlaceFromHand(hId, x, y);
						state.AlterSphereSelectedHandInstanceId = "";
						state.AlterSphereSelectedX = x;
						state.AlterSphereSelectedY = y;
					}
					else if (state.AlterSphereMovingFromGrid)
					{
						int fx = state.AlterSphereMoveFromX;
						int fy = state.AlterSphereMoveFromY;
						state.AlterSphereMovingFromGrid = false;
						if (fx != x || fy != y)
							cb.MoveOrSwap(fx, fy, x, y);
						state.AlterSphereSelectedX = x;
						state.AlterSphereSelectedY = y;
					}
					else
					{
						state.AlterSphereSelectedX = x;
						state.AlterSphereSelectedY = y;
						state.AlterSphereDragFromX = -1;
						state.AlterSphereDragFromY = -1;
						cb.PlaySfx?.Invoke("button");
					}
				}
			}
		}

		// 3) Draw Cross-Field Reaction Badges right on the shared edge between reacting cells!
		var drawnEdges = new HashSet<string>(StringComparer.Ordinal);
		foreach (AlterSphereActiveReaction rx in snap.ActiveReactions)
		{
			string edgeKey = $"{rx.CellA.X},{rx.CellA.Y}-{rx.CellB.X},{rx.CellB.Y}";
			if (!drawnEdges.Add(edgeKey))
				continue;

			EgoRect rA = GetCellRect(rx.CellA.X, rx.CellA.Y);
			EgoRect rB = GetCellRect(rx.CellB.X, rx.CellB.Y);
			float mx = (rA.Center.X + rB.Center.X) * 0.5f;
			float my = (rA.Center.Y + rB.Center.Y) * 0.5f;
			EgoColor rxCol = EgoColor.FromHex(rx.AccentHex, EgoOrbitalPalette.RoseOrbit);

			var badgeR = new EgoRect(mx - 42f, my - 10f, 84f, 20f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = badgeR,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.94f),
				BorderColor = rxCol,
				BorderWidth = 1.3f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = zBase + 12,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(badgeR.X + 4f, badgeR.Y + 3f, badgeR.Width - 8f, 14f),
				ui.TextArena.Alloc($"⚡P{rx.Priority} {rx.Name}"), 9.2f, rxCol,
				bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 13);
		}
	}

	private static void RenderRightInspector(
		EgoUi ui,
		ExplorationEgoUiState state,
		AlterSphereSnapshot snap,
		ExplorationUiSnapshot worldSnap,
		EgoRect panel,
		bool blocked,
		float opacity,
		int zBase,
		AlterSphereHoverPreview? hoverPreview,
		int hoveredX,
		int hoveredY,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, panel, 14f,
			EgoOrbitalPalette.ObsidianPill.WithAlpha(0.78f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.88f),
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ChampagneGold, 1.0f, 0f, opacity: opacity, zIndex: zBase);

		float x = panel.X + 12f;
		float w = panel.Width - 24f;
		float y = panel.Y + 10f;

		// A. Live Hover Chain Preview Card (appears immediately when hovering a target while placing/moving!)
		if (hoverPreview is not null && hoveredX >= 0)
		{
			float ph = hoverPreview.IsValid ? 104f : 56f;
			var pr = new EgoRect(x, y, w, ph);
			EgoColor pBorder = hoverPreview.IsValid ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = pr,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.88f),
				BorderColor = pBorder,
				BorderWidth = 1.3f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = zBase + 2,
			});

			string hdr = hoverPreview.IsValid
				? ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.hdr", ("hovered_x", hoveredX), ("hovered_y", hoveredY), ("operation_label", hoverPreview.OperationLabel))
				: ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.hdr.2", ("hovered_x", hoveredX), ("hovered_y", hoveredY), ("blocked_reason", hoverPreview.BlockedReason));
			ui.DrawBuffer.AddText(new EgoRect(pr.X + 8f, pr.Y + 6f, pr.Width - 16f, 18f),
				ui.TextArena.Alloc(hdr), 11.4f, pBorder, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);

			if (hoverPreview.IsValid)
			{
				string deltaStr = ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.delta_str", ("value", $"{(hoverPreview.ProsperityDelta >= 0 ? "+" : "")}"), ("prosperity_delta", hoverPreview.ProsperityDelta), ("value2", $"{(hoverPreview.ProjectedDpDelta >= 0 ? "+" : "")}"), ("projected_dp_delta", hoverPreview.ProjectedDpDelta), ("predicted_target_resonance", hoverPreview.PredictedTargetResonance));
				ui.DrawBuffer.AddText(new EgoRect(pr.X + 8f, pr.Y + 26f, pr.Width - 16f, 16f),
					ui.TextArena.Alloc(deltaStr), 10.4f, EgoOrbitalPalette.ChampagneGold, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);

				string rxStr = hoverPreview.GainedReactionNames.Count > 0
					? ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.rx_str", ("join", string.Join("、", hoverPreview.GainedReactionNames)))
					: (hoverPreview.LostReactionNames.Count > 0
						? ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.rx_str.2", ("join", string.Join("、", hoverPreview.LostReactionNames)))
						: ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.rx_str.3"));
				ui.DrawBuffer.AddText(new EgoRect(pr.X + 8f, pr.Y + 46f, pr.Width - 16f, 16f),
					ui.TextArena.Alloc(rxStr), 10.4f,
					hoverPreview.GainedReactionNames.Count > 0 ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.TextMuted,
					textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);

				string npcStr = hoverPreview.PredictedAttractedNames.Count > 0
					? ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.npc_str", ("join", string.Join("、", hoverPreview.PredictedAttractedNames)))
					: (hoverPreview.PreviewLines.Count > 0 ? hoverPreview.PreviewLines[0] : ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.npc_str.2"));
				ui.DrawBuffer.AddText(new EgoRect(pr.X + 8f, pr.Y + 66f, pr.Width - 16f, 30f),
					ui.TextArena.Alloc(npcStr), 10.2f, EgoOrbitalPalette.SoftCyan,
					textOverflow: EgoTextOverflow.Ellipsis, maxLines: 2, zIndex: zBase + 3);
			}

			y = pr.Bottom + 8f;
		}

		// B. Selected Cell Detail + Actions
		AlterSphereCellSnapshot? sel = snap.Cells.FirstOrDefault(c => c.X == state.AlterSphereSelectedX && c.Y == state.AlterSphereSelectedY);
		if (sel is { HasTile: true })
		{
			EgoColor selAccent = EgoColor.FromHex(sel.AccentHex, EgoOrbitalPalette.ElectricCyan);
			string selHdr = $"[{sel.X},{sel.Y}] {sel.TileName} · {AlterSphereFormatters.GetAttributeLabel(sel.Attribute)} · Lv.{sel.Level} ({sel.Progress}%)";
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 20f), ui.TextArena.Alloc(selHdr), 13.0f, selAccent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);
			y += 22f;

			string selMeta = ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.sel_meta", ("projected_prosperity", sel.ProjectedProsperity), ("projected_dp_yield", sel.ProjectedDpYield), ("projected_rep_yield", sel.ProjectedRepYield), ("effective_hazard_level", sel.EffectiveHazardLevel))
				+ (sel.IsLocked ? $" · 🔒{sel.LockReason}" : "");
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 17f), ui.TextArena.Alloc(selMeta), 10.6f, EgoOrbitalPalette.TextMuted, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);
			y += 20f;

			// Action Button Row 1 (Tile Edit: Move/Swap, Retrieve, Lock, Dimensional Merge)
			float bw = MathF.Floor((w - 18f) / 4f);
			const float bh = 28f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_move"),
				new EgoRect(x, y, bw, bh), state.AlterSphereMovingFromGrid ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.2"),
				CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan),
				EgoOrbitalPalette.ElectricCyan, blocked || sel.IsLocked, zIndex: zBase + 4))
			{
				if (state.AlterSphereMovingFromGrid)
				{
					state.AlterSphereMovingFromGrid = false;
				}
				else
				{
					state.AlterSphereSelectedHandInstanceId = "";
					state.AlterSphereMovingFromGrid = true;
					state.AlterSphereMoveFromX = sel.X;
					state.AlterSphereMoveFromY = sel.Y;
				}
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_ret"),
				new EgoRect(x + bw + 6f, y, bw, bh), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.3"),
				CyberIcons.PackTextureId(CyberIcon.RefreshCw, EgoOrbitalPalette.SoftCyan),
				EgoOrbitalPalette.SoftCyan, blocked || sel.IsLocked, zIndex: zBase + 4))
			{
				cb.RetrieveToStash(sel.X, sel.Y, false);
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_lock"),
				new EgoRect(x + (bw + 6f) * 2f, y, bw, bh), sel.IsLocked ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.4") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.5"),
				CyberIcons.PackTextureId(CyberIcon.Shield, sel.IsLocked ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextBright),
				sel.IsLocked ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, blocked, zIndex: zBase + 4))
			{
				cb.ToggleTileLock(sel.X, sel.Y, !sel.IsLocked);
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_merge"),
				new EgoRect(x + (bw + 6f) * 3f, y, bw, bh), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.6"),
				CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.RoseOrbit),
				EgoOrbitalPalette.RoseOrbit, blocked || sel.IsLocked, zIndex: zBase + 4))
			{
				cb.TryDimensionalMerge(sel.X, sel.Y);
			}
			y += bh + 6f;

			// Action Button Row 2 (SLG/RPG/Duel: Explore, Launch Duel with Modifiers, Collect Cell, Banish)
			string? activePartnerId = worldSnap.LeadCompanion?.Id ?? worldSnap.FocusedTarget?.Id;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_explore"),
				new EgoRect(x, y, bw, bh), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.7"),
				CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.EmeraldGlow),
				EgoOrbitalPalette.EmeraldGlow, blocked, zIndex: zBase + 4))
			{
				cb.ExploreTileNode(sel.X, sel.Y, activePartnerId);
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_duel"),
				new EgoRect(x + bw + 6f, y, bw, bh), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.8"),
				CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold),
				EgoOrbitalPalette.ChampagneGold, blocked, zIndex: zBase + 4))
			{
				cb.LaunchTileDuel(sel.X, sel.Y, activePartnerId);
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_col"),
				new EgoRect(x + (bw + 6f) * 2f, y, bw, bh), sel.PendingYieldDp > 0 ? ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.9", ("pending_yield_dp", sel.PendingYieldDp)) : ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.10"),
				CyberIcons.PackTextureId(CyberIcon.Coins, sel.PendingYieldDp > 0 ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted),
				sel.PendingYieldDp > 0 ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim,
				blocked || (sel.PendingYieldDp <= 0 && sel.PendingYieldRep <= 0), zIndex: zBase + 4))
			{
				cb.CollectPendingYield(sel.X, sel.Y);
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_act_banish"),
				new EgoRect(x + (bw + 6f) * 3f, y, bw, bh), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.11"),
				CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.AlertCrimson),
				EgoOrbitalPalette.AlertCrimson, blocked || sel.IsLocked, zIndex: zBase + 4))
			{
				cb.BanishRecycleTile(sel.X, sel.Y);
			}
			y += bh + 10f;

			// Active Reactions on this cell (Priority DESC)
			if (sel.ActiveReactions.Count > 0)
			{
				ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f),
					ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.true", ("count", sel.ActiveReactions.Count))),
					10.8f, EgoOrbitalPalette.RoseOrbit, bold: true, maxLines: 1, zIndex: zBase + 3);
				y += 18f;

				int showRx = Math.Min(3, sel.ActiveReactions.Count);
				for (int i = 0; i < showRx && y + 32f < panel.Bottom - 80f; i++)
				{
					AlterSphereActiveReaction rx = sel.ActiveReactions[i];
					EgoColor rc = EgoColor.FromHex(rx.AccentHex, EgoOrbitalPalette.RoseOrbit);
					ui.DrawBuffer.AddText(new EgoRect(x + 4f, y, w - 8f, 15f),
						ui.TextArena.Alloc($"[P{rx.Priority}] {rx.Name} ({rx.TileNameA}×{rx.TileNameB})"),
						10.5f, rc, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);
					ui.DrawBuffer.AddText(new EgoRect(x + 4f, y + 14f, w - 8f, 15f),
						ui.TextArena.Alloc(rx.DuelRuleSummary),
						9.8f, EgoOrbitalPalette.TextMuted, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);
					y += 31f;
				}
				y += 4f;
			}

			// Attracted Characters + Gal Interaction Buttons
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f),
				ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.true.2", ("count", sel.AttractedCharacters.Count))),
				10.8f, EgoOrbitalPalette.ElectricCyan, bold: true, maxLines: 1, zIndex: zBase + 3);
			y += 19f;

			int showNpc = Math.Min(3, sel.AttractedCharacters.Count);
			for (int i = 0; i < showNpc && y + 30f < panel.Bottom - 44f; i++)
			{
				AlterSphereAttractedCharacter ch = sel.AttractedCharacters[i];
				bool onDuty = sel.AssignedNpcIds.Contains(ch.CharacterId, StringComparer.OrdinalIgnoreCase);
				EgoColor cc = EgoColor.FromHex(ch.AccentHex, EgoOrbitalPalette.SoftCyan);
				string tag = ch.IsGuestOrMod ? "[Mod]" : (onDuty ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.tag") : "");

				ui.DrawBuffer.AddText(new EgoRect(x + 2f, y + 4f, MathF.Max(60f, w - 208f), 18f),
					ui.TextArena.Alloc($"{tag}{ch.DisplayName} · {ch.ReasonSummary}"),
					10.3f, cc, bold: onDuty, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 3);

				float gx = x + w - 202f;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash($"as_gal_t_{i}_{ch.CharacterId}"),
					new EgoRect(gx, y, 44f, 24f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.12"), 0UL, EgoOrbitalPalette.ElectricCyan, blocked, zIndex: zBase + 4))
				{
					cb.InteractWithCharacter(sel.X, sel.Y, ch.CharacterId, AlterSphereGalActionKind.Talk);
				}
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash($"as_gal_g_{i}_{ch.CharacterId}"),
					new EgoRect(gx + 48f, y, 44f, 24f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.13"), 0UL, EgoOrbitalPalette.RoseOrbit, blocked, zIndex: zBase + 4))
				{
					cb.InteractWithCharacter(sel.X, sel.Y, ch.CharacterId, AlterSphereGalActionKind.Gift);
				}
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash($"as_gal_c_{i}_{ch.CharacterId}"),
					new EgoRect(gx + 96f, y, 52f, 24f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.14"), 0UL, EgoOrbitalPalette.EmeraldGlow, blocked || cb.CompleteBondCommission is null, zIndex: zBase + 4))
				{
					cb.CompleteBondCommission?.Invoke(sel.X, sel.Y, ch.CharacterId);
				}
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash($"as_gal_d_{i}_{ch.CharacterId}"),
					new EgoRect(gx + 152f, y, 50f, 24f), onDuty ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.15") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.16"), 0UL,
					onDuty ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.ChampagneGold, blocked, zIndex: zBase + 4))
				{
					cb.InteractWithCharacter(sel.X, sel.Y, ch.CharacterId, AlterSphereGalActionKind.JointDuty);
				}
				y += 28f;
			}
		}
		else
		{
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 20f),
				ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_alter_sphere_view.right_inspector.true.3", ("alter_sphere_selected_x", state.AlterSphereSelectedX), ("alter_sphere_selected_y", state.AlterSphereSelectedY))),
				13.0f, EgoOrbitalPalette.TextBright, bold: true, maxLines: 1, zIndex: zBase + 3);
			y += 24f;
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 34f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_alter_sphere_view.right_inspector.17")),
				11.0f, EgoOrbitalPalette.TextMuted, maxLines: 2, zIndex: zBase + 3);
			y += 40f;
		}

		// C. Latest Recalculation Diff / Status Footer
		float footY = MathF.Max(y + 4f, panel.Bottom - 54f);
		if (footY + 20f <= panel.Bottom)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(x, footY, w, panel.Bottom - footY - 8f),
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.75f),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.6f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(8f),
				ZIndex = zBase + 2,
			});
			string diffTxt = snap.LastDiff.SummaryLines.Count > 0
				? string.Join("  |  ", snap.LastDiff.SummaryLines.Take(2))
				: snap.LastStatusMessage;
			ui.DrawBuffer.AddText(
				new EgoRect(x + 8f, footY + 6f, w - 16f, panel.Bottom - footY - 18f),
				ui.TextArena.Alloc(diffTxt), 10.2f, EgoOrbitalPalette.ChampagneGold,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 2, zIndex: zBase + 3);
		}
	}

	private static void RenderBottomHandDock(
		EgoUi ui,
		ExplorationEgoUiState state,
		AlterSphereSnapshot snap,
		EgoRect dock,
		bool blocked,
		float opacity,
		int zBase,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dock, 14f,
			EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.92f),
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, 1.0f, 0f, opacity: opacity, zIndex: zBase);

		// Right-side Dynamic Evolution & Anti-Softlock Action Stack
		float toolsW = 248f;
		float toolsX = dock.Right - toolsW - 10f;
		float btnW = 118f;
		const float btnH = 28f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_mulligan"),
			new EgoRect(toolsX, dock.Y + 14f, btnW, btnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock"),
			CyberIcons.PackTextureId(CyberIcon.RefreshCw, EgoOrbitalPalette.RoseOrbit),
			EgoOrbitalPalette.RoseOrbit, blocked, zIndex: zBase + 4))
		{
			cb.HandDestructionMulligan();
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_rescue"),
			new EgoRect(toolsX + btnW + 8f, dock.Y + 14f, btnW, btnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.2"),
			CyberIcons.PackTextureId(CyberIcon.Sparkles, snap.EmergencyRescueAvailable ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted),
			snap.EmergencyRescueAvailable ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.BorderDim,
			blocked || !snap.EmergencyRescueAvailable, zIndex: zBase + 4))
		{
			cb.ClaimEmergencySupplyRescue();
		}

		bool hasSelHand = !string.IsNullOrEmpty(state.AlterSphereSelectedHandInstanceId) &&
		                  snap.HandCards.Any(c => string.Equals(c.InstanceId, state.AlterSphereSelectedHandInstanceId, StringComparison.OrdinalIgnoreCase));
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_reforge"),
			new EgoRect(toolsX, dock.Y + 50f, btnW, btnH), ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.3"),
			CyberIcons.PackTextureId(CyberIcon.Flame, hasSelHand ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted),
			hasSelHand ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim,
			blocked || !hasSelHand, zIndex: zBase + 4))
		{
			cb.LowCostReforgeTile(state.AlterSphereSelectedHandInstanceId);
		}
		AlterSphereHandCardSnapshot? selHandCard = hasSelHand
			? snap.HandCards.FirstOrDefault(c => string.Equals(c.InstanceId, state.AlterSphereSelectedHandInstanceId, StringComparison.OrdinalIgnoreCase))
			: null;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_pin"),
			new EgoRect(toolsX + btnW + 8f, dock.Y + 50f, btnW, btnH), selHandCard is { IsPinned: true } ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.4") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.5"),
			CyberIcons.PackTextureId(CyberIcon.Shield, selHandCard is { IsPinned: true } ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextMuted),
			selHandCard is { IsPinned: true } ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim,
			blocked || selHandCard is null, zIndex: zBase + 4))
		{
			cb.ToggleHandPin(selHandCard!.InstanceId, !selHandCard.IsPinned);
		}

		// Left-side Hand / Stash Tile Cards Strip
		ui.DrawBuffer.AddText(
			new EgoRect(dock.X + 12f, dock.Y + 6f, toolsX - dock.X - 20f, 16f),
			ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.true", ("count", snap.HandCards.Count))),
			10.8f, EgoOrbitalPalette.ChampagneGold, bold: true, maxLines: 1, zIndex: zBase + 2);

		var stripRect = new EgoRect(dock.X + 10f, dock.Y + 25f, toolsX - dock.X - 20f, dock.Height - 32f);
		float cardW = 148f;
		float cardGap = 8f;
		float totalContentW = snap.HandCards.Count * (cardW + cardGap);
		float maxScroll = MathF.Max(0f, totalContentW - stripRect.Width);
		if (!blocked && stripRect.Contains(ui.Input.PointerPos) && MathF.Abs(ui.Input.ScrollDelta.Y) > 0.01f)
		{
			state.AlterSphereHandScroll = Math.Clamp(state.AlterSphereHandScroll - ui.Input.ScrollDelta.Y * 48f, 0f, maxScroll);
		}
		state.AlterSphereHandScroll = Math.Clamp(state.AlterSphereHandScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(stripRect);
		for (int i = 0; i < snap.HandCards.Count; i++)
		{
			AlterSphereHandCardSnapshot card = snap.HandCards[i];
			float cx = stripRect.X + i * (cardW + cardGap) - state.AlterSphereHandScroll;
			var cr = new EgoRect(cx, stripRect.Y + 2f, cardW, stripRect.Height - 4f);
			if (cr.Right < stripRect.X || cr.X > stripRect.Right)
				continue;

			bool isSel = string.Equals(state.AlterSphereSelectedHandInstanceId, card.InstanceId, StringComparison.OrdinalIgnoreCase);
			bool hov = !blocked && stripRect.Contains(ui.Input.PointerPos) && cr.Contains(ui.Input.PointerPos);
			EgoColor accent = EgoColor.FromHex(card.AccentHex, EgoOrbitalPalette.ElectricCyan);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = isSel ? EgoColor.Lerp(EgoOrbitalPalette.ObsidianPillAlt, accent, 0.22f) : EgoOrbitalPalette.CanvasVoid.WithAlpha(0.86f),
				BorderColor = isSel ? EgoOrbitalPalette.ChampagneGold : (hov ? accent : accent.WithAlpha(0.45f)),
				BorderWidth = isSel ? 2.0f : 1.1f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = zBase + 3,
			});

			string pinPrefix = card.IsPinned ? "📌 " : "";
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 7f, cr.Y + 5f, cr.Width - 14f, 16f),
				ui.TextArena.Alloc($"{pinPrefix}{card.Name}"), 11.0f, EgoOrbitalPalette.TextBright,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

			string sub = $"{AlterSphereFormatters.GetAttributeLabel(card.Attribute)} · Lv.{card.Level} · DP {card.BaseDpYield}";
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 7f, cr.Y + 23f, cr.Width - 14f, 15f),
				ui.TextArena.Alloc(sub), 9.8f, accent, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

			string dailyTag = card.ClaimedDailyPlacementToday ? ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.daily_tag") : ViewText.Get("ui.exploration.exploration_alter_sphere_view.bottom_hand_dock.daily_tag.2");
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 7f, cr.Y + 40f, cr.Width - 14f, 14f),
				ui.TextArena.Alloc(dailyTag), 9.2f,
				card.ClaimedDailyPlacementToday ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

			// Drag start from hand card
			if (hov && ui.Input.PointerPressed)
			{
				state.AlterSphereDragStartPos = ui.Input.PointerPos;
				state.AlterSphereDragIsHand = true;
				state.AlterSphereDragHandInstanceId = card.InstanceId;
			}
			if (!blocked && ui.Input.PointerDown && !state.AlterSphereDragging && state.AlterSphereDragIsHand &&
			    string.Equals(state.AlterSphereDragHandInstanceId, card.InstanceId, StringComparison.OrdinalIgnoreCase))
			{
				float dx = ui.Input.PointerPos.X - state.AlterSphereDragStartPos.X;
				float dy = ui.Input.PointerPos.Y - state.AlterSphereDragStartPos.Y;
				if (dx * dx + dy * dy >= 64f)
					state.AlterSphereDragging = true;
			}

			if (hov && ui.TryConsumePointerRelease())
			{
				state.AlterSphereDragging = false;
				state.AlterSphereMovingFromGrid = false;
				state.AlterSphereSelectedHandInstanceId = isSel ? "" : card.InstanceId;
				cb.PlaySfx?.Invoke("button");
			}
		}
		ui.DrawBuffer.PopClip();
	}

	private static void RenderPendingYieldConfirmModal(
		EgoUi ui,
		ExplorationEgoUiState state,
		PendingAlterSphereConfirm confirm,
		EgoRect hostModal,
		int zBase,
		in Callbacks cb)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = hostModal,
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.70f),
			Radius = EgoCornerRadii.All(18f),
			ZIndex = zBase,
		});

		var box = new EgoRect(hostModal.Center.X - 220f, hostModal.Center.Y - 88f, 440f, 176f);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, box, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.AlertCrimson, 1.5f, 0.1f, zIndex: zBase + 2);

		ui.DrawBuffer.AddText(new EgoRect(box.X + 18f, box.Y + 14f, box.Width - 36f, 22f),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_alter_sphere_view.pending_yield_confirm_modal.true")), 14.0f, EgoOrbitalPalette.ChampagneGold, bold: true, maxLines: 1, zIndex: zBase + 4);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 18f, box.Y + 42f, box.Width - 36f, 70f),
			ui.TextArena.Alloc(confirm.Prompt), 11.4f, EgoOrbitalPalette.TextBright, maxLines: 4, zIndex: zBase + 4);

		float by = box.Bottom - 44f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_cfm_collect"),
			new EgoRect(box.X + 18f, by, 122f, 30f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.pending_yield_confirm_modal.false"),
			CyberIcons.PackTextureId(CyberIcon.Coins, EgoOrbitalPalette.EmeraldGlow),
			EgoOrbitalPalette.EmeraldGlow, false, zIndex: zBase + 5))
		{
			state.AlterSpherePendingConfirm = null;
			cb.CollectPendingYield(confirm.TargetX, confirm.TargetY);
			return;
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_cfm_force"),
			new EgoRect(box.X + 148f, by, 152f, 30f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.pending_yield_confirm_modal.false.2"),
			CyberIcons.PackTextureId(CyberIcon.Check, EgoOrbitalPalette.AlertCrimson),
			EgoOrbitalPalette.AlertCrimson, false, zIndex: zBase + 5))
		{
			state.AlterSpherePendingConfirm = null;
			if (confirm.IsOverwrite)
				cb.OverwriteWithCard(confirm.HandInstanceId, confirm.TargetX, confirm.TargetY, true);
			else
				cb.RetrieveToStash(confirm.TargetX, confirm.TargetY, true);
			return;
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("as_cfm_cancel"),
			new EgoRect(box.Right - 108f, by, 90f, 30f), ViewText.Get("ui.exploration.exploration_alter_sphere_view.pending_yield_confirm_modal.false.3"),
			CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright),
			EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.AlterSpherePendingConfirm = null;
		}
	}
}
