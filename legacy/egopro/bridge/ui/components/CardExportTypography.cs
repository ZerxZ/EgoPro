using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>离屏画布的文字排版和字形测量。</summary>
public static partial class CyberProceduralCardRenderer
{
	private sealed partial class ExportCardCanvasControl
	{
		private void DrawEffectBox(Rect2 box, string body, Color border, bool isMonster, bool isLink)
		{
			DrawRect(box, new Color(0.95f, 0.925f, 0.865f, 0.95f), filled: true);
			DrawRect(box, border, filled: false, width: 3f);
			float x = box.Position.X + 16f;
			float width = box.Size.X - 32f;
			float top = box.Position.Y + 10f;
			float bottom = box.End.Y - 10f;
			if (isMonster)
			{
				// 魔法与陷阱的类别已在插画上方显示，只有怪兽在正文前列种族与类型。
				string type = CyberTokens.FormatRaceBracket(_spec.CardType, _spec.Race);
				DrawTextBox(new Rect2(x, top, width, 36f), Styled(type, EgoFontRole.Subtitle), new Color("#151924"), 24, 15);
				top += 39f;

				float ruleY = box.End.Y - 46f;
				bottom = ruleY - 6f;
				DrawLine(new Vector2(x, ruleY), new Vector2(x + width, ruleY), new Color("#514836"), 2f);
				var stats = StatSegments(in _spec, isLink);
				DrawTextBox(new Rect2(x, ruleY + 2f, width, 42f), Styled(stats.Attack, EgoFontRole.Numeric),
					new Color("#121520"), 27, 16, HorizontalAlignment.Right,
					suffix: Styled(stats.DefenseOrLink, isLink ? EgoFontRole.Rating : EgoFontRole.Numeric));
			}

			if (string.IsNullOrWhiteSpace(body))
				body = ViewText.Get("ui.components.cyber_procedural_card_renderer.draw.desc_body");
			DrawTextBox(new Rect2(x, top, width, bottom - top), Styled(body, DescriptionFace(_spec.CardType)),
				new Color("#1C2230"), 22, 14, wrap: true);
		}

		private readonly record struct ExportRun(string Text, Font Face);

		private ExportRun Styled(string text, EgoFontRole role)
		{
			Font fallback = role switch
			{
				EgoFontRole.Body or EgoFontRole.Italic => _regFont,
				EgoFontRole.Serial => _monoFont,
				_ => _boldFont,
			};
			return new ExportRun(text, _fonts.Resolve(role, text, fallback) ?? fallback);
		}

		// 以输出像素排版，独立于界面缩放。攻守与 LINK 共用一个段落，按各自字体排在同一基线上。
		private void DrawTextBox(Rect2 box, ExportRun run, Color ink, int preferred, int minimum,
			HorizontalAlignment alignment = HorizontalAlignment.Left, bool wrap = false, ExportRun? suffix = null)
		{
			if (string.IsNullOrWhiteSpace(run.Text) || box.Size.X <= 0f || box.Size.Y <= 0f)
				return;

			using var paragraph = new TextParagraph
			{
				BreakFlags = wrap ? EgoGuiLowLevelDrawer.CjkBreakFlags : TextServer.LineBreakFlag.None,
				Width = wrap ? box.Size.X : -1f,
				JustificationFlags = TextServer.JustificationFlag.None,
				TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming,
			};

			bool Fits(int size)
			{
				paragraph.Clear();
				paragraph.AddString(run.Text, run.Face, size);
				if (suffix is { } second)
				{
					paragraph.AddString("   ", _regFont, size);
					paragraph.AddString(second.Text, second.Face, size);
				}
				Vector2 measured = paragraph.GetSize();
				return measured.X <= box.Size.X && measured.Y <= box.Size.Y;
			}

			if (!Fits(preferred))
			{
				int low = minimum, high = preferred - 1;
				while (low < high)
				{
					int mid = (low + high + 1) / 2;
					if (Fits(mid)) low = mid;
					else high = mid - 1;
				}
				if (!Fits(low))
				{
					// 达到字号下限后，只显示完整行，避免切断字形或盖住下一个栏位。
					float height = 0f;
					int visible = 0;
					int lines = paragraph.GetLineCount();
					while (visible < lines)
					{
						height += paragraph.GetLineSize(visible).Y;
						if (height > box.Size.Y) break;
						visible++;
					}
					if (visible == 0) return;
					paragraph.MaxLinesVisible = visible;
					paragraph.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsisForce;
				}
			}

			paragraph.Width = box.Size.X;
			paragraph.Alignment = alignment;
			float offset = wrap ? 0f : MathF.Max(0f, (box.Size.Y - paragraph.GetSize().Y) * 0.5f);
			paragraph.Draw(GetCanvasItem(), box.Position + new Vector2(0f, MathF.Round(offset)), ink);
		}
	}
}
