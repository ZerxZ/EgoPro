using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 统一矢量 SVG 图标标识（素材来源：Lucide Icons [ISC] via Iconify，离线打包于 <c>res://assets/icons/lucide/</c>）。
/// </summary>
public enum CyberIcon : ushort
{
	None = 0,
	ChevronLeft = 1,
	ChevronRight = 2,
	ChevronUp = 3,
	ChevronDown = 4,
	ArrowLeft = 5,
	X = 6,
	Settings = 7,
	Home = 8,
	Menu = 9,
	Info = 10,
	ScrollText = 11,
	Layers = 12,
	Swords = 13,
	Shield = 14,
	Star = 15,
	Sparkles = 16,
	Heart = 17,
	Scale = 18,
	Eye = 19,
	Play = 20,
	Pause = 21,
	RefreshCw = 22,
	Users = 23,
	UserRound = 24,
	Pencil = 25,
	Check = 26,
	Plus = 27,
	Minus = 28,
	ZoomIn = 29,
	Search = 30,
	Link2 = 31,
	Flag = 32,
	BookOpen = 33,
	FolderOpen = 34,
	Save = 35,
	Copy = 36,
	Trash2 = 37,
	SkipForward = 38,
	Flame = 39,
	ArrowUp = 40,
	ArrowDown = 41,
	ArrowDownToLine = 42,
	RotateCw = 43,
	Zap = 44,
	Crown = 45,
	Volume2 = 46,
	Volume1 = 47,
	VolumeX = 48,
	Clock = 49,
	Hourglass = 50,
	Undo2 = 51,
	Redo2 = 52,
	Lock = 53,
	Filter = 54,
	ArrowUpDown = 55,
	LayoutGrid = 56,
	List = 57,
	GraduationCap = 58,
	Ban = 59,
	TriangleAlert = 60,
	ExternalLink = 61,
	Compass = 62,
	ArrowLeftRight = 63,
	Bookmark = 64,
	Gem = 65,
	SquareStack = 66,
	Store = 67,
	Coins = 68,
	Package = 69,
	Eraser = 70,
	Feather = 71,
	Map = 72,
	CircleHelp = 73,
	Gift = 74,
	TrendingUp = 75,
	Tag = 76,
	Award = 77,
}

/// <summary>
/// 零重复上传、GPU 实时任意着色的矢量 SVG 图标注册表：
/// <para>
/// • 通过高 16 位魔数 <c>0xEC01</c> 将 <c>(CyberIcon, EgoColor)</c> 压缩进单个 64 位 <c>TextureId</c>，
///   <see cref="EgoGuiLowLevelDrawer"/> 在绘制阶段零分配解码并直接复用单份白底高分（72×72 ThorVG）SVG 纹理叠加 GPU <c>modulate</c> 着色；
/// • 全部 <see cref="EgoGuiCanvasHost"/>（主大厅 / 决斗 HUD / 卡组编辑器 / 角色编辑器）自动共享缓存，零样板注册代码，编辑器 <c>[Tool]</c> 与运行时完全一致。
/// </para>
/// </summary>
public static class CyberIcons
{
	private const ulong MagicMask = 0xFFFF_0000_0000_0000UL;
	private const ulong MagicTag = 0xEC01_0000_0000_0000UL;
	private const int IconSlotCount = 78;

	private static readonly string?[] s_slugs =
	[
		null,
		"chevron-left",
		"chevron-right",
		"chevron-up",
		"chevron-down",
		"arrow-left",
		"x",
		"settings",
		"home",
		"menu",
		"info",
		"scroll-text",
		"layers",
		"swords",
		"shield",
		"star",
		"sparkles",
		"heart",
		"scale",
		"eye",
		"play",
		"pause",
		"refresh-cw",
		"users",
		"user-round",
		"pencil",
		"check",
		"plus",
		"minus",
		"zoom-in",
		"search",
		"link-2",
		"flag",
		"book-open",
		"folder-open",
		"save",
		"copy",
		"trash-2",
		"skip-forward",
		"flame",
		"arrow-up",
		"arrow-down",
		"arrow-down-to-line",
		"rotate-cw",
		"zap",
		"crown",
		"volume-2",
		"volume-1",
		"volume-x",
		"clock",
		"hourglass",
		"undo-2",
		"redo-2",
		"lock",
		"filter",
		"arrow-up-down",
		"layout-grid",
		"list",
		"graduation-cap",
		"ban",
		"triangle-alert",
		"external-link",
		"compass",
		"arrow-left-right",
		"bookmark",
		"gem",
		"square-stack",
		"store",
		"coins",
		"package",
		"eraser",
		"feather",
		"map",
		"circle-help",
		"gift",
		"trending-up",
		"tag",
		"award",
	];

