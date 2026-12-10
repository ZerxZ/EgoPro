using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Shared Godot Texture2D loader &amp; aspect-ratio cache for protagonist standing portraits
/// (built-in <c>res://assets/portraits/player/...</c> for Desktop &amp; Android APK, plus external Mod &amp; Custom images).
/// </summary>
public static class PlayerPortraitTextureLoader
{
	private sealed record CachedEntry(Texture2D? Texture, float Aspect);

	private static readonly Dictionary<string, CachedEntry> s_cache = new(StringComparer.OrdinalIgnoreCase);

	public static void ClearCache() => s_cache.Clear();

	public static (ulong TextureId, float Aspect) ResolveForHost(
		EgoGuiCanvasHost host,
		PlayerPortraitCatalog? catalog,
		string? portraitId,
		EraGender fallbackGender = EraGender.Male)
	{
		PlayerPortraitOption opt = catalog is not null
			? catalog.ResolvePortrait(portraitId, fallbackGender)
			: ResolveBuiltInOnly(portraitId, fallbackGender);
		return ResolveOptionForHost(host, opt);
	}

	public static (ulong TextureId, float Aspect) ResolveOptionForHost(EgoGuiCanvasHost host, PlayerPortraitOption opt)
	{
		string cacheKey = !string.IsNullOrEmpty(opt.ResourcePath)
			? opt.ResourcePath
			: (opt.FilePath ?? opt.Id);
		if (string.IsNullOrWhiteSpace(cacheKey))
			return (0UL, 0.68f);

		if (!s_cache.TryGetValue(cacheKey, out CachedEntry? entry))
		{
			Texture2D? tex = LoadTexture(opt);
			float aspect = 0.68f;
			if (tex is not null)
			{
				Vector2 sz = tex.GetSize();
				if (sz.X > 1f && sz.Y > 1f)
					aspect = sz.X / sz.Y;
			}
			entry = new CachedEntry(tex, aspect);
			s_cache[cacheKey] = entry;
		}

		if (entry.Texture is null)
			return (0UL, entry.Aspect);

		ulong tid = host.RegisterTexture($"pp:{cacheKey}", entry.Texture);
		return (tid, entry.Aspect);
	}

	private static PlayerPortraitOption ResolveBuiltInOnly(string? portraitId, EraGender fallbackGender)
	{
		if (!string.IsNullOrWhiteSpace(portraitId))
		{
			PlayerPortraitOption? found = PlayerPortraitCatalog.BuiltInPortraits.FirstOrDefault(p =>
				string.Equals(p.Id, portraitId.Trim(), StringComparison.OrdinalIgnoreCase));
			if (found is not null)
				return found;
		}
		string defId = PlayerPortraitCatalog.ResolveDefaultPortraitId(fallbackGender);
		return PlayerPortraitCatalog.BuiltInPortraits.FirstOrDefault(p =>
			string.Equals(p.Id, defId, StringComparison.OrdinalIgnoreCase))
			?? PlayerPortraitCatalog.BuiltInPortraits[0];
	}

	private static Texture2D? LoadTexture(PlayerPortraitOption opt)
	{
		// 1. Prefer Godot ResourceLoader for res:// assets (works inside exported Windows & Android .pck!)
		if (!string.IsNullOrWhiteSpace(opt.ResourcePath) && ResourceLoader.Exists(opt.ResourcePath))
		{
			try
			{
				Texture2D? resTex = ResourceLoader.Load<Texture2D>(opt.ResourcePath);
				if (resTex is not null)
					return resTex;
			}
			catch
			{
			}
		}

		// 2. Direct res:// raw image fallback (handles brand-new PNGs before Godot editor generates .import)
		if (!string.IsNullOrWhiteSpace(opt.ResourcePath) && opt.ResourcePath.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				string globalPath = ProjectSettings.GlobalizePath(opt.ResourcePath);
				if (File.Exists(globalPath))
				{
					using var img = new Image();
					if (img.Load(globalPath) == Error.Ok)
						return ImageTexture.CreateFromImage(img);
				}
			}
			catch
			{
			}
		}

		// 3. External disk file (Custom imported portraits or Mod portraits)
		if (!string.IsNullOrWhiteSpace(opt.FilePath) && File.Exists(opt.FilePath))
		{
			try
			{
				using var img = new Image();
				if (img.Load(opt.FilePath) == Error.Ok)
					return ImageTexture.CreateFromImage(img);
			}
			catch
			{
			}
		}

		return null;
	}
}
