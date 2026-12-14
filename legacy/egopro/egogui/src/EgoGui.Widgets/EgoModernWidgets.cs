using System.Globalization;
using EgoGui.Core;

namespace EgoGui.Widgets;

// =============================================================================
// 1. EgoCommandPalette (VS Code / Linear Ctrl+K Fuzzy Command Launcher)
// =============================================================================

public readonly record struct EgoCommandItem(
	string Id,
	string Label,
	string Category = "",
	string Subtitle = "",
	string Shortcut = "",
	EgoColor? Accent = null);

public static class EgoCommandPalette
{
	private struct PaletteState
	{
		public int SelectedIndex;
		public bool WasOpen;
	}

	public static string? Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ref bool isOpen,
		ref string query,
		ReadOnlySpan<EgoCommandItem> items,
		ReadOnlySpan<char> placeholder = default,
		float width = 560f,
		int maxVisibleItems = 9,
		int zIndex = 1180)
	{
		if (!isOpen)
			return null;

		if (ui.ConsumeKey(EgoKey.Escape))
		{
			isOpen = false;
			ui.RequestDirty();
			return null;
		}

		var t = ui.Theme;
		var accent = t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var fg = t.GetColor("--overlay-foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));
		var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
		var overlayBg = t.GetColor("--overlay", EgoColor.FromHex("#141D2E"));

		string? activatedId = null;
		query ??= string.Empty;

		// Fuzzy filter & score matching commands
		var scored = new List<(EgoCommandItem Item, int Score)>(items.Length);
		var q = query.Trim();
		for (var i = 0; i < items.Length; i++)
		{
			var item = items[i];
			if (q.Length == 0)
			{
				scored.Add((item, 1000 - i));
			}
			else
			{
				var s1 = ScoreFuzzy(item.Label, q) * 3;
				var s2 = ScoreFuzzy(item.Category, q) * 2;
				var s3 = ScoreFuzzy(item.Subtitle, q);
				var best = Math.Max(s1, Math.Max(s2, s3));
				if (best > 0)
					scored.Add((item, best));
			}
		}
		if (q.Length > 0)
			scored.Sort(static (a, b) => b.Score.CompareTo(a.Score));

		using var backdrop = ui.Div(id)
			.Position(EgoPosition.Fixed)
			.InsetAll(0f)
			.Justify(EgoJustify.Start)
			.Align(EgoAlign.Center)
			.Pad(MathF.Max(42f, ui.Input.ViewportSize.Y * 0.12f), 16f)
			.Bg(t.GetColor("--scrim", EgoColor.FromRgba(6, 10, 18, 178)))
			.ZIndex(zIndex)
			.Interactive();

		var st = ui.UseState(new PaletteState());
		var fade = ui.UseMountTween(0f, 1f, 0.18f, EgoEase.OutCubic);
		var pop = ui.UseMountTween(0f, 1f, 0.22f, EgoEase.OutBack);
		backdrop.Opacity(Math.Clamp(fade, 0.05f, 1f));
		ui.ConsumeScrollWheel();

		if (scored.Count == 0)
			st.Ref.SelectedIndex = -1;
		else
			st.Ref.SelectedIndex = Math.Clamp(st.Ref.SelectedIndex, 0, scored.Count - 1);

		if (scored.Count > 0)
		{
			if (ui.ConsumeKey(EgoKey.Down))
			{
				st.Ref.SelectedIndex = (st.Ref.SelectedIndex + 1) % scored.Count;
				ui.RequestDirty();
			}
			else if (ui.ConsumeKey(EgoKey.Up))
			{
				st.Ref.SelectedIndex = (st.Ref.SelectedIndex - 1 + scored.Count) % scored.Count;
				ui.RequestDirty();
			}
		}

		var dlgW = MathF.Min(width, MathF.Max(300f, ui.Input.ViewportSize.X - 32f));
		using var dialog = ui.Column("__cp_dlg")
			.Width(dlgW)
			.Bg(overlayBg)
			.Border(1.2f, accent.WithAlpha(0.55f))
			.Radius(t.GetNumber("--radius-lg", 12f))
			.Shadow(0f, 20f, 48f, EgoColor.FromRgba(0, 0, 0, 195))
			.Overflow(EgoOverflow.Hidden)
			.Translate(0f, (1f - fade) * -14f)
			.Scale(0.95f + 0.05f * pop)
			.CapturePointer();

		// Top search header
		using (ui.Row("__cp_hdr").WidthPct(100f).Pad(10f, 12f).Gap(8f).Align(EgoAlign.Center))
		{
			ui.Label("__cp_ico", "⌘").FontSize(15f).Bold().Color(accent).NoWrap();
			var ph = placeholder.IsEmpty ? "输入命令、页面、剧本或主题名称..." : placeholder;
			var edited = EgoTextInput.Render(ui, "__cp_q", ref query, out var submitted, ph, size: EgoSize.Sm, clearable: true);
			if (!st.Ref.WasOpen)
			{
				st.Ref.WasOpen = true;
				var inputId = ui.Arena.Get(ui.Arena.Count - 1).Parent >= 0
					? dialog.Id.Combine("__cp_hdr").Combine("__cp_q")
					: default;
				if (inputId.IsValid)
					ui.SetFocus(inputId);
			}
			if (edited)
				st.Ref.SelectedIndex = scored.Count > 0 ? 0 : -1;
			if (submitted && st.Ref.SelectedIndex >= 0 && st.Ref.SelectedIndex < scored.Count)
				activatedId = scored[st.Ref.SelectedIndex].Item.Id;
			EgoKbd.Key(ui, "__cp_esc", "ESC", EgoSize.Xs);
		}

		EgoSeparator.Horizontal(ui, marginVertical: 0f);

		// Results list
		using (ui.Column("__cp_list").WidthPct(100f).Pad(6f).Gap(3f))
		{
			if (scored.Count == 0)
			{
				using (ui.Row("__cp_emp").WidthPct(100f).Pad(16f).Justify(EgoJustify.Center))
					ui.Label("__cp_em", "未找到匹配的命令").FontSize(13f).Color(muted);
			}
			else
			{
				var limit = Math.Min(scored.Count, Math.Max(1, maxVisibleItems));
				for (var i = 0; i < limit; i++)
				{
					var item = scored[i].Item;
					var isSel = i == st.Ref.SelectedIndex;
					var itemAccent = item.Accent ?? accent;

					using (ui.Key(item.Id))
					using (var row = ui.Row("__cp_it")
						.WidthPct(100f)
						.Pad(7f, 10f)
						.Gap(8f)
						.Align(EgoAlign.Center)
						.Bg(isSel ? itemAccent.WithAlpha(0.18f) : EgoColor.Transparent)
						.HoverBg(isSel ? itemAccent.WithAlpha(0.22f) : t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
						.Border(isSel ? 1f : 0f, isSel ? itemAccent.WithAlpha(0.65f) : EgoColor.Transparent)
						.Radius(6f)
						.Transition(0.12f, EgoEase.OutCubic)
						.Interactive())
					{
						if (!string.IsNullOrEmpty(item.Category))
						{
							using (ui.Row("__cat").Pad(2f, 6f).Radius(4f).Bg(itemAccent.WithAlpha(0.16f)).Shrink(0f))
								ui.Label("__cl", item.Category).FontSize(10.5f).Bold().Color(itemAccent).NoWrap();
						}

						using (ui.Column("__txt").Grow(1f).Gap(1f))
						{
							ui.Label("__lb", item.Label).FontSize(13f).Bold(isSel).Color(isSel ? fg : fg.WithAlpha(0.92f)).Ellipsis();
							if (!string.IsNullOrEmpty(item.Subtitle))
								ui.Label("__sb", item.Subtitle).FontSize(11f).Color(muted).Ellipsis();
						}

						if (!string.IsNullOrEmpty(item.Shortcut))
							EgoKbd.Key(ui, "__sc", item.Shortcut, EgoSize.Xs);

						if (row.Hovered() && ui.Input.PointerDelta != EgoVec2.Zero)
							st.Ref.SelectedIndex = i;
						if (row.Clicked())
							activatedId = item.Id;
					}
				}
			}
		}

		// Footer hint strip
		EgoSeparator.Horizontal(ui, marginVertical: 0f);
		using (ui.Row("__cp_ftr").WidthPct(100f).Pad(6f, 12f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(t.GetColor("--surface-secondary", EgoColor.FromHex("#101726"))))
		{
			ui.Label("__cp_cnt", $"{scored.Count} 条命令").FontSize(11f).Color(muted);
			using (ui.Row("__cp_h").Gap(8f).Align(EgoAlign.Center))
			{
				ui.Label("__h1", "↑↓ 选择").FontSize(10.8f).Color(muted);
				ui.Label("__h2", "Enter 执行").FontSize(10.8f).Color(muted);
				ui.Label("__h3", "Esc 关闭").FontSize(10.8f).Color(muted);
			}
		}

		if (activatedId is null && st.Ref.SelectedIndex >= 0 && st.Ref.SelectedIndex < scored.Count && ui.ConsumeKey(EgoKey.Enter))
			activatedId = scored[st.Ref.SelectedIndex].Item.Id;

		if (activatedId is not null)
		{
			isOpen = false;
			st.Ref.WasOpen = false;
			ui.ClearFocus();
			ui.RequestDirty();
		}
		else if (backdrop.Clicked() && !dialog.ContainsPointer())
		{
			isOpen = false;
			st.Ref.WasOpen = false;
			ui.ClearFocus();
			ui.RequestDirty();
		}

		return activatedId;
	}

	internal static int ScoreFuzzy(string candidate, string query)
	{
		if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(query))
			return 0;
		var idx = candidate.IndexOf(query, StringComparison.OrdinalIgnoreCase);
		if (idx == 0) return 120 + Math.Max(0, 30 - candidate.Length);
		if (idx > 0) return 80 + Math.Max(0, 20 - idx);

		// Subsequence match
		var qi = 0;
		var score = 0;
		var streak = 0;
		for (var i = 0; i < candidate.Length && qi < query.Length; i++)
		{
			if (char.ToLowerInvariant(candidate[i]) == char.ToLowerInvariant(query[qi]))
			{
				qi++;
				streak++;
				score += 10 + streak * 4;
			}
			else
			{
				streak = 0;
			}
		}
		return qi == query.Length ? score : 0;
	}
}

// =============================================================================
// 2. EgoStepper (Animated Horizontal / Vertical Multi-Step Wizard)
// =============================================================================

public enum EgoStepState : byte { Pending = 0, Active = 1, Completed = 2, Error = 3 }

public readonly record struct EgoStepItem(string Title, string Description = "", EgoStepState? OverrideState = null);

public static class EgoStepper
{
	public static int Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<EgoStepItem> steps,
		ref int activeStep,
		bool allowClickJump = true,
		EgoColor? accentOverride = null)
	{
		var clicked = -1;
		if (steps.Length == 0) return -1;
		activeStep = Math.Clamp(activeStep, 0, steps.Length - 1);

		var t = ui.Theme;
		var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var success = t.GetColor("--success", EgoColor.FromHex("#10B981"));
		var danger = t.GetColor("--danger", EgoColor.FromHex("#EF4444"));
		var surface = t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));
		var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		using (ui.Row(id).WidthPct(100f).Gap(0f).Align(EgoAlign.Center))
		{
			for (var i = 0; i < steps.Length; i++)
			{
				ref readonly var step = ref steps[i];
				var st = step.OverrideState ?? (i < activeStep ? EgoStepState.Completed : (i == activeStep ? EgoStepState.Active : EgoStepState.Pending));
				var circleCol = st switch
				{
					EgoStepState.Completed => success,
					EgoStepState.Active => accent,
					EgoStepState.Error => danger,
					_ => surface,
				};
				var circleFg = st == EgoStepState.Pending ? muted : EgoColor.White;

				using (ui.Key(i))
				{
					if (i > 0)
					{
						var segDone = i <= activeStep ? 1f : 0f;
						var segProg = ui.UseTween(segDone, 0.28f, EgoEase.OutCubic);
						using (ui.Div("__rail").Grow(1f).Height(3f).Bg(border).Radius(2f).Margin(0f, 6f).Overflow(EgoOverflow.Hidden))
						{
							if (segProg > 0.01f)
							{
								using (ui.Div("__rfill").WidthPct(segProg * 100f).Height(3f).Bg(success).Radius(2f)) { }
							}
						}
					}

					var scalePop = ui.UseTween(st == EgoStepState.Active ? 1.08f : 1f, 0.20f, EgoEase.OutBack);
					using var item = ui.Row("__st").Gap(7f).Align(EgoAlign.Center).Pad(4f, 6f).Radius(6f)
						.HoverBg(allowClickJump ? t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")) : EgoColor.Transparent)
						.Transition(0.14f, EgoEase.OutCubic);
					if (allowClickJump) item.Interactive();

					using (ui.Div("__dot")
						.Size(24f, 24f)
						.Radius(12f)
						.Justify(EgoJustify.Center)
						.Align(EgoAlign.Center)
						.Bg(circleCol)
						.Border(st == EgoStepState.Active ? 2f : 1f, st == EgoStepState.Pending ? border : circleCol)
						.Scale(scalePop))
					{
						var glyph = st switch
						{
							EgoStepState.Completed => "✓",
							EgoStepState.Error => "!",
							_ => (i + 1).ToString(CultureInfo.InvariantCulture),
						};
						ui.Label("__num", glyph).FontSize(11.5f).Bold().Color(circleFg).NoWrap();
					}

					using (ui.Column("__meta").Gap(1f))
					{
						ui.Label("__ttl", step.Title).FontSize(12.5f).Bold(st == EgoStepState.Active)
							.Color(st == EgoStepState.Pending ? muted : fg).NoWrap();
						if (!string.IsNullOrEmpty(step.Description))
							ui.Label("__dsc", step.Description).FontSize(10.5f).Color(muted).NoWrap();
					}

					if (allowClickJump && item.Clicked())
					{
						activeStep = i;
						clicked = i;
						ui.RequestDirty();
					}
				}
			}
		}
		return clicked;
	}
}

