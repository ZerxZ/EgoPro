using EgoGui.Core;
using EgoGui.Widgets;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 全局多主题配色盘与设计令牌定义（零第三方版权资产）：
/// 一套完整主题同时驱动 <see cref="EgoUi.Theme"/>（<see cref="EgoThemeVars"/>）、<see cref="CyberTokens"/>、
/// <see cref="DeckEditorTheme"/> 以及 Godot 原生 IME <c>LineEdit</c> 样式，支持任意时刻零重启热切换。
/// </summary>
public sealed record EgoProThemePalette(
	string Id,
	string Name,
	string Subtitle,
	bool IsLight,
	// Surfaces & Layers
	EgoColor BgVoid,
	EgoColor BgCyberTop,
	EgoColor BgCyberBot,
	EgoColor BgSteelTop,
	EgoColor BgSteelBot,
	EgoColor BgSteelDeep,
	EgoColor BgModalTop,
	EgoColor BgModalBot,
	EgoColor BgHeaderBar,
	EgoColor BgBlackBtn,
	EgoColor BgBlackBtnHover,
	EgoColor BgInputDark,
	EgoColor BgTabInactive,
	EgoColor BgSubmenuPanel,
	EgoColor BgSubmenuRow,
	EgoColor BgSubmenuRowHover,
	EgoColor BgSettingCard,
	EgoColor BgSettingCardHover,
	EgoColor BackdropDim,
	EgoColor PanelGlass,
	EgoColor PanelGlassHover,
	EgoColor RailTrackBg,
	// Primary Signature Accent (formerly fixed Lime)
	EgoColor Accent,
	EgoColor AccentBright,
	EgoColor AccentDark,
	EgoColor AccentGlow,
	EgoColor AccentTileTop,
	EgoColor AccentTileBot,
	EgoColor AccentSelectedTint,
	EgoColor TextOnAccent,
	// Secondary Rule & Metallic Borders
	EgoColor CyanRule,
	EgoColor CyanBright,
	EgoColor CyanGlow,
	EgoColor CyanHairline,
	EgoColor SilverBorder,
	EgoColor SilverBorderDim,
	// Semantic Accents & Typography
	EgoColor Gold,
	EgoColor Mint,
	EgoColor Violet,
	EgoColor Danger,
	EgoColor DangerBg,
	EgoColor CrimsonStripe,
	EgoColor TextPrimary,
	EgoColor TextMuted,
	EgoColor TextDim,
	// Backdrop Geometric Ribbons
	EgoColor Ribbon1Start,
	EgoColor Ribbon1End,
	EgoColor Ribbon2Start,
	EgoColor Ribbon2End,
	EgoColor Ribbon3Start,
	EgoColor Ribbon3End,
	EgoColor TopGlowStart,
	EgoColor TopGlowEnd)
{
	public EgoThemeVars BuildEgoThemeVars()
	{
		EgoThemeVars vars = IsLight ? EgoThemeVars.CreateDefaultLight() : EgoThemeVars.CreateDefaultDark();
		vars
			// Legacy EgoGui aliases
			.SetColor("--bg-canvas", BgVoid)
			.SetColor("--bg-surface", BgSteelTop)
			.SetColor("--bg-card", BgSubmenuRow)
			.SetColor("--bg-card-hover", BgSubmenuRowHover)
			.SetColor("--bg-input", BgInputDark)
			.SetColor("--border-subtle", SilverBorderDim)
			.SetColor("--accent-primary", CyanRule)
			.SetColor("--accent-gold", Gold)
			.SetColor("--text-primary", TextPrimary)
			.SetColor("--text-muted", TextMuted)
			// HeroUI v3 layered tokens
			.SetColor("--background", BgCyberBot)
			.SetColor("--foreground", TextPrimary)
			.SetColor("--surface", BgSettingCard)
			.SetColor("--surface-foreground", TextPrimary)
			.SetColor("--surface-secondary", BgSubmenuRow)
			.SetColor("--surface-tertiary", BgSubmenuRowHover)
			.SetColor("--overlay", BgModalTop)
			.SetColor("--overlay-foreground", TextPrimary)
			.SetColor("--scrim", BackdropDim)
			.SetColor("--default", BgBlackBtn)
			.SetColor("--default-hover", BgBlackBtnHover)
			.SetColor("--default-foreground", TextPrimary)
			.SetColor("--accent", Accent)
			.SetColor("--accent-hover", AccentBright)
			.SetColor("--accent-foreground", TextOnAccent)
			.SetColor("--accent-soft", AccentSelectedTint)
			.SetColor("--success", Mint)
			.SetColor("--success-foreground", TextOnAccent)
			.SetColor("--warning", Gold)
			.SetColor("--warning-foreground", EgoColor.FromHex("#1A1202"))
			.SetColor("--danger", Danger)
			.SetColor("--danger-foreground", EgoColor.White)
			.SetColor("--danger-soft", DangerBg)
			.SetColor("--info", CyanBright)
			.SetColor("--info-foreground", IsLight ? EgoColor.White : EgoColor.FromHex("#041926"))
			.SetColor("--muted", TextMuted)
			.SetColor("--field", BgInputDark)
			.SetColor("--field-foreground", TextPrimary)
			.SetColor("--field-placeholder", TextDim)
			.SetColor("--field-border", SilverBorderDim)
			.SetColor("--border", SilverBorderDim)
			.SetColor("--border-hover", AccentBright)
			.SetColor("--focus-ring", AccentBright)
			.SetColor("--separator", CyanHairline)
			// Unified cross-screen visual surface & geometry tokens (Lobby / Exploration / CardShop / Deck / Duel)
			.SetColor("--orbital-surface-top", BgModalTop.WithAlpha(IsLight ? 0.86f : 0.90f))
			.SetColor("--orbital-surface-bot", BgModalBot.WithAlpha(IsLight ? 0.90f : 0.94f))
			.SetColor("--orbital-elevated", BgSubmenuRow.WithAlpha(IsLight ? 0.88f : 0.92f))
			.SetColor("--orbital-pill", BgBlackBtn.WithAlpha(IsLight ? 0.86f : 0.88f))
			.SetColor("--orbital-pill-hover", BgBlackBtnHover.WithAlpha(0.94f))
			.SetColor("--orbital-selected", AccentSelectedTint.WithAlpha(IsLight ? 0.92f : 0.94f))
			.SetNumber("--radius-sm", 8f)
			.SetNumber("--radius-md", 12f)
			.SetNumber("--radius-lg", 16f)
			.SetNumber("--radius-pill", 999f)
			.SetNumber("--panel-frost", IsLight ? 0.14f : 0.12f);
		return vars;
	}
}

