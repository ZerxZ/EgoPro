#if DEBUG
using EgoGui.Core;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;
using CardSpec = EgoPro.GodotBridge.UI.CyberProceduralCardRenderer.CardRenderSpec;

namespace EgoPro.GodotBridge.UI;

public partial class EgoGuiCanvasHost
{
	private const string ChineseEffect = "① 每回合一次，选择一位搭档。对方可以将手牌中的一张卡放回卡组，然后抽一张卡。";
	private const string EnglishEffect = "2 practice partners\nOnce per turn, reveal a signal from your hand. Your partner can return it to draw a card.";
	private int _previewReady;
	private bool _exported;

	public bool preview_exported_for_test() => _exported;

	public void export_card_skin_for_test()
	{
		_exported = false;
		var art = GD.Load<Texture2D>("res://assets/backgrounds/duel_partners.png");
		var sample = new CardSpec(90000002, 0, "天台练习赛 · 双星接力", "两位搭档共同参加练习。\n① 每回合一次，选择一条航线。",
			(int)(CardType.Monster | CardType.Effect | CardType.Link), (int)CardAttribute.Wind,
			1, 4, 1500, 0, 0x145, 0, 0, 0, RegisterTexture("test_art", art), 1.5f);
		string folder = System.Environment.GetEnvironmentVariable("EGOPRO_PROJECT_DIR") ?? "";
		if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, ".ui-test"))) return;
		CyberProceduralCardRenderer.ExportForTest(this, sample, art, Path.Combine(folder, "preview.png"),
			(ok, _) => _exported = ok);
	}

	public int card_previews_ready_for_test() => _previewReady;

	public bool enlarged_effects_fit_for_test()
	{
		bool chinese = false, english = false;
		foreach (ref readonly var cmd in Ui.DrawBuffer.Commands)
		{
			if (cmd.Kind != EgoDrawCmdKind.Text || cmd.FontRole != EgoFontRole.Body) continue;
			var text = Ui.GetText(cmd.Text);
			var size = MeasureStyledText(text, cmd.FontSize, cmd.Bold, cmd.Rect.Width, cmd.FontRole);
			if (cmd.TextOverflow != EgoTextOverflow.Wrap || size.Y > cmd.Rect.Height + 1f)
				return false;
			chinese |= text.SequenceEqual(ChineseEffect);
			english |= text.SequenceEqual(EnglishEffect);
		}
		return chinese && english;
	}

	public void preview_card_skin_for_test(bool enlarged = false)
	{
		var art = GD.Load<Texture2D>("res://assets/backgrounds/duel_partners.png");
		ulong id = RegisterTexture("test_art", art);
		CardType[] types = [
			CardType.Monster | CardType.Effect,
			CardType.Monster | CardType.Link | CardType.Effect,
			CardType.Monster | CardType.Xyz | CardType.Pendulum,
			CardType.Spell | CardType.Continuous
		];
		RenderCallback = ui =>
		{
			_previewReady = 0;
			float w = enlarged
				? MathF.Min(ui.Input.ViewportSize.X / 2.2f, (ui.Input.ViewportSize.Y - 48) * CyberProceduralCardRenderer.StandardAspect)
				: MathF.Min(360, ui.Input.ViewportSize.X / 4.5f);
			float h = w / CyberProceduralCardRenderer.StandardAspect;
			using var row = ui.Row("sample").Size(ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y)
				.Align(EgoAlign.Center).Justify(EgoJustify.Center).Gap(12).Bg(MainLobbyViews.Navy);
			for (int i = 0; i < (enlarged ? 2 : types.Length); i++)
			{
				string name = i switch { 1 => "Skyline Relay", 2 => "双星轨道 · 暮色的领航员", 3 => "Harbor Signal", _ => "天台练习赛" };
				string body = i switch
				{
					1 => EnglishEffect,
					2 => "双方各抽一张卡。【怪兽效果】搭档行动后，本回合可以再选择一条航线。",
					3 => "Your first signal each turn remains active until both partners have acted.",
					_ => ChineseEffect
				};
				var sample = new CardSpec(90000001 + i, 0, name, body,
					(int)types[i], (int)CardAttribute.Wind, 1, 4, 1500, 1200, 0x145, 3, 5, 0, id, 1.5f);
				if (CardSkinPreview.TryRender(ui, this, $"test{i}", w, h, in sample)) _previewReady++;
				else CyberProceduralCardRenderer.RenderInEgoGui(ui, $"fallback{i}", w, h, in sample);
			}
			if (FontsReady()) _previewReady++;
		};
		MarkDirty();
	}

	private bool FontsReady()
	{
		var fonts = CardSkin.Fonts;
		if (fonts.Resolve(EgoFontRole.Heading, "天台练习赛", null) is null) return false;
		var runs = new HashSet<Font>();
		foreach (var role in new[] { EgoFontRole.Heading, EgoFontRole.Subtitle, EgoFontRole.Body, EgoFontRole.Italic,
			EgoFontRole.Numeric, EgoFontRole.Rating, EgoFontRole.Serial })
		{
			if (fonts.Resolve(role, "1500", null) is not { } font || !runs.Add(font)) return false;
		}
		return true;
	}
}

public static partial class CyberProceduralCardRenderer
{
	internal static void ExportForTest(EgoGuiCanvasHost host, CardSpec card, Texture2D texture, string path,
		Action<bool, string> completed) => _ = ExportCompositeAsync(host, card, texture, path, completed);
}
#endif
