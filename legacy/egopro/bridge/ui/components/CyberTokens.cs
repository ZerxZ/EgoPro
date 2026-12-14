using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 全局统一多主题 UI 设计令牌与基础视觉解析器（零第三方版权资产，全模块共享）。
/// 所有颜色属性实时映射至 <see cref="EgoProThemes.Current"/>，任意时刻切换主题全应用同帧零重启换肤。
/// 被卡组大厅、卡组编辑器、决斗 HUD、游戏设置、角色编辑器、弹窗与 Gal/VN 舞台共同复用。
/// </summary>
public static class CyberTokens
{
	public static EgoProThemePalette Theme => EgoProThemes.Current;
	public static bool IsLight => Theme.IsLight;

	// Core Surfaces & Glass Palette (100% live theme-driven)
	public static EgoColor BgVoid => Theme.BgVoid;
	public static EgoColor BgCyberTop => Theme.BgCyberTop;
	public static EgoColor BgCyberBot => Theme.BgCyberBot;
	public static EgoColor BgSteelTop => Theme.BgSteelTop;
	public static EgoColor BgSteelBot => Theme.BgSteelBot;
	public static EgoColor BgSteelDeep => Theme.BgSteelDeep;
	public static EgoColor BgModalTop => Theme.BgModalTop;
	public static EgoColor BgModalBot => Theme.BgModalBot;
	public static EgoColor BgHeaderBar => Theme.BgHeaderBar;
	public static EgoColor BgBlackBtn => Theme.BgBlackBtn;
	public static EgoColor BgBlackBtnHover => Theme.BgBlackBtnHover;
	public static EgoColor BgInputDark => Theme.BgInputDark;
	public static EgoColor BgTabInactive => Theme.BgTabInactive;
	public static EgoColor BgSubmenuPanel => Theme.BgSubmenuPanel;
	public static EgoColor BgSubmenuRow => Theme.BgSubmenuRow;
	public static EgoColor BgSubmenuRowHover => Theme.BgSubmenuRowHover;
	public static EgoColor BgSettingCard => Theme.BgSettingCard;
	public static EgoColor BgSettingCardHover => Theme.BgSettingCardHover;
	public static EgoColor BackdropDim => Theme.BackdropDim;
	public static EgoColor PanelGlass => Theme.PanelGlass;
	public static EgoColor PanelGlassHover => Theme.PanelGlassHover;
	public static EgoColor RailTrackBg => Theme.RailTrackBg;

	// Primary Signature Accent (Dynamic per Theme — keeps Lime* API aliases for 100% compatibility)
	public static EgoColor Lime => Theme.Accent;
	public static EgoColor LimeBright => Theme.AccentBright;
	public static EgoColor LimeDark => Theme.AccentDark;
	public static EgoColor LimeGlow => Theme.AccentGlow;
	public static EgoColor LimeTileTop => Theme.AccentTileTop;
	public static EgoColor LimeTileBot => Theme.AccentTileBot;
	public static EgoColor LimeSelectedTint => Theme.AccentSelectedTint;
	public static EgoColor LimeTextDark => Theme.TextOnAccent;
	public static EgoColor Accent => Theme.Accent;
	public static EgoColor AccentBright => Theme.AccentBright;
	public static EgoColor AccentHover => Theme.AccentHover;
	public static EgoColor AccentDark => Theme.AccentDark;
	public static EgoColor AccentGlow => Theme.AccentGlow;
	public static EgoColor TextOnAccent => Theme.TextOnAccent;

	// Secondary Rule & Metallic Borders
	public static EgoColor CyanRule => Theme.CyanRule;
	public static EgoColor CyanBright => Theme.CyanBright;
	public static EgoColor CyanGlow => Theme.CyanGlow;
	public static EgoColor CyanHairline => Theme.CyanHairline;
	public static EgoColor SilverBorder => Theme.SilverBorder;
	public static EgoColor SilverBorderDim => Theme.SilverBorderDim;

	// Semantic Accents & Typography
	public static EgoColor Gold => Theme.Gold;
	public static EgoColor Mint => Theme.Mint;
	public static EgoColor Violet => Theme.Violet;
	public static EgoColor Danger => Theme.Danger;
	public static EgoColor DangerBg => Theme.DangerBg;
	public static EgoColor CrimsonStripe => Theme.CrimsonStripe;
	public static EgoColor TextPrimary => Theme.TextPrimary;
	public static EgoColor TextMuted => Theme.TextMuted;
	public static EgoColor TextDim => Theme.TextDim;