/// <summary>
/// EgoPro 全局主题注册表与跨界面 Toast 反馈总线。
/// 任意界面切换主题后立即广播 <see cref="ThemeChanged"/>，所有活动 <see cref="EgoGuiCanvasHost"/> 同帧自动换肤。
/// </summary>
public static class EgoProThemes
{
	public const string DefaultThemeId = "cyber_lime";

	private static readonly EgoProThemePalette[] s_presets =
	[
		// 1. Cyber Lime (Default Master Esports Dark)
		new EgoProThemePalette(
			Id: "cyber_lime",
			Name: "赛博酸柠",
			Subtitle: "经典深空曜石 · 酸柠荧光与电光青（默认）",
			IsLight: false,
			BgVoid: EgoColor.FromRgba(5, 7, 15, 254),
			BgCyberTop: EgoColor.FromRgba(10, 16, 38, 254),
			BgCyberBot: EgoColor.FromRgba(5, 8, 18, 254),
			BgSteelTop: EgoColor.FromRgba(15, 38, 60, 246),
			BgSteelBot: EgoColor.FromRgba(7, 18, 32, 248),
			BgSteelDeep: EgoColor.FromRgba(7, 17, 30, 244),
			BgModalTop: EgoColor.FromRgba(18, 40, 58, 250),
			BgModalBot: EgoColor.FromRgba(6, 13, 22, 252),
			BgHeaderBar: EgoColor.FromRgba(7, 11, 20, 244),
			BgBlackBtn: EgoColor.FromRgba(5, 8, 14, 248),
			BgBlackBtnHover: EgoColor.FromRgba(18, 29, 44, 248),
			BgInputDark: EgoColor.FromRgba(24, 30, 40, 244),
			BgTabInactive: EgoColor.FromRgba(26, 44, 66, 240),
			BgSubmenuPanel: EgoColor.FromRgba(11, 27, 44, 252),
			BgSubmenuRow: EgoColor.FromRgba(22, 46, 68, 244),
			BgSubmenuRowHover: EgoColor.FromRgba(32, 64, 92, 248),
			BgSettingCard: EgoColor.FromRgba(7, 10, 16, 238),
			BgSettingCardHover: EgoColor.FromRgba(12, 20, 30, 246),
			BackdropDim: EgoColor.FromRgba(3, 6, 14, 204),
			PanelGlass: EgoColor.FromRgba(8, 16, 28, 224),
			PanelGlassHover: EgoColor.FromRgba(18, 34, 54, 238),
			RailTrackBg: EgoColor.FromRgba(52, 68, 88, 220),
			Accent: EgoColor.FromHex("#B6E618"),
			AccentBright: EgoColor.FromHex("#D0FA24"),
			AccentDark: EgoColor.FromHex("#88B80A"),
			AccentGlow: EgoColor.FromRgba(184, 238, 24, 135),
			AccentTileTop: EgoColor.FromRgba(8, 20, 10, 248),
			AccentTileBot: EgoColor.FromRgba(54, 88, 14, 244),
			AccentSelectedTint: EgoColor.FromRgba(34, 54, 10, 242),
			TextOnAccent: EgoColor.FromHex("#0A1204"),
			CyanRule: EgoColor.FromHex("#24AEFF"),
			CyanBright: EgoColor.FromHex("#6AE0FF"),
			CyanGlow: EgoColor.FromRgba(36, 174, 255, 140),
			CyanHairline: EgoColor.FromRgba(54, 118, 168, 165),
			SilverBorder: EgoColor.FromHex("#8498B0"),
			SilverBorderDim: EgoColor.FromRgba(92, 118, 148, 165),
			Gold: EgoColor.FromHex("#F2CE74"),
			Mint: EgoColor.FromHex("#6CF2C2"),
			Violet: EgoColor.FromHex("#C084FC"),
			Danger: EgoColor.FromHex("#F06256"),
			DangerBg: EgoColor.FromRgba(86, 22, 30, 244),
			CrimsonStripe: EgoColor.FromHex("#EB3448"),
			TextPrimary: EgoColor.FromHex("#F4F8FF"),
			TextMuted: EgoColor.FromHex("#9FB5CE"),
			TextDim: EgoColor.FromHex("#6C829D"),
			Ribbon1Start: EgoColor.FromRgba(24, 34, 72, 115),
			Ribbon1End: EgoColor.FromRgba(10, 14, 34, 40),
			Ribbon2Start: EgoColor.FromRgba(34, 24, 68, 72),
			Ribbon2End: EgoColor.FromRgba(8, 12, 28, 0),
			Ribbon3Start: EgoColor.FromRgba(22, 42, 82, 74),
			Ribbon3End: EgoColor.FromRgba(38, 22, 74, 96),
			TopGlowStart: EgoColor.FromRgba(38, 152, 232, 95),
			TopGlowEnd: EgoColor.FromRgba(120, 76, 224, 65)),

		// 2. Azure Starlight (Crisp Future Blue + Aurora Violet)
		new EgoProThemePalette(
			Id: "azure_starlight",
			Name: "星辉蔚蓝",
			Subtitle: "深海天幕 · 琉璃星蓝与香槟金高可读",
			IsLight: false,
			BgVoid: EgoColor.FromRgba(5, 9, 20, 254),
			BgCyberTop: EgoColor.FromRgba(10, 22, 52, 254),
			BgCyberBot: EgoColor.FromRgba(5, 11, 26, 254),
			BgSteelTop: EgoColor.FromRgba(14, 34, 68, 246),
			BgSteelBot: EgoColor.FromRgba(8, 18, 40, 248),
			BgSteelDeep: EgoColor.FromRgba(7, 16, 36, 244),
			BgModalTop: EgoColor.FromRgba(16, 36, 72, 250),
			BgModalBot: EgoColor.FromRgba(8, 16, 34, 252),
			BgHeaderBar: EgoColor.FromRgba(7, 14, 30, 244),
			BgBlackBtn: EgoColor.FromRgba(8, 14, 28, 248),
			BgBlackBtnHover: EgoColor.FromRgba(20, 38, 68, 248),
			BgInputDark: EgoColor.FromRgba(15, 25, 48, 244),
			BgTabInactive: EgoColor.FromRgba(22, 40, 76, 240),
			BgSubmenuPanel: EgoColor.FromRgba(10, 24, 52, 252),
			BgSubmenuRow: EgoColor.FromRgba(18, 40, 76, 244),
			BgSubmenuRowHover: EgoColor.FromRgba(28, 58, 104, 248),
			BgSettingCard: EgoColor.FromRgba(9, 16, 32, 238),
			BgSettingCardHover: EgoColor.FromRgba(14, 26, 52, 246),
			BackdropDim: EgoColor.FromRgba(4, 8, 20, 206),
			PanelGlass: EgoColor.FromRgba(10, 20, 42, 224),
			PanelGlassHover: EgoColor.FromRgba(20, 38, 74, 238),
			RailTrackBg: EgoColor.FromRgba(44, 66, 102, 220),
			Accent: EgoColor.FromHex("#38BDF8"),
			AccentBright: EgoColor.FromHex("#7DD3FC"),
			AccentDark: EgoColor.FromHex("#0284C7"),
			AccentGlow: EgoColor.FromRgba(56, 189, 248, 140),
			AccentTileTop: EgoColor.FromRgba(8, 26, 48, 248),
			AccentTileBot: EgoColor.FromRgba(14, 72, 118, 244),
			AccentSelectedTint: EgoColor.FromRgba(14, 48, 86, 242),
			TextOnAccent: EgoColor.FromHex("#031524"),
			CyanRule: EgoColor.FromHex("#818CF8"),
			CyanBright: EgoColor.FromHex("#A5B4FC"),
			CyanGlow: EgoColor.FromRgba(129, 140, 248, 135),
			CyanHairline: EgoColor.FromRgba(74, 116, 194, 165),
			SilverBorder: EgoColor.FromHex("#8EA8CC"),
			SilverBorderDim: EgoColor.FromRgba(92, 124, 174, 165),
			Gold: EgoColor.FromHex("#FCD34D"),
			Mint: EgoColor.FromHex("#5EEAD4"),
			Violet: EgoColor.FromHex("#C4B5FD"),
			Danger: EgoColor.FromHex("#FB7185"),
			DangerBg: EgoColor.FromRgba(90, 20, 42, 244),
			CrimsonStripe: EgoColor.FromHex("#F43F5E"),
			TextPrimary: EgoColor.FromHex("#F1F5FF"),
			TextMuted: EgoColor.FromHex("#A3B8DC"),
			TextDim: EgoColor.FromHex("#6B83AE"),
			Ribbon1Start: EgoColor.FromRgba(24, 62, 128, 118),
			Ribbon1End: EgoColor.FromRgba(10, 20, 52, 36),
			Ribbon2Start: EgoColor.FromRgba(58, 44, 132, 74),
			Ribbon2End: EgoColor.FromRgba(8, 16, 40, 0),
			Ribbon3Start: EgoColor.FromRgba(14, 82, 128, 76),
			Ribbon3End: EgoColor.FromRgba(48, 36, 112, 92),
			TopGlowStart: EgoColor.FromRgba(56, 189, 248, 110),
			TopGlowEnd: EgoColor.FromRgba(129, 140, 248, 85)),

		// 3. Crimson Obsidian (High-Energy Competitive Arena)
		new EgoProThemePalette(
			Id: "crimson_obsidian",
			Name: "绯红暗曜",
			Subtitle: "炽曜黑铁 · 绯红高能与烈焰琥珀",
			IsLight: false,
			BgVoid: EgoColor.FromRgba(12, 6, 10, 254),
			BgCyberTop: EgoColor.FromRgba(34, 12, 20, 254),
			BgCyberBot: EgoColor.FromRgba(12, 6, 10, 254),
			BgSteelTop: EgoColor.FromRgba(44, 18, 26, 246),
			BgSteelBot: EgoColor.FromRgba(22, 10, 14, 248),
			BgSteelDeep: EgoColor.FromRgba(20, 9, 14, 244),
			BgModalTop: EgoColor.FromRgba(48, 20, 28, 250),
			BgModalBot: EgoColor.FromRgba(18, 8, 12, 252),
			BgHeaderBar: EgoColor.FromRgba(18, 8, 12, 244),
			BgBlackBtn: EgoColor.FromRgba(16, 8, 12, 248),
			BgBlackBtnHover: EgoColor.FromRgba(46, 20, 28, 248),
			BgInputDark: EgoColor.FromRgba(30, 15, 20, 244),
			BgTabInactive: EgoColor.FromRgba(50, 22, 32, 240),
			BgSubmenuPanel: EgoColor.FromRgba(32, 13, 20, 252),
			BgSubmenuRow: EgoColor.FromRgba(50, 22, 32, 244),
			BgSubmenuRowHover: EgoColor.FromRgba(72, 30, 44, 248),
			BgSettingCard: EgoColor.FromRgba(18, 9, 13, 238),
			BgSettingCardHover: EgoColor.FromRgba(32, 15, 22, 246),
			BackdropDim: EgoColor.FromRgba(10, 4, 8, 208),
			PanelGlass: EgoColor.FromRgba(26, 11, 16, 226),
			PanelGlassHover: EgoColor.FromRgba(48, 20, 30, 238),
			RailTrackBg: EgoColor.FromRgba(78, 44, 54, 220),
			Accent: EgoColor.FromHex("#FF4D6D"),
			AccentBright: EgoColor.FromHex("#FF758F"),
			AccentDark: EgoColor.FromHex("#C9184A"),
			AccentGlow: EgoColor.FromRgba(255, 77, 109, 145),
			AccentTileTop: EgoColor.FromRgba(46, 12, 22, 248),
			AccentTileBot: EgoColor.FromRgba(110, 22, 46, 244),
			AccentSelectedTint: EgoColor.FromRgba(82, 18, 36, 242),
			TextOnAccent: EgoColor.FromHex("#FFFFFF"),
			CyanRule: EgoColor.FromHex("#F59E0B"),
			CyanBright: EgoColor.FromHex("#FCD34D"),
			CyanGlow: EgoColor.FromRgba(245, 158, 11, 135),
			CyanHairline: EgoColor.FromRgba(174, 82, 98, 165),
			SilverBorder: EgoColor.FromHex("#B58E98"),
			SilverBorderDim: EgoColor.FromRgba(148, 96, 108, 165),
			Gold: EgoColor.FromHex("#FBBF24"),
			Mint: EgoColor.FromHex("#4ADE80"),
			Violet: EgoColor.FromHex("#E879F9"),
			Danger: EgoColor.FromHex("#FF6B6B"),
			DangerBg: EgoColor.FromRgba(108, 22, 32, 244),
			CrimsonStripe: EgoColor.FromHex("#FF2E54"),
			TextPrimary: EgoColor.FromHex("#FFF5F7"),
			TextMuted: EgoColor.FromHex("#D6B2BC"),
			TextDim: EgoColor.FromHex("#9A727E"),
			Ribbon1Start: EgoColor.FromRgba(108, 24, 48, 112),
			Ribbon1End: EgoColor.FromRgba(28, 10, 18, 36),
			Ribbon2Start: EgoColor.FromRgba(118, 52, 22, 68),
			Ribbon2End: EgoColor.FromRgba(22, 8, 12, 0),
			Ribbon3Start: EgoColor.FromRgba(92, 20, 42, 74),
			Ribbon3End: EgoColor.FromRgba(62, 18, 52, 90),
			TopGlowStart: EgoColor.FromRgba(255, 77, 109, 115),
			TopGlowEnd: EgoColor.FromRgba(245, 158, 11, 80)),

		// 4. Sakura Twilight (Era / Gal Visual Novel Soft Violet-Rose)
		new EgoProThemePalette(
			Id: "sakura_twilight",
			Name: "樱夜暮光",
			Subtitle: "黛紫夜幕 · 樱粉柔光（剧情 / 角色编缉推荐）",
			IsLight: false,
			BgVoid: EgoColor.FromRgba(14, 10, 24, 254),
			BgCyberTop: EgoColor.FromRgba(30, 20, 52, 254),
			BgCyberBot: EgoColor.FromRgba(14, 10, 26, 254),
			BgSteelTop: EgoColor.FromRgba(40, 26, 66, 246),
			BgSteelBot: EgoColor.FromRgba(20, 14, 36, 248),
			BgSteelDeep: EgoColor.FromRgba(18, 12, 34, 244),
			BgModalTop: EgoColor.FromRgba(44, 28, 70, 250),
			BgModalBot: EgoColor.FromRgba(18, 12, 32, 252),
			BgHeaderBar: EgoColor.FromRgba(18, 12, 32, 244),
			BgBlackBtn: EgoColor.FromRgba(18, 12, 30, 248),
			BgBlackBtnHover: EgoColor.FromRgba(46, 30, 72, 248),
			BgInputDark: EgoColor.FromRgba(28, 20, 46, 244),
			BgTabInactive: EgoColor.FromRgba(46, 32, 74, 240),
			BgSubmenuPanel: EgoColor.FromRgba(28, 18, 48, 252),
			BgSubmenuRow: EgoColor.FromRgba(46, 30, 74, 244),
			BgSubmenuRowHover: EgoColor.FromRgba(64, 42, 98, 248),
			BgSettingCard: EgoColor.FromRgba(20, 14, 34, 238),
			BgSettingCardHover: EgoColor.FromRgba(34, 22, 56, 246),
			BackdropDim: EgoColor.FromRgba(10, 6, 20, 204),
			PanelGlass: EgoColor.FromRgba(26, 16, 44, 226),
			PanelGlassHover: EgoColor.FromRgba(44, 28, 70, 238),
			RailTrackBg: EgoColor.FromRgba(74, 54, 104, 220),
			Accent: EgoColor.FromHex("#F472B6"),
			AccentBright: EgoColor.FromHex("#F9A8D4"),
			AccentDark: EgoColor.FromHex("#DB2777"),
			AccentGlow: EgoColor.FromRgba(244, 114, 182, 140),
			AccentTileTop: EgoColor.FromRgba(46, 18, 42, 248),
			AccentTileBot: EgoColor.FromRgba(104, 32, 76, 244),
			AccentSelectedTint: EgoColor.FromRgba(76, 26, 62, 242),
			TextOnAccent: EgoColor.FromHex("#240615"),
			CyanRule: EgoColor.FromHex("#C084FC"),
			CyanBright: EgoColor.FromHex("#DDD6FE"),
			CyanGlow: EgoColor.FromRgba(192, 132, 252, 135),
			CyanHairline: EgoColor.FromRgba(148, 102, 198, 165),
			SilverBorder: EgoColor.FromHex("#B49EC8"),
			SilverBorderDim: EgoColor.FromRgba(134, 108, 168, 165),
			Gold: EgoColor.FromHex("#FDE68A"),
			Mint: EgoColor.FromHex("#6EE7B7"),
			Violet: EgoColor.FromHex("#D8B4FE"),
			Danger: EgoColor.FromHex("#FB7185"),
			DangerBg: EgoColor.FromRgba(96, 24, 48, 244),
			CrimsonStripe: EgoColor.FromHex("#F43F5E"),
			TextPrimary: EgoColor.FromHex("#FDF6FF"),
			TextMuted: EgoColor.FromHex("#CFC0E4"),
			TextDim: EgoColor.FromHex("#9682B2"),
			Ribbon1Start: EgoColor.FromRgba(96, 44, 128, 110),
			Ribbon1End: EgoColor.FromRgba(26, 16, 46, 36),
			Ribbon2Start: EgoColor.FromRgba(128, 46, 94, 72),
			Ribbon2End: EgoColor.FromRgba(18, 12, 34, 0),
			Ribbon3Start: EgoColor.FromRgba(74, 40, 124, 74),
			Ribbon3End: EgoColor.FromRgba(114, 38, 86, 88),
			TopGlowStart: EgoColor.FromRgba(244, 114, 182, 110),
			TopGlowEnd: EgoColor.FromRgba(192, 132, 252, 95)),

		// 5. Emerald Tactical (Low-Blue-Light Eye-Care Studio Theme)
		new EgoProThemePalette(
			Id: "emerald_tactical",
			Name: "翡翠战术",
			Subtitle: "暗松墨绿 · 护眼碧青与暖金",
			IsLight: false,
			BgVoid: EgoColor.FromRgba(5, 13, 11, 254),
			BgCyberTop: EgoColor.FromRgba(10, 28, 24, 254),
			BgCyberBot: EgoColor.FromRgba(5, 14, 12, 254),
			BgSteelTop: EgoColor.FromRgba(14, 42, 36, 246),
			BgSteelBot: EgoColor.FromRgba(7, 22, 19, 248),
			BgSteelDeep: EgoColor.FromRgba(7, 20, 18, 244),
			BgModalTop: EgoColor.FromRgba(16, 44, 38, 250),
			BgModalBot: EgoColor.FromRgba(7, 18, 16, 252),
			BgHeaderBar: EgoColor.FromRgba(7, 16, 14, 244),
			BgBlackBtn: EgoColor.FromRgba(7, 16, 14, 248),
			BgBlackBtnHover: EgoColor.FromRgba(18, 42, 36, 248),
			BgInputDark: EgoColor.FromRgba(14, 28, 24, 244),
			BgTabInactive: EgoColor.FromRgba(22, 50, 44, 240),
			BgSubmenuPanel: EgoColor.FromRgba(10, 30, 26, 252),
			BgSubmenuRow: EgoColor.FromRgba(18, 48, 40, 244),
			BgSubmenuRowHover: EgoColor.FromRgba(28, 68, 56, 248),
			BgSettingCard: EgoColor.FromRgba(8, 18, 16, 238),
			BgSettingCardHover: EgoColor.FromRgba(14, 30, 26, 246),
			BackdropDim: EgoColor.FromRgba(3, 10, 8, 206),
			PanelGlass: EgoColor.FromRgba(9, 22, 19, 226),
			PanelGlassHover: EgoColor.FromRgba(18, 42, 36, 238),
			RailTrackBg: EgoColor.FromRgba(44, 78, 68, 220),
			Accent: EgoColor.FromHex("#10B981"),
			AccentBright: EgoColor.FromHex("#34D399"),
			AccentDark: EgoColor.FromHex("#059669"),
			AccentGlow: EgoColor.FromRgba(16, 185, 129, 138),
			AccentTileTop: EgoColor.FromRgba(8, 30, 22, 248),
			AccentTileBot: EgoColor.FromRgba(16, 78, 56, 244),
			AccentSelectedTint: EgoColor.FromRgba(14, 58, 42, 242),
			TextOnAccent: EgoColor.FromHex("#021B12"),
			CyanRule: EgoColor.FromHex("#2DD4BF"),
			CyanBright: EgoColor.FromHex("#5EEAD4"),
			CyanGlow: EgoColor.FromRgba(45, 212, 191, 130),
			CyanHairline: EgoColor.FromRgba(52, 136, 118, 165),
			SilverBorder: EgoColor.FromHex("#84B2A6"),
			SilverBorderDim: EgoColor.FromRgba(86, 138, 124, 165),
			Gold: EgoColor.FromHex("#F5D06B"),
			Mint: EgoColor.FromHex("#6EE7B7"),
			Violet: EgoColor.FromHex("#A78BFA"),
			Danger: EgoColor.FromHex("#F87171"),
			DangerBg: EgoColor.FromRgba(88, 24, 28, 244),
			CrimsonStripe: EgoColor.FromHex("#EF4444"),
			TextPrimary: EgoColor.FromHex("#ECFDF5"),
			TextMuted: EgoColor.FromHex("#9EC7B8"),
			TextDim: EgoColor.FromHex("#689284"),
			Ribbon1Start: EgoColor.FromRgba(18, 76, 62, 108),
			Ribbon1End: EgoColor.FromRgba(8, 24, 20, 34),
			Ribbon2Start: EgoColor.FromRgba(24, 84, 58, 66),
			Ribbon2End: EgoColor.FromRgba(6, 18, 16, 0),
			Ribbon3Start: EgoColor.FromRgba(16, 72, 68, 72),
			Ribbon3End: EgoColor.FromRgba(22, 54, 48, 86),
			TopGlowStart: EgoColor.FromRgba(16, 185, 129, 105),
			TopGlowEnd: EgoColor.FromRgba(45, 212, 191, 80)),

		// 6. Ivory Daylight (Soft Warm Alabaster & Frosted Parchment — Zero Glare, Refined Light Theme)
		new EgoProThemePalette(
			Id: "ivory_daylight",
			Name: "象牙晨曦",
			Subtitle: "柔光象牙 · 暖羊皮纸质感与沉静黛蓝",
			IsLight: true,
			BgVoid: EgoColor.FromRgba(232, 226, 215, 255),          // #E8E2D7 warm alabaster canvas
			BgCyberTop: EgoColor.FromRgba(236, 231, 222, 255),      // #ECE7DE calm warm stone top
			BgCyberBot: EgoColor.FromRgba(225, 219, 207, 255),      // #E1DBCF soft parchment bottom
			BgSteelTop: EgoColor.FromRgba(242, 237, 228, 255),      // #F2EDE4 elevated warm linen
			BgSteelBot: EgoColor.FromRgba(234, 228, 217, 255),      // #EAE4D9
			BgSteelDeep: EgoColor.FromRgba(226, 220, 208, 255),     // #E2DCD0
			BgModalTop: EgoColor.FromRgba(244, 239, 230, 255),      // #F4EFE6 warm ivory paper (no pure #FFF glare!)
			BgModalBot: EgoColor.FromRgba(236, 230, 219, 255),      // #ECE6DB
			BgHeaderBar: EgoColor.FromRgba(241, 236, 226, 255),     // #F1ECE2
			BgBlackBtn: EgoColor.FromRgba(232, 225, 213, 255),      // #E8E1D5 soft warm sand button
			BgBlackBtnHover: EgoColor.FromRgba(223, 215, 201, 255), // #DFD7C9
			BgInputDark: EgoColor.FromRgba(246, 242, 234, 255),     // #F6F2EA subtle cream field
			BgTabInactive: EgoColor.FromRgba(227, 220, 208, 255),   // #E3DCD0
			BgSubmenuPanel: EgoColor.FromRgba(242, 237, 228, 255),  // #F2EDE4
			BgSubmenuRow: EgoColor.FromRgba(235, 229, 218, 255),    // #EBE5DA
			BgSubmenuRowHover: EgoColor.FromRgba(224, 219, 210, 255),
			BgSettingCard: EgoColor.FromRgba(243, 238, 229, 255),   // #F3EEE5
			BgSettingCardHover: EgoColor.FromRgba(236, 231, 221, 255),
			BackdropDim: EgoColor.FromRgba(26, 22, 18, 128),        // warm umber scrim
			PanelGlass: EgoColor.FromRgba(243, 238, 228, 224),      // ~88% frosted warm ivory
			PanelGlassHover: EgoColor.FromRgba(236, 230, 218, 240),
			RailTrackBg: EgoColor.FromRgba(209, 201, 187, 255),     // #D1C9BB
			Accent: EgoColor.FromHex("#2E5594"),                    // calm editorial slate-indigo
			AccentBright: EgoColor.FromHex("#24467E"),
			AccentDark: EgoColor.FromHex("#1D3866"),
			AccentGlow: EgoColor.FromRgba(46, 85, 148, 52),
			AccentTileTop: EgoColor.FromRgba(226, 233, 244, 255),
			AccentTileBot: EgoColor.FromRgba(212, 223, 239, 255),
			AccentSelectedTint: EgoColor.FromRgba(216, 226, 240, 255),
			TextOnAccent: EgoColor.FromHex("#F6F3ED"),
			CyanRule: EgoColor.FromHex("#1E6F7D"),                  // muted deep teal
			CyanBright: EgoColor.FromHex("#175C68"),
			CyanGlow: EgoColor.FromRgba(30, 111, 125, 48),
			CyanHairline: EgoColor.FromRgba(196, 186, 170, 220),    // warm bronze-taupe hairline
			SilverBorder: EgoColor.FromHex("#A69B89"),
			SilverBorderDim: EgoColor.FromRgba(194, 184, 168, 210),
			Gold: EgoColor.FromHex("#9A6316"),                      // antique warm bronze-gold
			Mint: EgoColor.FromHex("#236B52"),                      // muted sage-emerald
			Violet: EgoColor.FromHex("#6B468A"),                    // muted wisteria-plum
			Danger: EgoColor.FromHex("#B83333"),
			DangerBg: EgoColor.FromRgba(244, 222, 220, 255),
			CrimsonStripe: EgoColor.FromHex("#B83333"),
			TextPrimary: EgoColor.FromHex("#22252C"),               // soft charcoal ink (~11.8:1)
			TextMuted: EgoColor.FromHex("#52555E"),                 // warm slate (~6.1:1)
			TextDim: EgoColor.FromHex("#6D6F78"),                   // subtle taupe-slate (~4.5:1)
			Ribbon1Start: EgoColor.FromRgba(198, 184, 158, 66),
			Ribbon1End: EgoColor.FromRgba(236, 231, 222, 0),
			Ribbon2Start: EgoColor.FromRgba(184, 198, 218, 52),
			Ribbon2End: EgoColor.FromRgba(236, 231, 222, 0),
			Ribbon3Start: EgoColor.FromRgba(214, 198, 172, 58),
			Ribbon3End: EgoColor.FromRgba(236, 231, 222, 0),
			TopGlowStart: EgoColor.FromRgba(46, 85, 148, 72),
			TopGlowEnd: EgoColor.FromRgba(154, 99, 22, 54)),
	];

