using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Persistent scroll state for <see cref="EgoVirtualGrid"/> (survives frame rebuilds &amp; allows programmatic reset on filter changes).
/// </summary>
public sealed class EgoVirtualGridState
{
	public float ScrollY;
	public bool DraggingThumb;
	public float DragGrabOffsetY;
	public EgoRect LastViewportRect;
	public float LastTotalHeight;
	public float LastMaxScroll;

	public void ResetScroll()
	{
		ScrollY = 0f;
		DraggingThumb = false;
	}
}

public readonly record struct EgoVirtualGridRange(int FirstItemIndex, int VisibleItemCount, int FirstRow, int EndRow, float ScrollY, float MaxScroll);

/// <summary>
/// Pixel-smooth virtualized N-column grid built directly on EgoGui's <c>ScrollOffset</c> &amp; <c>ClipChildren</c>.
/// Materializes ONLY visible rows + overscan (~24–40 tiles out of 15,000+ cards) with zero row-snap jitter and a draggable scrollbar.
/// </summary>
public static class EgoVirtualGrid
{
	public static EgoVirtualGridRange Render(
		EgoUi ui,
		EgoGuiCanvasHost host,
		ReadOnlySpan<char> id,
		EgoVirtualGridState state,
		int totalItemCount,
		int columnCount,
		float cellHeight,
		float rowGap,
		float colGap,
		float viewportWidth,
		float viewportHeight,
		Action<EgoUi, int, float, float> renderCell,
		int overscanRows = 1,
		bool allowScroll = true)
	{
		columnCount = Math.Max(1, columnCount);
		totalItemCount = Math.Max(0, totalItemCount);
		cellHeight = MathF.Max(24f, cellHeight);
		float rowStride = cellHeight + MathF.Max(0f, rowGap);
		int totalRows = totalItemCount == 0 ? 0 : (totalItemCount + columnCount - 1) / columnCount;
		float totalHeight = totalRows == 0 ? 0f : totalRows * rowStride - MathF.Max(0f, rowGap);
		const float scrollbarWidth = 10f;
		float contentWidth = MathF.Max(40f, viewportWidth - scrollbarWidth - 4f);
		float cellWidth = MathF.Max(24f, (contentWidth - MathF.Max(0f, colGap) * (columnCount - 1)) / columnCount);

		float maxScroll = MathF.Max(0f, totalHeight - MathF.Max(1f, viewportHeight));
		state.LastTotalHeight = totalHeight;
		state.LastMaxScroll = maxScroll;

		// Handle pointer wheel inside viewport (strictly gated by allowScroll so overlays never bleed scroll behind!)
		float deltaY = allowScroll && maxScroll > 0.5f
			? host.ConsumeVerticalScroll(state.LastViewportRect, Math.Clamp(rowStride * 0.48f, 40f, 62f))
			: 0f;
		state.ScrollY = Math.Clamp(state.ScrollY - deltaY, 0f, maxScroll);

		// Handle scrollbar drag
		if (!allowScroll)
			state.DraggingThumb = false;
		if (state.DraggingThumb)
		{
			if (!host.LeftDownThisFrame || maxScroll <= 0.5f)
			{
				state.DraggingThumb = false;
			}
			else if (!state.LastViewportRect.IsEmpty)
			{
				float trackH = MathF.Max(1f, state.LastViewportRect.Height);
				float thumbH = Math.Clamp(trackH * (trackH / MathF.Max(trackH, totalHeight)), MathF.Min(26f, trackH), trackH);
				float usable = MathF.Max(1f, trackH - thumbH);
				float relY = host.PointerPosCanvas.Y - state.LastViewportRect.Y - state.DragGrabOffsetY;
				state.ScrollY = Math.Clamp(relY / usable, 0f, 1f) * maxScroll;
			}
		}

		int firstRow = totalRows == 0 ? 0 : Math.Clamp((int)MathF.Floor(state.ScrollY / rowStride) - overscanRows, 0, totalRows - 1);
		int visibleRows = (int)MathF.Ceiling(viewportHeight / rowStride) + overscanRows * 2 + 2;
		int endRow = Math.Min(totalRows, firstRow + visibleRows);
		float subOffsetY = MathF.Max(0f, state.ScrollY - firstRow * rowStride);

		using var outer = ui.Row(id).Size(viewportWidth, viewportHeight).Gap(4f).Align(EgoAlign.Stretch).CapturePointer();
		state.LastViewportRect = ui.GetLastRect(ui.Arena.Get(outer.NodeIndex).Id);

		// Left: Clipped pixel-smooth virtualized cell viewport
		using (var clipScope = ui.Column("vg_clip")
			.Size(contentWidth, viewportHeight)
			.Overflow(EgoOverflow.Hidden)
			.Gap(rowGap)
			.CapturePointer())
		{
			ref var clipNode = ref ui.Arena.Get(clipScope.NodeIndex);
			clipNode.Flags |= UiNodeFlags.ClipChildren;
			clipNode.ScrollOffset = new EgoVec2(0f, subOffsetY);

			for (int r = firstRow; r < endRow; r++)
			{
				using (ui.Key(r))
				using (ui.Row("vg_row").Width(contentWidth).Height(cellHeight).Shrink(0f).Gap(colGap).Align(EgoAlign.Stretch))
				{
					int baseIdx = r * columnCount;
					int rowEnd = Math.Min(totalItemCount, baseIdx + columnCount);
					for (int idx = baseIdx; idx < rowEnd; idx++)
					{
						using (ui.Key(idx))
						{
							renderCell(ui, idx, cellWidth, cellHeight);
						}
					}
				}
			}

			if (maxScroll > 1f)
				EgoGui.Widgets.EgoScrollShadow.RenderVertical(ui, state.ScrollY, maxScroll, shadowSize: 18f, fadeColor: CyberTokens.BgCyberBot);
		}

		// Right: Interactive vertical scrollbar track + thumb (theme-adaptive)
		using (var trackScope = ui.Div("vg_sb_track")
			.Size(scrollbarWidth, viewportHeight)
			.Bg(CyberTokens.RailTrackBg.WithAlpha(0.55f))
			.Radius(5f)
			.Interactive())
		{
			EgoRect trackRect = ui.GetLastRect(ui.Arena.Get(trackScope.NodeIndex).Id);
			if (maxScroll > 0.5f && viewportHeight > 8f)
			{
				float thumbH = Math.Clamp(viewportHeight * (viewportHeight / MathF.Max(viewportHeight, totalHeight)), MathF.Min(26f, viewportHeight), viewportHeight);
				float thumbY = (viewportHeight - thumbH) * (state.ScrollY / maxScroll);
				bool hoveringTrack = !trackRect.IsEmpty && trackRect.Contains(host.PointerPosCanvas);
				EgoColor thumbCol = state.DraggingThumb
					? CyberTokens.AccentBright
					: (hoveringTrack ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim);

				using (ui.Div("vg_sb_thumb")
					.Position(EgoPosition.Absolute)
					.Inset(thumbY, 1f)
					.Size(scrollbarWidth - 2f, thumbH)
					.Bg(thumbCol)
					.Radius(4f))
				{
				}

				if (allowScroll && hoveringTrack && host.LeftPressedThisFrame)
				{
					host.CaptureScrollbarThumb();
					float localY = host.PointerPosCanvas.Y - trackRect.Y;
					if (localY >= thumbY && localY <= thumbY + thumbH)
					{
						state.DraggingThumb = true;
						state.DragGrabOffsetY = localY - thumbY;
					}
					else
					{
						float usable = MathF.Max(1f, viewportHeight - thumbH);
						state.ScrollY = Math.Clamp((localY - thumbH * 0.5f) / usable, 0f, 1f) * maxScroll;
						state.DraggingThumb = true;
						state.DragGrabOffsetY = thumbH * 0.5f;
					}
				}
			}
		}

		int firstItem = firstRow * columnCount;
		int lastItem = Math.Min(totalItemCount, endRow * columnCount);
		return new EgoVirtualGridRange(firstItem, Math.Max(0, lastItem - firstItem), firstRow, endRow, state.ScrollY, maxScroll);
	}
}

