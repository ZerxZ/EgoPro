using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Duelist Avatar Texture Manager (100% original procedural portraits by default + BYOD custom local PNG/JPG/WEBP loading).
/// Zero third-party copyrighted assets; works identically in live Forward+ runtime and Godot Editor [Tool] preview.
/// </summary>
public static class DuelAvatarRegistry
{
	private const int AvatarSize = 128;

	private readonly record struct AvatarCacheKey(string Slot, string Path, long FileTicks, string GenderKey);

	private static readonly Dictionary<AvatarCacheKey, ImageTexture> s_cache = new();

	public static ImageTexture ResolveAvatarTexture(string slot, string? customFilePath, string genderKey = "male")
	{
		string normSlot = NormalizeSlot(slot);
		string cleanPath = string.IsNullOrWhiteSpace(customFilePath) ? "" : customFilePath.Trim();
		long ticks = 0;

		if (cleanPath.Length > 0 && System.IO.File.Exists(cleanPath))
		{
			try { ticks = System.IO.File.GetLastWriteTimeUtc(cleanPath).Ticks; }
			catch { ticks = 1; }
		}
		else
		{
			cleanPath = "";
		}

		var key = new AvatarCacheKey(normSlot, cleanPath, ticks, normSlot == "player" ? (genderKey ?? "male") : "");
		if (s_cache.TryGetValue(key, out ImageTexture? cached))
			return cached;

		ImageTexture? loaded = cleanPath.Length > 0 ? TryLoadCustomPortrait(cleanPath) : null;
		ImageTexture result = loaded ?? BuildOriginalProceduralPortrait(normSlot, genderKey ?? "male");
		s_cache[key] = result;
		return result;
	}

	private static string NormalizeSlot(string? slot) => (slot ?? "").Trim().ToLowerInvariant() switch
	{
		"partner" or "teammate" => "partner",
		"opp1" or "opponent" or "opponent1" => "opp1",
		"opp2" or "opponent2" => "opp2",
		_ => "player",
	};

	private static ImageTexture? TryLoadCustomPortrait(string filePath)
	{
		try
		{
			Image img = Image.LoadFromFile(filePath);
			if (img is null || img.IsEmpty())
				return null;

			if (img.IsCompressed())
				img.Decompress();
			if (img.GetFormat() != Image.Format.Rgba8)
				img.Convert(Image.Format.Rgba8);

			int w = img.GetWidth();
			int h = img.GetHeight();
			if (w <= 0 || h <= 0)
				return null;

			// Center-square crop (slightly biased upward for tall portrait photos/art so heads stay framed cleanly)
			int side = Math.Min(w, h);
			int cx = (w - side) / 2;
			int cy = h > w ? Math.Max(0, (int)((h - side) * 0.24f)) : (h - side) / 2;
			if (w != h)
				img = img.GetRegion(new Rect2I(cx, cy, side, side));

			if (img.GetWidth() != AvatarSize || img.GetHeight() != AvatarSize)
				img.Resize(AvatarSize, AvatarSize, Image.Interpolation.Lanczos);

			// Subtle crisp inner edge frame so bright user portraits integrate seamlessly into the dark duel HUD bezel
			ApplySubtlePortraitFrame(img);
			return ImageTexture.CreateFromImage(img);
		}
		catch
		{
			return null;
		}
	}

	private static void ApplySubtlePortraitFrame(Image img)
	{
		int n = img.GetWidth();
		for (int y = 0; y < n; y++)
		{
			for (int x = 0; x < n; x++)
			{
				int edgeDist = Math.Min(Math.Min(x, n - 1 - x), Math.Min(y, n - 1 - y));
				if (edgeDist >= 4) continue;
				Color c = img.GetPixel(x, y);
				float factor = edgeDist switch
				{
					0 => 0.62f,
					1 => 0.78f,
					2 => 0.90f,
					_ => 0.96f,
				};
				img.SetPixel(x, y, new Color(c.R * factor, c.G * factor, c.B * factor, c.A));
			}
		}
	}