	private static EgoProThemePalette s_current = s_presets[0];
	private static EgoThemeVars s_activeVars = s_presets[0].BuildEgoThemeVars();
	private static int s_revision = 1;

	static EgoProThemes()
	{
		SyncOrbitalPalette(s_current);
	}

	private static void SyncOrbitalPalette(EgoProThemePalette t)
	{
		// Harmonize Exploration / Overworld / Dossier orbital primitives directly with active global theme!
		// Light theme uses airy warm frosted glass (0.85..0.90) instead of harsh opaque white stickers.
		EgoColor surfaceTop = t.BgModalTop.WithAlpha(t.IsLight ? 0.86f : 0.90f);
		EgoColor surfaceBot = t.BgModalBot.WithAlpha(t.IsLight ? 0.90f : 0.94f);
		EgoColor elevated = t.BgSubmenuRow.WithAlpha(t.IsLight ? 0.88f : 0.92f);
		EgoColor pill = t.BgBlackBtn.WithAlpha(t.IsLight ? 0.86f : 0.88f);
		EgoColor pillHover = t.BgBlackBtnHover.WithAlpha(t.IsLight ? 0.94f : 0.94f);
		EgoColor selected = t.AccentSelectedTint.WithAlpha(t.IsLight ? 0.92f : 0.94f);
		EgoColor scrim = t.BackdropDim;
		EgoColor textBody = EgoColor.Lerp(t.TextPrimary, t.TextMuted, 0.22f);

		EgoOrbitalPalette.ApplyPalette(
			canvasVoid: t.BgVoid,
			surfaceTop: surfaceTop,
			surfaceBot: surfaceBot,
			elevated: elevated,
			pill: pill,
			pillHover: pillHover,
			selectedSurface: selected,
			scrim: scrim,
			primaryAccent: t.AccentBright,
			softAccent: t.CyanBright,
			gold: t.Gold,
			emerald: t.Mint,
			rose: t.Violet,
			danger: t.Danger,
			borderDim: t.SilverBorderDim,
			trackRing: t.RailTrackBg,
			textBright: t.TextPrimary,
			textBody: textBody,
			textMuted: t.TextMuted,
			textDim: t.TextDim);
	}