	/// <summary>
	/// Ensures semantic/category accent hex colors (designed for dark neon UIs like #67E8F9 / #FDE68A / #BEF264)
	/// automatically darken into high-contrast ink-readable hues on white/light themes while keeping full vibrancy in dark mode.
	/// </summary>
	public static EgoColor ReadableAccent(EgoColor raw)
	{
		if (!IsLight)
			return raw;
		float lum = (0.299f * raw.R + 0.587f * raw.G + 0.114f * raw.B) / 255f;
		if (lum <= 0.48f)
			return raw;
		float scale = 0.44f / MathF.Max(0.01f, lum);
		byte r = (byte)Math.Clamp((int)MathF.Round(raw.R * scale), 0, 255);
		byte g = (byte)Math.Clamp((int)MathF.Round(raw.G * scale), 0, 255);
		byte b = (byte)Math.Clamp((int)MathF.Round(raw.B * scale), 0, 255);
		return EgoColor.FromRgba(r, g, b, raw.A);
	}

	/// <summary>Theme-aware recessed track fill for progress bars, rating meters, and badges.</summary>
	public static EgoColor RecessedTrackBg => IsLight
		? EgoColor.FromRgba(226, 232, 240, 255)
		: EgoColor.FromRgba(14, 22, 36, 232);

	// =========================================================================
	// Zero-Alloc Hardware Linear Gradient Fluent Helpers
	// =========================================================================

	public static EgoNodeScope Grad(this EgoNodeScope scope, EgoUi ui, EgoColor end, float angleDeg = 90f)
	{
		ref EgoNodeStyle st = ref ui.Arena.Get(scope.NodeIndex).Style;
		st.GradientEnd = end;
		st.GradientAngleDeg = angleDeg;
		return scope;
	}

	public static EgoLeafHandle Grad(this EgoLeafHandle leaf, EgoUi ui, EgoColor end, float angleDeg = 90f)
	{
		ref EgoNodeStyle st = ref ui.Arena.Get(leaf.NodeIndex).Style;
		st.GradientEnd = end;
		st.GradientAngleDeg = angleDeg;
		return leaf;
	}

	// =========================================================================
	// Theme-Aware Geometric Light Ribbon Backdrop
	// =========================================================================

	public static void RenderCyberBackdrop(EgoUi ui, float vpW, float vpH, string prefix)
	{
		EgoProThemePalette th = Theme;
		float ribbonW = vpW * 0.48f;
		using (ui.Div($"{prefix}_rib1")
			.Position(EgoPosition.Absolute).Inset(0f, vpW * 0.24f).Size(ribbonW, vpH)
			.Bg(th.Ribbon1Start).Grad(ui, th.Ribbon1End, 145f)
			.Chamfer(vpW * 0.14f, 0f, vpW * 0.14f, 0f))
		{ }

		using (ui.Div($"{prefix}_rib2")
			.Position(EgoPosition.Absolute).Inset(vpH * 0.12f, 0f).Size(vpW * 0.36f, vpH * 0.88f)
			.Bg(th.Ribbon2Start).Grad(ui, th.Ribbon2End, 120f)
			.Chamfer(0f, vpW * 0.18f, 0f, 0f))
		{ }

		using (ui.Div($"{prefix}_rib3")
			.Position(EgoPosition.Absolute).Inset(vpH * 0.34f, vpW * 0.62f).Size(vpW * 0.38f, vpH * 0.66f)
			.Bg(th.Ribbon3Start).Grad(ui, th.Ribbon3End, 135f)
			.Chamfer(vpW * 0.12f, 0f, 0f, 0f))
		{ }

		using (ui.Div($"{prefix}_glw_t")
			.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(vpW, 3f)
			.Bg(th.TopGlowStart).Grad(ui, th.TopGlowEnd, 0f))
		{ }
	}

	// =========================================================================
	// Unified Card Visual & Attribute Resolvers (Shared by Duel HUD & Deck Editor)
	// =========================================================================

	public static (string Glyph, EgoColor Bg, EgoColor Rim) ResolveAttributeVisual(NamedCard card) =>
		ResolveAttributeVisual(card.Type, card.Attribute);

