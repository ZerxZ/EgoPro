using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 共享 CG 图片纹理懒加载与纵横比缓存（支持缩略图 <c>520px</c> 与全屏高清 <c>1600px</c> 两档，
/// 兼顾 120Hz 零卡顿浏览与全屏鉴赏清晰度，同时支持外部 Mod 目录与 <c>res://</c> 资源）。
/// </summary>
public static class CgImageTextureLoader
{
	private sealed record CachedCgTex(Texture2D? Texture, float Aspect);

	private static readonly Dictionary<string, CachedCgTex> s_cache = new(StringComparer.OrdinalIgnoreCase);

	public static void ClearCache() => s_cache.Clear();

	public static (ulong TextureId, float Aspect) ResolveForHost(
		EgoGuiCanvasHost host,
		string? filePath,
		bool fullResolution = false)
	{
		if (host is null || string.IsNullOrWhiteSpace(filePath))
			return (0UL, 16f / 9f);

		string path = filePath.Trim();
		int maxDim = fullResolution ? 1600 : 520;
		string tierKey = fullResolution ? "full" : "thumb";
		string cacheKey = $"{tierKey}|{path}";

		if (!s_cache.TryGetValue(cacheKey, out CachedCgTex? entry))
		{
			entry = LoadFromDiskOrRes(path, maxDim);
			s_cache[cacheKey] = entry;
		}

		if (entry.Texture is null)
			return (0UL, entry.Aspect);

		ulong tid = host.RegisterTexture($"cg:{cacheKey}", entry.Texture);
		return (tid, entry.Aspect);
	}

	private static CachedCgTex LoadFromDiskOrRes(string path, int maxDim)
	{
		try
		{
			if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
			{
				if (ResourceLoader.Exists(path))
				{
					Texture2D? resTex = ResourceLoader.Load<Texture2D>(path);
					if (resTex is not null)
					{
						Vector2 sz = resTex.GetSize();
						float asp = sz.Y > 1f ? sz.X / sz.Y : (16f / 9f);
						return new CachedCgTex(resTex, asp);
					}
				}
				string abs = ProjectSettings.GlobalizePath(path);
				if (File.Exists(abs))
					return LoadDiskImage(abs, maxDim);
				return new CachedCgTex(null, 16f / 9f);
			}

			if (File.Exists(path))
				return LoadDiskImage(path, maxDim);

			// Relative built-in res:// fallback (e.g. "assets/cg/cg_tushan_first_meeting.png" inside exported .pck / Android APK)
			if (!Path.IsPathRooted(path))
			{
				string resCand = "res://" + path.Replace('\\', '/').TrimStart('/');
				if (ResourceLoader.Exists(resCand))
				{
					Texture2D? resTex = ResourceLoader.Load<Texture2D>(resCand);
					if (resTex is not null)
					{
						Vector2 sz = resTex.GetSize();
						float asp = sz.Y > 1f ? sz.X / sz.Y : (16f / 9f);
						return new CachedCgTex(resTex, asp);
					}
				}
				string absCand = ProjectSettings.GlobalizePath(resCand);
				if (File.Exists(absCand))
					return LoadDiskImage(absCand, maxDim);
			}
		}
		catch
		{
		}

		return new CachedCgTex(null, 16f / 9f);
	}

	private static CachedCgTex LoadDiskImage(string filePath, int maxDim)
	{
		try
		{
			byte[] bytes = File.ReadAllBytes(filePath);
			if (bytes.Length == 0)
				return new CachedCgTex(null, 16f / 9f);

			using var img = new Image();
			string ext = Path.GetExtension(filePath).ToLowerInvariant();
			Error err = ext switch
			{
				".png" => img.LoadPngFromBuffer(bytes),
				".webp" => img.LoadWebpFromBuffer(bytes),
				".jpg" or ".jpeg" => img.LoadJpgFromBuffer(bytes),
				_ => img.Load(filePath),
			};
			if (err != Error.Ok || img.IsEmpty())
				return new CachedCgTex(null, 16f / 9f);

			int w = img.GetWidth();
			int h = img.GetHeight();
			float aspect = h > 0 ? w / (float)h : (16f / 9f);
			if (maxDim > 0 && (w > maxDim || h > maxDim))
			{
				float scale = maxDim / (float)Math.Max(w, h);
				img.Resize(
					Math.Max(1, (int)MathF.Round(w * scale)),
					Math.Max(1, (int)MathF.Round(h * scale)),
					Image.Interpolation.Lanczos);
			}

			ImageTexture? tex = ImageTexture.CreateFromImage(img);
			return new CachedCgTex(tex, aspect);
		}
		catch
		{
			return new CachedCgTex(null, 16f / 9f);
		}
	}
}

/// <summary>
/// CG 鉴赏室纯视图交互状态（零 GC 复用，供探索舞台弹窗与主大厅独立页共同驱动）。
/// </summary>
public sealed class CgGalleryUiState
{
	public string ActiveCategory = "all";
	public string ActiveCharacterId = "";
	public string SelectedCgId = "";
	public float ZoomLevel = 1.0f;
	public bool HideViewerHud;
	public float GridScrollY;
	public readonly List<EraCgViewEntry> FilteredScratch = new(32);

	public bool IsViewerOpen => !string.IsNullOrEmpty(SelectedCgId);

	public void OpenViewer(string cgId)
	{
		SelectedCgId = cgId ?? "";
		ZoomLevel = 1.0f;
		HideViewerHud = false;
	}

	public bool CloseViewerIfOpen()
	{
		if (string.IsNullOrEmpty(SelectedCgId))
			return false;
		SelectedCgId = "";
		ZoomLevel = 1.0f;
		HideViewerHud = false;
		return true;
	}

	public void AdjustZoom(float delta)
	{
		ZoomLevel = Math.Clamp(MathF.Round((ZoomLevel + delta) * 4f) * 0.25f, 1.0f, 2.5f);
	}

