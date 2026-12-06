using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组模块主题门面（现已组件化委托至全局 <see cref="CyberTokens"/> 与 <see cref="CyberPrimitives"/>），
/// 额外保留卡组专属的程序化 3D 卡盒与 3 卡扇形封面展台图元。
/// </summary>
public static class DeckEditorTheme
{
	// Palette forwards to unified CyberTokens (zero duplication)
	public static EgoColor BgVoid => CyberTokens.BgVoid;
	public static EgoColor BgCyberTop => CyberTokens.BgCyberTop;
	public static EgoColor BgCyberBot => CyberTokens.BgCyberBot;
	public static EgoColor BgSteelTop => CyberTokens.BgSteelTop;
	public static EgoColor BgSteelBot => CyberTokens.BgSteelBot;
	public static EgoColor BgSteelDeep => CyberTokens.BgSteelDeep;
	public static EgoColor BgModalTop => CyberTokens.BgModalTop;
	public static EgoColor BgModalBot => CyberTokens.BgModalBot;
	public static EgoColor BgHeaderBar => CyberTokens.BgHeaderBar;
	public static EgoColor BgBlackBtn => CyberTokens.BgBlackBtn;
	public static EgoColor BgBlackBtnHover => CyberTokens.BgBlackBtnHover;
	public static EgoColor BgInputDark => CyberTokens.BgInputDark;
	public static EgoColor BgTabInactive => CyberTokens.BgTabInactive;
	public static EgoColor BgSubmenuPanel => CyberTokens.BgSubmenuPanel;
	public static EgoColor BgSubmenuRow => CyberTokens.BgSubmenuRow;
	public static EgoColor BgSubmenuRowHover => CyberTokens.BgSubmenuRowHover;
	public static EgoColor BackdropDim => CyberTokens.BackdropDim;

	public static EgoColor Lime => CyberTokens.Lime;
	public static EgoColor LimeBright => CyberTokens.LimeBright;
	public static EgoColor LimeDark => CyberTokens.LimeDark;
	public static EgoColor LimeGlow => CyberTokens.LimeGlow;
	public static EgoColor LimeTileTop => CyberTokens.LimeTileTop;
	public static EgoColor LimeTileBot => CyberTokens.LimeTileBot;
	public static EgoColor LimeSelectedTint => CyberTokens.LimeSelectedTint;
	public static EgoColor LimeTextDark => CyberTokens.LimeTextDark;

	public static EgoColor CyanRule => CyberTokens.CyanRule;
	public static EgoColor CyanBright => CyberTokens.CyanBright;
	public static EgoColor CyanGlow => CyberTokens.CyanGlow;
	public static EgoColor CyanHairline => CyberTokens.CyanHairline;
	public static EgoColor SilverBorder => CyberTokens.SilverBorder;
	public static EgoColor SilverBorderDim => CyberTokens.SilverBorderDim;

	public static EgoColor Gold => CyberTokens.Gold;
	public static EgoColor Mint => CyberTokens.Mint;
	public static EgoColor Violet => CyberTokens.Violet;
	public static EgoColor Danger => CyberTokens.Danger;
	public static EgoColor DangerBg => CyberTokens.DangerBg;
	public static EgoColor TextPrimary => CyberTokens.TextPrimary;
	public static EgoColor TextMuted => CyberTokens.TextMuted;
	public static EgoColor TextDim => CyberTokens.TextDim;

	// Shared Primitive Forwards
	public static void RenderCyberBackdrop(EgoUi ui, float vpW, float vpH, string prefix) =>
		CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, prefix);

	public static bool RenderCircleBackButton(EgoUi ui, string id, float size = 38f) =>
		CyberPrimitives.CircleBackButton(ui, id, size);

	public static bool RenderCircleCloseButton(EgoUi ui, string id, float size = 40f) =>
		CyberPrimitives.CircleCloseButton(ui, id, size);

	public static void RenderCyanGlowDivider(EgoUi ui, string id, float width) =>
		CyberPrimitives.CyanGlowDivider(ui, id, width);

	public static bool RenderChamferSlashButton(
		EgoUi ui, string id, string label, float width, float height,
		bool primary = false, bool danger = false, float fontSize = 14.5f,
		CyberIcon icon = CyberIcon.None, string? keyHint = null) =>
		CyberPrimitives.ChamferSlashButton(ui, id, label, width, height, primary, danger, fontSize, icon, keyHint);

	public static bool RenderOvalPillButton(
		EgoUi ui, string id, string label, float width, float height,
		bool activeLime = false, EgoColor? borderOverride = null, float fontSize = 14.5f,
		CyberIcon icon = CyberIcon.None) =>
		CyberPrimitives.OvalPillButton(ui, id, label, width, height, activeLime, borderOverride, fontSize, icon);

	public static bool RenderSubmenuRow(
		EgoUi ui, string id, string label, float width, float height = 50f,
		string? rightHint = null, bool accentPrimary = false) =>
		CyberPrimitives.SubmenuRow(ui, id, label, width, height, rightHint, accentPrimary);

	public static void RenderTechCornerBrackets(EgoUi ui, string id, float width, float height, EgoColor? col = null) =>
		CyberPrimitives.TechCornerBrackets(ui, id, width, height, col);

	public static void RenderAttributeBadge(EgoUi ui, string id, NamedCard card, float size = 26f) =>
		CyberPrimitives.AttributeBadge(ui, id, card, size);

	public static (string Glyph, EgoColor Bg, EgoColor Rim) ResolveAttributeVisual(NamedCard card) =>
		CyberTokens.ResolveAttributeVisual(card);

	public static (EgoColor Start, EgoColor End, EgoColor Border) ResolveCardHeaderGradient(int cardType) =>
		CyberTokens.ResolveCardHeaderGradient(cardType);

	// Deck-Specific Procedural Showcase Graphics (delegated to shared CyberDeckBoxCard)
	public static EgoColor ResolveDeckCaseColor(DeckCosmeticsCatalog? catalog, string deckId, int explicitCaseId = -1) =>
		CyberDeckBoxCard.ResolveDeckCaseColor(catalog, deckId, explicitCaseId);

	public static void RenderDeckShowcaseGraphic(
		EgoUi ui,
		string id,
		float w,
		float h,
		EgoColor caseColor,
		IReadOnlyList<int> pickupCodes,
		DeckEditorViews.Callbacks cb) =>
		CyberDeckBoxCard.RenderShowcaseGraphic(ui, id, w, h, caseColor, pickupCodes, code =>
		{
			NamedCard? nc = cb.LookupCard(code);
			ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, nc?.Type ?? 0, nc?.Attribute ?? 0, false);
			return new CyberDeckBoxCard.CardVisual(tex, nc?.Type ?? 0);
		});
}