/// <summary>
/// Persistent state for <see cref="EgoClampedScroll"/> with strict [0, maxScroll] clamp and optional global wheel forwarding.
/// </summary>
public sealed class EgoClampedScrollState
{
	public float ScrollY;
	public bool DraggingThumb;
	public float DragGrabOffsetY;
	public EgoRect LastViewportRect;
	public float LastContentHeight;
	public float LastMaxScroll;

	public void ResetScroll()
	{
		ScrollY = 0f;
		DraggingThumb = false;
	}
}

/// <summary>
/// Smooth clamped vertical scroll container with optional YGOPro2-style global mouse-wheel forwarding
/// (so players can scroll long card descriptions even while hovering cards in the deck or catalog!)
/// and an interactive draggable scrollbar thumb.
/// </summary>
public static class EgoClampedScroll
{
	public static void Render(
		EgoUi ui,
		EgoGuiCanvasHost host,
		ReadOnlySpan<char> id,
		EgoClampedScrollState state,
		float viewportWidth,
		float viewportHeight,
		Action<EgoUi, float> renderContent,
		bool acceptUnconsumedGlobalWheel = false,
		float wheelStepPx = 42f,
		bool allowScroll = true)
	{
		float maxScroll = MathF.Max(0f, state.LastContentHeight - MathF.Max(1f, viewportHeight));
		state.LastMaxScroll = maxScroll;

		float deltaY = allowScroll && maxScroll > 0.5f
			? host.ConsumeVerticalScroll(state.LastViewportRect, wheelStepPx, acceptUnconsumedGlobalWheel)
			: 0f;
		state.ScrollY = Math.Clamp(state.ScrollY - deltaY, 0f, maxScroll);

		if (!allowScroll)
			state.DraggingThumb = false;
		if (state.DraggingThumb)
		{
			if (!host.LeftDownThisFrame || maxScroll <= 0.5f)
			{
				state.DraggingThumb = false;
			}
			else if (!state.LastViewportRect.IsEmpty)
			{
				float trackH = MathF.Max(1f, state.LastViewportRect.Height);
				float thumbH = Math.Clamp(trackH * (trackH / MathF.Max(trackH, state.LastContentHeight)), MathF.Min(26f, trackH), trackH);
				float usable = MathF.Max(1f, trackH - thumbH);
				float relY = host.PointerPosCanvas.Y - state.LastViewportRect.Y - state.DragGrabOffsetY;
				state.ScrollY = Math.Clamp(relY / usable, 0f, 1f) * maxScroll;
			}
		}

		const float sbW = 8f;
		float contentW = MathF.Max(24f, viewportWidth - (maxScroll > 0.5f ? sbW + 4f : 0f));

		using var outer = ui.Row(id).Size(viewportWidth, viewportHeight).Gap(4f).Align(EgoAlign.Stretch).CapturePointer();
		state.LastViewportRect = ui.GetLastRect(ui.Arena.Get(outer.NodeIndex).Id);

		using (var clipScope = ui.Column("cs_clip")
			.Size(contentW, viewportHeight)
			.Overflow(EgoOverflow.Hidden)
			.CapturePointer())
		{
			ref var clipNode = ref ui.Arena.Get(clipScope.NodeIndex);
			clipNode.Flags |= UiNodeFlags.ClipChildren;
			if (allowScroll && ui.TryConsumePendingScrollDelta(clipNode.Id, out EgoVec2 focusDelta))
			{
				state.ScrollY = Math.Clamp(state.ScrollY + focusDelta.Y, 0f, maxScroll);
			}
			clipNode.ScrollOffset = new EgoVec2(0f, state.ScrollY);

			// 关键：Shrink(0f) 阻止 Flexbox 将滚动内容压缩到视口高度以内！
			using (var innerCol = ui.Column("cs_inner").Width(contentW).Shrink(0f))
			{
				EgoRect innerRect = ui.GetLastRect(ui.Arena.Get(innerCol.NodeIndex).Id);
				if (innerRect.Height > 0.5f)
					state.LastContentHeight = innerRect.Height;

				renderContent(ui, contentW);
			}

			if (maxScroll > 1f)
				EgoGui.Widgets.EgoScrollShadow.RenderVertical(ui, state.ScrollY, maxScroll, shadowSize: 18f, fadeColor: CyberTokens.BgCyberBot);
		}

		if (maxScroll > 0.5f && viewportHeight > 8f)
		{
			float thumbH = Math.Clamp(viewportHeight * (viewportHeight / MathF.Max(viewportHeight, state.LastContentHeight)), MathF.Min(26f, viewportHeight), viewportHeight);
			float thumbY = (viewportHeight - thumbH) * (state.ScrollY / maxScroll);
			using var trackScope = ui.Div("cs_sb").Size(sbW, viewportHeight).Bg(CyberTokens.RailTrackBg.WithAlpha(0.55f)).Radius(4f).Interactive();
			EgoRect trackRect = ui.GetLastRect(ui.Arena.Get(trackScope.NodeIndex).Id);
			bool hoveringTrack = !trackRect.IsEmpty && trackRect.Contains(host.PointerPosCanvas);
			EgoColor thumbCol = state.DraggingThumb
				? CyberTokens.AccentBright
				: (hoveringTrack ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim);

			using (ui.Div("cs_thumb")
				.Position(EgoPosition.Absolute).Inset(thumbY, 0f).Size(sbW, thumbH)
				.Bg(thumbCol).Radius(4f))
			{
			}

			if (allowScroll && hoveringTrack && host.LeftPressedThisFrame)
			{
				host.CaptureScrollbarThumb();
				float localY = host.PointerPosCanvas.Y - trackRect.Y;
				if (localY >= thumbY && localY <= thumbY + thumbH)
				{
					state.DraggingThumb = true;
					state.DragGrabOffsetY = localY - thumbY;
				}
				else
				{
					float usable = MathF.Max(1f, viewportHeight - thumbH);
					state.ScrollY = Math.Clamp((localY - thumbH * 0.5f) / usable, 0f, 1f) * maxScroll;
					state.DraggingThumb = true;
					state.DragGrabOffsetY = thumbH * 0.5f;
				}
			}
		}
	}
}