	/// <summary>全局 Toast 反馈队列（任意宿主或回调均可直接推送，由活动顶层画布自动渲染与定时消失）。</summary>
	public static EgoToastQueue GlobalToasts { get; } = new() { MaxVisible = 3 };

	public static IReadOnlyList<EgoProThemePalette> Presets => s_presets;
	public static EgoProThemePalette Current => s_current;
	public static EgoThemeVars ActiveThemeVars => s_activeVars;
	public static string ActiveId => s_current.Id;
	public static int Revision => s_revision;

	public static event Action<EgoProThemePalette>? ThemeChanged;

	/// <summary>全局减弱动态效果状态（无障碍与省电，自动同步至所有存活的 <see cref="EgoGuiCanvasHost"/>）。</summary>
	public static bool GlobalReducedMotion { get; private set; }
	public static event Action<bool>? ReducedMotionChanged;

	/// <summary>可选持久化钩子（由 <see cref="BackendBridge"/> 注入），任意界面切主题均可自动写入本地配置。</summary>
	public static Action<string>? PersistThemeCallback { get; set; }
	/// <summary>可选持久化钩子（由 <see cref="BackendBridge"/> 注入），切换减弱动态效果时自动写入本地配置。</summary>
	public static Action<bool>? PersistReducedMotionCallback { get; set; }