	public static (string Glyph, EgoColor Bg, EgoColor Rim) ResolveAttributeVisual(int cardType, int attribute)
	{
		if ((cardType & (int)CardType.Spell) != 0)
			return (ViewText.Get("ui.components.cyber_tokens.attribute_visual"), EgoColor.FromHex("#127A66"), EgoColor.FromHex("#6FF2CE"));
		if ((cardType & (int)CardType.Trap) != 0)
			return (ViewText.Get("ui.components.cyber_tokens.attribute_visual.2"), EgoColor.FromHex("#8A2464"), EgoColor.FromHex("#F48CD4"));

		return attribute switch
		{
			(int)CardAttribute.Light => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.3"), EgoColor.FromHex("#9A781A"), EgoColor.FromHex("#FFE882")),
			(int)CardAttribute.Dark => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.4"), EgoColor.FromHex("#582880"), EgoColor.FromHex("#D69EFF")),
			(int)CardAttribute.Earth => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.5"), EgoColor.FromHex("#7B5324"), EgoColor.FromHex("#E6B87A")),
			(int)CardAttribute.Water => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.6"), EgoColor.FromHex("#1A669E"), EgoColor.FromHex("#7AD4FF")),
			(int)CardAttribute.Fire => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.7"), EgoColor.FromHex("#A83022"), EgoColor.FromHex("#FF8A74")),
			(int)CardAttribute.Wind => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.8"), EgoColor.FromHex("#1E7A48"), EgoColor.FromHex("#7AEFA8")),
			(int)CardAttribute.Divine => (ViewText.Get("ui.components.cyber_tokens.attribute_visual.9"), EgoColor.FromHex("#A47818"), EgoColor.FromHex("#FFF099")),
			_ => ("?", EgoColor.FromHex("#3A4C66"), SilverBorder),
		};
	}

	public static (EgoColor Start, EgoColor End, EgoColor Border) ResolveCardHeaderGradient(int cardType)
	{
		if ((cardType & (int)CardType.Spell) != 0)
			return (EgoColor.FromHex("#126052"), EgoColor.FromHex("#09322C"), EgoColor.FromHex("#4EE0B8"));
		if ((cardType & (int)CardType.Trap) != 0)
			return (EgoColor.FromHex("#782058"), EgoColor.FromHex("#3D0E2C"), EgoColor.FromHex("#EC7EC8"));
		if ((cardType & (int)CardType.Link) != 0)
			return (EgoColor.FromHex("#154586"), EgoColor.FromHex("#0A2148"), EgoColor.FromHex("#58B8FF"));
		if ((cardType & (int)CardType.Xyz) != 0)
			return (EgoColor.FromHex("#242834"), EgoColor.FromHex("#0C0E14"), EgoColor.FromHex("#A8B8CE"));
		if ((cardType & (int)CardType.Synchro) != 0)
			return (EgoColor.FromHex("#6B7786"), EgoColor.FromHex("#343C48"), EgoColor.FromHex("#E8F2FF"));
		if ((cardType & (int)CardType.Fusion) != 0)
			return (EgoColor.FromHex("#582E7C"), EgoColor.FromHex("#2D1544"), EgoColor.FromHex("#C88CFF"));
		if ((cardType & (int)CardType.Ritual) != 0)
			return (EgoColor.FromHex("#254A82"), EgoColor.FromHex("#12264A"), EgoColor.FromHex("#7CB6F8"));
		if ((cardType & (int)CardType.Effect) != 0)
			return (EgoColor.FromHex("#7A461C"), EgoColor.FromHex("#3E210C"), EgoColor.FromHex("#E49A58"));
		if ((cardType & (int)CardType.Monster) != 0)
			return (EgoColor.FromHex("#786128"), EgoColor.FromHex("#423414"), EgoColor.FromHex("#E6C672"));
		return (BgModalTop, BgModalBot, CyanRule);
	}

	public static EgoColor ResolveCardFrameBg(int cardType, bool hidden = false)
	{
		if (hidden || cardType == 0) return EgoColor.FromRgba(26, 39, 62, 248);
		if ((cardType & (int)CardType.Trap) != 0) return EgoColor.FromRgba(94, 30, 70, 246);
		if ((cardType & (int)CardType.Spell) != 0) return EgoColor.FromRgba(18, 76, 66, 246);
		if ((cardType & (int)CardType.Link) != 0) return EgoColor.FromRgba(17, 52, 102, 248);
		if ((cardType & (int)CardType.Xyz) != 0) return EgoColor.FromRgba(24, 28, 42, 250);
		if ((cardType & (int)CardType.Synchro) != 0) return EgoColor.FromRgba(74, 84, 102, 246);
		if ((cardType & (int)CardType.Fusion) != 0) return EgoColor.FromRgba(72, 36, 114, 248);
		if ((cardType & (int)CardType.Ritual) != 0) return EgoColor.FromRgba(28, 58, 108, 248);
		if ((cardType & (int)CardType.Effect) != 0) return EgoColor.FromRgba(92, 52, 26, 248);
		return EgoColor.FromRgba(96, 78, 34, 248);
	}