public enum DeckDragSourceKind
{
	None = 0,
	Catalog = 1,
	Main = 2,
	Extra = 3,
	Side = 4,
}

public readonly record struct DeckDropCommit(
	DeckDragSourceKind SourceKind,
	int SourceIndex,
	int CardCode,
	DeckDragSourceKind TargetKind,
	int InsertIndex);

/// <summary>
/// Lightweight pointer drag-and-drop state machine supporting Catalog → Main/Extra/Side,
/// Deck in-zone reorder, Main/Extra ↔ Side transfer, and Drag-back-to-Catalog delete.
/// </summary>
public sealed class EgoDeckDragState
{
	// EgoGui.HoveredId 在帧末更新。触屏没有前一帧的鼠标悬停，按下和松手必须用当前指针
	// 与上次实际绘制的卡片位置判定。逆序命中可保证压叠牌只操作最上面一张。
	private readonly List<(EgoId Id, bool Catalog)> _tiles = new(144);
	private EgoId _underPointer;

	public EgoWidgetResult TrackTile(EgoWidgetResult tile, bool catalog = false)
	{
		_tiles.Add((tile.Id, catalog));
		return tile with { Hovered = tile.Id == _underPointer };
	}

	public bool HasCandidate { get; private set; }
	public bool IsDragging { get; private set; }
	public DeckDragSourceKind SourceKind { get; private set; }
	public int SourceIndex { get; private set; } = -1;
	public int CardCode { get; private set; }
	public string CardName { get; private set; } = "";
	public int CardType { get; private set; }
	public ulong TextureId { get; private set; }
	public EgoVec2 PressPos { get; private set; }

