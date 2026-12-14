using EgoGui.Core;
using EgoPro.Backend.Content;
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
	// AccentBright 也用于正文高亮。只在它能衬托按钮文字时用于悬停底色。
	public EgoColor AccentHover { get; } = EgoColor.ContrastRatio(AccentBright, TextOnAccent) >= 4.5f
		? AccentBright
		: EgoColor.Lerp(Accent, TextOnAccent.RelativeLuminance() < Accent.RelativeLuminance() ? EgoColor.White : EgoColor.Black, 0.18f);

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
			.SetColor("--accent-hover", AccentHover)
			.SetColor("--accent-foreground", TextOnAccent)
			.SetColor("--accent-soft", AccentSelectedTint)
			.SetColor("--success", Mint)
			.SetColor("--success-foreground", TextOnAccent.EnsureReadableOn(Mint))
			.SetColor("--warning", Gold)
			.SetColor("--warning-foreground", EgoColor.FromHex("#1A1202").EnsureReadableOn(Gold))
			.SetColor("--danger", Danger)
			.SetColor("--danger-foreground", EgoColor.White.EnsureReadableOn(Danger))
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
			.SetColor("--orbital-surface-top", BgModalTop)
			.SetColor("--orbital-surface-bot", BgModalBot)
			.SetColor("--orbital-elevated", BgSubmenuRow)
			.SetColor("--orbital-pill", BgBlackBtn)
			.SetColor("--orbital-pill-hover", BgBlackBtnHover)
			.SetColor("--orbital-selected", AccentSelectedTint)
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
	public const string DefaultThemeId = EgoPro.Backend.LauncherUserSettings.DefaultUiTheme;

	// 未挂载数据目录时使用浅空蓝。正常启动时由外部 EraScript 覆盖。
	private static readonly EgoProThemePalette Fallback = new(
		Id: DefaultThemeId,
		Name: "浅空蓝",
		Subtitle: "浅蓝底色 · 墨蓝文字",
		IsLight: true,
		BgVoid: EgoColor.FromHex("#B8D0E1"),
		BgCyberTop: EgoColor.FromHex("#ADD8E6"),
		BgCyberBot: EgoColor.FromHex("#B8D0E1"),
		BgSteelTop: EgoColor.FromHex("#F4FBFF"),
		BgSteelBot: EgoColor.FromHex("#D5EAF3"),
		BgSteelDeep: EgoColor.FromHex("#C0D9E9"),
		BgModalTop: EgoColor.FromHex("#F1FAFD"),
		BgModalBot: EgoColor.FromHex("#D2E8F2"),
		BgHeaderBar: EgoColor.FromHex("#ADD8E6FA"),
		BgBlackBtn: EgoColor.FromHex("#EAF6FB"),
		BgBlackBtnHover: EgoColor.FromHex("#C2E8F5"),
		BgInputDark: EgoColor.FromHex("#F6FBFE"),
		BgTabInactive: EgoColor.FromHex("#D4E7F1"),
		BgSubmenuPanel: EgoColor.FromHex("#E5F3FAFC"),
		BgSubmenuRow: EgoColor.FromHex("#E4F3FA"),
		BgSubmenuRowHover: EgoColor.FromHex("#CDE9F5"),
		BgSettingCard: EgoColor.FromHex("#9FBFDC"),
		BgSettingCardHover: EgoColor.FromHex("#B7DDED"),
		BackdropDim: EgoColor.FromHex("#0D263F94"),
		PanelGlass: EgoColor.FromHex("#ADD8E6F7"),
		PanelGlassHover: EgoColor.FromHex("#C8ECF7FA"),
		RailTrackBg: EgoColor.FromHex("#92B2CA"),
		Accent: EgoColor.FromHex("#69A5D3"),
		AccentBright: EgoColor.FromHex("#16446B"),
		AccentDark: EgoColor.FromHex("#5F99C8"),
		AccentGlow: EgoColor.FromHex("#4087BE46"),
		AccentTileTop: EgoColor.FromHex("#E0F3FA"),
		AccentTileBot: EgoColor.FromHex("#B8D0E1"),
		AccentSelectedTint: EgoColor.FromHex("#9FBFDC"),
		TextOnAccent: EgoColor.FromHex("#071B2E"),
		CyanRule: EgoColor.FromHex("#28638C"),
		CyanBright: EgoColor.FromHex("#113F60"),
		CyanGlow: EgoColor.FromHex("#69A5D34A"),
		CyanHairline: EgoColor.FromHex("#8EB5CE"),
		SilverBorder: EgoColor.FromHex("#668FAB"),
		SilverBorderDim: EgoColor.FromHex("#86A9C3"),
		Gold: EgoColor.FromHex("#643700"),
		Mint: EgoColor.FromHex("#004737"),
		Violet: EgoColor.FromHex("#413978"),
		Danger: EgoColor.FromHex("#8B1536"),
		DangerBg: EgoColor.FromHex("#FFE8EE"),
		CrimsonStripe: EgoColor.FromHex("#BB264B"),
		TextPrimary: EgoColor.FromHex("#13283B"),
		TextMuted: EgoColor.FromHex("#253F56"),
		TextDim: EgoColor.FromHex("#304760"),
		Ribbon1Start: EgoColor.FromHex("#69A5D340"),
		Ribbon1End: EgoColor.FromHex("#E4FAFF00"),
		Ribbon2Start: EgoColor.FromHex("#FFFFFF99"),
		Ribbon2End: EgoColor.FromHex("#FFFFFF07"),
		Ribbon3Start: EgoColor.FromHex("#9FBFDC70"),
		Ribbon3End: EgoColor.FromHex("#ADD8E600"),
		TopGlowStart: EgoColor.FromHex("#ADD8E6D9"),
		TopGlowEnd: EgoColor.FromHex("#C3EDF62A"));

	private static EgoProThemePalette[] s_presets = [Fallback];
	private static IReadOnlyDictionary<string, string>? s_colors;
	private static EgoProThemePalette s_current = s_presets[0];
	private static EgoThemeVars s_activeVars = s_presets[0].BuildEgoThemeVars();
	private static int s_revision = 1;

	static EgoProThemes()
	{
		SyncOrbitalPalette(s_current);
	}

	private static void SyncOrbitalPalette(EgoProThemePalette t)
	{
		// 与 EgoGui 的主题表使用同一层级，避免舞台底图透过文字。
		EgoColor surfaceTop = t.BgModalTop;
		EgoColor surfaceBot = t.BgModalBot;
		EgoColor elevated = t.BgSubmenuRow;
		EgoColor pill = t.BgBlackBtn;
		EgoColor pillHover = t.BgBlackBtnHover;
		EgoColor selected = t.AccentSelectedTint;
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

	public static EgoColor Color(string key, EgoColor fallback) =>
		s_colors is not null && s_colors.TryGetValue(key, out string? value) ? EgoColor.FromHex(value, fallback) : fallback;

	private static Dictionary<string, EraUiThemeDef> s_definitions = new(StringComparer.OrdinalIgnoreCase);

	internal static void LoadCatalog(EraGameContentSnapshot content, string selectedId)
	{
		s_definitions = content.UiThemes.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
		var presets = new List<EgoProThemePalette>();
		if (!s_definitions.ContainsKey(DefaultThemeId)) presets.Add(Fallback);
		foreach (var theme in content.UiThemes)
		{
			EgoColor Read(string key, EgoColor fallback) =>
				theme.Colors.TryGetValue(key, out string? value) ? EgoColor.FromHex(value, fallback) : fallback;

			presets.Add(new EgoProThemePalette(
				theme.Id, content.UiText($"ui.theme.{theme.Id}.name", theme.Name),
				content.UiText($"ui.theme.{theme.Id}.subtitle", theme.Subtitle), theme.IsLight,
				BgVoid: Read("BgVoid", Fallback.BgVoid),
				BgCyberTop: Read("BgCyberTop", Fallback.BgCyberTop),
				BgCyberBot: Read("BgCyberBot", Fallback.BgCyberBot),
				BgSteelTop: Read("BgSteelTop", Fallback.BgSteelTop),
				BgSteelBot: Read("BgSteelBot", Fallback.BgSteelBot),
				BgSteelDeep: Read("BgSteelDeep", Fallback.BgSteelDeep),
				BgModalTop: Read("BgModalTop", Fallback.BgModalTop),
				BgModalBot: Read("BgModalBot", Fallback.BgModalBot),
				BgHeaderBar: Read("BgHeaderBar", Fallback.BgHeaderBar),
				BgBlackBtn: Read("BgBlackBtn", Fallback.BgBlackBtn),
				BgBlackBtnHover: Read("BgBlackBtnHover", Fallback.BgBlackBtnHover),
				BgInputDark: Read("BgInputDark", Fallback.BgInputDark),
				BgTabInactive: Read("BgTabInactive", Fallback.BgTabInactive),
				BgSubmenuPanel: Read("BgSubmenuPanel", Fallback.BgSubmenuPanel),
				BgSubmenuRow: Read("BgSubmenuRow", Fallback.BgSubmenuRow),
				BgSubmenuRowHover: Read("BgSubmenuRowHover", Fallback.BgSubmenuRowHover),
				BgSettingCard: Read("BgSettingCard", Fallback.BgSettingCard),
				BgSettingCardHover: Read("BgSettingCardHover", Fallback.BgSettingCardHover),
				BackdropDim: Read("BackdropDim", Fallback.BackdropDim),
				PanelGlass: Read("PanelGlass", Fallback.PanelGlass),
				PanelGlassHover: Read("PanelGlassHover", Fallback.PanelGlassHover),
				RailTrackBg: Read("RailTrackBg", Fallback.RailTrackBg),
				Accent: Read("Accent", Fallback.Accent),
				AccentBright: Read("AccentBright", Fallback.AccentBright),
				AccentDark: Read("AccentDark", Fallback.AccentDark),
				AccentGlow: Read("AccentGlow", Fallback.AccentGlow),
				AccentTileTop: Read("AccentTileTop", Fallback.AccentTileTop),
				AccentTileBot: Read("AccentTileBot", Fallback.AccentTileBot),
				AccentSelectedTint: Read("AccentSelectedTint", Fallback.AccentSelectedTint),
				TextOnAccent: Read("TextOnAccent", Fallback.TextOnAccent),
				CyanRule: Read("CyanRule", Fallback.CyanRule),
				CyanBright: Read("CyanBright", Fallback.CyanBright),
				CyanGlow: Read("CyanGlow", Fallback.CyanGlow),
				CyanHairline: Read("CyanHairline", Fallback.CyanHairline),
				SilverBorder: Read("SilverBorder", Fallback.SilverBorder),
				SilverBorderDim: Read("SilverBorderDim", Fallback.SilverBorderDim),
				Gold: Read("Gold", Fallback.Gold),
				Mint: Read("Mint", Fallback.Mint),
				Violet: Read("Violet", Fallback.Violet),
				Danger: Read("Danger", Fallback.Danger),
				DangerBg: Read("DangerBg", Fallback.DangerBg),
				CrimsonStripe: Read("CrimsonStripe", Fallback.CrimsonStripe),
				TextPrimary: Read("TextPrimary", Fallback.TextPrimary),
				TextMuted: Read("TextMuted", Fallback.TextMuted),
				TextDim: Read("TextDim", Fallback.TextDim),
				Ribbon1Start: Read("Ribbon1Start", Fallback.Ribbon1Start),
				Ribbon1End: Read("Ribbon1End", Fallback.Ribbon1End),
				Ribbon2Start: Read("Ribbon2Start", Fallback.Ribbon2Start),
				Ribbon2End: Read("Ribbon2End", Fallback.Ribbon2End),
				Ribbon3Start: Read("Ribbon3Start", Fallback.Ribbon3Start),
				Ribbon3End: Read("Ribbon3End", Fallback.Ribbon3End),
				TopGlowStart: Read("TopGlowStart", Fallback.TopGlowStart),
				TopGlowEnd: Read("TopGlowEnd", Fallback.TopGlowEnd)));
		}
		s_presets = presets.ToArray();
		SetActive(selectedId, refresh: true);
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

	public static bool SetActive(string? id, bool showToast = false, bool persist = false, bool refresh = false)
	{
		EgoProThemePalette target = Find(id);
		bool changed = !string.Equals(s_current.Id, target.Id, StringComparison.OrdinalIgnoreCase);
		s_current = target;
		s_colors = s_definitions.GetValueOrDefault(target.Id)?.Colors;
		s_activeVars = target.BuildEgoThemeVars();
		SyncOrbitalPalette(target);
		if (changed || refresh)
		{
			s_revision++;
			ThemeChanged?.Invoke(target);
		}
		if (persist)
			PersistThemeCallback?.Invoke(target.Id);
		if (showToast)
			NotifyToast($"已切换配色 · {target.Name}", target.Subtitle, EgoStatusIntent.Info, 2.4f);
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