	public static void SetReducedMotion(bool enabled, bool showToast = false, bool persist = false)
	{
		bool changed = GlobalReducedMotion != enabled;
		GlobalReducedMotion = enabled;
		if (changed)
			ReducedMotionChanged?.Invoke(enabled);
		if (persist)
			PersistReducedMotionCallback?.Invoke(enabled);
		if (showToast)
			NotifyToast(enabled ? "已开启减弱动态效果" : "已恢复完整动态效果", enabled ? "关闭震屏/闪白并开启空闲省电" : "已恢复星轨流光与平滑过渡动效", EgoStatusIntent.Info, 2.2f);
	}

	public static string NormalizeId(string? id)
	{
		if (string.IsNullOrWhiteSpace(id))
			return DefaultThemeId;
		string key = id.Trim().ToLowerInvariant();
		for (int i = 0; i < s_presets.Length; i++)
		{
			if (string.Equals(s_presets[i].Id, key, StringComparison.OrdinalIgnoreCase))
				return s_presets[i].Id;
		}
		return DefaultThemeId;
	}

	public static EgoProThemePalette Find(string? id)
	{
		string norm = NormalizeId(id);
		for (int i = 0; i < s_presets.Length; i++)
		{
			if (string.Equals(s_presets[i].Id, norm, StringComparison.OrdinalIgnoreCase))
				return s_presets[i];
		}
		return s_presets[0];
	}