	public EgoRect MainZoneRect;
	public EgoRect ExtraZoneRect;
	public EgoRect SideZoneRect;
	public EgoRect CatalogZoneRect;
	public int HoveredInsertIndex = -1;
	public DeckDragSourceKind HoveredTargetKind = DeckDragSourceKind.None;

	public void BeginCandidate(DeckDragSourceKind source, int sourceIndex, int cardCode, string cardName, int cardType, ulong textureId, EgoVec2 pointerPos)
	{
		HasCandidate = true;
		IsDragging = false;
		SourceKind = source;
		SourceIndex = sourceIndex;
		CardCode = cardCode;
		CardName = cardName;
		CardType = cardType;
		TextureId = textureId;
		PressPos = pointerPos;
	}

	// 先用上一帧布局确定区域。绘制卡片时细化插入位置，松手时沿用同一目标。
	public void BeginFrame(EgoGuiCanvasHost host, EgoRect catalogClip)
	{
		_underPointer = default;
		for (int i = _tiles.Count - 1; i >= 0; i--)
		{
			var (id, catalog) = _tiles[i];
			if (catalog && !catalogClip.Contains(host.PointerPosCanvas)) continue;
			EgoRect rect = host.Ui.GetLastRect(id);
			if (rect.IsEmpty || !rect.Contains(host.PointerPosCanvas)) continue;
			_underPointer = id;
			break;
		}
		_tiles.Clear();
		HoveredInsertIndex = -1;
		HoveredTargetKind = DeckDragSourceKind.None;
		if (!HasCandidate) return;
		EgoVec2 pos = host.PointerPosCanvas;
		float dx = pos.X - PressPos.X;
		float dy = pos.Y - PressPos.Y;
		if (!IsDragging && (host.LeftDownThisFrame || host.LeftReleasedThisFrame))
		{
			float threshold = host.ActiveInputModality == EgoInputModality.Touch ? 14f : 8f;
			IsDragging = dx * dx + dy * dy >= threshold * threshold;
		}
		if (IsDragging) HoveredTargetKind = ResolveZoneAt(pos);
	}