	/// <summary>
	/// Generates a crisp 128x128 100% original stylized duelist crest portrait using anti-aliased SDF layers.
	/// </summary>
	private static ImageTexture BuildOriginalProceduralPortrait(string slot, string genderKey)
	{
		Image img = Image.CreateEmpty(AvatarSize, AvatarSize, false, Image.Format.Rgba8);

		// Per-slot distinct color choreography
		(Color bgTop, Color bgBot, Color glowA, Color glowB, Color coatDark, Color coatRim, Color eyeCol, int styleVariant) = slot switch
		{
			"partner" => (
				new Color(0.05f, 0.14f, 0.18f),
				new Color(0.03f, 0.06f, 0.11f),
				new Color(0.24f, 0.92f, 0.74f),
				new Color(0.95f, 0.82f, 0.44f),
				new Color(0.09f, 0.20f, 0.26f),
				new Color(0.45f, 0.96f, 0.84f),
				new Color(0.68f, 1.00f, 0.88f),
				1),
			"opp1" => (
				new Color(0.20f, 0.06f, 0.09f),
				new Color(0.07f, 0.03f, 0.06f),
				new Color(0.98f, 0.36f, 0.28f),
				new Color(0.98f, 0.72f, 0.30f),
				new Color(0.20f, 0.09f, 0.13f),
				new Color(1.00f, 0.56f, 0.42f),
				new Color(1.00f, 0.84f, 0.44f),
				2),
			"opp2" => (
				new Color(0.15f, 0.07f, 0.22f),
				new Color(0.05f, 0.03f, 0.10f),
				new Color(0.88f, 0.38f, 0.86f),
				new Color(0.56f, 0.62f, 1.00f),
				new Color(0.16f, 0.10f, 0.24f),
				new Color(0.92f, 0.60f, 0.98f),
				new Color(1.00f, 0.70f, 0.96f),
				3),
			_ => ResolvePlayerPalette(genderKey),
		};

		float inv = 1f / (AvatarSize - 1);
		for (int py = 0; py < AvatarSize; py++)
		{
			float ny = py * inv; // 0 top .. 1 bottom
			float cy = ny * 2f - 1f; // -1 .. +1
			for (int px = 0; px < AvatarSize; px++)
			{
				float nx = px * inv;
				float cx = nx * 2f - 1f;

				// 1. Studio backdrop vertical gradient + subtle diagonal energy ray
				Color col = bgTop.Lerp(bgBot, MathF.Pow(ny, 0.85f));
				float rad = MathF.Sqrt(cx * cx + (cy + 0.10f) * (cy + 0.10f));
				float centerGlow = MathF.Exp(-rad * rad * 2.4f);
				col = AddColor(col, glowA, centerGlow * 0.36f);

				float ray = MathF.Exp(-MathF.Pow((cx * 0.72f + cy * 0.68f - 0.12f) * 3.6f, 2f));
				col = AddColor(col, glowB, ray * 0.11f);

				// 2. Decorative starlight ring / halo behind duelist silhouette
				float haloR = styleVariant switch { 1 => 0.64f, 2 => 0.68f, 3 => 0.62f, _ => 0.66f };
				float haloD = MathF.Abs(MathF.Sqrt(cx * cx + (cy + 0.14f) * (cy + 0.14f)) - haloR);
				float haloMask = SmoothStep(0.036f, 0.008f, haloD);
				if (styleVariant == 2)
				{
					// Sharp diagonal gap for Rival 1
					if (MathF.Abs(cx) < 0.18f && cy < -0.55f) haloMask *= 0.15f;
				}
				else if (styleVariant == 3)
				{
					// Crescent lunar arc for Rival 2
					if (cx > 0.35f && cy < -0.15f) haloMask *= 0.25f;
				}
				col = AddColor(col, glowA.Lerp(glowB, 0.45f), haloMask * 0.58f);

				// Subtle corner star diamond sparkle (top-left or top-right)
				float sx = styleVariant >= 2 ? (cx + 0.66f) : (cx - 0.66f);
				float sy = cy + 0.64f;
				float starD = MathF.Abs(sx) + MathF.Abs(sy);
				float starSpark = SmoothStep(0.16f, 0.01f, starD) * 0.65f;
				col = AddColor(col, glowB, starSpark);

				// 3. Stylized Duelist Bust Silhouette (anti-aliased SDF union: shoulders/mantle + neck + head + hair crest)
				float bustSdf = EvaluateDuelistBustSdf(cx, cy, styleVariant);
				float bustAlpha = SmoothStep(0.022f, -0.022f, bustSdf);

				if (bustAlpha > 0.001f)
				{
					// Interior directional rim shading on the bust
					float rimFactor = SmoothStep(-0.14f, 0.0f, bustSdf) * (0.45f + 0.55f * Math.Clamp(1f - (cy + 0.45f) * 0.85f, 0f, 1f));
					float topLight = Math.Clamp(0.45f - cy * 0.45f + (styleVariant >= 2 ? -cx : cx) * 0.22f, 0f, 1f);
					Color bodyCol = coatDark.Lerp(coatDark * 1.55f + glowA * 0.12f, topLight);
					bodyCol = bodyCol.Lerp(coatRim, rimFactor * 0.78f);

					// Collar V-trim / Emblem pin on chest
					float collarLine = MathF.Abs(MathF.Abs(cx) - (0.34f - (cy - 0.36f) * 0.62f));
					if (cy > 0.26f && cy < 0.84f && collarLine < 0.042f)
					{
						float trim = SmoothStep(0.042f, 0.012f, collarLine);
						bodyCol = bodyCol.Lerp(glowB, trim * 0.72f);
					}
					// Chest star crest diamond
					float pinD = MathF.Abs(cx) + MathF.Abs(cy - 0.62f);
					if (pinD < 0.11f)
					{
						float pinA = SmoothStep(0.11f, 0.03f, pinD);
						bodyCol = bodyCol.Lerp(glowB, pinA * 0.90f);
					}

					// Head interior face/visor glow
					float faceGlow = EvaluateVisorGlow(cx, cy, styleVariant);
					if (faceGlow > 0.01f)
						bodyCol = bodyCol.Lerp(eyeCol, Math.Clamp(faceGlow, 0f, 1f));

					col = col.Lerp(bodyCol, bustAlpha);
				}

				// 4. Outer dark vignette + crisp subtle bevel rim
				float vignette = Math.Clamp(1f - (cx * cx + cy * cy) * 0.18f, 0.62f, 1f);
				col = new Color(
					Math.Clamp(col.R * vignette, 0f, 1f),
					Math.Clamp(col.G * vignette, 0f, 1f),
					Math.Clamp(col.B * vignette, 0f, 1f),
					1f);

				// Crisp 1.5px inner luminous hairline frame
				int edge = Math.Min(Math.Min(px, AvatarSize - 1 - px), Math.Min(py, AvatarSize - 1 - py));
				if (edge == 0)
					col = col.Lerp(new Color(0.03f, 0.05f, 0.09f), 0.55f);
				else if (edge == 1)
					col = col.Lerp(glowA, 0.30f);

				img.SetPixel(px, py, col);
			}
		}

		return ImageTexture.CreateFromImage(img);
	}