// =============================================================================
// 3. EgoTimeline (Vertical Activity / History / Changelog Timeline)
// =============================================================================

public readonly record struct EgoTimelineItem(
	string Title,
	string Description = "",
	string Timestamp = "",
	EgoStatusIntent Intent = EgoStatusIntent.Info,
	string BadgeText = "");

public static class EgoTimeline
{
	public static int Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<EgoTimelineItem> items,
		float width = 0f)
	{
		var clicked = -1;
		var t = ui.Theme;
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));
		var railCol = t.GetColor("--border", EgoColor.FromHex("#314263"));

		var root = ui.Column(id).Gap(0f);
		if (width > 0f) root.Width(width); else root.WidthPct(100f);

		using (root)
		{
			for (var i = 0; i < items.Length; i++)
			{
				ref readonly var item = ref items[i];
				var isLast = i == items.Length - 1;
				t.ResolveIntentColors(item.Intent, out var dotCol, out _, out _, out _);

				using (ui.Key(i))
				using (var row = ui.Row("__tl_row").WidthPct(100f).Gap(10f).Align(EgoAlign.Stretch).Interactive())
				{
					// Left dot + connecting rail
					using (ui.Column("__rail_col").Width(16f).Align(EgoAlign.Center).Shrink(0f))
					{
						using (ui.Div("__top_sp").Size(2f, 6f).Bg(i == 0 ? EgoColor.Transparent : railCol)) { }
						using (ui.Div("__dot").Size(10f, 10f).Radius(5f).Bg(dotCol).Border(2f, dotCol.WithAlpha(0.35f))) { }
						if (!isLast)
							using (ui.Div("__line").Width(2f).Grow(1f).MinHeight(18f).Bg(railCol)) { }
					}

					// Right content card
					using (ui.Column("__body").Grow(1f).Pad(2f, 4f, isLast ? 2f : 12f, 2f).Gap(2f))
					{
						using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
						{
							using (ui.Row("__hl").Gap(6f).Align(EgoAlign.Center))
							{
								ui.Label("__ttl", item.Title).FontSize(13f).Bold().Color(fg);
								if (!string.IsNullOrEmpty(item.BadgeText))
									EgoBadge.Text(ui, "__bdg", item.BadgeText, item.Intent, solid: false, size: EgoSize.Xs);
							}
							if (!string.IsNullOrEmpty(item.Timestamp))
								ui.Label("__ts", item.Timestamp).FontSize(11f).Color(muted).NoWrap();
						}
						if (!string.IsNullOrEmpty(item.Description))
							ui.Label("__dsc", item.Description).FontSize(12f).Color(muted);
					}

					if (row.Clicked())
						clicked = i;
				}
			}
		}
		return clicked;
	}
}