	public static CyberIcon ResolveByKey(string? key, CyberIcon fallback = CyberIcon.Sparkles) =>
		(key ?? "").Trim().ToLowerInvariant() switch
		{
			"store" or "shop" => CyberIcon.Store,
			"search" => CyberIcon.Search,
			"home" => CyberIcon.Home,
			"scroll-text" => CyberIcon.ScrollText,
			"book-open" => CyberIcon.BookOpen,
			"save" => CyberIcon.Save,
			"x" => CyberIcon.X,
			"triangle-alert" => CyberIcon.TriangleAlert,
			"coins" or "coin" or "dp" => CyberIcon.Coins,
			"package" or "box" => CyberIcon.Package,
			"eraser" => CyberIcon.Eraser,
			"feather" or "pen" => CyberIcon.Feather,
			"map" => CyberIcon.Map,
			"help" or "circle-help" or "mystery" => CyberIcon.CircleHelp,
			"gift" or "chest" or "treasure" => CyberIcon.Gift,
			"trending" or "trending-up" => CyberIcon.TrendingUp,
			"tag" => CyberIcon.Tag,
			"award" => CyberIcon.Award,
			"heart" or "lp" => CyberIcon.Heart,
			"layers" or "deck" => CyberIcon.Layers,
			"swords" or "duel" => CyberIcon.Swords,
			"shield" => CyberIcon.Shield,
			"star" => CyberIcon.Star,
			"sparkles" => CyberIcon.Sparkles,
			"flame" or "fire" or "rest" => CyberIcon.Flame,
			"zap" => CyberIcon.Zap,
			"crown" or "boss" => CyberIcon.Crown,
			"hourglass" => CyberIcon.Hourglass,
			"clock" => CyberIcon.Clock,
			"gem" or "relic" => CyberIcon.Gem,
			"compass" => CyberIcon.Compass,
			"users" => CyberIcon.Users,
			"user" or "user-round" => CyberIcon.UserRound,
			_ => fallback,
		};

	private static readonly Texture2D?[] s_cache = new Texture2D?[IconSlotCount];
	private static readonly bool[] s_loaded = new bool[IconSlotCount];

	public static ulong PackTextureId(CyberIcon icon, EgoColor tint) =>
		icon == CyberIcon.None
			? 0UL
			: MagicTag | ((ulong)(ushort)icon << 32) | tint.PackedRgba;

	/// <summary>在 EgoGui 布局中绘制一个精准矢量 SVG 图标（支持任意主题色 GPU 实时着色）。</summary>
	public static void Render(EgoUi ui, string id, CyberIcon icon, float size, EgoColor tint)
	{
		if (icon == CyberIcon.None) return;
		ui.Image(id, PackTextureId(icon, tint)).Size(size, size).Shrink(0f);
	}

	/// <summary>供 <see cref="EgoGuiLowLevelDrawer"/> 在 <c>EgoDrawCmdKind.Image</c> 阶段 O(1) 解码 SVG 图标与着色。</summary>
	public static bool TryDecodeTexture(ulong textureId, out Texture2D? texture, out Color modulate)
	{
		if ((textureId & MagicMask) != MagicTag)
		{
			texture = null;
			modulate = Colors.White;
			return false;
		}

		int idx = (int)((textureId >> 32) & 0xFFFFUL);
		if (idx <= 0 || idx >= IconSlotCount)
		{
			texture = null;
			modulate = Colors.White;
			return false;
		}

		var c = new EgoColor((uint)(textureId & 0xFFFF_FFFFUL));
		modulate = new Color(c.Rf, c.Gf, c.Bf, c.Af);
		texture = GetOrLoadTexture(idx);
		return texture is not null;
	}

	public static Texture2D? GetOrLoadTexture(CyberIcon icon) =>
		GetOrLoadTexture((int)icon);

	/// <summary>释放全局缓存的矢量图标 GPU 纹理（在最后一个 <see cref="EgoGuiCanvasHost"/> 退出场景树时调用，杜绝退出泄漏）。</summary>
	public static void ClearCache()
	{
		for (int i = 0; i < IconSlotCount; i++)
		{
			if (s_cache[i] is ImageTexture imgTex)
				imgTex.Dispose();
			s_cache[i] = null;
			s_loaded[i] = false;
		}
	}

	private static Texture2D? GetOrLoadTexture(int idx)
	{
		if (idx <= 0 || idx >= IconSlotCount) return null;
		if (s_loaded[idx]) return s_cache[idx];
		s_loaded[idx] = true;

		string? slug = s_slugs[idx];
		if (string.IsNullOrEmpty(slug)) return null;

		string resPath = $"res://assets/icons/lucide/{slug}.svg";

		// 1. 优先直接读取原生 SVG 并用 ThorVG 3x 光栅化（72×72 超清晰边缘，不依赖编辑器预导入，且在桌面与打包环境下均稳定）
		try
		{
			if (Godot.FileAccess.FileExists(resPath))
			{
				using var f = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
				if (f is not null)
				{
					string svgText = f.GetAsText();
					if (!string.IsNullOrWhiteSpace(svgText))
					{
						using var img = new Image();
						if (img.LoadSvgFromString(svgText, 3.0f) == Error.Ok && !img.IsEmpty())
						{
							var tex = ImageTexture.CreateFromImage(img);
							s_cache[idx] = tex;
							return tex;
						}
					}
				}
			}
		}
		catch
		{
			// Fall back to ResourceLoader below
		}

		// 2. 回退：若导出预设仅保留导入后的资源纹理，使用 ResourceLoader 直接载入
		try
		{
			if (ResourceLoader.Exists(resPath))
			{
				var tex = ResourceLoader.Load<Texture2D>(resPath);
				if (tex is not null)
				{
					s_cache[idx] = tex;
					return tex;
				}
			}
		}
		catch
		{
			// Ignore missing icon gracefully
		}

		return null;
	}
}
