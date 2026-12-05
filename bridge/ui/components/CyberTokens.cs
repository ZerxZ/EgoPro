using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 全局统一赛博电竞风 UI 设计令牌与基础视觉解析器（零第三方版权资产，全模块共享）。
/// 被卡组大厅、卡组编辑器、决斗 HUD、游戏设置、弹窗与 Gal/VN 舞台共同复用。
/// </summary>
public static class CyberTokens
{
	// Core Cyber Obsidian + Deep Steel + Modal Glass Palette
	public static readonly EgoColor BgVoid = EgoColor.FromRgba(5, 7, 15, 254);
	public static readonly EgoColor BgCyberTop = EgoColor.FromRgba(10, 16, 38, 254);
	public static readonly EgoColor BgCyberBot = EgoColor.FromRgba(5, 8, 18, 254);
	public static readonly EgoColor BgSteelTop = EgoColor.FromRgba(15, 38, 60, 246);
	public static readonly EgoColor BgSteelBot = EgoColor.FromRgba(7, 18, 32, 248);
	public static readonly EgoColor BgSteelDeep = EgoColor.FromRgba(7, 17, 30, 244);
	public static readonly EgoColor BgModalTop = EgoColor.FromRgba(18, 40, 58, 250);
	public static readonly EgoColor BgModalBot = EgoColor.FromRgba(6, 13, 22, 252);
	public static readonly EgoColor BgHeaderBar = EgoColor.FromRgba(7, 11, 20, 244);
	public static readonly EgoColor BgBlackBtn = EgoColor.FromRgba(5, 8, 14, 248);
	public static readonly EgoColor BgBlackBtnHover = EgoColor.FromRgba(18, 29, 44, 248);
	public static readonly EgoColor BgInputDark = EgoColor.FromRgba(24, 30, 40, 244);
	public static readonly EgoColor BgTabInactive = EgoColor.FromRgba(26, 44, 66, 240);
	public static readonly EgoColor BgSubmenuPanel = EgoColor.FromRgba(11, 27, 44, 252);
	public static readonly EgoColor BgSubmenuRow = EgoColor.FromRgba(22, 46, 68, 244);
	public static readonly EgoColor BgSubmenuRowHover = EgoColor.FromRgba(32, 64, 92, 248);
	public static readonly EgoColor BgSettingCard = EgoColor.FromRgba(7, 10, 16, 238);
	public static readonly EgoColor BgSettingCardHover = EgoColor.FromRgba(12, 20, 30, 246);
	public static readonly EgoColor BackdropDim = EgoColor.FromRgba(3, 6, 14, 204);

	// Signature Acid-Lime Accent
	public static readonly EgoColor Lime = EgoColor.FromHex("#B6E618");
	public static readonly EgoColor LimeBright = EgoColor.FromHex("#D0FA24");
	public static readonly EgoColor LimeDark = EgoColor.FromHex("#88B80A");
	public static readonly EgoColor LimeGlow = EgoColor.FromRgba(184, 238, 24, 135);
	public static readonly EgoColor LimeTileTop = EgoColor.FromRgba(8, 20, 10, 248);
	public static readonly EgoColor LimeTileBot = EgoColor.FromRgba(54, 88, 14, 244);
	public static readonly EgoColor LimeSelectedTint = EgoColor.FromRgba(34, 54, 10, 242);
	public static readonly EgoColor LimeTextDark = EgoColor.FromHex("#0A1204");

	// Electric Cyan & Metallic Silver Borders
	public static readonly EgoColor CyanRule = EgoColor.FromHex("#24AEFF");
	public static readonly EgoColor CyanBright = EgoColor.FromHex("#6AE0FF");
	public static readonly EgoColor CyanGlow = EgoColor.FromRgba(36, 174, 255, 140);
	public static readonly EgoColor CyanHairline = EgoColor.FromRgba(54, 118, 168, 165);
	public static readonly EgoColor SilverBorder = EgoColor.FromHex("#8498B0");
	public static readonly EgoColor SilverBorderDim = EgoColor.FromRgba(92, 118, 148, 165);

	// Semantic Accents
	public static readonly EgoColor Gold = EgoColor.FromHex("#F2CE74");
	public static readonly EgoColor Mint = EgoColor.FromHex("#6CF2C2");
	public static readonly EgoColor Violet = EgoColor.FromHex("#C084FC");
	public static readonly EgoColor Danger = EgoColor.FromHex("#F06256");
	public static readonly EgoColor DangerBg = EgoColor.FromRgba(86, 22, 30, 244);
	public static readonly EgoColor CrimsonStripe = EgoColor.FromHex("#EB3448");
	public static readonly EgoColor TextPrimary = EgoColor.FromHex("#F4F8FF");
	public static readonly EgoColor TextMuted = EgoColor.FromHex("#9FB5CE");
	public static readonly EgoColor TextDim = EgoColor.FromHex("#6C829D");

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
	// Cyber-Space Diagonal Light Ribbon Backdrop
	// =========================================================================