// =============================================================================
// 4. EgoRating (Interactive Star Rating with Hover Preview & Bounce Tween)
// =============================================================================

public static class EgoRating
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ref float rating,
		int maxStars = 5,
		bool allowHalf = false,
		bool readOnly = false,
		float starSize = 22f,
		EgoColor? activeColor = null,
		bool showValue = true)
	{
		maxStars = Math.Clamp(maxStars, 1, 10);
		rating = Math.Clamp(rating, 0f, maxStars);
		var changed = false;

		var t = ui.Theme;
		var gold = activeColor ?? t.GetColor("--accent-gold", EgoColor.FromHex("#FBBF24"));
		var emptyCol = t.GetColor("--surface-tertiary", EgoColor.FromHex("#334155"));
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		var hoverRating = -1f;

		using (ui.Row(id).Gap(4f).Align(EgoAlign.Center))
		{
			var prevHover = ui.UseState(-1f);
			var previewVal = prevHover.Value >= 0f ? prevHover.Value : rating;

			for (var i = 0; i < maxStars; i++)
			{
				var starIndex = i + 1;
				var filled = previewVal >= starIndex - 0.1f;
				var half = !filled && allowHalf && previewVal >= starIndex - 0.6f;

				using (ui.Key(i))
				{
					var pop = ui.UseTween(filled || half ? 1.12f : 1f, 0.18f, EgoEase.OutBack);
					using var star = ui.Row("__star")
						.Size(starSize, starSize)
						.Justify(EgoJustify.Center)
						.Align(EgoAlign.Center)
						.Radius(4f)
						.Scale(pop);
					if (!readOnly) star.Interactive();

					var col = filled ? gold : (half ? gold.WithAlpha(0.65f) : emptyCol);
					ui.Label("__g", filled ? "★" : (half ? "⯪" : "☆")).FontSize(starSize * 0.85f).Bold().Color(col).NoWrap();

					if (!readOnly)
					{
						var res = star.Result();
						if (res.Hovered)
						{
							var val = (float)starIndex;
							if (allowHalf && !res.PrevRect.IsEmpty && ui.Input.PointerPos.X < res.PrevRect.Center.X)
								val = starIndex - 0.5f;
							hoverRating = val;
						}
						if (res.Clicked)
						{
							var next = (float)starIndex;
							if (allowHalf && !res.PrevRect.IsEmpty && ui.Input.PointerPos.X < res.PrevRect.Center.X)
								next = starIndex - 0.5f;
							if (MathF.Abs(next - rating) > 0.01f)
							{
								rating = next;
								changed = true;
								ui.RequestDirty();
							}
						}
					}
				}
			}

			prevHover.Value = hoverRating;

			if (showValue)
			{
				var display = hoverRating >= 0f ? hoverRating : rating;
				ui.Label("__rv", allowHalf ? $"{display:0.0} / {maxStars}" : $"{(int)MathF.Round(display)} / {maxStars}")
					.FontSize(12f).Bold().Color(muted).Pad(0f, 4f).NoWrap();
			}
		}

		return changed;
	}
}

