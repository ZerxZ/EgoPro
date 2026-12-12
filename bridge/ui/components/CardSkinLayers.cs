using EgoGui.Core;
using YGOProSharp.Abstractions.Ocg.Enums;
using CardSpec = EgoPro.GodotBridge.UI.CyberProceduralCardRenderer.CardRenderSpec;

namespace EgoPro.GodotBridge.UI;

/// <summary>仅用公开的卡片字段挑选卡面包图层，不读取卡库。所有资源就绪后才替换整张预览。</summary>
internal readonly record struct CardSkinLayers(ulong Frame, ulong ArtBorder, ulong Attribute, ulong Symbol, ulong Pendulum)
{
	internal readonly record struct Arrow(CardLinkMarker Bit, string Direction, EgoRect Bounds);

	internal static readonly Arrow[] Arrows =
	[
		new(CardLinkMarker.TopLeft, "left-up", new(100, 305, 168, 168)),
		new(CardLinkMarker.Top, "up", new(556, 284, 281, 98)),
		new(CardLinkMarker.TopRight, "right-up", new(1126, 305, 168, 168)),
		new(CardLinkMarker.Left, "left", new(78, 758, 100, 287)),
		new(CardLinkMarker.Right, "right", new(1218, 761, 98, 281)),
		new(CardLinkMarker.BottomLeft, "left-down", new(100, 1330, 168, 168)),
		new(CardLinkMarker.Bottom, "down", new(556, 1405, 281, 98)),
		new(CardLinkMarker.BottomRight, "right-down", new(1126, 1330, 168, 168))
	];

	internal static bool TryResolve(CardSkinAssets assets, in CardSpec card, Span<ulong> arrows, out CardSkinLayers layers)
	{
		layers = default;
		CardType type = (CardType)card.CardType;
		if (!assets.Available || (type & (CardType.Monster | CardType.Spell | CardType.Trap)) == 0) return false;

		bool pendulum = type.HasFlag(CardType.Pendulum);
		string frameName = FrameName(type);
		string? attribute = AttributeName(type, (CardAttribute)card.Attribute);
		if (attribute is null) return false;

		// 纹理首次请求时异步加载。在同一帧提交所有图层，避免逐层等待。
		ulong frame = assets.Texture($"image/card/card-{frameName}{(pendulum ? "-pendulum" : "")}.png");
		ulong artBorder = assets.Texture(pendulum
			? "image/pendulum-frame/pframe-art-base.png" : "image/art-border/art-frame-base.png");
		ulong effect = pendulum ? assets.Texture("image/pendulum-frame/pframe-effect-base.png") : 0;
		ulong badge = assets.Texture($"image/attribute/attribute-{attribute}{LocaleSuffix(assets.Locale)}.png");
		string? symbolPath = SymbolPath(type, card.Level & 0xFF);
		ulong symbol = symbolPath is null ? 0 : assets.Texture(symbolPath);
		layers = new(frame, artBorder, badge, symbol, effect);

		bool ready = frame != 0 && artBorder != 0 && badge != 0 && (!pendulum || effect != 0)
			&& (symbolPath is null || symbol != 0);
		for (int i = 0; i < arrows.Length; i++)
		{
			Arrow arrow = Arrows[i];
			bool active = (card.LinkMarker & (int)arrow.Bit) != 0;
			arrows[i] = assets.Texture($"image/linkmarker/arrow-{arrow.Direction}-{(active ? "on" : "off")}.png");
			ready &= arrows[i] != 0;
		}
		return ready;
	}

	private static string FrameName(CardType type)
	{
		if (type.HasFlag(CardType.Spell)) return "spell";
		if (type.HasFlag(CardType.Trap)) return "trap";
		if (type.HasFlag(CardType.Link)) return "link";
		if (type.HasFlag(CardType.Xyz)) return "xyz";
		if (type.HasFlag(CardType.Synchro)) return "synchro";
		if (type.HasFlag(CardType.Fusion)) return "fusion";
		if (type.HasFlag(CardType.Ritual)) return "ritual";
		if (type.HasFlag(CardType.Token)) return "token";
		return type.HasFlag(CardType.Effect) ? "effect" : "normal";
	}

	private static string? AttributeName(CardType type, CardAttribute attribute)
	{
		if (type.HasFlag(CardType.Spell)) return "spell";
		if (type.HasFlag(CardType.Trap)) return "trap";
		return attribute switch
		{
			CardAttribute.Earth => "earth", CardAttribute.Water => "water",
			CardAttribute.Fire => "fire", CardAttribute.Wind => "wind",
			CardAttribute.Light => "light", CardAttribute.Dark => "dark",
			CardAttribute.Divine => "divine", _ => null
		};
	}

	private static string LocaleSuffix(string locale)
	{
		if (locale.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return "-jp";
		if (locale.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return "-en";
		if (locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return "-kr";
		return "";
	}

	private static string? SymbolPath(CardType type, int level)
	{
		if ((type & (CardType.Spell | CardType.Trap)) == 0)
		{
			if (type.HasFlag(CardType.Link) || level == 0) return null;
			return type.HasFlag(CardType.Xyz) ? "image/level/rank.png" : "image/level/level.png";
		}
		if (type.HasFlag(CardType.QuickPlay)) return "image/icon/icon-quick-play.png";
		if (type.HasFlag(CardType.Continuous)) return "image/icon/icon-continuous.png";
		if (type.HasFlag(CardType.Equip)) return "image/icon/icon-equip.png";
		if (type.HasFlag(CardType.Field)) return "image/icon/icon-field.png";
		if (type.HasFlag(CardType.Ritual)) return "image/icon/icon-ritual.png";
		if (type.HasFlag(CardType.Counter)) return "image/icon/icon-counter.png";
		return null;
	}
}