	public static void RenderCyberBackdrop(EgoUi ui, float vpW, float vpH, string prefix)
	{
		float ribbonW = vpW * 0.48f;
		using (ui.Div($"{prefix}_rib1")
			.Position(EgoPosition.Absolute).Inset(0f, vpW * 0.24f).Size(ribbonW, vpH)
			.Bg(EgoColor.FromRgba(24, 34, 72, 115)).Grad(ui, EgoColor.FromRgba(10, 14, 34, 40), 145f)
			.Chamfer(vpW * 0.14f, 0f, vpW * 0.14f, 0f))
		{ }

		using (ui.Div($"{prefix}_rib2")
			.Position(EgoPosition.Absolute).Inset(vpH * 0.12f, 0f).Size(vpW * 0.36f, vpH * 0.88f)
			.Bg(EgoColor.FromRgba(34, 24, 68, 72)).Grad(ui, EgoColor.FromRgba(8, 12, 28, 0), 120f)
			.Chamfer(0f, vpW * 0.18f, 0f, 0f))
		{ }

		using (ui.Div($"{prefix}_rib3")
			.Position(EgoPosition.Absolute).Inset(vpH * 0.34f, vpW * 0.62f).Size(vpW * 0.38f, vpH * 0.66f)
			.Bg(EgoColor.FromRgba(22, 42, 82, 74)).Grad(ui, EgoColor.FromRgba(38, 22, 74, 96), 135f)
			.Chamfer(vpW * 0.12f, 0f, 0f, 0f))
		{ }

		using (ui.Div($"{prefix}_glw_t")
			.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(vpW, 3f)
			.Bg(EgoColor.FromRgba(38, 152, 232, 90)).Grad(ui, EgoColor.FromRgba(120, 76, 224, 60), 0f))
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
			return ("魔", EgoColor.FromHex("#127A66"), EgoColor.FromHex("#6FF2CE"));
		if ((cardType & (int)CardType.Trap) != 0)
			return ("陷", EgoColor.FromHex("#8A2464"), EgoColor.FromHex("#F48CD4"));

		return attribute switch
		{
			(int)CardAttribute.Light => ("光", EgoColor.FromHex("#9A781A"), EgoColor.FromHex("#FFE882")),
			(int)CardAttribute.Dark => ("暗", EgoColor.FromHex("#582880"), EgoColor.FromHex("#D69EFF")),
			(int)CardAttribute.Earth => ("地", EgoColor.FromHex("#7B5324"), EgoColor.FromHex("#E6B87A")),
			(int)CardAttribute.Water => ("水", EgoColor.FromHex("#1A669E"), EgoColor.FromHex("#7AD4FF")),
			(int)CardAttribute.Fire => ("炎", EgoColor.FromHex("#A83022"), EgoColor.FromHex("#FF8A74")),
			(int)CardAttribute.Wind => ("风", EgoColor.FromHex("#1E7A48"), EgoColor.FromHex("#7AEFA8")),
			(int)CardAttribute.Divine => ("神", EgoColor.FromHex("#A47818"), EgoColor.FromHex("#FFF099")),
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
			if ((cardType & (int)CardType.QuickPlay) != 0) return "【速攻魔法】";
			if ((cardType & (int)CardType.Continuous) != 0) return "【永续魔法】";
			if ((cardType & (int)CardType.Equip) != 0) return "【装备魔法】";
			if ((cardType & (int)CardType.Field) != 0) return "【场地魔法】";
			if ((cardType & (int)CardType.Ritual) != 0) return "【仪式魔法】";
			return "【通常魔法】";
		}
		if ((cardType & (int)CardType.Trap) != 0)
		{
			if ((cardType & (int)CardType.Continuous) != 0) return "【永续陷阱】";
			if ((cardType & (int)CardType.Counter) != 0) return "【反击陷阱】";
			return "【通常陷阱】";
		}
		if ((cardType & (int)CardType.Monster) == 0)
			return "";

		var parts = new List<string>(5);
		string raceName = DecodeRaceName(race);
		if (!string.IsNullOrEmpty(raceName)) parts.Add(raceName);

		if ((cardType & (int)CardType.Fusion) != 0) parts.Add("融合");
		if ((cardType & (int)CardType.Synchro) != 0) parts.Add("同调");
		if ((cardType & (int)CardType.Xyz) != 0) parts.Add("超量");
		if ((cardType & (int)CardType.Link) != 0) parts.Add("连接");
		if ((cardType & (int)CardType.Ritual) != 0) parts.Add("仪式");
		if ((cardType & (int)CardType.Pendulum) != 0) parts.Add("灵摆");
		if ((cardType & (int)CardType.Tuner) != 0) parts.Add("调整");
		if ((cardType & (int)CardType.Flip) != 0) parts.Add("反转");
		if ((cardType & (int)CardType.Spirit) != 0) parts.Add("灵魂");
		if ((cardType & (int)CardType.Union) != 0) parts.Add("同盟");
		if ((cardType & (int)CardType.Dual) != 0) parts.Add("二重");
		if ((cardType & (int)CardType.Toon) != 0) parts.Add("卡通");
		if ((cardType & (int)CardType.Effect) != 0) parts.Add("效果");
		else if ((cardType & (int)CardType.Normal) != 0) parts.Add("通常");

		return parts.Count > 0 ? $"【{string.Join("/", parts)}】" : "【怪兽】";
	}

	public static string DecodeRaceName(int race) => race switch
	{
		0x1 => "战士族",
		0x2 => "魔法师族",
		0x4 => "天使族",
		0x8 => "恶魔族",
		0x10 => "不死族",
		0x20 => "机械族",
		0x40 => "水族",
		0x80 => "炎族",
		0x100 => "岩石族",
		0x200 => "鸟兽族",
		0x400 => "植物族",
		0x800 => "昆虫族",
		0x1000 => "雷族",
		0x2000 => "龙族",
		0x4000 => "兽族",
		0x8000 => "兽战士族",
		0x10000 => "恐龙族",
		0x20000 => "鱼族",
		0x40000 => "海龙族",
		0x80000 => "爬虫类族",
		0x100000 => "念动力族",
		0x200000 => "幻神兽族",
		0x400000 => "创造神族",
		0x800000 => "幻龙族",
		0x1000000 => "电子界族",
		0x2000000 => "幻想魔族",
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