// =============================================================================
// 5. EgoTagInput (Interactive Editable Chip/Tag Input with Quick Suggestions)
// =============================================================================

public static class EgoTagInput
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		List<string> tags,
		ReadOnlySpan<char> placeholder = default,
		ReadOnlySpan<string> suggestions = default,
		int maxTags = 24,
		bool disabled = false)
	{
		var changed = false;
		var t = ui.Theme;
		var draftBox = ui.UseManagedState(string.Empty);

		using (ui.Column(id).WidthPct(100f).Gap(6f))
		{
			using (ui.Row("__box")
				.WidthPct(100f)
				.Wrap()
				.Gap(5f)
				.Pad(6f, 8f)
				.Align(EgoAlign.Center)
				.Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
				.Border(1.3f, t.GetColor("--field-border", EgoColor.FromHex("#334566")))
				.Radius(t.GetNumber("--radius-sm", 6f)))
			{
				var removeIdx = -1;
				for (var i = 0; i < tags.Count; i++)
				{
					using (ui.Key(i))
					{
						var res = EgoChip.Render(ui, "__tg", tags[i], EgoStatusIntent.Info, selected: false, removable: !disabled, size: EgoSize.Xs);
						if (res.Removed)
							removeIdx = i;
					}
				}
				if (removeIdx >= 0 && removeIdx < tags.Count)
				{
					tags.RemoveAt(removeIdx);
					changed = true;
					ui.RequestDirty();
				}

				if (!disabled && tags.Count < maxTags)
				{
					var draft = draftBox.Value;
					var wasEmpty = draft.Length == 0;
					using (ui.Div("__inw").Grow(1f).MinWidth(110f))
					{
						var ph = placeholder.IsEmpty ? "输入标签按 Enter..." : placeholder;
						EgoTextInput.Render(ui, "__in", ref draft, out var submitted, ph, size: EgoSize.Xs);

						// Comma-separated quick commit
						if (draft.Contains(',', StringComparison.Ordinal) || draft.Contains('，', StringComparison.Ordinal))
						{
							var parts = draft.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
							foreach (var p in parts)
								changed |= TryAddTag(tags, p, maxTags);
							draft = string.Empty;
						}
						else if (submitted && !string.IsNullOrWhiteSpace(draft))
						{
							changed |= TryAddTag(tags, draft, maxTags);
							draft = string.Empty;
						}
						else if (wasEmpty && ui.ConsumeKey(EgoKey.Backspace) && tags.Count > 0)
						{
							tags.RemoveAt(tags.Count - 1);
							changed = true;
						}
					}
					draftBox.Value = draft;
				}
			}

			if (!disabled && suggestions.Length > 0 && tags.Count < maxTags)
			{
				using (ui.Row("__sugs").Wrap().Gap(4f).Align(EgoAlign.Center))
				{
					ui.Label("__sl", "推荐:").FontSize(11f).Color(t.GetColor("--muted", EgoColor.FromHex("#94A3B8"))).NoWrap();
					for (var i = 0; i < suggestions.Length; i++)
					{
						var s = suggestions[i];
						if (tags.Contains(s, StringComparer.OrdinalIgnoreCase)) continue;
						using (ui.Key(i))
						{
							var res = EgoChip.Render(ui, "__sg", $"+ {s}", EgoStatusIntent.Neutral, selected: false, removable: false, size: EgoSize.Xs);
							if (res.Clicked)
							{
								changed |= TryAddTag(tags, s, maxTags);
								ui.RequestDirty();
							}
						}
					}
				}
			}
		}

		if (changed) ui.RequestDirty();
		return changed;
	}

	private static bool TryAddTag(List<string> tags, string raw, int maxTags)
	{
		var clean = raw.Trim();
		if (clean.Length == 0 || tags.Count >= maxTags) return false;
		if (tags.Contains(clean, StringComparer.OrdinalIgnoreCase)) return false;
		tags.Add(clean);
		return true;
	}
}

// =============================================================================
// 6. EgoToggleCard (Rich Animated Selectable Option Card)
// =============================================================================

public static class EgoToggleCard
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<char> title,
		ReadOnlySpan<char> description,
		bool selected,
		ReadOnlySpan<char> badge = default,
		ulong iconTexId = 0UL,
		EgoColor? accentOverride = null,
		bool disabled = false)
	{
		var t = ui.Theme;
		var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var bg = selected ? accent.WithAlpha(0.14f) : t.GetColor("--surface-secondary", EgoColor.FromHex("#161F31"));
		var hoverBg = selected ? accent.WithAlpha(0.19f) : t.GetColor("--surface-tertiary", EgoColor.FromHex("#1F2C45"));
		var borderCol = selected ? accent : t.GetColor("--border", EgoColor.FromHex("#314263"));
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		using var card = ui.Row(id)
			.WidthPct(100f)
			.Pad(11f, 13f)
			.Gap(10f)
			.Align(EgoAlign.Center)
			.Bg(bg)
			.HoverBg(hoverBg)
			.Border(selected ? 1.8f : 1.1f, borderCol)
			.HoverBorder(selected ? accent : t.GetColor("--border-hover", EgoColor.FromHex("#5372A6")))
			.Radius(t.GetNumber("--radius-md", 10f))
			.ActiveScale(0.985f)
			.Transition(0.16f, EgoEase.OutCubic)
			.Selected(selected)
			.Interactive()
			.Disabled(disabled);

		var checkAnim = ui.UseTween(selected ? 1f : 0f, 0.20f, selected ? EgoEase.OutBack : EgoEase.OutCubic);

		if (iconTexId != 0UL)
			ui.Image("__ico", iconTexId).Size(22f, 22f).Tint(selected ? accent : muted);

		using (ui.Column("__txt").Grow(1f).Gap(2f))
		{
			using (ui.Row("__tr").Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("__ttl", title).FontSize(13.8f).Bold().Color(selected ? accent : fg);
				if (!badge.IsEmpty)
					EgoBadge.Text(ui, "__bdg", badge, selected ? EgoStatusIntent.Info : EgoStatusIntent.Neutral, size: EgoSize.Xs);
			}
			if (!description.IsEmpty)
				ui.Label("__dsc", description).FontSize(11.8f).Color(muted);
		}

		using (ui.Div("__chk")
			.Size(20f, 20f)
			.Radius(10f)
			.Justify(EgoJustify.Center)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.Lerp(t.GetColor("--field", EgoColor.FromHex("#0F172A")), accent, Math.Clamp(checkAnim, 0f, 1f)))
			.Border(1.5f, EgoColor.Lerp(borderCol, accent, Math.Clamp(checkAnim, 0f, 1f)))
			.Scale(0.9f + 0.1f * checkAnim))
		{
			if (checkAnim > 0.15f)
				ui.Label("__ck", "✓").FontSize(11.5f).Bold().Color(EgoColor.White).Opacity(Math.Clamp(checkAnim, 0f, 1f));
		}

		return !disabled && card.Clicked();
	}
}