	public static EgoColor ResolveCardFrameBorder(int cardType, bool hidden = false)
	{
		if (hidden || cardType == 0) return CyanRule;
		if ((cardType & (int)CardType.Trap) != 0) return EgoColor.FromHex("#E675BA");
		if ((cardType & (int)CardType.Spell) != 0) return EgoColor.FromHex("#44E0C0");
		if ((cardType & (int)CardType.Link) != 0) return EgoColor.FromHex("#4AC8FF");
		if ((cardType & (int)CardType.Xyz) != 0) return EgoColor.FromHex("#F4CF72");
		if ((cardType & (int)CardType.Synchro) != 0) return EgoColor.FromHex("#E2ECFA");
		if ((cardType & (int)CardType.Fusion) != 0) return EgoColor.FromHex("#C68CFF");
		if ((cardType & (int)CardType.Ritual) != 0) return EgoColor.FromHex("#78B8FF");
		if ((cardType & (int)CardType.Effect) != 0) return EgoColor.FromHex("#F2A358");
		return EgoColor.FromHex("#F0CD6E");
	}

	public static string FormatRaceBracket(int cardType, int race)
	{
		if ((cardType & (int)CardType.Spell) != 0)
		{
			if ((cardType & (int)CardType.QuickPlay) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket");
			if ((cardType & (int)CardType.Continuous) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.2");
			if ((cardType & (int)CardType.Equip) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.3");
			if ((cardType & (int)CardType.Field) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.4");
			if ((cardType & (int)CardType.Ritual) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.5");
			return ViewText.Get("ui.components.cyber_tokens.race_bracket.6");
		}
		if ((cardType & (int)CardType.Trap) != 0)
		{
			if ((cardType & (int)CardType.Continuous) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.7");
			if ((cardType & (int)CardType.Counter) != 0) return ViewText.Get("ui.components.cyber_tokens.race_bracket.8");
			return ViewText.Get("ui.components.cyber_tokens.race_bracket.9");
		}
		if ((cardType & (int)CardType.Monster) == 0)
			return "";

		var parts = new List<string>(5);
		string raceName = DecodeRaceName(race);
		if (!string.IsNullOrEmpty(raceName)) parts.Add(raceName);

		if ((cardType & (int)CardType.Fusion) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.10"));
		if ((cardType & (int)CardType.Synchro) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.11"));
		if ((cardType & (int)CardType.Xyz) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.12"));
		if ((cardType & (int)CardType.Link) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.13"));
		if ((cardType & (int)CardType.Ritual) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.14"));
		if ((cardType & (int)CardType.Pendulum) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.15"));
		if ((cardType & (int)CardType.Tuner) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.16"));
		if ((cardType & (int)CardType.Flip) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.17"));
		if ((cardType & (int)CardType.Spirit) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.18"));
		if ((cardType & (int)CardType.Union) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.19"));
		if ((cardType & (int)CardType.Dual) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.20"));
		if ((cardType & (int)CardType.Toon) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.21"));
		if ((cardType & (int)CardType.Effect) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.22"));
		else if ((cardType & (int)CardType.Normal) != 0) parts.Add(ViewText.Get("ui.components.cyber_tokens.race_bracket.23"));

		return parts.Count > 0 ? $"【{string.Join("/", parts)}】" : ViewText.Get("ui.components.cyber_tokens.race_bracket.24");
	}

	public static string DecodeRaceName(int race) => race switch
	{
		0x1 => ViewText.Get("ui.components.cyber_tokens.decode_race_name"),
		0x2 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.2"),
		0x4 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.3"),
		0x8 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.4"),
		0x10 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.5"),
		0x20 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.6"),
		0x40 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.7"),
		0x80 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.8"),
		0x100 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.9"),
		0x200 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.10"),
		0x400 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.11"),
		0x800 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.12"),
		0x1000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.13"),
		0x2000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.14"),
		0x4000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.15"),
		0x8000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.16"),
		0x10000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.17"),
		0x20000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.18"),
		0x40000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.19"),
		0x80000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.20"),
		0x100000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.21"),
		0x200000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.22"),
		0x400000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.23"),
		0x800000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.24"),
		0x1000000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.25"),
		0x2000000 => ViewText.Get("ui.components.cyber_tokens.decode_race_name.26"),
		_ => "",
	};

	public static string FormatLinkArrowsCompact(int linkMarker)
	{
		if (linkMarker == 0) return "";
		var sb = new System.Text.StringBuilder(8);
		if ((linkMarker & 0x040) != 0) sb.Append('↖');
		if ((linkMarker & 0x080) != 0) sb.Append('↑');
		if ((linkMarker & 0x100) != 0) sb.Append('↗');
		if ((linkMarker & 0x008) != 0) sb.Append('←');
		if ((linkMarker & 0x020) != 0) sb.Append('→');
		if ((linkMarker & 0x001) != 0) sb.Append('↙');
		if ((linkMarker & 0x002) != 0) sb.Append('↓');
		if ((linkMarker & 0x004) != 0) sb.Append('↘');
		return sb.ToString();
	}
}