	private static (Color, Color, Color, Color, Color, Color, Color, int) ResolvePlayerPalette(string genderKey) =>
		(genderKey ?? "male").ToLowerInvariant() switch
		{
			"female" => (
				new Color(0.09f, 0.12f, 0.26f),
				new Color(0.04f, 0.05f, 0.12f),
				new Color(0.42f, 0.84f, 1.00f),
				new Color(1.00f, 0.78f, 0.52f),
				new Color(0.11f, 0.16f, 0.30f),
				new Color(0.62f, 0.92f, 1.00f),
				new Color(0.84f, 0.98f, 1.00f),
				0),
			"futanari" => (
				new Color(0.11f, 0.10f, 0.25f),
				new Color(0.04f, 0.04f, 0.11f),
				new Color(0.46f, 0.86f, 0.98f),
				new Color(0.96f, 0.62f, 0.90f),
				new Color(0.12f, 0.15f, 0.28f),
				new Color(0.68f, 0.90f, 1.00f),
				new Color(0.88f, 0.94f, 1.00f),
				0),
			"genderless" => (
				new Color(0.07f, 0.14f, 0.20f),
				new Color(0.03f, 0.06f, 0.10f),
				new Color(0.64f, 0.92f, 0.96f),
				new Color(0.90f, 0.94f, 1.00f),
				new Color(0.10f, 0.18f, 0.24f),
				new Color(0.76f, 0.96f, 1.00f),
				new Color(0.94f, 1.00f, 1.00f),
				0),
			_ => (
				new Color(0.06f, 0.13f, 0.24f),
				new Color(0.03f, 0.05f, 0.11f),
				new Color(0.32f, 0.82f, 0.98f),
				new Color(0.95f, 0.80f, 0.42f),
				new Color(0.09f, 0.16f, 0.28f),
				new Color(0.50f, 0.92f, 1.00f),
				new Color(0.76f, 0.98f, 1.00f),
				0),
		};