// =============================================================================
// 7. EgoStatCard & EgoAnimatedCounter (Rolling Tween KPI Metric Card)
// =============================================================================

public static class EgoStatCard
{
	public static void AnimatedCounter(
		EgoUi ui,
		ReadOnlySpan<char> id,
		float targetValue,
		string format = "N0",
		ReadOnlySpan<char> prefix = default,
		ReadOnlySpan<char> suffix = default,
		float duration = 0.35f,
		float fontSize = 24f,
		EgoColor? color = null)
	{
		var cur = ui.UseTween(targetValue, duration, EgoEase.OutCubic);
		var formatted = cur.ToString(format, CultureInfo.InvariantCulture);
		var display = (prefix.IsEmpty && suffix.IsEmpty)
			? formatted
			: $"{prefix}{formatted}{suffix}";
		ui.Label(id, display)
			.FontSize(fontSize)
			.Bold()
			.Color(color ?? ui.Theme.GetColor("--foreground", EgoColor.White))
			.NoWrap();
	}

	public static void Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<char> label,
		float value,
		string valueFormat = "N0",
		ReadOnlySpan<char> prefix = default,
		ReadOnlySpan<char> suffix = default,
		ReadOnlySpan<char> deltaText = default,
		EgoStatusIntent deltaIntent = EgoStatusIntent.Success,
		ReadOnlySpan<float> sparkline = default,
		EgoColor? accentOverride = null,
		float width = 0f)
	{
		var t = ui.Theme;
		var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var bg = t.GetColor("--surface-secondary", EgoColor.FromHex("#152034"));
		var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		var card = ui.Column(id)
			.Pad(12f, 14f)
			.Gap(6f)
			.Bg(bg)
			.Border(1.1f, border)
			.HoverBorder(accent.WithAlpha(0.75f))
			.Radius(t.GetNumber("--radius-md", 10f))
			.Transition(0.16f, EgoEase.OutCubic);
		if (width > 0f) card.Width(width); else card.Grow(1f);

		using (card)
		{
			using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				using (ui.Row("__hl").Gap(6f).Align(EgoAlign.Center))
				{
					using (ui.Div("__bar").Size(3.5f, 13f).Radius(2f).Bg(accent)) { }
					ui.Label("__lbl", label).FontSize(12f).Bold().Color(muted).NoWrap();
				}
				if (!deltaText.IsEmpty)
					EgoBadge.Text(ui, "__dlt", deltaText, deltaIntent, size: EgoSize.Xs);
			}

			AnimatedCounter(ui, "__num", value, valueFormat, prefix, suffix, duration: 0.36f, fontSize: 22f, color: t.GetColor("--foreground", EgoColor.White));

			if (sparkline.Length >= 2)
				EgoSparkline.Render(ui, "__spk", sparkline, width > 32f ? width - 28f : 160f, 28f, accent);
		}
	}
}

/// <summary>
/// Compact GPU line/area sparkline chart for inline KPI metric cards and telemetry monitors.
/// </summary>
public static class EgoSparkline
{
	private sealed class SparkDrawer : IEgoCustomDrawer
	{
		public float[] Samples = Array.Empty<float>();
		public int Count;
		public EgoColor Color;

		public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect bounds, float opacity, int zIndex)
		{
			if (Count < 2 || bounds.IsEmpty) return;
			var min = Samples[0];
			var max = Samples[0];
			for (var i = 1; i < Count; i++)
			{
				if (Samples[i] < min) min = Samples[i];
				if (Samples[i] > max) max = Samples[i];
			}
			var span = MathF.Max(0.0001f, max - min);
			var stepX = bounds.Width / (Count - 1);
			var lineCol = Color.WithAlpha(Color.Af * opacity);
			var fillTop = Color.WithAlpha(0.28f * opacity);
			var fillBot = Color.WithAlpha(0.02f * opacity);

			var vCount = Count * 2;
			var iCount = (Count - 1) * 6;
			var verts = new EgoDrawVertex[vCount];
			var indices = new uint[iCount];

			for (var i = 0; i < Count; i++)
			{
				var norm = (Samples[i] - min) / span;
				var x = bounds.X + i * stepX;
				var y = bounds.Bottom - 2f - norm * MathF.Max(2f, bounds.Height - 4f);
				verts[i * 2 + 0] = new EgoDrawVertex(x, y, 0f, 0f, fillTop);
				verts[i * 2 + 1] = new EgoDrawVertex(x, bounds.Bottom, 0f, 1f, fillBot);
				if (i > 0)
				{
					var px = bounds.X + (i - 1) * stepX;
					var pNorm = (Samples[i - 1] - min) / span;
					var py = bounds.Bottom - 2f - pNorm * MathF.Max(2f, bounds.Height - 4f);
					buffer.AddLine(new EgoVec2(px, py), new EgoVec2(x, y), 1.6f, lineCol, zIndex);

					var b = (uint)((i - 1) * 2);
					var o = (i - 1) * 6;
					indices[o + 0] = b;
					indices[o + 1] = b + 2;
					indices[o + 2] = b + 3;
					indices[o + 3] = b;
					indices[o + 4] = b + 3;
					indices[o + 5] = b + 1;
				}
			}
			buffer.AddColoredMesh(verts, indices, bounds, zIndex);
		}
	}

	public static void Render(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<float> samples, float width, float height, EgoColor? color = null)
	{
		if (samples.Length < 2) return;
		var box = ui.UseManagedState<SparkDrawer?>(null);
		box.Value ??= new SparkDrawer();
		var d = box.Value;
		if (d.Samples.Length < samples.Length)
			d.Samples = new float[samples.Length];
		samples.CopyTo(d.Samples);
		d.Count = samples.Length;
		d.Color = color ?? ui.Theme.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		ui.CustomDraw(id, d).Size(width, height);
	}
}