	public DeckDropCommit? Update(EgoGuiCanvasHost host)
	{
		if (!HasCandidate && !IsDragging)
			return null;

		if (!host.LeftReleasedThisFrame)
		{
			// 滚动接管、失焦或遮罩夺走按键不代表用户确认放置。
			if (!host.LeftDownThisFrame) Cancel();
			return null;
		}

		DeckDropCommit? commit = IsDragging && HoveredTargetKind != DeckDragSourceKind.None
			? new DeckDropCommit(SourceKind, SourceIndex, CardCode, HoveredTargetKind, HoveredInsertIndex)
			: null;
		Cancel();
		return commit;
	}

	public DeckDragSourceKind ResolveZoneAt(EgoVec2 pos)
	{
		if (!MainZoneRect.IsEmpty && MainZoneRect.Contains(pos)) return DeckDragSourceKind.Main;
		if (!ExtraZoneRect.IsEmpty && ExtraZoneRect.Contains(pos)) return DeckDragSourceKind.Extra;
		if (!SideZoneRect.IsEmpty && SideZoneRect.Contains(pos)) return DeckDragSourceKind.Side;
		if (!CatalogZoneRect.IsEmpty && CatalogZoneRect.Contains(pos)) return DeckDragSourceKind.Catalog;
		return DeckDragSourceKind.None;
	}

	public void Cancel()
	{
		HasCandidate = false;
		IsDragging = false;
		SourceKind = DeckDragSourceKind.None;
		SourceIndex = -1;
		CardCode = 0;
		CardName = "";
		CardType = 0;
		TextureId = 0UL;
		HoveredInsertIndex = -1;
		HoveredTargetKind = DeckDragSourceKind.None;
	}
}