	private static float EvaluateDuelistBustSdf(float x, float y, int styleVariant)
	{
		// Shoulders / Coat ellipse at bottom
		float shW = styleVariant == 2 ? 0.74f : 0.66f;
		float shH = 0.56f;
		float shD = EllipseSdf(x, y - 0.82f, shW, shH);

		// Raised collar / mantle wings
		float collarL = CapsuleSdf(x, y, -0.30f, 0.42f, -0.46f, 0.22f, styleVariant == 2 ? 0.11f : 0.08f);
		float collarR = CapsuleSdf(x, y, 0.30f, 0.42f, 0.46f, 0.22f, styleVariant == 2 ? 0.11f : 0.08f);

		// Neck
		float neck = CapsuleSdf(x, y, 0f, 0.12f, 0f, 0.36f, 0.12f);

		// Head oval
		float head = EllipseSdf(x, y + 0.18f, 0.27f, 0.31f);

		// Distinct stylized hair / crown / crest silhouettes per slot
		float crest = 10f;
		if (styleVariant == 0)
		{
			// Player: swept heroic hair crest
			float h1 = CapsuleSdf(x, y, -0.22f, -0.36f, 0.08f, -0.54f, 0.13f);
			float h2 = CapsuleSdf(x, y, 0.14f, -0.48f, 0.32f, -0.26f, 0.11f);
			float h3 = CapsuleSdf(x, y, -0.28f, -0.20f, -0.22f, 0.08f, 0.09f);
			crest = MathF.Min(h1, MathF.Min(h2, h3));
		}
		else if (styleVariant == 1)
		{
			// Partner: flowing side-locks + delicate twin-crest crown
			float l1 = CapsuleSdf(x, y, -0.26f, -0.26f, -0.36f, 0.28f, 0.10f);
			float l2 = CapsuleSdf(x, y, 0.26f, -0.26f, 0.36f, 0.28f, 0.10f);
			float top = EllipseSdf(x, y + 0.34f, 0.30f, 0.20f);
			crest = MathF.Min(top, MathF.Min(l1, l2));
		}
		else if (styleVariant == 2)
		{
			// Rival 1: sharp angular swept spikes
			float sp1 = CapsuleSdf(x, y, -0.24f, -0.34f, -0.38f, -0.56f, 0.08f);
			float sp2 = CapsuleSdf(x, y, 0.02f, -0.44f, 0.26f, -0.58f, 0.09f);
			float sp3 = CapsuleSdf(x, y, 0.24f, -0.30f, 0.38f, -0.44f, 0.08f);
			crest = MathF.Min(sp1, MathF.Min(sp2, sp3));
		}
		else
		{
			// Rival 2: sleek hooded / tactical cowl profile
			float hood = EllipseSdf(x, y + 0.20f, 0.36f, 0.38f);
			crest = hood;
		}

		float d = MathF.Min(shD, MathF.Min(neck, head));
		d = MathF.Min(d, MathF.Min(collarL, collarR));
		d = MathF.Min(d, crest);
		return d;
	}

	private static float EvaluateVisorGlow(float x, float y, int styleVariant)
	{
		if (styleVariant == 2)
		{
			// Sleek glowing battle visor band
			float v = CapsuleSdf(x, y, -0.15f, -0.15f, 0.15f, -0.19f, 0.028f);
			return SmoothStep(0.030f, 0.002f, v) * 0.95f;
		}
		if (styleVariant == 3)
		{
			// Asymmetrical glowing monocle / visor + eye
			float e1 = CapsuleSdf(x, y, -0.12f, -0.16f, -0.05f, -0.17f, 0.024f);
			float e2 = MathF.Abs(MathF.Sqrt((x - 0.10f) * (x - 0.10f) + (y + 0.16f) * (y + 0.16f)) - 0.055f);
			return MathF.Max(SmoothStep(0.024f, 0.002f, e1), SmoothStep(0.022f, 0.004f, e2)) * 0.92f;
		}
		// Player & Partner: crisp luminous anime eye highlights
		float eyeL = CapsuleSdf(x, y, -0.13f, -0.16f, -0.06f, -0.17f, 0.024f);
		float eyeR = CapsuleSdf(x, y, 0.06f, -0.17f, 0.13f, -0.16f, 0.024f);
		return SmoothStep(0.025f, 0.002f, MathF.Min(eyeL, eyeR)) * 0.92f;
	}

	private static float EllipseSdf(float x, float y, float rx, float ry)
	{
		float qx = x / rx;
		float qy = y / ry;
		return (MathF.Sqrt(qx * qx + qy * qy) - 1f) * MathF.Min(rx, ry);
	}

	private static float CapsuleSdf(float px, float py, float ax, float ay, float bx, float by, float r)
	{
		float pax = px - ax;
		float pay = py - ay;
		float bax = bx - ax;
		float bay = by - ay;
		float denom = MathF.Max(0.0001f, bax * bax + bay * bay);
		float h = Math.Clamp((pax * bax + pay * bay) / denom, 0f, 1f);
		float dx = pax - bax * h;
		float dy = pay - bay * h;
		return MathF.Sqrt(dx * dx + dy * dy) - r;
	}

	private static float SmoothStep(float e0, float e1, float x)
	{
		float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static Color AddColor(Color a, Color b, float weight) => new(
		Math.Clamp(a.R + b.R * weight, 0f, 1f),
		Math.Clamp(a.G + b.G * weight, 0f, 1f),
		Math.Clamp(a.B + b.B * weight, 0f, 1f),
		1f);
}