// =============================================================================
// 8. EgoCarousel (Smooth Tween-Sliding Carousel with Animated Indicator Pills)
// =============================================================================

public static class EgoCarousel
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		int slideCount,
		ref int activeSlide,
		float width,
		float height,
		Action<EgoUi, int, float, float> renderSlide,
		float autoPlaySeconds = 0f)
	{
		if (slideCount <= 0) return false;
		activeSlide = ((activeSlide % slideCount) + slideCount) % slideCount;
		var changed = false;

		var t = ui.Theme;
		var accent = t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
		var bg = t.GetColor("--surface", EgoColor.FromHex("#101726"));

		using (var root = ui.Column(id).Width(width).Gap(8f))
		{
			var autoTimer = ui.UseState(0f);
			var slideOffset = ui.UseTween((float)activeSlide, 0.32f, EgoEase.OutExpo);

			using (var viewport = ui.Div("__vp")
				.Size(width, height)
				.Bg(bg)
				.Border(1.1f, border)
				.Radius(t.GetNumber("--radius-md", 10f))
				.Overflow(EgoOverflow.Hidden)
				.CapturePointer())
			{
				var hovered = viewport.ContainsPointer();
				if (autoPlaySeconds > 0.2f && slideCount > 1 && !hovered)
				{
					ui.RequestActiveAnimation();
					autoTimer.Ref += ui.Input.DeltaTime;
					if (autoTimer.Ref >= autoPlaySeconds)
					{
						autoTimer.Ref = 0f;
						activeSlide = (activeSlide + 1) % slideCount;
						changed = true;
					}
				}

				// Render only slides currently intersecting the tweened window
				var firstVisible = Math.Max(0, (int)MathF.Floor(slideOffset) - 1);
				var lastVisible = Math.Min(slideCount - 1, (int)MathF.Ceiling(slideOffset) + 1);
				for (var i = firstVisible; i <= lastVisible; i++)
				{
					var x = (i - slideOffset) * width;
					using (ui.Key(i))
					using (ui.Div("__sl")
						.Position(EgoPosition.Absolute)
						.Inset(0f, x)
						.Size(width, height))
					{
						renderSlide(ui, i, width, height);
					}
				}

				// Overlay Prev / Next controls
				if (slideCount > 1)
				{
					using (var prevBtn = ui.Row("__prev")
						.Position(EgoPosition.Absolute)
						.Inset((height - 30f) * 0.5f, 8f)
						.Size(30f, 30f)
						.Radius(15f)
						.Justify(EgoJustify.Center)
						.Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(10, 15, 28, 175))
						.HoverBg(accent.WithAlpha(0.85f))
						.Border(1f, border)
						.ActiveScale(0.92f)
						.Transition(0.14f, EgoEase.OutCubic)
						.ZIndex(10)
						.Interactive())
					{
						ui.Label("__pl", "‹").FontSize(18f).Bold().Color(EgoColor.White);
						if (prevBtn.Clicked())
						{
							activeSlide = (activeSlide - 1 + slideCount) % slideCount;
							autoTimer.Ref = 0f;
							changed = true;
						}
					}

					using (var nextBtn = ui.Row("__next")
						.Position(EgoPosition.Absolute)
						.Inset((height - 30f) * 0.5f, width - 38f)
						.Size(30f, 30f)
						.Radius(15f)
						.Justify(EgoJustify.Center)
						.Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(10, 15, 28, 175))
						.HoverBg(accent.WithAlpha(0.85f))
						.Border(1f, border)
						.ActiveScale(0.92f)
						.Transition(0.14f, EgoEase.OutCubic)
						.ZIndex(10)
						.Interactive())
					{
						ui.Label("__nl", "›").FontSize(18f).Bold().Color(EgoColor.White);
						if (nextBtn.Clicked())
						{
							activeSlide = (activeSlide + 1) % slideCount;
							autoTimer.Ref = 0f;
							changed = true;
						}
					}
				}
			}

			// Animated expanding pill dots
			if (slideCount > 1)
			{
				using (ui.Row("__dots").Width(width).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f))
				{
					for (var i = 0; i < slideCount; i++)
					{
						var isCur = i == activeSlide;
						using (ui.Key(i))
						{
							var dotW = ui.UseTween(isCur ? 22f : 7f, 0.22f, EgoEase.OutCubic);
							var dotCol = ui.UseTween(isCur ? accent : border, 0.18f, EgoEase.OutCubic);
							using var dot = ui.Div("__d").Size(dotW, 7f).Radius(3.5f).Bg(dotCol).Interactive();
							if (dot.Clicked() && i != activeSlide)
							{
								activeSlide = i;
								autoTimer.Ref = 0f;
								changed = true;
							}
						}
					}
				}
			}
		}

		if (changed) ui.RequestDirty();
		return changed;
	}
}

// =============================================================================
// 9. EgoRadialKnob (GPU Colored-Mesh Rotary Dial Knob)
// =============================================================================

public static class EgoRadialKnob
{
	private struct DragState
	{
		public bool Dragging;
		public float StartY;
		public float StartNorm;
	}

	private sealed class KnobDrawer : IEgoCustomDrawer
	{
		public float Norm;
		public EgoColor TrackColor;
		public EgoColor FillColor;
		public EgoColor BodyColor;
		public EgoColor NeedleColor;