	public static bool SetActive(string? id, bool showToast = false, bool persist = false)
	{
		EgoProThemePalette target = Find(id);
		bool changed = !string.Equals(s_current.Id, target.Id, StringComparison.OrdinalIgnoreCase);
		s_current = target;
		s_activeVars = target.BuildEgoThemeVars();
		SyncOrbitalPalette(target);
		if (changed)
		{
			s_revision++;
			ThemeChanged?.Invoke(target);
		}
		if (persist)
			PersistThemeCallback?.Invoke(target.Id);
		if (showToast)
			NotifyToast($"已切换主题：{target.Name}", target.Subtitle, EgoStatusIntent.Info, 2.4f);
		return changed;
	}

	public static string CycleNext(bool showToast = true, bool persist = true)
	{
		int idx = 0;
		for (int i = 0; i < s_presets.Length; i++)
		{
			if (string.Equals(s_presets[i].Id, s_current.Id, StringComparison.OrdinalIgnoreCase))
			{
				idx = i;
				break;
			}
		}
		EgoProThemePalette next = s_presets[(idx + 1) % s_presets.Length];
		SetActive(next.Id, showToast, persist);
		return next.Id;
	}

	public static void NotifyToast(string title, string description = "", EgoStatusIntent intent = EgoStatusIntent.Info, float durationSec = 2.8f)
	{
		GlobalToasts.Push(title, description, intent, durationSec);
	}
}
