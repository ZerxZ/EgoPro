using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public static partial class ExplorationEgoUiViews
{
	private readonly record struct StoryReadingLayout(
		float Scale, bool Compact, float NameFont, float BodyFont, float ColumnWidth, float Height);

	// 横屏沿用原稿比例。竖屏 expand 增加了逻辑高度，补偿文字和触点即可，保留原始场景缩放。
	private static float StoryScale(EgoUi ui, EgoRect area) =>
		EgoDialogueTheme.ReadingScale(ui.Input.ViewportSize, area.Width, 580f, 2.4f);

	private static StoryReadingLayout MeasureStoryReading(EgoUi ui, EgoRect area, bool compact, EgoDialogueLine? line)
	{
		float scale = StoryScale(ui, area);
		float column = scale > 1f ? area.Width * 0.93f : MathF.Min(1160f, area.Width * (compact ? 0.90f : 0.80f));
		float name = (compact ? 20f : 25f) * scale;
		float body = (compact ? 16f : 20f) * scale;
		float textLine = ui.MeasureText("正文".AsSpan(), body).Y;
		float nameLine = ui.MeasureText("角色".AsSpan(), name, bold: true).Y;
		float textHeight = textLine * 3.6f;
		if (scale > 1f && line != null)
		{
			// 从完整台词预留高度，逐字出现时不挤动选项和立绘。
			float measured = ui.MeasureText(line.PlainText.AsSpan(), body, maxWidth: column - 24f * scale).Y;
			if (!string.IsNullOrEmpty(line.ThoughtText)) measured += textLine;
			textHeight = Math.Clamp(measured + 0.35f * textLine, 2.6f * textLine, 5.6f * textLine);
		}
		float desired = MathF.Max((compact ? 158f : 204f) * scale, nameLine + textHeight + (compact ? 38f : 56f) * scale);
		float height = ui.Input.SafeArea.Bottom + MathF.Min(area.Height * 0.49f, desired);
		return new(scale, compact, name, body, column, height);
	}

	private static void RenderBlueArchiveStoryDialogue(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		float vpW,
		float vpH,
		StoryReadingLayout layout,
		float toolbarBottom,
		bool inputBlocked,
		bool hasActiveChoices)
	{
		EgoDialogueLine? line = state.VnDialogue.CurrentLine;
		if (line is null)
			return;

		const int z = 30;
		float unit = layout.Scale;
		bool compactStage = layout.Compact;
		float fadeTopH = (compactStage ? 64f : 96f) * unit;
		float scrimTopY = MathF.Round(vpH - layout.Height);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, scrimTopY - fadeTopH, vpW, fadeTopH),
			FillColor = MainLobbyViews.Navy.WithAlpha(0f),
			GradientEndColor = MainLobbyViews.Navy.WithAlpha(0.74f),
			GradientAngleDeg = 90f,
			ZIndex = z,
		});
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, scrimTopY, vpW, vpH - scrimTopY + 1f),
			FillColor = MainLobbyViews.Navy.WithAlpha(0.74f),
			GradientEndColor = MainLobbyViews.Navy,
			GradientAngleDeg = 90f,
			ZIndex = z,
		});

		float colW = layout.ColumnWidth;
		float colX = area.Center.X - colW * 0.5f;
		float nameY = scrimTopY + (compactStage ? 10f : 18f) * unit;

		// Resolve Speaker Name + Sky-Blue Affiliation/Role Subtitle (e.g. "星辉导师 · 艾莉亚" -> "艾莉亚" + "星辉导师")
		string rawSpk = line.Character ?? "";
		string displayName = rawSpk;
		string affiliation = line.CharacterTitle ?? "";
		if (string.IsNullOrWhiteSpace(affiliation))
		{
			int dotIdx = rawSpk.IndexOf('·');
			if (dotIdx > 0 && dotIdx < rawSpk.Length - 1)
			{
				string leftPart = rawSpk[..dotIdx].Trim();
				string rightPart = rawSpk[(dotIdx + 1)..].Trim();
				// If left looks like district/role and right is character name (e.g. "星辉导师 · 艾莉亚"), put name first!
				displayName = rightPart;
				affiliation = leftPart;
			}
			else if (snap.FocusedTarget is { } ft &&
					 (string.Equals(ft.ShortName, rawSpk, StringComparison.Ordinal) || string.Equals(ft.Name, rawSpk, StringComparison.Ordinal)))
			{
				displayName = ft.ShortName;
				affiliation = string.IsNullOrWhiteSpace(ft.Title) ? snap.DistrictName : ft.Title;
			}
		}

		float nameFz = layout.NameFont;
		float affFz = (compactStage ? 12.2f : 15f) * unit;
		float bodyFz = layout.BodyFont;

		float nameH = MathF.Max(nameFz + 4f, ui.MeasureText((string.IsNullOrEmpty(displayName) ? "旁白" : displayName).AsSpan(), nameFz, bold: true).Y);
		if (!string.IsNullOrWhiteSpace(displayName))
		{
			float nameW = MathF.Min(colW * 0.55f, ui.MeasureText(displayName.AsSpan(), nameFz, bold: true).X + 8f);
			// Crisp soft drop shadow under white speaker name
			ui.DrawBuffer.AddText(
				new EgoRect(colX + 1.5f, nameY + 1.5f, nameW, nameH + 4f),
				ui.TextArena.Alloc(displayName), nameFz, EgoColor.FromRgba(0, 0, 0, 150),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
			ui.DrawBuffer.AddText(
				new EgoRect(colX, nameY, nameW, nameH + 4f),
				ui.TextArena.Alloc(displayName), nameFz, EgoColor.White,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

			if (!string.IsNullOrWhiteSpace(affiliation))
			{
				float affH = MathF.Max(affFz + 2f, ui.MeasureText(affiliation.AsSpan(), affFz, bold: true).Y);
				float affX = colX + nameW + 10f * unit;
				float affY = nameY + nameH - affH - 1f;
				EgoColor skyCyan = MainLobbyViews.Sky;
				ui.DrawBuffer.AddText(
					new EgoRect(affX + 1f, affY + 1f, MathF.Max(40f, colX + colW - affX), affH + 4f),
					ui.TextArena.Alloc(affiliation), affFz, EgoColor.FromRgba(0, 0, 0, 140),
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
				ui.DrawBuffer.AddText(
					new EgoRect(affX, affY, MathF.Max(40f, colX + colW - affX), affH + 4f),
					ui.TextArena.Alloc(affiliation), affFz, skyCyan,
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
			}
		}

		float ruleY = nameY + nameH + (compactStage ? 6f : 10f) * unit;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(colX, ruleY, colW, unit),
			FillColor = MainLobbyViews.Sky.WithAlpha(0.68f),
			ZIndex = z + 2,
		});

		// Crisp Typewriter Body Text directly beneath the hairline divider
		string plain = line.PlainText ?? "";
		int visCount = Math.Clamp(state.VnDialogue.VisibleCharacters, 0, plain.Length);
		string shownBody = visCount < plain.Length ? plain[..visCount] : plain;
		bool hasThought = !string.IsNullOrWhiteSpace(line.ThoughtText) && !state.VnDialogue.IsTyping;

		float bodyY = ruleY + (compactStage ? 9f : 14f) * unit;
		float bodyMaxH = MathF.Max(36f, vpH - ui.Input.SafeArea.Bottom - bodyY - (compactStage ? 12f : 18f) * unit);
		float thoughtReserve = hasThought ? MathF.Max(24f, ui.MeasureText("心声".AsSpan(), bodyFz - 2.5f * unit).Y + 6f) : 0f;
		float mainBodyH = MathF.Max(26f, bodyMaxH - thoughtReserve);
		byte maxLines = (byte)Math.Clamp((int)MathF.Floor(mainBodyH / MathF.Max(bodyFz, ui.MeasureText("正文".AsSpan(), bodyFz).Y)), 1, 7);

		var bodyRect = new EgoRect(colX, bodyY, colW - 24f * unit, mainBodyH);
		ui.DrawBuffer.PushClip(new EgoRect(colX - 2f, bodyY - 2f, colW + 4f, bodyMaxH + 4f));
		ui.DrawBuffer.AddText(
			new EgoRect(bodyRect.X + 1f, bodyRect.Y + 1f, bodyRect.Width, bodyRect.Height),
			ui.TextArena.Alloc(shownBody), bodyFz, EgoColor.FromRgba(0, 0, 0, 140),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: maxLines, zIndex: z + 1);
		ui.DrawBuffer.AddText(
			bodyRect,
			ui.TextArena.Alloc(shownBody), bodyFz, EgoColor.FromHex("#F6FAFF"),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: maxLines, zIndex: z + 2);

		if (hasThought)
		{
			float thY = MathF.Min(vpH - 28f, bodyY + mainBodyH + 4f);
			ui.DrawBuffer.AddText(
				new EgoRect(colX, thY, colW - 28f, thoughtReserve - 4f),
				ui.TextArena.Alloc($"（{line.ThoughtText}）"), bodyFz - 2.5f * unit, EgoColor.FromHex("#A5D8FF"),
				bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		}
		ui.DrawBuffer.PopClip();

		if (!state.VnDialogue.IsTyping && !hasActiveChoices)
		{
			float pulse = ui.Input.ReducedMotion ? 1f : 0.55f + 0.45f * MathF.Sin(state.AmbientOrbitAngle * 5.2f);
			float bob = ui.Input.ReducedMotion ? 0f : MathF.Sin(state.AmbientOrbitAngle * 5.2f) * 2.5f;
			float triX = colX + colW - 14f * unit;
			float triY = vpH - ui.Input.SafeArea.Bottom - (compactStage ? 18f : 26f) * unit + bob;
			ui.DrawBuffer.AddText(
				new EgoRect(triX - 6f * unit, triY - 8f * unit, 20f * unit, 18f * unit),
				ui.TextArena.Alloc("▼"), 13.0f * unit, MainLobbyViews.Sky.WithAlpha(pulse),
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
		}

		// Tap anywhere on the dialogue reading zone (or open stage when no choices pending) to advance / close
		if (!inputBlocked && !hasActiveChoices)
		{
			var hitBand = new EgoRect(0f, toolbarBottom, vpW, vpH - toolbarBottom);
			if (hitBand.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
				state.VnDialogue.HandlePrimaryAdvance();
		}
	}
}