		public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect bounds, float opacity, int zIndex)
		{
			var cx = bounds.Center.X;
			var cy = bounds.Center.Y;
			var radius = MathF.Min(bounds.Width, bounds.Height) * 0.46f;
			if (radius < 6f) return;

			const float startAngle = MathF.PI * 0.75f; // 135 deg (bottom-left)
			const float sweep = MathF.PI * 1.50f;      // 270 deg clockwise
			const int segs = 28;

			EmitArcRing(buffer, cx, cy, radius * 0.78f, radius, startAngle, sweep, segs, TrackColor.WithAlpha(TrackColor.Af * opacity), bounds, zIndex);
			if (Norm > 0.002f)
				EmitArcRing(buffer, cx, cy, radius * 0.78f, radius, startAngle, sweep * Math.Clamp(Norm, 0f, 1f), Math.Max(4, (int)(segs * Norm)), FillColor.WithAlpha(FillColor.Af * opacity), bounds, zIndex);

			// Inner dial cap
			EmitDisc(buffer, cx, cy, radius * 0.66f, 20, BodyColor.WithAlpha(BodyColor.Af * opacity), bounds, zIndex);

			// Needle line
			var angle = startAngle + sweep * Math.Clamp(Norm, 0f, 1f);
			var n0 = new EgoVec2(cx + MathF.Cos(angle) * (radius * 0.22f), cy + MathF.Sin(angle) * (radius * 0.22f));
			var n1 = new EgoVec2(cx + MathF.Cos(angle) * (radius * 0.60f), cy + MathF.Sin(angle) * (radius * 0.60f));
			buffer.AddLine(n0, n1, MathF.Max(2f, radius * 0.11f), NeedleColor.WithAlpha(NeedleColor.Af * opacity), zIndex);
		}

		private static void EmitArcRing(EgoDrawBuffer buf, float cx, float cy, float rIn, float rOut, float a0, float sweep, int segs, EgoColor col, EgoRect bounds, int zIndex)
		{
			if (segs < 1 || col.A == 0) return;
			var vCount = (segs + 1) * 2;
			var iCount = segs * 6;
			Span<EgoDrawVertex> verts = stackalloc EgoDrawVertex[vCount];
			Span<uint> indices = stackalloc uint[iCount];

			for (var i = 0; i <= segs; i++)
			{
				var a = a0 + sweep * (i / (float)segs);
				var cos = MathF.Cos(a);
				var sin = MathF.Sin(a);
				verts[i * 2 + 0] = new EgoDrawVertex(cx + cos * rIn, cy + sin * rIn, 0f, 0f, col);
				verts[i * 2 + 1] = new EgoDrawVertex(cx + cos * rOut, cy + sin * rOut, 1f, 0f, col);
			}
			for (var i = 0; i < segs; i++)
			{
				var b = (uint)(i * 2);
				indices[i * 6 + 0] = b;
				indices[i * 6 + 1] = b + 1;
				indices[i * 6 + 2] = b + 3;
				indices[i * 6 + 3] = b;
				indices[i * 6 + 4] = b + 3;
				indices[i * 6 + 5] = b + 2;
			}
			buf.AddColoredMesh(verts, indices, bounds, zIndex);
		}

		private static void EmitDisc(EgoDrawBuffer buf, float cx, float cy, float r, int segs, EgoColor col, EgoRect bounds, int zIndex)
		{
			if (col.A == 0) return;
			Span<EgoDrawVertex> verts = stackalloc EgoDrawVertex[segs + 1];
			Span<uint> indices = stackalloc uint[segs * 3];
			verts[0] = new EgoDrawVertex(cx, cy, 0.5f, 0.5f, col);
			for (var i = 0; i < segs; i++)
			{
				var a = (i / (float)segs) * MathF.Tau;
				verts[i + 1] = new EgoDrawVertex(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r, 0f, 0f, col);
				indices[i * 3 + 0] = 0;
				indices[i * 3 + 1] = (uint)(i + 1);
				indices[i * 3 + 2] = (uint)(i + 1 == segs ? 1 : i + 2);
			}
			buf.AddColoredMesh(verts, indices, bounds, zIndex);
		}
	}

	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<char> label,
		ref float value,
		float min = 0f,
		float max = 100f,
		float defaultValue = 50f,
		float diameter = 54f,
		ReadOnlySpan<char> suffix = default,
		EgoColor? accentOverride = null)
	{
		var changed = false;
		var span = MathF.Max(0.0001f, max - min);
		value = Math.Clamp(value, min, max);
		var norm = (value - min) / span;

		var t = ui.Theme;
		var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var trackCol = t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));
		var bodyCol = t.GetColor("--surface-secondary", EgoColor.FromHex("#141E30"));
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		using (ui.Column(id).Align(EgoAlign.Center).Gap(4f))
		{
			var drag = ui.UseState(default(DragState));
			var drawerBox = ui.UseManagedState<KnobDrawer?>(null);
			drawerBox.Value ??= new KnobDrawer();
			var smoothNorm = ui.UseTween(norm, 0.10f, EgoEase.OutCubic);

			var drawer = drawerBox.Value;
			drawer.Norm = smoothNorm;
			drawer.TrackColor = trackCol;
			drawer.FillColor = accent;
			drawer.BodyColor = bodyCol;
			drawer.NeedleColor = fg;

			var hit = ui.CustomDraw("__dial", drawer).Size(diameter, diameter).Interactive();
			var res = hit.Result();

			if (res.Hovered && ui.Input.DoubleClicked)
			{
				value = Math.Clamp(defaultValue, min, max);
				changed = true;
			}
			else if (res.Hovered && ui.Input.PointerPressed)
			{
				drag.Ref.Dragging = true;
				drag.Ref.StartY = ui.Input.PointerPos.Y;
				drag.Ref.StartNorm = norm;
			}

			if (drag.Ref.Dragging)
			{
				if (ui.Input.PointerDown)
				{
					var sensitivity = ui.Input.Modifiers.HasFlag(EgoKeyModifiers.Shift) ? 480f : 150f;
					var dy = drag.Ref.StartY - ui.Input.PointerPos.Y;
					var nextNorm = Math.Clamp(drag.Ref.StartNorm + dy / sensitivity, 0f, 1f);
					var nextVal = min + nextNorm * span;
					if (MathF.Abs(nextVal - value) > 0.0005f)
					{
						value = nextVal;
						changed = true;
					}
				}
				else
				{
					drag.Ref.Dragging = false;
				}
			}

			var valText = suffix.IsEmpty
				? value.ToString("0.#", CultureInfo.InvariantCulture)
				: $"{value.ToString("0.#", CultureInfo.InvariantCulture)}{suffix}";
			ui.Label("__v", valText).FontSize(11.5f).Bold().Color(drag.Ref.Dragging ? accent : fg).NoWrap();

			if (!label.IsEmpty)
				ui.Label("__l", label).FontSize(11f).Color(muted).NoWrap();
		}

		if (changed) ui.RequestDirty();
		return changed;
	}
}

