using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>卡面配色和种族图标。</summary>
public static partial class CyberProceduralCardRenderer
{
	public readonly record struct CardFramePalette(
		EgoColor BodyTop,
		EgoColor BodyBot,
		EgoColor LowerPendulumTop,
		EgoColor LowerPendulumBot,
		EgoColor TrimBright,
		EgoColor TrimDark,
		EgoColor NameplateBg,
		EgoColor NameplateText,
		EgoColor AccentRule,
		bool IsLightFrame,
		bool IsPendulum);

	public readonly record struct RaceVisual(string Name, CyberIcon Icon, EgoColor Bg, EgoColor Rim);

	public static CardFramePalette ResolveFramePalette(int cardType)
	{
		bool isPendulum = (cardType & (int)CardType.Pendulum) != 0;
		EgoColor pendTop = EgoColor.FromHex("#1A7F6E");
		EgoColor pendBot = EgoColor.FromHex("#0E4E46");

		if ((cardType & (int)CardType.Spell) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#188573"), EgoColor.FromHex("#0E5449"), pendTop, pendBot,
				EgoColor.FromHex("#6FF2CE"), EgoColor.FromHex("#0A3830"),
				EgoColor.FromRgba(12, 58, 50, 224), EgoColor.White,
				EgoColor.FromHex("#4EE0B8"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Trap) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#9A2D6C"), EgoColor.FromHex("#5C163E"), pendTop, pendBot,
				EgoColor.FromHex("#F492D4"), EgoColor.FromHex("#3A0C26"),
				EgoColor.FromRgba(78, 18, 54, 228), EgoColor.White,
				EgoColor.FromHex("#EC7EC8"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Link) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#1A559E"), EgoColor.FromHex("#0D2F60"), pendTop, pendBot,
				EgoColor.FromHex("#60C8FF"), EgoColor.FromHex("#081B3A"),
				EgoColor.FromRgba(14, 42, 86, 232), EgoColor.White,
				EgoColor.FromHex("#58B8FF"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Xyz) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#272B38"), EgoColor.FromHex("#0E1018"), pendTop, pendBot,
				EgoColor.FromHex("#E6C682"), EgoColor.FromHex("#07090F"),
				EgoColor.FromRgba(18, 22, 32, 238), EgoColor.White,
				EgoColor.FromHex("#C8D4E6"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Synchro) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#DCE3EE"), EgoColor.FromHex("#A5B1C2"), pendTop, pendBot,
				EgoColor.FromHex("#FFFFFF"), EgoColor.FromHex("#5C687A"),
				EgoColor.FromRgba(242, 246, 252, 228), EgoColor.FromHex("#141923"),
				EgoColor.FromHex("#E8F2FF"), IsLightFrame: true, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Fusion) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#7D4BA2"), EgoColor.FromHex("#4B246C"), pendTop, pendBot,
				EgoColor.FromHex("#CFA0FF"), EgoColor.FromHex("#2E1248"),
				EgoColor.FromRgba(62, 28, 92, 228), EgoColor.White,
				EgoColor.FromHex("#C88CFF"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Ritual) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#4373B8"), EgoColor.FromHex("#244880"), pendTop, pendBot,
				EgoColor.FromHex("#92C8FF"), EgoColor.FromHex("#152D54"),
				EgoColor.FromRgba(28, 56, 102, 228), EgoColor.White,
				EgoColor.FromHex("#7CB6F8"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Token) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#6B7686"), EgoColor.FromHex("#404856"), pendTop, pendBot,
				EgoColor.FromHex("#C6D2E2"), EgoColor.FromHex("#262C36"),
				EgoColor.FromRgba(52, 58, 70, 226), EgoColor.White,
				EgoColor.FromHex("#AAB8CC"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Effect) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#BF723E"), EgoColor.FromHex("#884920"), pendTop, pendBot,
				EgoColor.FromHex("#F4B274"), EgoColor.FromHex("#4E260D"),
				EgoColor.FromRgba(118, 62, 24, 224), EgoColor.White,
				EgoColor.FromHex("#E49A58"), IsLightFrame: false, IsPendulum: isPendulum);
		}

		// Normal Monster (Warm Metallic Gold)
		return new CardFramePalette(
			EgoColor.FromHex("#D6B668"), EgoColor.FromHex("#A48036"), pendTop, pendBot,
			EgoColor.FromHex("#F8E4A4"), EgoColor.FromHex("#5C4416"),
			EgoColor.FromRgba(234, 214, 152, 226), EgoColor.FromHex("#1D1608"),
			EgoColor.FromHex("#E6C672"), IsLightFrame: true, IsPendulum: isPendulum);
	}

	public static RaceVisual ResolveRaceVisual(int race) => race switch
	{
		0x1 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual"), CyberIcon.Swords, EgoColor.FromHex("#6B3624"), EgoColor.FromHex("#F09C70")),
		0x2 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.2"), CyberIcon.Sparkles, EgoColor.FromHex("#3B2878"), EgoColor.FromHex("#B596FF")),
		0x4 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.3"), CyberIcon.Star, EgoColor.FromHex("#7A641E"), EgoColor.FromHex("#FFE88A")),
		0x8 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.4"), CyberIcon.Flame, EgoColor.FromHex("#5E1B3A"), EgoColor.FromHex("#F06AA2")),
		0x10 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.5"), CyberIcon.Hourglass, EgoColor.FromHex("#342A48"), EgoColor.FromHex("#A696D2")),
		0x20 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.6"), CyberIcon.Settings, EgoColor.FromHex("#2C4256"), EgoColor.FromHex("#8CC4EE")),
		0x40 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.7"), CyberIcon.Compass, EgoColor.FromHex("#16527E"), EgoColor.FromHex("#62CCFF")),
		0x80 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.8"), CyberIcon.Flame, EgoColor.FromHex("#8E281A"), EgoColor.FromHex("#FF8266")),
		0x100 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.9"), CyberIcon.Shield, EgoColor.FromHex("#5C4A34"), EgoColor.FromHex("#D4B892")),
		0x200 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.10"), CyberIcon.Compass, EgoColor.FromHex("#1A6648"), EgoColor.FromHex("#6CEAB2")),
		0x400 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.11"), CyberIcon.Sparkles, EgoColor.FromHex("#1F6A34"), EgoColor.FromHex("#74E88E")),
		0x800 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.12"), CyberIcon.Zap, EgoColor.FromHex("#46641A"), EgoColor.FromHex("#B8E658")),
		0x1000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.13"), CyberIcon.Zap, EgoColor.FromHex("#7C6812"), EgoColor.FromHex("#FFE85A")),
		0x2000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.14"), CyberIcon.Crown, EgoColor.FromHex("#1E5E36"), EgoColor.FromHex("#6EE890")),
		0x4000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.15"), CyberIcon.Shield, EgoColor.FromHex("#704822"), EgoColor.FromHex("#E6AA6A")),
		0x8000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.16"), CyberIcon.Swords, EgoColor.FromHex("#783C1E"), EgoColor.FromHex("#F29C64")),
		0x10000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.17"), CyberIcon.Flame, EgoColor.FromHex("#6E4E1E"), EgoColor.FromHex("#E6BE68")),
		0x20000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.18"), CyberIcon.Compass, EgoColor.FromHex("#185C8A"), EgoColor.FromHex("#6CD2FF")),
		0x40000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.19"), CyberIcon.Crown, EgoColor.FromHex("#164A88"), EgoColor.FromHex("#66B8FF")),
		0x80000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.20"), CyberIcon.Eye, EgoColor.FromHex("#2E5E38"), EgoColor.FromHex("#82DA90")),
		0x100000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.21"), CyberIcon.Eye, EgoColor.FromHex("#4C2A84"), EgoColor.FromHex("#C294FF")),
		0x200000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.22"), CyberIcon.Crown, EgoColor.FromHex("#886614"), EgoColor.FromHex("#FFE87A")),
		0x400000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.23"), CyberIcon.Crown, EgoColor.FromHex("#926E16"), EgoColor.FromHex("#FFF29C")),
		0x800000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.24"), CyberIcon.Gem, EgoColor.FromHex("#225E66"), EgoColor.FromHex("#6CE8EE")),
		0x1000000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.25"), CyberIcon.Zap, EgoColor.FromHex("#124E82"), EgoColor.FromHex("#48D8FF")),
		0x2000000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.26"), CyberIcon.Eye, EgoColor.FromHex("#58287C"), EgoColor.FromHex("#DA8EFF")),
		_ => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.27"), CyberIcon.Star, EgoColor.FromHex("#334155"), EgoColor.FromHex("#94A3B8")),
	};
}
