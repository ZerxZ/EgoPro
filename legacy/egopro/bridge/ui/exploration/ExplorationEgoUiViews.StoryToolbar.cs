using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public static partial class ExplorationEgoUiViews
{
	private enum StoryTool { History, QuickSave, Save, Auto, Skip, Hide, DismissCg, Exit }
	private readonly record struct StoryButton(StoryTool Id, string Label, bool Active, float Width);

	private static bool RenderStoryToolbar(EgoUi ui, ExplorationEgoUiState state, ExplorationUiSnapshot snap,
		EgoRect area, bool inputBlocked, bool hasCg, in Callbacks cb, out float bottom)
	{
		float scale = StoryScale(ui, area);
		float gap = 8f * scale;
		float font = scale > 1f ? 16f * scale : 13f;
		float buttonHeight = scale > 1f ? 58f * scale : 42f;
		var buttons = new List<StoryButton>(8);
		void Add(StoryTool tool, string key, float minimum, bool active = false)
		{
			string text = ViewText.Get(key);
			float measured = ui.MeasureText(text.AsSpan(), font, bold: true).X;
			float width = MathF.Max(minimum * scale, measured + (scale > 1f ? 16f * scale : 26f));
			buttons.Add(new(tool, text, active, MathF.Min(area.Width, MathF.Ceiling(width))));
		}

		const string stem = "ui.exploration.exploration_ego_ui.blue_archive_story_stage";
		var dialogue = state.VnDialogue;
		Add(StoryTool.History, stem + ".false", 82f);
		if (state.VnTheaterActive)
		{
			if (!hasCg) Add(StoryTool.QuickSave, "vn.quick_save", 76f);
			Add(StoryTool.Save, "vn.save_slots", 80f);
		}
		Add(StoryTool.Auto, stem + ".2", 70f, dialogue.AutoMode);
		if (state.VnTheaterActive)
		{
			Add(StoryTool.Skip, stem, 66f, dialogue.SkipMode);
			Add(StoryTool.Hide, stem + ".false.2", 64f);
		}
		if (hasCg) Add(StoryTool.DismissCg, stem + ".true", 78f, true);
		Add(StoryTool.Exit, stem + ".exit_lbl", 68f);

		// 依据实际翻译和安全区宽度确定行数。回顾始终在首位，退出始终在末位。
		StoryTool? pressed = null;
		float y = area.Y + 2f * scale;
		bool captionPending = hasCg && !string.IsNullOrWhiteSpace(snap.ActiveCgTitle);
		for (int first = 0; first < buttons.Count;)
		{
			int end = first + 1;
			float width = buttons[first].Width;
			while (end < buttons.Count && width + gap + buttons[end].Width <= area.Width)
				width += gap + buttons[end++].Width;
			float free = MathF.Max(0f, area.Width - width);
			bool fill = scale > 1f && buttons.Count >= 6;
			float extra = fill ? free / (end - first) : 0f;
			float x = area.X;
			for (int i = first; i < end; i++)
			{
				if (!fill && i == first + 1)
				{
					if (captionPending && free >= 130f * scale)
					{
						DrawStoryCgTitle(ui, new(x, y, free - gap, buttonHeight), snap.ActiveCgTitle, font);
						captionPending = false;
					}
					x += free;
				}
				var button = buttons[i];
				var rect = new EgoRect(x, y, button.Width + extra, buttonHeight);
				if (DrawBaStorySlantedPill(ui, rect, button.Label, button.Active, inputBlocked, 60, font))
					pressed = button.Id;
				x = rect.Right + gap;
			}
			first = end;
			y += buttonHeight + gap;
		}
		if (captionPending)
		{
			float height = buttonHeight * 0.72f;
			DrawStoryCgTitle(ui, new(area.X, y, area.Width, height), snap.ActiveCgTitle, font);
			y += height + gap;
		}
		bottom = y + 6f;
		if (pressed is not { } action) return false;
		HandleStoryTool(action, state, hasCg, in cb);
		return true;
	}

	private static void HandleStoryTool(StoryTool action, ExplorationEgoUiState state, bool hasCg, in Callbacks cb)
	{
		var dialogue = state.VnDialogue;
		switch (action)
		{
			case StoryTool.History: dialogue.BacklogOpen = true; break;
			case StoryTool.QuickSave: cb.QuickAutoSaveWorld(); break;
			case StoryTool.Save: cb.SaveProgress(); break;
			case StoryTool.Auto:
				dialogue.AutoMode = !dialogue.AutoMode;
				if (dialogue.AutoMode) dialogue.SkipMode = false;
				break;
			case StoryTool.Skip:
				dialogue.SkipMode = !dialogue.SkipMode;
				if (dialogue.SkipMode) dialogue.AutoMode = false;
				break;
			case StoryTool.Hide: dialogue.UiHidden = true; break;
			case StoryTool.DismissCg: cb.DismissActiveEventCg?.Invoke(); break;
			case StoryTool.Exit:
				if (hasCg) cb.DismissActiveEventCg?.Invoke();
				if (state.VnTheaterActive) cb.ToggleVnTheater();
				else
				{
					state.ClearPendingGalKojoBeats();
					state.GalDialogueVisible = false;
				}
				break;
		}
	}

	private static void DrawStoryCgTitle(EgoUi ui, EgoRect rect, string? title, float font)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect, Rect = rect, FillColor = MainLobbyViews.Navy.WithAlpha(0.9f),
			BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.72f), BorderWidth = 1f,
			Radius = EgoCornerRadii.All(9f), ZIndex = 60,
		});
		ui.DrawBuffer.AddText(new EgoRect(rect.X + 10f, rect.Y, rect.Width - 20f, rect.Height),
			ui.TextArena.Alloc($"✦ CG · {title}"), font, EgoOrbitalPalette.ChampagneGold,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 61);
	}

	private static bool DrawBaStorySlantedPill(
		EgoUi ui,
		EgoRect rect,
		string label,
		bool activeGold,
		bool inputBlocked,
		int zIndex,
		float font = 0f)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		EgoColor bgTop = activeGold
			? MainLobbyViews.Highlight
			: (hov ? MainLobbyViews.HoverIce : EgoProThemes.Current.BgSubmenuRow);
		EgoColor bgBot = activeGold
			? EgoColor.Lerp(MainLobbyViews.Highlight, CyberTokens.Gold, 0.2f)
			: (hov ? MainLobbyViews.HoverIce : EgoProThemes.Current.BgModalTop);
		EgoColor brd = activeGold
			? EgoColor.FromHex("#FFF29C")
			: (hov ? MainLobbyViews.Sky : EgoProThemes.Current.SilverBorderDim);
		EgoColor fg = activeGold ? MainLobbyViews.Navy : MainLobbyViews.Ink;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = bgTop,
			GradientEndColor = bgBot,
			GradientAngleDeg = 90f,
			BorderColor = brd,
			BorderWidth = hov || activeGold ? 1.3f : 1.0f,
			Chamfer = new EgoCornerRadii(10f, 0f, 10f, 0f),
			Radius = new EgoCornerRadii(0f, 5f, 0f, 5f),
			Shadow = new EgoShadow(0f, 3f, 8f, 0f, EgoColor.FromRgba(8, 16, 32, 86)),
			ZIndex = zIndex,
		});

		float fz = font > 0f ? font : rect.Height >= 34f ? 13.0f : 11.6f;
		float txtH = MathF.Max(fz + 2f, ui.MeasureText(label.AsSpan(), fz, bold: true).Y);
		ui.DrawBuffer.AddText(
			new EgoRect(rect.X + 4f, rect.Center.Y - txtH * 0.5f, rect.Width - 8f, txtH + 2f),
			ui.TextArena.Alloc(label), fz, fg, bold: true, textAlign: EgoAlign.Center,
			textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zIndex + 1);

		return hov && ui.TryConsumePointerRelease();
	}
}