	public void BuildFilteredEntries(CgGallerySnapshot? snap)
	{
		FilteredScratch.Clear();
		if (snap is null || snap.Entries.Count == 0)
			return;

		for (int i = 0; i < snap.Entries.Count; i++)
		{
			EraCgViewEntry e = snap.Entries[i];
			if (string.Equals(ActiveCategory, "favorites", StringComparison.OrdinalIgnoreCase))
			{
				if (!e.IsFavorite) continue;
			}
			else if (!string.Equals(ActiveCategory, "all", StringComparison.OrdinalIgnoreCase))
			{
				if (!string.Equals(e.Category, ActiveCategory, StringComparison.OrdinalIgnoreCase))
					continue;
			}

			if (!string.IsNullOrEmpty(ActiveCharacterId) &&
				!string.Equals(e.CharacterId, ActiveCharacterId, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			FilteredScratch.Add(e);
		}
	}

	public bool StepViewer(CgGallerySnapshot? snap, int delta)
	{
		if (snap is null || string.IsNullOrEmpty(SelectedCgId) || delta == 0)
			return false;

		BuildFilteredEntries(snap);
		var unlocked = new List<EraCgViewEntry>(FilteredScratch.Count);
		for (int i = 0; i < FilteredScratch.Count; i++)
		{
			if (FilteredScratch[i].IsUnlocked)
				unlocked.Add(FilteredScratch[i]);
		}
		if (unlocked.Count == 0)
		{
			for (int i = 0; i < snap.Entries.Count; i++)
			{
				if (snap.Entries[i].IsUnlocked)
					unlocked.Add(snap.Entries[i]);
			}
		}
		if (unlocked.Count <= 1)
			return false;

		int curIdx = -1;
		for (int i = 0; i < unlocked.Count; i++)
		{
			if (string.Equals(unlocked[i].Id, SelectedCgId, StringComparison.OrdinalIgnoreCase))
			{
				curIdx = i;
				break;
			}
		}

		int nextIdx = curIdx < 0
			? 0
			: ((curIdx + delta) % unlocked.Count + unlocked.Count) % unlocked.Count;
		SelectedCgId = unlocked[nextIdx].Id;
		ZoomLevel = 1.0f;
		return true;
	}
}

/// <summary>
/// 统一零 GC 立即模式「CG 鉴赏室 · 事件插画画廊与全屏灯箱检视器」：
/// <list type="bullet">
///   <item>在 <see cref="ExplorationEgoUiViews"/> 的故事模式覆盖层中展示插画。</item>
///   <item>支持按分类（全部 / 角色剧情 / 合影群像 / 我的收藏）与角色双维度筛选、收集度进度条、未解锁线索提示；</item>
///   <item>支持全屏灯箱检视（1.0x~2.5x 滚轮/按钮缩放、左右切换已解锁 CG、收藏星标、纯净欣赏 <c>[H]</c> 键与探索舞台投影）。</item>
/// </list>
/// </summary>
public static class CyberCgGalleryView
{
	public readonly struct Callbacks
	{
		public required Action OnClose { get; init; }
		public required Action<string> OnToggleFavorite { get; init; }
		public required Action OnUnlockAll { get; init; }
		public Action<string>? OnShowOnStage { get; init; }
		public Action<string>? OnPlaySfx { get; init; }
		public required Func<string, bool, (ulong TextureId, float Aspect)> ResolveCgTexture { get; init; }
	}

	/// <summary>
	/// 轻量 <see cref="IEgoCustomDrawer"/> 适配器，供 <see cref="MainLobbyViews"/> 等 Flexbox 布局宿主零样板挂载全屏 CG 鉴赏室。
	/// </summary>
	public sealed class CustomDrawer : IEgoCustomDrawer
	{
		private EgoUi? _ui;
		private CgGalleryUiState? _state;
		private CgGallerySnapshot? _snap;
		private Callbacks _callbacks;
		private int _baseZ;

		public void Configure(EgoUi ui, CgGalleryUiState state, CgGallerySnapshot? snap, in Callbacks callbacks, int baseZ = 340)
		{
			_ui = ui;
			_state = state;
			_snap = snap;
			_callbacks = callbacks;
			_baseZ = baseZ;
		}

		public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect rect, float opacity, int zIndex)
		{
			if (_ui is null || _state is null)
				return;
			Render(_ui, _state, _snap, in _callbacks, Math.Max(zIndex, _baseZ));
		}
	}

	public static void Render(
		EgoUi ui,
		CgGalleryUiState state,
		CgGallerySnapshot? snap,
		in Callbacks cb,
		int baseZIndex = 340)
	{
		EgoVec2 vp = ui.Input.ViewportSize;
		EgoEdges safe = ui.Input.SafeArea;
		float w = MathF.Max(320f, vp.X);
		float h = MathF.Max(320f, vp.Y);

		// If fullscreen lightbox viewer is active, render viewer cleanly over the entire screen!
		if (state.IsViewerOpen && snap is not null)
		{
			EraCgViewEntry? selected = null;
			for (int i = 0; i < snap.Entries.Count; i++)
			{
				if (string.Equals(snap.Entries[i].Id, state.SelectedCgId, StringComparison.OrdinalIgnoreCase))
				{
					selected = snap.Entries[i];
					break;
				}
			}

			if (selected is not null && selected.IsUnlocked)
			{
				RenderFullscreenViewer(ui, state, snap, selected, w, h, safe, in cb, baseZIndex + 20);
				return;
			}
			state.CloseViewerIfOpen();
		}

		float safeX = safe.Left;
		float safeY = safe.Top;
		float safeW = MathF.Max(300f, w - safe.Horizontal);
		float safeH = MathF.Max(300f, h - safe.Vertical);
		bool compact = safeW < 900f || safeH < 520f;

		// 1. Full-Viewport Backdrop Dim + Modal Container Frame
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, w, h),
			FillColor = CyberTokens.BackdropDim,
			ZIndex = baseZIndex,
		});

		float outerPad = compact ? 8f : 18f;
		float panelW = MathF.Min(safeW - outerPad * 2f, 1460f);
		float panelH = MathF.Max(280f, safeH - outerPad * 2f);
		float panelX = safeX + (safeW - panelW) * 0.5f;
		float panelY = safeY + (safeH - panelH) * 0.5f;
		var panel = new EgoRect(panelX, panelY, panelW, panelH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = panel,
			FillColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.97f),
			GradientEndColor = EgoOrbitalPalette.ObsidianBot.WithAlpha(0.98f),
			GradientAngleDeg = 135f,
			BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.68f),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(16f),
			Shadow = new EgoShadow(0f, 10f, 34f, 0f, MainLobbyViews.Shade),
			ZIndex = baseZIndex + 1,
		});

		float pad = compact ? 12f : 18f;
		float contentX = panel.X + pad;
		float contentW = panel.Width - pad * 2f;
		float curY = panel.Y + pad;

		int unlockedCount = snap?.UnlockedCount ?? 0;
		int totalCount = snap?.TotalCount ?? 0;
		int pct = totalCount > 0 ? (int)MathF.Round(unlockedCount * 100f / totalCount) : 0;

		// 2. Top Header Bar (Back + Title + Progress Pill + Unlock All + Close)
		float headerH = compact ? 42f : 48f;
		float backSz = compact ? 34f : 38f;
		var backR = new EgoRect(contentX, curY + (headerH - backSz) * 0.5f, backSz, backSz);
		if (DrawCircleIconButton(ui, backR, CyberIcon.ArrowLeft, EgoOrbitalPalette.ElectricCyan, baseZIndex + 4))
		{
			cb.OnPlaySfx?.Invoke("cancel");
			cb.OnClose();
			return;
		}

		float closeSz = backSz;
		var closeR = new EgoRect(contentX + contentW - closeSz, curY + (headerH - closeSz) * 0.5f, closeSz, closeSz);
		if (DrawCircleIconButton(ui, closeR, CyberIcon.X, EgoOrbitalPalette.TextBright, baseZIndex + 4))
		{
			cb.OnPlaySfx?.Invoke("cancel");
			cb.OnClose();
			return;
		}

		float rightEdge = closeR.X - 10f;

		// Optional "Unlock All Preview" button when locked CGs remain
		if (totalCount > 0 && unlockedCount < totalCount)
		{
			string unlockLbl = compact ? ViewText.Get("ui.components.cyber_cg_gallery_view.render.unlock_lbl") : ViewText.Get("ui.components.cyber_cg_gallery_view.render.unlock_lbl.2");
			float unlockW = MeasurePillWidth(ui, unlockLbl, hasIcon: true, 32f, minW: compact ? 74f : 124f);
			var unlockR = new EgoRect(rightEdge - unlockW, curY + (headerH - 32f) * 0.5f, unlockW, 32f);
			if (DrawPillButton(ui, unlockR, unlockLbl, CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold, active: false, baseZIndex + 4))
			{
				cb.OnUnlockAll();
				cb.OnPlaySfx?.Invoke("button");
			}
			rightEdge = unlockR.X - 10f;
		}

		// Collection Progress Pill
		string progText = ViewText.Format("ui.components.cyber_cg_gallery_view.render.prog_text", ("unlocked_count", unlockedCount), ("total_count", totalCount), ("pct", pct));
		float progW = MathF.Max(134f, ui.MeasureText(progText.AsSpan(), 12.0f, bold: true, monospace: true).X + 34f);
		if (rightEdge - (backR.Right + 160f) >= progW)
		{
			var progR = new EgoRect(rightEdge - progW, curY + (headerH - 32f) * 0.5f, progW, 32f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = progR,
				FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f),
				BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.45f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(16f),
				ZIndex = baseZIndex + 3,
			});
			float fillRatio = totalCount > 0 ? Math.Clamp(unlockedCount / (float)totalCount, 0f, 1f) : 0f;
			if (fillRatio > 0.01f)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(progR.X + 8f, progR.Bottom - 4f, (progR.Width - 16f) * fillRatio, 2.4f),
					FillColor = EgoOrbitalPalette.ElectricCyan,
					Radius = EgoCornerRadii.All(1.2f),
					ZIndex = baseZIndex + 4,
				});
			}
			ui.DrawBuffer.AddText(
				new EgoRect(progR.X + 8f, progR.Y + 6f, progR.Width - 16f, 18f),
				ui.TextArena.Alloc(progText), 12.0f,
				EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f),
				bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: baseZIndex + 4);
			rightEdge = progR.X - 12f;
		}

		float titleX = backR.Right + 12f;
		float titleW = MathF.Max(120f, rightEdge - titleX);
		string titleStr = compact ? ViewText.Get("ui.components.cyber_cg_gallery_view.render.title_str") : ViewText.Get("ui.components.cyber_cg_gallery_view.render.title_str.2");
		ui.DrawBuffer.AddText(
			new EgoRect(titleX, curY + 3f, titleW, 24f),
			ui.TextArena.Alloc(titleStr), compact ? 16.5f : 19.5f, EgoOrbitalPalette.TextBright,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 4);
		if (!compact)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(titleX, curY + 27f, titleW, 18f),
				ui.TextArena.Alloc(ViewText.Get("ui.components.cyber_cg_gallery_view.render")),
				11.8f, EgoOrbitalPalette.TextMuted,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 4);
		}

		curY += headerH + 8f;

		// Divider Line
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(contentX, curY, contentW, 1.2f),
			FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.32f),
			ZIndex = baseZIndex + 3,
		});
		curY += 10f;

		// 3. Category Tabs Row
		float filterH = 30f;
		if (snap is not null && snap.Categories.Count > 0)
		{
			float fx = contentX;
			for (int i = 0; i < snap.Categories.Count; i++)
			{
				CgGalleryCategoryTab cat = snap.Categories[i];
				string lbl = $"{cat.Label} ({cat.UnlockedCount}/{cat.TotalCount})";
				float bw = MeasurePillWidth(ui, lbl, hasIcon: false, filterH, minW: 86f);
				if (fx + bw > contentX + contentW && fx > contentX)
				{
					fx = contentX;
					curY += filterH + 6f;
				}
				bool active = string.Equals(state.ActiveCategory, cat.Key, StringComparison.OrdinalIgnoreCase);
				EgoColor accent = cat.Key == "favorites" ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan;
				if (DrawPillButton(ui, new EgoRect(fx, curY, bw, filterH), lbl, CyberIcon.None, accent, active, baseZIndex + 4))
				{
					state.ActiveCategory = cat.Key;
					state.GridScrollY = 0f;
					cb.OnPlaySfx?.Invoke("button");
				}
				fx += bw + 8f;
			}
			curY += filterH + 8f;
		}

		// 4. Optional Character Filter Chips Row
		if (snap is not null && snap.Characters.Count > 0)
		{
			float cx = contentX;
			float chH = 26f;
			float allW = MeasurePillWidth(ui, ViewText.Get("ui.components.cyber_cg_gallery_view.render.false"), hasIcon: false, chH, minW: 72f);
			if (DrawPillButton(ui, new EgoRect(cx, curY, allW, chH), ViewText.Get("ui.components.cyber_cg_gallery_view.render.false"), CyberIcon.None, EgoOrbitalPalette.SoftCyan, string.IsNullOrEmpty(state.ActiveCharacterId), baseZIndex + 4))
			{
				state.ActiveCharacterId = "";
				state.GridScrollY = 0f;
				cb.OnPlaySfx?.Invoke("button");
			}
			cx += allW + 6f;

			for (int i = 0; i < snap.Characters.Count; i++)
			{
				(string cid, string cLabel) = snap.Characters[i];
				float cw = MeasurePillWidth(ui, cLabel, hasIcon: false, chH, minW: 72f);
				if (cx + cw > contentX + contentW && cx > contentX)
				{
					cx = contentX;
					curY += chH + 5f;
				}
				bool active = string.Equals(state.ActiveCharacterId, cid, StringComparison.OrdinalIgnoreCase);
				if (DrawPillButton(ui, new EgoRect(cx, curY, cw, chH), cLabel, CyberIcon.None, EgoOrbitalPalette.RoseOrbit, active, baseZIndex + 4))
				{
					state.ActiveCharacterId = active ? "" : cid;
					state.GridScrollY = 0f;
					cb.OnPlaySfx?.Invoke("button");
				}
				cx += cw + 6f;
			}
			curY += chH + 10f;
		}

		// 5. Responsive 16:9 Scrollable CG Grid
		var gridViewport = new EgoRect(contentX, curY, contentW, MathF.Max(120f, panel.Bottom - pad - curY));
		state.BuildFilteredEntries(snap);
		List<EraCgViewEntry> entries = state.FilteredScratch;

		if (entries.Count == 0)
		{
			RenderEmptyState(ui, gridViewport, state.ActiveCategory == "favorites", baseZIndex + 4);
			return;
		}

		int cols = gridViewport.Width >= 1180f ? 4 : (gridViewport.Width >= 800f ? 3 : (gridViewport.Width >= 500f ? 2 : 1));
		float cardGap = compact ? 10f : 14f;
		float scrollbarReserve = 10f;
		float usableGridW = MathF.Max(200f, gridViewport.Width - scrollbarReserve);
		float cardW = MathF.Floor((usableGridW - cardGap * (cols - 1)) / cols);
		float imgH = MathF.Floor(cardW * 9f / 16f);
		float footerH = 54f;
		float cardH = imgH + footerH;

		int rows = (entries.Count + cols - 1) / cols;
		float totalContentH = rows * cardH + Math.Max(0, rows - 1) * cardGap + 8f;
		float maxScroll = MathF.Max(0f, totalContentH - gridViewport.Height);
		if (gridViewport.Contains(ui.Input.PointerPos) && MathF.Abs(ui.Input.ScrollDelta.Y) > 0.001f)
		{
			state.GridScrollY = Math.Clamp(state.GridScrollY - ui.Input.ScrollDelta.Y * 56f, 0f, maxScroll);
		}
		else
		{
			state.GridScrollY = Math.Clamp(state.GridScrollY, 0f, maxScroll);
		}

		ui.DrawBuffer.PushClip(gridViewport);
		for (int i = 0; i < entries.Count; i++)
		{
			int r = i / cols;
			int c = i % cols;
			float x = gridViewport.X + c * (cardW + cardGap);
			float y = gridViewport.Y + r * (cardH + cardGap) - state.GridScrollY;
			if (y + cardH < gridViewport.Y - 24f || y > gridViewport.Bottom + 24f)
				continue;

			RenderCgCard(ui, state, entries[i], new EgoRect(x, y, cardW, cardH), imgH, gridViewport, in cb, baseZIndex + 5);
		}
		ui.DrawBuffer.PopClip();

		// Crisp vertical scrollbar indicator
		if (maxScroll > 2f)
		{
			float trackX = gridViewport.Right - 5f;
			float thumbRatio = Math.Clamp(gridViewport.Height / MathF.Max(1f, totalContentH), 0.12f, 1f);
			float thumbH = MathF.Max(26f, gridViewport.Height * thumbRatio);
			float scrollFrac = state.GridScrollY / maxScroll;
			float thumbY = gridViewport.Y + (gridViewport.Height - thumbH) * scrollFrac;
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(trackX, gridViewport.Y, 4f, gridViewport.Height),
				FillColor = EgoColor.FromRgba(255, 255, 255, 22),
				Radius = EgoCornerRadii.All(2f),
				ZIndex = baseZIndex + 6,
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(trackX, thumbY, 4f, thumbH),
				FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.75f),
				Radius = EgoCornerRadii.All(2f),
				ZIndex = baseZIndex + 7,
			});
		}
	}

	private static void RenderCgCard(
		EgoUi ui,
		CgGalleryUiState state,
		EraCgViewEntry entry,
		EgoRect cardR,
		float imgH,
		EgoRect clipBounds,
		in Callbacks cb,
		int z)
	{
		EgoColor accent = EgoColor.FromHex(entry.AccentHex, EgoOrbitalPalette.ElectricCyan);
		bool inClip = clipBounds.Contains(ui.Input.PointerPos);
		bool cardHov = inClip && cardR.Contains(ui.Input.PointerPos);

		// Favorite Star Hit Rect (top-right inside thumbnail)
		var favR = new EgoRect(cardR.Right - 34f, cardR.Y + 8f, 26f, 26f);
		bool favHov = entry.IsUnlocked && inClip && favR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = cardR,
			FillColor = cardHov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f),
			BorderColor = cardHov && entry.IsUnlocked ? accent : (entry.IsUnlocked ? accent.WithAlpha(0.45f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f)),
			BorderWidth = cardHov ? 1.6f : 1.0f,
			Radius = EgoCornerRadii.All(10f),
			Shadow = cardHov && entry.IsUnlocked
				? new EgoShadow(0f, 4f, 16f, 0f, accent.WithAlpha(0.35f))
				: new EgoShadow(0f, 2f, 8f, 0f, EgoColor.FromRgba(0, 0, 0, 90)),
			ZIndex = z,
		});

		var imgR = new EgoRect(cardR.X + 2f, cardR.Y + 2f, cardR.Width - 4f, imgH - 2f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = imgR,
			FillColor = EgoColor.FromRgba(10, 16, 28, 245),
			Radius = new EgoCornerRadii(8f, 8f, 0f, 0f),
			ZIndex = z + 1,
		});

		if (entry.IsUnlocked)
		{
			var (texId, aspect) = cb.ResolveCgTexture(
				string.IsNullOrWhiteSpace(entry.ThumbnailPath) ? entry.ImagePath : entry.ThumbnailPath,
				false);
			if (texId != 0UL)
			{
				EgoRect drawR = ComputeAspectRect(imgR, aspect, cover: aspect >= 1.15f);
				ui.DrawBuffer.PushClip(imgR);
				ui.DrawBuffer.AddImage(drawR, texId, EgoColor.White, default, z + 2);
				ui.DrawBuffer.PopClip();
			}
			else
			{
				ui.DrawBuffer.AddImage(
					new EgoRect(imgR.Center.X - 16f, imgR.Center.Y - 16f, 32f, 32f),
					CyberIcons.PackTextureId(CyberIcon.Sparkles, accent), EgoColor.White, default, z + 2);
			}

			// Category micro-badge top-left
			string catBadge = entry.Category switch
			{
				"character" => ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.cat_badge"),
				"group" => ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.cat_badge.2"),
				"duel" => ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.cat_badge.3"),
				"special" => ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.cat_badge.4"),
				_ => ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.cat_badge.5"),
			};
			float badgeW = MathF.Max(52f, ui.MeasureText(catBadge.AsSpan(), 10.0f, bold: true).X + 14f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(imgR.X + 8f, imgR.Y + 8f, badgeW, 20f),
				FillColor = EgoColor.FromRgba(8, 14, 26, 206),
				BorderColor = accent.WithAlpha(0.75f),
				BorderWidth = 0.9f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = z + 3,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(imgR.X + 8f, imgR.Y + 10f, badgeW, 16f),
				ui.TextArena.Alloc(catBadge), 10.0f, accent.EnsureReadableOn(EgoColor.FromRgba(8, 14, 26, 255), 4.0f),
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 4);

			// Favorite star button top-right
			EgoColor starCol = entry.IsFavorite ? EgoOrbitalPalette.ChampagneGold : EgoColor.FromRgba(220, 232, 248, favHov ? (byte)245 : (byte)160);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = favR,
				FillColor = favHov ? EgoColor.FromRgba(22, 34, 58, 235) : EgoColor.FromRgba(8, 14, 26, 188),
				BorderColor = entry.IsFavorite ? EgoOrbitalPalette.ChampagneGold : EgoColor.FromRgba(255, 255, 255, 65),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(13f),
				ZIndex = z + 3,
			});
			ui.DrawBuffer.AddImage(
				new EgoRect(favR.Center.X - 7f, favR.Center.Y - 7f, 14f, 14f),
				CyberIcons.PackTextureId(CyberIcon.Star, starCol), EgoColor.White, default, z + 4);

			if (favHov && ui.TryConsumePointerRelease())
			{
				cb.OnToggleFavorite(entry.Id);
				cb.OnPlaySfx?.Invoke("button");
				return;
			}
		}
		else
		{
			// Locked mystery silhouette frame with clear unlock guidance
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = imgR,
				FillColor = CyberTokens.BgTabInactive,
				GradientEndColor = CyberTokens.BgSteelDeep,
				GradientAngleDeg = 135f,
				Radius = new EgoCornerRadii(8f, 8f, 0f, 0f),
				ZIndex = z + 2,
			});
			ui.DrawBuffer.AddImage(
				new EgoRect(imgR.Center.X - 15f, imgR.Center.Y - 24f, 30f, 30f),
				CyberIcons.PackTextureId(CyberIcon.Lock, EgoOrbitalPalette.TextMuted), EgoColor.White, default, z + 3);
			ui.DrawBuffer.AddText(
				new EgoRect(imgR.X + 12f, imgR.Center.Y + 12f, imgR.Width - 24f, 18f),
				ui.TextArena.Alloc(ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.true")), 12.2f, EgoOrbitalPalette.TextMuted,
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
		}

		// Footer Metadata
		float fy = imgR.Bottom + 6f;
		string title = entry.IsUnlocked ? entry.Title : $"？？？ · {entry.CharacterLabel}";
		string sub = entry.IsUnlocked
			? (!string.IsNullOrWhiteSpace(entry.Subtitle) ? $"{entry.CharacterLabel} · {entry.Subtitle}" : entry.CharacterLabel)
			: (string.IsNullOrWhiteSpace(entry.UnlockHint) ? ViewText.Get("ui.components.cyber_cg_gallery_view.cg_card.sub") : entry.UnlockHint);

		ui.DrawBuffer.AddText(
			new EgoRect(cardR.X + 10f, fy, cardR.Width - 20f, 20f),
			ui.TextArena.Alloc(title), 13.0f, entry.IsUnlocked ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);
		ui.DrawBuffer.AddText(
			new EgoRect(cardR.X + 10f, fy + 21f, cardR.Width - 20f, 18f),
			ui.TextArena.Alloc(sub), 11.2f, entry.IsUnlocked ? accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 3.8f) : EgoOrbitalPalette.TextMuted.WithAlpha(0.85f),
			textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);

		if (cardHov && entry.IsUnlocked && !favHov && ui.TryConsumePointerRelease())
		{
			state.OpenViewer(entry.Id);
			cb.OnPlaySfx?.Invoke("button");
		}
	}

	private static void RenderFullscreenViewer(
		EgoUi ui,
		CgGalleryUiState state,
		CgGallerySnapshot snap,
		EraCgViewEntry entry,
		float w,
		float h,
		EgoEdges safe,
		in Callbacks cb,
		int z)
	{
		EgoColor accent = EgoColor.FromHex(entry.AccentHex, EgoOrbitalPalette.ElectricCyan);

		// Deep pure black cinema backdrop
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, w, h),
			FillColor = EgoColor.FromRgba(4, 6, 12, 250),
			ZIndex = z,
		});

		// Wheel zoom smoothly inside viewer
		if (MathF.Abs(ui.Input.ScrollDelta.Y) > 0.001f)
		{
			state.AdjustZoom(ui.Input.ScrollDelta.Y > 0f ? 0.25f : -0.25f);
		}

		// Render Full-Resolution CG Artwork centered with ZoomLevel
		var (texId, aspect) = cb.ResolveCgTexture(entry.ImagePath, true);
		if (texId != 0UL)
		{
			var fullViewport = new EgoRect(0f, 0f, w, h);
			EgoRect fitted = ComputeAspectRect(fullViewport, aspect, cover: false);
			float zoomedW = fitted.Width * state.ZoomLevel;
			float zoomedH = fitted.Height * state.ZoomLevel;
			var drawR = new EgoRect((w - zoomedW) * 0.5f, (h - zoomedH) * 0.5f, zoomedW, zoomedH);
			ui.DrawBuffer.PushClip(fullViewport);
			ui.DrawBuffer.AddImage(drawR, texId, EgoColor.White, default, z + 1);
			ui.DrawBuffer.PopClip();
		}

		float safeX = safe.Left + 14f;
		float safeY = safe.Top + 12f;
		float safeRight = w - safe.Right - 14f;
		float safeBot = h - safe.Bottom - 12f;

		// Pure Appreciation Mode ([H] Hide HUD)
		if (state.HideViewerHud)
		{
			string restLbl = ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.rest_lbl");
			float restW = MeasurePillWidth(ui, restLbl, hasIcon: true, 32f, minW: 112f);
			var restR = new EgoRect(safeRight - restW, safeY, restW, 32f);
			bool restClicked = DrawPillButton(ui, restR, restLbl, CyberIcon.Eye, EgoOrbitalPalette.ElectricCyan, active: false, z + 10);
			if (restClicked || ui.TryConsumePointerRelease())
			{
				state.HideViewerHud = false;
				cb.OnPlaySfx?.Invoke("button");
			}
			return;
		}

		// Top Translucent Control Bar
		float topH = 44f;
		var topBar = new EgoRect(safeX, safeY, MathF.Max(260f, safeRight - safeX), topH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = topBar,
			FillColor = CyberTokens.PanelGlass,
			BorderColor = accent.WithAlpha(0.45f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = z + 5,
		});

		bool ctrlClicked = false;
		float lx = topBar.X + 8f;
		float btnY = topBar.Y + 6f;
		const float btnH = 32f;

		float backW = MeasurePillWidth(ui, ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true"), hasIcon: true, btnH, minW: 92f);
		if (DrawPillButton(ui, new EgoRect(lx, btnY, backW, btnH), ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true"), CyberIcon.ArrowLeft, EgoOrbitalPalette.ElectricCyan, false, z + 6))
		{
			state.CloseViewerIfOpen();
			cb.OnPlaySfx?.Invoke("cancel");
			return;
		}
		lx += backW + 10f;

		// Right-side viewer controls (Hide HUD, Stage Project, Favorite, Zoom)
		float rx = topBar.Right - 8f;
		float hideW = MeasurePillWidth(ui, ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true.2"), hasIcon: true, btnH, minW: 86f);
		rx -= hideW;
		if (DrawPillButton(ui, new EgoRect(rx, btnY, hideW, btnH), ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true.2"), CyberIcon.Eye, EgoOrbitalPalette.SoftCyan, false, z + 6))
		{
			state.HideViewerHud = true;
			cb.OnPlaySfx?.Invoke("button");
			return;
		}
		rx -= 8f;

		if (cb.OnShowOnStage is not null)
		{
			float stageW = MeasurePillWidth(ui, ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true.3"), hasIcon: true, btnH, minW: 92f);
			rx -= stageW;
			if (DrawPillButton(ui, new EgoRect(rx, btnY, stageW, btnH), ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.true.3"), CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold, false, z + 6))
			{
				cb.OnShowOnStage(entry.Id);
				state.CloseViewerIfOpen();
				cb.OnClose();
				cb.OnPlaySfx?.Invoke("button");
				return;
			}
			rx -= 8f;
		}

		string favLbl = entry.IsFavorite ? ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.fav_lbl") : ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.fav_lbl.2");
		float favW = MeasurePillWidth(ui, favLbl, hasIcon: true, btnH, minW: 78f);
		rx -= favW;
		if (DrawPillButton(ui, new EgoRect(rx, btnY, favW, btnH), favLbl, CyberIcon.Star, EgoOrbitalPalette.ChampagneGold, entry.IsFavorite, z + 6))
		{
			cb.OnToggleFavorite(entry.Id);
			cb.OnPlaySfx?.Invoke("button");
			ctrlClicked = true;
		}
		rx -= 8f;

		// Zoom controls: [-] [100%] [+]
		if (rx - lx > 210f)
		{
			const float zBtnW = 30f;
			rx -= zBtnW;
			if (DrawPillButton(ui, new EgoRect(rx, btnY, zBtnW, btnH), "+", CyberIcon.None, EgoOrbitalPalette.ElectricCyan, false, z + 6))
			{
				state.AdjustZoom(0.25f);
				ctrlClicked = true;
			}
			rx -= 58f;
			string zLbl = $"{(int)MathF.Round(state.ZoomLevel * 100f)}%";
			if (DrawPillButton(ui, new EgoRect(rx, btnY, 54f, btnH), zLbl, CyberIcon.None, EgoOrbitalPalette.TextBright, false, z + 6))
			{
				state.ZoomLevel = 1.0f;
				ctrlClicked = true;
			}
			rx -= (zBtnW + 4f);
			if (DrawPillButton(ui, new EgoRect(rx, btnY, zBtnW, btnH), "-", CyberIcon.None, EgoOrbitalPalette.ElectricCyan, false, z + 6))
			{
				state.AdjustZoom(-0.25f);
				ctrlClicked = true;
			}
			rx -= 10f;
		}

		// Title + Counter in remaining center header space
		if (rx > lx + 40f)
		{
			int unlockedIndex = 1;
			int unlockedTotal = 0;
			for (int i = 0; i < snap.Entries.Count; i++)
			{
				if (!snap.Entries[i].IsUnlocked) continue;
				unlockedTotal++;
				if (string.Equals(snap.Entries[i].Id, entry.Id, StringComparison.OrdinalIgnoreCase))
					unlockedIndex = unlockedTotal;
			}
			string hdr = $"{entry.Title}  ·  {entry.CharacterLabel}  ({unlockedIndex}/{Math.Max(1, unlockedTotal)})";
			ui.DrawBuffer.AddText(
				new EgoRect(lx, topBar.Y + 12f, rx - lx, 22f),
				ui.TextArena.Alloc(hdr), 13.8f, EgoColor.White,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 6);
		}

		// Left / Right Edge Prev/Next Chevrons (when >1 unlocked CG)
		if (snap.UnlockedCount > 1)
		{
			float navSz = 44f;
			float navY = h * 0.5f - navSz * 0.5f;
			if (DrawCircleIconButton(ui, new EgoRect(safeX, navY, navSz, navSz), CyberIcon.ChevronLeft, EgoOrbitalPalette.ElectricCyan, z + 6))
			{
				state.StepViewer(snap, -1);
				cb.OnPlaySfx?.Invoke("button");
				ctrlClicked = true;
			}
			if (DrawCircleIconButton(ui, new EgoRect(safeRight - navSz, navY, navSz, navSz), CyberIcon.ChevronRight, EgoOrbitalPalette.ElectricCyan, z + 6))
			{
				state.StepViewer(snap, +1);
				cb.OnPlaySfx?.Invoke("button");
				ctrlClicked = true;
			}
		}

		// Bottom Translucent Caption & Lore Card
		float botH = 82f;
		var botBar = new EgoRect(safeX, safeBot - botH, MathF.Max(260f, safeRight - safeX), botH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = botBar,
			FillColor = CyberTokens.PanelGlass,
			BorderColor = accent.WithAlpha(0.42f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = z + 5,
		});

		string capTitle = string.IsNullOrWhiteSpace(entry.Subtitle)
			? $"{entry.Title} · {entry.CharacterLabel}"
			: $"{entry.Title}  —  {entry.Subtitle}";
		ui.DrawBuffer.AddText(
			new EgoRect(botBar.X + 16f, botBar.Y + 10f, botBar.Width - 180f, 22f),
			ui.TextArena.Alloc(capTitle), 14.5f, accent.EnsureReadableOn(CyberTokens.PanelGlass, 4.2f),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 6);

		string metaRight = !string.IsNullOrWhiteSpace(entry.UnlockedAtUtc)
			? ViewText.Format("ui.components.cyber_cg_gallery_view.fullscreen_viewer.meta_right", ("unlocked_at_utc", entry.UnlockedAtUtc))
			: (!string.IsNullOrWhiteSpace(entry.ModId) ? $"Mod: {entry.ModId}" : ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.meta_right.2"));
		ui.DrawBuffer.AddText(
			new EgoRect(botBar.Right - 184f, botBar.Y + 12f, 168f, 18f),
			ui.TextArena.Alloc(metaRight), 11.0f, EgoOrbitalPalette.TextMuted,
			textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 6);

		string desc = string.IsNullOrWhiteSpace(entry.Description) ? ViewText.Get("ui.components.cyber_cg_gallery_view.fullscreen_viewer.desc") : entry.Description;
		ui.DrawBuffer.AddText(
			new EgoRect(botBar.X + 16f, botBar.Y + 36f, botBar.Width - 32f, 38f),
			ui.TextArena.Alloc(desc), 12.6f, EgoColor.FromHex("#EAF4FF"),
			textOverflow: EgoTextOverflow.Ellipsis, maxLines: 2, zIndex: z + 6);

		_ = ctrlClicked;
	}

	private static void RenderEmptyState(EgoUi ui, EgoRect area, bool isFavoritesTab, int z)
	{
		string title = isFavoritesTab ? ViewText.Get("ui.components.cyber_cg_gallery_view.empty_state.title") : ViewText.Get("ui.components.cyber_cg_gallery_view.empty_state.title.2");
		string hint = isFavoritesTab
			? ViewText.Get("ui.components.cyber_cg_gallery_view.empty_state.hint")
			: ViewText.Get("ui.components.cyber_cg_gallery_view.empty_state.hint.2");

		float boxW = MathF.Min(480f, area.Width - 32f);
		float boxH = 128f;
		var box = new EgoRect(area.Center.X - boxW * 0.5f, area.Center.Y - boxH * 0.5f, boxW, boxH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.86f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(14f),
			ZIndex = z,
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(box.Center.X - 16f, box.Y + 18f, 32f, 32f),
			CyberIcons.PackTextureId(isFavoritesTab ? CyberIcon.Star : CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan),
			EgoColor.White, default, z + 1);
		ui.DrawBuffer.AddText(
			new EgoRect(box.X + 16f, box.Y + 58f, box.Width - 32f, 22f),
			ui.TextArena.Alloc(title), 14.5f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: z + 1);
		ui.DrawBuffer.AddText(
			new EgoRect(box.X + 20f, box.Y + 84f, box.Width - 40f, 34f),
			ui.TextArena.Alloc(hint), 11.8f, EgoOrbitalPalette.TextMuted, textAlign: EgoAlign.Center, maxLines: 2, zIndex: z + 1);
	}

	internal static EgoRect ComputeAspectRect(EgoRect bounds, float imageAspect, bool cover)
	{
		float safeAspect = imageAspect > 0.1f ? imageAspect : (16f / 9f);
		float boxAspect = bounds.Height > 1f ? bounds.Width / bounds.Height : (16f / 9f);
		float drawW, drawH;
		if (cover ? (boxAspect >= safeAspect) : (boxAspect <= safeAspect))
		{
			drawW = bounds.Width;
			drawH = drawW / safeAspect;
		}
		else
		{
			drawH = bounds.Height;
			drawW = drawH * safeAspect;
		}
		return new EgoRect(
			bounds.X + (bounds.Width - drawW) * 0.5f,
			bounds.Y + (bounds.Height - drawH) * 0.5f,
			drawW,
			drawH);
	}

	private static float MeasurePillWidth(EgoUi ui, string label, bool hasIcon, float btnH, float minW = 64f)
	{
		float fz = btnH >= 30f ? 12.0f : 11.2f;
		float tw = string.IsNullOrEmpty(label) ? 0f : ui.MeasureText(label.AsSpan(), fz, bold: true).X;
		float iw = hasIcon ? 18f : 0f;
		return MathF.Max(minW, MathF.Ceiling(tw + iw + 22f));
	}

	private static bool DrawPillButton(
		EgoUi ui,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor accent,
		bool active,
		int z)
	{
		bool hov = rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = active
				? accent.WithAlpha(0.24f)
				: (hov ? EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.95f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.86f)),
			BorderColor = active || hov ? accent : EgoOrbitalPalette.BorderDim.WithAlpha(0.65f),
			BorderWidth = active || hov ? 1.3f : 1.0f,
			Radius = EgoCornerRadii.All(rect.Height * 0.45f),
			ZIndex = z,
		});

		float fz = rect.Height >= 30f ? 12.0f : 11.2f;
		EgoColor fg = active || hov
			? accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.0f)
			: EgoOrbitalPalette.TextBright;
		float tw = ui.MeasureText(label.AsSpan(), fz, bold: true).X;
		float icSz = icon != CyberIcon.None ? 14f : 0f;
		float contentW = (icSz > 0f ? icSz + 5f : 0f) + tw;
		float cx = rect.Center.X - contentW * 0.5f;

		if (icon != CyberIcon.None)
		{
			ui.DrawBuffer.AddImage(
				new EgoRect(cx, rect.Center.Y - icSz * 0.5f, icSz, icSz),
				CyberIcons.PackTextureId(icon, fg), EgoColor.White, default, z + 1);
			cx += icSz + 5f;
		}
		ui.DrawBuffer.AddText(
			new EgoRect(cx, rect.Center.Y - fz * 0.62f, tw + 6f, fz + 5f),
			ui.TextArena.Alloc(label), fz, fg, bold: true, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, zIndex: z + 1);

		return hov && ui.TryConsumePointerRelease();
	}

	private static bool DrawCircleIconButton(EgoUi ui, EgoRect rect, CyberIcon icon, EgoColor accent, int z)
	{
		bool hov = rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov ? EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.96f) : CyberTokens.BgBlackBtn,
			BorderColor = hov ? accent : accent.WithAlpha(0.50f),
			BorderWidth = hov ? 1.4f : 1.0f,
			Radius = EgoCornerRadii.All(rect.Height * 0.5f),
			ZIndex = z,
		});
		float icSz = MathF.Min(20f, rect.Height * 0.48f);
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.Center.X - icSz * 0.5f, rect.Center.Y - icSz * 0.5f, icSz, icSz),
			CyberIcons.PackTextureId(icon, hov ? accent : EgoOrbitalPalette.TextBright),
			EgoColor.White, default, z + 1);
		return hov && ui.TryConsumePointerRelease();
	}
}