// =============================================================================
// 10. EgoFileDropZone (Modern Upload / Asset Picker Drop Area)
// =============================================================================

public static class EgoFileDropZone
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<char> title,
		ReadOnlySpan<char> subtitle = default,
		ReadOnlySpan<string> acceptedExtensions = default,
		float height = 112f,
		EgoColor? accentOverride = null)
	{
		var t = ui.Theme;
		var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var bg = t.GetColor("--field", EgoColor.FromHex("#0F172A"));
		var hoverBg = accent.WithAlpha(0.10f);
		var border = t.GetColor("--border", EgoColor.FromHex("#334155"));
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		using var zone = ui.Column(id)
			.WidthPct(100f)
			.MinHeight(height)
			.Pad(14f)
			.Gap(6f)
			.Justify(EgoJustify.Center)
			.Align(EgoAlign.Center)
			.Bg(bg)
			.HoverBg(hoverBg)
			.Border(1.5f, border)
			.HoverBorder(accent)
			.Radius(t.GetNumber("--radius-md", 10f))
			.ActiveScale(0.99f)
			.Transition(0.16f, EgoEase.OutCubic)
			.Interactive();

		ui.Label("__up", "⬆").FontSize(20f).Bold().Color(zone.Hovered() ? accent : muted);
		ui.Label("__ttl", title).FontSize(13.5f).Bold().Color(fg);
		if (!subtitle.IsEmpty)
			ui.Label("__sub", subtitle).FontSize(11.5f).Color(muted);

		if (acceptedExtensions.Length > 0)
		{
			using (ui.Row("__exts").Wrap().Gap(4f).Justify(EgoJustify.Center))
			{
				for (var i = 0; i < acceptedExtensions.Length; i++)
				{
					using (ui.Key(i))
						EgoBadge.Text(ui, "__ext", acceptedExtensions[i], EgoStatusIntent.Neutral, size: EgoSize.Xs);
				}
			}
		}

		return zone.Clicked();
	}
}

// =============================================================================
// 11. EgoCollapsibleSideNav (Tween-Expanding / Collapsing Navigation Rail)
// =============================================================================

public readonly record struct EgoNavRailItem(string Key, string Label, string Glyph, int BadgeCount = 0);

public static class EgoCollapsibleSideNav
{
	public static bool Render(
		EgoUi ui,
		ReadOnlySpan<char> id,
		ReadOnlySpan<EgoNavRailItem> items,
		ref int selectedIndex,
		ref bool isExpanded,
		float height,
		float collapsedWidth = 58f,
		float expandedWidth = 204f)
	{
		var changed = false;
		var t = ui.Theme;
		var accent = t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
		var bg = t.GetColor("--surface", EgoColor.FromHex("#111827"));
		var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
		var fg = t.GetColor("--foreground", EgoColor.White);
		var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

		var expandT = ui.UseTween(isExpanded ? 1f : 0f, 0.24f, EgoEase.OutExpo);
		var curW = collapsedWidth + (expandedWidth - collapsedWidth) * expandT;

		using (ui.Column(id)
			.Size(curW, height)
			.Pad(8f)
			.Gap(5f)
			.Bg(bg)
			.Border(1.1f, border)
			.Radius(t.GetNumber("--radius-md", 10f))
			.Overflow(EgoOverflow.Hidden))
		{
			// Collapse toggle header
			using (var tog = ui.Row("__tog")
				.WidthPct(100f)
				.Height(32f)
				.Pad(0f, 8f)
				.Justify(expandT > 0.35f ? EgoJustify.SpaceBetween : EgoJustify.Center)
				.Align(EgoAlign.Center)
				.HoverBg(t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
				.Radius(6f)
				.Transition(0.14f, EgoEase.OutCubic)
				.Interactive())
			{
				if (expandT > 0.35f)
					ui.Label("__nt", "导航").FontSize(12f).Bold().Color(muted).Opacity(Math.Clamp((expandT - 0.35f) / 0.65f, 0f, 1f)).NoWrap();
				ui.Label("__tg", isExpanded ? "◧" : "☰").FontSize(14f).Bold().Color(accent).NoWrap();
				if (tog.Clicked())
				{
					isExpanded = !isExpanded;
					ui.RequestDirty();
				}
			}

			EgoSeparator.Horizontal(ui, marginVertical: 2f);

			for (var i = 0; i < items.Length; i++)
			{
				ref readonly var item = ref items[i];
				var active = i == selectedIndex;

				using (ui.Key(item.Key))
				using (var btn = ui.Row("__it")
					.WidthPct(100f)
					.Height(36f)
					.Pad(0f, 9f)
					.Gap(10f)
					.Justify(expandT > 0.3f ? EgoJustify.Start : EgoJustify.Center)
					.Align(EgoAlign.Center)
					.Bg(active ? accent.WithAlpha(0.18f) : EgoColor.Transparent)
					.HoverBg(active ? accent.WithAlpha(0.22f) : t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
					.Border(active ? 1.1f : 0f, active ? accent.WithAlpha(0.65f) : EgoColor.Transparent)
					.Radius(7f)
					.ActiveScale(0.97f)
					.Transition(0.14f, EgoEase.OutCubic)
					.Interactive())
				{
					ui.Label("__gl", item.Glyph).FontSize(15f).Bold().Color(active ? accent : muted).NoWrap();
					if (expandT > 0.28f)
					{
						var labelAlpha = Math.Clamp((expandT - 0.28f) / 0.72f, 0f, 1f);
						ui.Label("__lb", item.Label).Grow(1f).FontSize(12.8f).Bold(active)
							.Color(active ? fg : muted).Opacity(labelAlpha).Ellipsis();
						if (item.BadgeCount > 0 && labelAlpha > 0.5f)
							EgoBadge.Count(ui, "__bdg", item.BadgeCount, intent: active ? EgoStatusIntent.Info : EgoStatusIntent.Neutral);
					}

					if (btn.Clicked() && selectedIndex != i)
					{
						selectedIndex = i;
						changed = true;
						ui.RequestDirty();
					}
				}
			}
		}

		return changed;
	}
}
