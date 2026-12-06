using EgoGui.Core;
using EgoPro.GodotBridge.Spine;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Lowest-level Godot <see cref="CanvasItem"/> (<c>_Draw()</c>) geometry batcher for <see cref="EgoUi"/>:
/// <para>
/// • Zero child <c>CanvasItem</c> RIDs, zero <c>ShaderMaterial</c> allocations, 100% strict painter's order inside <c>_Draw()</c>.
/// • Tessellates per-corner rounded &amp; HD-2D chamfered rects, linear gradients, soft multi-ring drop shadows,
///   crisp mitered borders, and lines into batched indexed GPU triangle arrays (<see cref="RenderingServer.CanvasItemAddTriangleArray"/>).
/// • Performs exact Sutherland-Hodgman polygon clipping, UV-subrect image cropping (<see cref="CanvasItem.DrawTextureRectRegion"/>),
///   and line-clamped text rendering against every nested <c>PushClip</c> / <c>PopClip</c> scroll viewport.
/// • Runs identically in both Runtime and Godot Editor (<c>[Tool]</c>) 2D viewport!
/// </para>
/// </summary>
public sealed class EgoGuiLowLevelDrawer
{
	public const TextServer.LineBreakFlag CjkBreakFlags =
		TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.GraphemeBound;
	public const float LineGapPx = 3f;

	private readonly List<Vector2> _verts = new(1024);
	private readonly List<Color> _cols = new(1024);
	private readonly List<int> _indices = new(2048);

	private readonly List<Vector2> _outerContour = new(48);
	private readonly List<Vector2> _innerContour = new(48);
	private readonly List<(Vector2 Pos, Color Col)> _polyA = new(64);
	private readonly List<(Vector2 Pos, Color Col)> _polyB = new(64);
	private readonly Dictionary<long, Dictionary<string, TextParagraph>> _paraCache = new(16);
	private int _paraCacheCount;
	private readonly HashSet<string> _stringPool = new(256, StringComparer.Ordinal);
	private readonly GodotSpineCanvasLayerPool _layerPool = new();

	/// <summary>移动端轻量几何模式：圆角细分 3 段 + 单层软阴影，减少约 55% 顶点数与数组分配。</summary>
	public bool MobileLiteGeometry { get; set; }

	/// <summary>全局字体缩放倍率（与 <see cref="EgoGuiCanvasHost.UiFontScale"/> 严格同步）。</summary>
	public float FontScale { get; set; } = 1.0f;

	public void ClearTextCaches()
	{
		foreach (Dictionary<string, TextParagraph> b in _paraCache.Values)
		{
			foreach (TextParagraph p in b.Values)
				p.Dispose();
		}
		_paraCache.Clear();
		_paraCacheCount = 0;
	}

	public void DisposeCachedResources()
	{
		ClearTextCaches();
		_stringPool.Clear();
		_layerPool.Dispose();
	}

	private EgoRect[] _clipStack = new EgoRect[16];
	private readonly List<Rect2> _hudHitRects = new(64);

	/// <summary>
	/// 同步判断逻辑画布坐标是否落在当前帧任何已绘制的 HUD 面板/按钮/弹窗之上，
	/// 避免移动端触摸首帧因一帧滞后的 <c>WantCaptureMouse</c> 被穿透到 3D 棋盘或误关闭右键菜单。
	/// </summary>
	public bool HitTestHud(Vector2 canvasPos)
	{
		for (int i = _hudHitRects.Count - 1; i >= 0; i--)
		{
			if (_hudHitRects[i].HasPoint(canvasPos))
				return true;
		}
		return false;
	}

	public void Execute(
		CanvasItem target,
		EgoUi ui,
		Font? regularFont,
		Font? boldFont,
		IReadOnlyDictionary<ulong, Texture2D> textures,
		EgoVec2 viewportSize)
	{
		Rid rootRid = target.GetCanvasItem();
		_verts.Clear();
		_cols.Clear();
		_indices.Clear();
		_hudHitRects.Clear();

		int clipDepth = 1;
		_clipStack[0] = new EgoRect(0f, 0f, MathF.Max(1f, viewportSize.X), MathF.Max(1f, viewportSize.Y));

		var commands = ui.DrawBuffer.Commands;
		bool hasTexturedMesh = false;
		for (int i = 0; i < commands.Length; i++)
		{
			if (commands[i].Kind == EgoDrawCmdKind.TexturedMesh)
			{
				hasTexturedMesh = true;
				break;
			}
		}

		if (hasTexturedMesh)
			_layerPool.BeginFrame(rootRid);
		else if (_layerPool.HasAnyAllocated)
			_layerPool.HideAll();

		Rid activeUiRid = hasTexturedMesh ? _layerPool.AcquireLayer(default) : rootRid;

		for (int i = 0; i < commands.Length; i++)
		{
			ref readonly var cmd = ref commands[i];
			EgoRect clip = _clipStack[clipDepth - 1];

			switch (cmd.Kind)
			{
				case EgoDrawCmdKind.PushClip:
				{
					EgoRect next = clip.Intersect(cmd.Rect);
					if (clipDepth >= _clipStack.Length)
						Array.Resize(ref _clipStack, _clipStack.Length * 2);
					_clipStack[clipDepth++] = next;
					break;
				}
				case EgoDrawCmdKind.PopClip:
				{
					if (clipDepth > 1) clipDepth--;
					break;
				}
				case EgoDrawCmdKind.SdfRect:
				{
					if (hasTexturedMesh)
					{
						Rid nextUiRid = _layerPool.AcquireLayer(default);
						if (nextUiRid != activeUiRid)
						{
							FlushTriangles(activeUiRid);
							activeUiRid = nextUiRid;
						}
					}
					if (cmd.FillColor.A > 0)
					{
						EgoRect hit = cmd.Rect.Intersect(clip);
						if (!hit.IsEmpty && hit.Width >= 2f && hit.Height >= 2f)
							_hudHitRects.Add(new Rect2(hit.X, hit.Y, hit.Width, hit.Height));
					}
					EmitRoundedChamferRect(in cmd, clip);
					break;
				}
				case EgoDrawCmdKind.Image:
				{
					if (hasTexturedMesh)
					{
						Rid nextUiRid = _layerPool.AcquireLayer(default);
						if (nextUiRid != activeUiRid)
						{
							FlushTriangles(activeUiRid);
							activeUiRid = nextUiRid;
						}
					}
					if (CyberIcons.TryDecodeTexture(cmd.TextureId, out Texture2D? iconTex, out Color iconTint) && iconTex is not null)
					{
						FlushTriangles(activeUiRid);
						EmitClippedTexture(activeUiRid, iconTex, cmd.Rect, clip, iconTint);
					}
					else if (textures.TryGetValue(cmd.TextureId, out Texture2D? tex))
					{
						FlushTriangles(activeUiRid);
						EmitClippedTexture(activeUiRid, tex, cmd.Rect, clip, ToColor(cmd.FillColor));
					}
					break;
				}
				case EgoDrawCmdKind.Text:
				{
					if (hasTexturedMesh)
					{
						Rid nextUiRid = _layerPool.AcquireLayer(default);
						if (nextUiRid != activeUiRid)
						{
							FlushTriangles(activeUiRid);
							activeUiRid = nextUiRid;
						}
					}
					ReadOnlySpan<char> txt = ui.GetText(cmd.Text);
					Font? font = (cmd.Bold ? boldFont : regularFont) ?? regularFont ?? boldFont;
					if (!txt.IsEmpty && font is not null)
					{
						FlushTriangles(activeUiRid);
						EmitClippedText(activeUiRid, font, txt, in cmd, clip);
					}
					break;
				}
				case EgoDrawCmdKind.Line:
				{
					if (hasTexturedMesh)
					{
						Rid nextUiRid = _layerPool.AcquireLayer(default);
						if (nextUiRid != activeUiRid)
						{
							FlushTriangles(activeUiRid);
							activeUiRid = nextUiRid;
						}
					}
					EmitClippedLine(cmd.Rect, MathF.Max(1f, cmd.BorderWidth), ToColor(cmd.FillColor), clip);
					break;
				}
				case EgoDrawCmdKind.TexturedMesh:
				{
					FlushTriangles(activeUiRid);
					if (cmd.MeshVertexCount > 0 && cmd.MeshIndexCount > 0 && !clip.IsEmpty)
					{
						bool needClip = !IsRectFullyInside(cmd.Rect, clip);
						if (cmd.TextureId == 0UL)
						{
							Rid colorMeshRid = _layerPool.AcquireLayer(default, needClip, clip);
							GodotSpineCanvasLayerPool.DrawColoredMesh(
								colorMeshRid,
								ui.DrawBuffer.Vertices.Slice(cmd.MeshVertexOffset, cmd.MeshVertexCount),
								ui.DrawBuffer.Indices.Slice(cmd.MeshIndexOffset, cmd.MeshIndexCount),
								cmd.MeshVertexOffset);
						}
						else if ((GodotSpineTextureRegistry.TryGet(cmd.TextureId, out Texture2D? meshTex) ||
						          textures.TryGetValue(cmd.TextureId, out meshTex)) &&
						         meshTex is not null)
						{
							ShaderMaterial mat = GodotSpineShaderCache.Get2DMaterial(cmd.BlendMode, cmd.MeshFlags, cmd.DarkColor);
							Rid meshRid = _layerPool.AcquireLayer(mat.GetRid(), needClip, clip);
							GodotSpineCanvasLayerPool.DrawTexturedMesh(
								meshRid,
								meshTex,
								ui.DrawBuffer.Vertices.Slice(cmd.MeshVertexOffset, cmd.MeshVertexCount),
								ui.DrawBuffer.Indices.Slice(cmd.MeshIndexOffset, cmd.MeshIndexCount),
								cmd.MeshVertexOffset);
						}
					}
					break;
				}
			}
		}

		FlushTriangles(activeUiRid);
		if (hasTexturedMesh)
			_layerPool.EndFrame();
	}

	private void FlushTriangles(Rid canvasRid)
	{
		if (_indices.Count == 0)
			return;

		RenderingServer.CanvasItemAddTriangleArray(
			canvasRid,
			_indices.ToArray(),
			_verts.ToArray(),
			_cols.ToArray());

		_verts.Clear();
		_cols.Clear();
		_indices.Clear();
	}

	private void EmitRoundedChamferRect(in EgoDrawCmd cmd, EgoRect clip)
	{
		if (clip.IsEmpty || cmd.Rect.Width <= 0.1f || cmd.Rect.Height <= 0.1f)
			return;

		// 1. Soft analytical drop shadow (desktop 3 rings, mobile 1 clean ring)
		if (cmd.Shadow.IsVisible)
		{
			Color baseShadow = ToColor(cmd.Shadow.Color);
			float blur = MathF.Max(2f, cmd.Shadow.Blur);
			int rings = MobileLiteGeometry ? 1 : 3;
			for (int r = rings; r >= 1; r--)
			{
				float frac = r / (float)rings;
				float expand = blur * frac * (MobileLiteGeometry ? 0.36f : 0.55f);
				float ringAlpha = MobileLiteGeometry
					? (baseShadow.A * 0.42f)
					: (baseShadow.A * (1f - frac * 0.72f) * 0.42f);
				if (ringAlpha <= 0.005f) continue;

				EgoRect shRect = new(
					cmd.Rect.X + cmd.Shadow.OffsetX - expand,
					cmd.Rect.Y + cmd.Shadow.OffsetY - expand,
					cmd.Rect.Width + expand * 2f,
					cmd.Rect.Height + expand * 2f);

				if (!RectsOverlap(shRect, clip)) continue;

				var shRad = new EgoCornerRadii(
					cmd.Radius.TopLeft > 0f ? cmd.Radius.TopLeft + expand * 0.5f : 0f,
					cmd.Radius.TopRight > 0f ? cmd.Radius.TopRight + expand * 0.5f : 0f,
					cmd.Radius.BottomRight > 0f ? cmd.Radius.BottomRight + expand * 0.5f : 0f,
					cmd.Radius.BottomLeft > 0f ? cmd.Radius.BottomLeft + expand * 0.5f : 0f);

				BuildContour(_outerContour, shRect, shRad, cmd.Chamfer, shRad, cmd.Chamfer, MobileLiteGeometry ? 3 : 5);
				EmitFilledConvexPolygon(_outerContour, shRect, new Color(baseShadow.R, baseShadow.G, baseShadow.B, ringAlpha), null, 0f, clip);
			}
		}

		if (!RectsOverlap(cmd.Rect, clip))
			return;

		// 2. Filled body (solid or hardware-interpolated linear gradient)
		bool hasFill = cmd.FillColor.A > 0;
		bool hasBorder = cmd.BorderWidth > 0.05f && cmd.BorderColor.A > 0;
		if (!hasFill && !hasBorder)
			return;

		int arcSegs = MobileLiteGeometry ? 3 : 5;
		bool rectFullyInside = IsRectFullyInside(cmd.Rect, clip);
		BuildContour(_outerContour, cmd.Rect, cmd.Radius, cmd.Chamfer, cmd.Radius, cmd.Chamfer, arcSegs);

		if (hasFill)
		{
			Color fillA = ToColor(cmd.FillColor);
			Color? fillB = cmd.GradientEndColor.A > 0 ? ToColor(cmd.GradientEndColor) : null;
			EmitFilledConvexPolygon(_outerContour, cmd.Rect, fillA, fillB, Mathf.DegToRad(cmd.GradientAngleDeg), clip, rectFullyInside);
		}

		// 3. Crisp mitered border ring (outer & inner share identical corner topology so counts always match 1:1)
		if (hasBorder)
		{
			float bw = MathF.Min(cmd.BorderWidth, MathF.Min(cmd.Rect.Width, cmd.Rect.Height) * 0.5f);
			Color bCol = ToColor(cmd.BorderColor);
			EgoRect inner = new(cmd.Rect.X + bw, cmd.Rect.Y + bw, MathF.Max(0f, cmd.Rect.Width - bw * 2f), MathF.Max(0f, cmd.Rect.Height - bw * 2f));
			var innerRad = new EgoCornerRadii(
				MathF.Max(0f, cmd.Radius.TopLeft - bw),
				MathF.Max(0f, cmd.Radius.TopRight - bw),
				MathF.Max(0f, cmd.Radius.BottomRight - bw),
				MathF.Max(0f, cmd.Radius.BottomLeft - bw));
			var innerCh = new EgoCornerRadii(
				MathF.Max(0f, cmd.Chamfer.TopLeft - bw * 0.707f),
				MathF.Max(0f, cmd.Chamfer.TopRight - bw * 0.707f),
				MathF.Max(0f, cmd.Chamfer.BottomRight - bw * 0.707f),
				MathF.Max(0f, cmd.Chamfer.BottomLeft - bw * 0.707f));

			BuildContour(_innerContour, inner, innerRad, innerCh, cmd.Radius, cmd.Chamfer, arcSegs);
			int n = _outerContour.Count;
			if (n == _innerContour.Count && n >= 3)
			{
				if (rectFullyInside)
				{
					// 无裁剪快路径：整圈边框一次性写入共享顶点与索引，0 次 Sutherland-Hodgman 裁剪
					int baseIdx = _verts.Count;
					for (int i = 0; i < n; i++)
					{
						_verts.Add(_outerContour[i]);
						_cols.Add(bCol);
						_verts.Add(_innerContour[i]);
						_cols.Add(bCol);
					}
					for (int i = 0; i < n; i++)
					{
						int next = (i + 1) % n;
						int o0 = baseIdx + i * 2;
						int i0 = o0 + 1;
						int o1 = baseIdx + next * 2;
						int i1 = o1 + 1;
						_indices.Add(o0); _indices.Add(o1); _indices.Add(i1);
						_indices.Add(o0); _indices.Add(i1); _indices.Add(i0);
					}
				}
				else
				{
					for (int i = 0; i < n; i++)
					{
						int next = (i + 1) % n;
						EmitClippedQuad(_outerContour[i], _outerContour[next], _innerContour[next], _innerContour[i], bCol, clip);
					}
				}
			}
		}
	}

	private static void BuildContour(List<Vector2> dst, EgoRect r, EgoCornerRadii rad, EgoCornerRadii ch, EgoCornerRadii modeRad, EgoCornerRadii modeCh, int arcSegs)
	{
		dst.Clear();
		float maxC = MathF.Min(r.Width, r.Height) * 0.5f;

		AddCorner(dst, r.X, r.Y, Math.Clamp(rad.TopLeft, 0f, maxC), Math.Clamp(ch.TopLeft, 0f, maxC), modeCh.TopLeft > 0.25f, modeRad.TopLeft > 0.25f, 0, arcSegs);
		AddCorner(dst, r.Right, r.Y, Math.Clamp(rad.TopRight, 0f, maxC), Math.Clamp(ch.TopRight, 0f, maxC), modeCh.TopRight > 0.25f, modeRad.TopRight > 0.25f, 1, arcSegs);
		AddCorner(dst, r.Right, r.Bottom, Math.Clamp(rad.BottomRight, 0f, maxC), Math.Clamp(ch.BottomRight, 0f, maxC), modeCh.BottomRight > 0.25f, modeRad.BottomRight > 0.25f, 2, arcSegs);
		AddCorner(dst, r.X, r.Bottom, Math.Clamp(rad.BottomLeft, 0f, maxC), Math.Clamp(ch.BottomLeft, 0f, maxC), modeCh.BottomLeft > 0.25f, modeRad.BottomLeft > 0.25f, 3, arcSegs);
	}

	private static void AddCorner(List<Vector2> dst, float cx, float cy, float r, float c, bool chamferMode, bool roundMode, int cornerIdx, int segs)
	{
		if (chamferMode)
		{
			switch (cornerIdx)
			{
				case 0: dst.Add(new Vector2(cx, cy + c)); dst.Add(new Vector2(cx + c, cy)); break;
				case 1: dst.Add(new Vector2(cx - c, cy)); dst.Add(new Vector2(cx, cy + c)); break;
				case 2: dst.Add(new Vector2(cx, cy - c)); dst.Add(new Vector2(cx - c, cy)); break;
				case 3: dst.Add(new Vector2(cx + c, cy)); dst.Add(new Vector2(cx, cy - c)); break;
			}
			return;
		}

		if (!roundMode)
		{
			dst.Add(new Vector2(cx, cy));
			return;
		}

		Vector2 center;
		float startAngle;
		switch (cornerIdx)
		{
			case 0: center = new Vector2(cx + r, cy + r); startAngle = MathF.PI; break;
			case 1: center = new Vector2(cx - r, cy + r); startAngle = -MathF.PI * 0.5f; break;
			case 2: center = new Vector2(cx - r, cy - r); startAngle = 0f; break;
			default: center = new Vector2(cx + r, cy - r); startAngle = MathF.PI * 0.5f; break;
		}

		float step = (MathF.PI * 0.5f) / segs;
		for (int i = 0; i <= segs; i++)
		{
			float a = startAngle + step * i;
			dst.Add(new Vector2(center.X + MathF.Cos(a) * r, center.Y + MathF.Sin(a) * r));
		}
	}

	private void EmitFilledConvexPolygon(List<Vector2> pts, EgoRect bounds, Color colA, Color? colB, float gradAngleRad, EgoRect clip, bool knownInside = false)
	{
		if (pts.Count < 3) return;

		bool useGrad = colB.HasValue;
		Vector2 gradDir = useGrad ? new Vector2(MathF.Cos(gradAngleRad), MathF.Sin(gradAngleRad)) : Vector2.Zero;
		float invW = bounds.Width > 0.01f ? 1f / bounds.Width : 0f;
		float invH = bounds.Height > 0.01f ? 1f / bounds.Height : 0f;
		float midX = bounds.X + bounds.Width * 0.5f;
		float midY = bounds.Y + bounds.Height * 0.5f;

		// 无裁剪快路径：矩形完全位于裁剪框内时直接写入顶点缓冲，跳过 4 边 Sutherland-Hodgman 裁剪
		if (knownInside || IsRectFullyInside(bounds, clip))
		{
			int baseDirect = _verts.Count;
			for (int i = 0; i < pts.Count; i++)
			{
				Vector2 p = pts[i];
				Color c = colA;
				if (useGrad)
				{
					float nx = (p.X - midX) * invW;
					float ny = (p.Y - midY) * invH;
					float t = Math.Clamp(nx * gradDir.X + ny * gradDir.Y + 0.5f, 0f, 1f);
					c = colA.Lerp(colB!.Value, t);
				}
				_verts.Add(p);
				_cols.Add(c);
			}
			for (int i = 1; i < pts.Count - 1; i++)
			{
				_indices.Add(baseDirect);
				_indices.Add(baseDirect + i);
				_indices.Add(baseDirect + i + 1);
			}
			return;
		}

		_polyA.Clear();
		for (int i = 0; i < pts.Count; i++)
		{
			Vector2 p = pts[i];
			Color c = colA;
			if (useGrad)
			{
				float nx = (p.X - midX) * invW;
				float ny = (p.Y - midY) * invH;
				float t = Math.Clamp(nx * gradDir.X + ny * gradDir.Y + 0.5f, 0f, 1f);
				c = colA.Lerp(colB!.Value, t);
			}
			_polyA.Add((p, c));
		}

		ClipPolygonToRect(_polyA, _polyB, clip);
		if (_polyA.Count < 3) return;

		int baseIdx = _verts.Count;
		for (int i = 0; i < _polyA.Count; i++)
		{
			_verts.Add(_polyA[i].Pos);
			_cols.Add(_polyA[i].Col);
		}
		for (int i = 1; i < _polyA.Count - 1; i++)
		{
			_indices.Add(baseIdx);
			_indices.Add(baseIdx + i);
			_indices.Add(baseIdx + i + 1);
		}
	}

	private void EmitClippedQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col, EgoRect clip)
	{
		_polyA.Clear();
		_polyA.Add((a, col));
		_polyA.Add((b, col));
		_polyA.Add((c, col));
		_polyA.Add((d, col));
		ClipPolygonToRect(_polyA, _polyB, clip);
		if (_polyA.Count < 3) return;

		int baseIdx = _verts.Count;
		for (int i = 0; i < _polyA.Count; i++)
		{
			_verts.Add(_polyA[i].Pos);
			_cols.Add(_polyA[i].Col);
		}
		for (int i = 1; i < _polyA.Count - 1; i++)
		{
			_indices.Add(baseIdx);
			_indices.Add(baseIdx + i);
			_indices.Add(baseIdx + i + 1);
		}
	}

	private void EmitClippedLine(EgoRect lineRect, float thickness, Color col, EgoRect clip)
	{
		Vector2 a = new(lineRect.X, lineRect.Y);
		Vector2 b = new(lineRect.X + lineRect.Width, lineRect.Y + lineRect.Height);
		Vector2 delta = b - a;
		float len = delta.Length();
		if (len < 0.001f) return;

		Vector2 perp = new Vector2(-delta.Y, delta.X) * (thickness * 0.5f / len);
		EmitClippedQuad(a + perp, b + perp, b - perp, a - perp, col, clip);
	}

	private static void EmitClippedTexture(Rid canvasRid, Texture2D tex, EgoRect dst, EgoRect clip, Color modulate)
	{
		if (clip.IsEmpty || dst.Width <= 0.01f || dst.Height <= 0.01f)
			return;

		Vector2 texSize = tex.GetSize();
		if (texSize.X <= 0f || texSize.Y <= 0f)
			return;

		// Aspect-preserving FitContain inside dst so 1:1 artworks & 59:86 scans are NEVER distorted or squished!
		float texAspect = texSize.X / texSize.Y;
		float dstAspect = dst.Width / dst.Height;
		EgoRect fit = dst;
		if (MathF.Abs(texAspect - dstAspect) > 0.03f)
		{
			if (texAspect > dstAspect)
			{
				float h = dst.Width / texAspect;
				fit = new EgoRect(dst.X, dst.Y + (dst.Height - h) * 0.5f, dst.Width, h);
			}
			else
			{
				float w = dst.Height * texAspect;
				fit = new EgoRect(dst.X + (dst.Width - w) * 0.5f, dst.Y, w, dst.Height);
			}
		}

		EgoRect inter = fit.Intersect(clip);
		if (inter.IsEmpty || fit.Width <= 0.01f || fit.Height <= 0.01f)
			return;

		float u0 = (inter.X - fit.X) / fit.Width;
		float v0 = (inter.Y - fit.Y) / fit.Height;
		float u1 = (inter.Right - fit.X) / fit.Width;
		float v1 = (inter.Bottom - fit.Y) / fit.Height;

		Rect2 dstRect = new(inter.X, inter.Y, inter.Width, inter.Height);
		Rect2 srcRect = new(u0 * texSize.X, v0 * texSize.Y, (u1 - u0) * texSize.X, (v1 - v0) * texSize.Y);
		RenderingServer.CanvasItemAddTextureRectRegion(canvasRid, dstRect, tex.GetRid(), srcRect, modulate);
	}

	private string GetPooledString(ReadOnlySpan<char> txt)
	{
		var lookup = _stringPool.GetAlternateLookup<ReadOnlySpan<char>>();
		if (lookup.TryGetValue(txt, out string? existing))
			return existing;
		if (_stringPool.Count >= 1024)
			_stringPool.Clear();
		string created = txt.ToString();
		_stringPool.Add(created);
		return created;
	}

	private TextParagraph GetOrShapeParagraph(ReadOnlySpan<char> txt, Font font, int fsize, bool bold, float availW)
	{
		int widthInt = Math.Max(8, (int)MathF.Round(availW));
		long key = ((long)fsize << 32) | ((bold ? 1L : 0L) << 31) | (uint)widthInt;
		if (_paraCache.TryGetValue(key, out Dictionary<string, TextParagraph>? bucket))
		{
			var lookup = bucket.GetAlternateLookup<ReadOnlySpan<char>>();
			if (lookup.TryGetValue(txt, out TextParagraph? cached))
				return cached;
		}
		else
		{
			bucket = new Dictionary<string, TextParagraph>(16, StringComparer.Ordinal);
			_paraCache[key] = bucket;
		}

		if (_paraCacheCount >= 128)
		{
			foreach (Dictionary<string, TextParagraph> b in _paraCache.Values)
			{
				foreach (TextParagraph p in b.Values)
					p.Dispose();
			}
			_paraCache.Clear();
			_paraCacheCount = 0;
			bucket = new Dictionary<string, TextParagraph>(16, StringComparer.Ordinal);
			_paraCache[key] = bucket;
		}

		string str = GetPooledString(txt);
		var para = new TextParagraph
		{
			BreakFlags = CjkBreakFlags,
			JustificationFlags = TextServer.JustificationFlag.None,
			Width = widthInt,
		};
		para.AddString(str, font, fsize);
		bucket[str] = para;
		_paraCacheCount++;
		return para;
	}

	private void EmitClippedText(Rid canvasRid, Font font, ReadOnlySpan<char> txt, in EgoDrawCmd cmd, EgoRect clip)
	{
		if (clip.IsEmpty || cmd.Rect.Right <= clip.X || cmd.Rect.X >= clip.Right)
			return;

		int fsize = EgoGuiCanvasHost.ResolveScaledFontPx(cmd.FontSize, FontScale);
		float ascent = font.GetAscent(fsize);
		float lineH = MathF.Max(1f, font.GetHeight(fsize));
		float availW = MathF.Min(cmd.Rect.Width > 1f ? cmd.Rect.Width : clip.Right - cmd.Rect.X, clip.Right - cmd.Rect.X);
		if (availW <= 2f) return;

		Color col = ToColor(cmd.FillColor);
		HorizontalAlignment hAlign = cmd.TextAlign switch
		{
			EgoAlign.Center => HorizontalAlignment.Center,
			EgoAlign.End => HorizontalAlignment.Right,
			_ => HorizontalAlignment.Left,
		};
		bool singleLineForced = cmd.TextOverflow == EgoTextOverflow.NoWrap ||
			(cmd.TextOverflow == EgoTextOverflow.Ellipsis && cmd.MaxLines <= 1);
		bool hasNewline = !singleLineForced && txt.Contains('\n');
		// 快路径：不含换行符且容器高度不足 1.45 行或强制单行时走单行绘制，省去每帧重复 font.GetStringSize() 调用
		bool multiLine = hasNewline;
		string? pooledStr = null;
		if (!singleLineForced && !multiLine && cmd.Rect.Height > lineH * 1.45f)
		{
			pooledStr = GetPooledString(txt);
			float singleW = font.GetStringSize(pooledStr, HorizontalAlignment.Left, -1f, fsize).X;
			multiLine = singleW > availW + 1f;
		}

		if (multiLine)
		{
			TextParagraph para = GetOrShapeParagraph(txt, font, fsize, cmd.Bold, availW);
			int lines = para.GetLineCount();
			if (cmd.MaxLines > 0 && lines > cmd.MaxLines)
				lines = cmd.MaxLines;
			float curY = cmd.Rect.Y;
			for (int li = 0; li < lines; li++)
			{
				float lh = para.GetLineSize(li).Y;
				// Per-line scroll clip strictly against clip.Y..clip.Bottom (never truncates mid-sentence when flex wraps taller!)
				if (curY + lh >= clip.Y - 1f && curY <= clip.Bottom - lh * 0.25f)
					para.DrawLine(canvasRid, new Vector2(cmd.Rect.X, curY), li, col);
				curY += lh + LineGapPx;
				if (curY > clip.Bottom)
					break;
			}
		}
		else
		{
			if (!RectsOverlap(cmd.Rect, clip))
				return;
			float yOff = cmd.Rect.Height > lineH ? (cmd.Rect.Height - lineH) * 0.5f : 0f;
			float topY = cmd.Rect.Y + yOff;
			if (topY + lineH * 0.35f < clip.Y || topY + lineH * 0.65f > clip.Bottom)
				return;

			string drawStr = pooledStr ?? GetPooledString(txt);
			if (cmd.TextOverflow == EgoTextOverflow.Ellipsis && font.GetStringSize(drawStr, HorizontalAlignment.Left, -1f, fsize).X > availW)
			{
				int lo = 0, hi = drawStr.Length;
				while (lo < hi)
				{
					int mid = (lo + hi + 1) >> 1;
					string cand = drawStr[..mid] + "…";
					if (font.GetStringSize(cand, HorizontalAlignment.Left, -1f, fsize).X <= availW)
						lo = mid;
					else
						hi = mid - 1;
				}
				drawStr = lo > 0 ? drawStr[..lo] + "…" : "…";
			}

			font.DrawString(
				canvasRid,
				new Vector2(cmd.Rect.X, topY + ascent),
				drawStr,
				hAlign,
				availW,
				fsize,
				col);
		}
	}

	/// <summary>
	/// Fast Sutherland-Hodgman polygon clip against axis-aligned <paramref name="clip"/> rect (in-place via scratch buffer).
	/// </summary>
	private static void ClipPolygonToRect(List<(Vector2 Pos, Color Col)> poly, List<(Vector2 Pos, Color Col)> scratch, EgoRect clip)
	{
		// Edge 0: x >= clip.X
		ClipEdge(poly, scratch, 0, clip.X);
		if (poly.Count < 3) return;
		// Edge 1: x <= clip.Right
		ClipEdge(poly, scratch, 1, clip.Right);
		if (poly.Count < 3) return;
		// Edge 2: y >= clip.Y
		ClipEdge(poly, scratch, 2, clip.Y);
		if (poly.Count < 3) return;
		// Edge 3: y <= clip.Bottom
		ClipEdge(poly, scratch, 3, clip.Bottom);
	}

	private static void ClipEdge(List<(Vector2 Pos, Color Col)> poly, List<(Vector2 Pos, Color Col)> scratch, int edge, float bound)
	{
		scratch.Clear();
		int n = poly.Count;
		if (n == 0) return;

		var prev = poly[n - 1];
		bool prevIn = IsInside(prev.Pos, edge, bound);

		for (int i = 0; i < n; i++)
		{
			var cur = poly[i];
			bool curIn = IsInside(cur.Pos, edge, bound);

			if (curIn)
			{
				if (!prevIn)
					scratch.Add(Intersect(prev, cur, edge, bound));
				scratch.Add(cur);
			}
			else if (prevIn)
			{
				scratch.Add(Intersect(prev, cur, edge, bound));
			}

			prev = cur;
			prevIn = curIn;
		}

		poly.Clear();
		for (int i = 0; i < scratch.Count; i++)
			poly.Add(scratch[i]);
	}

	private static bool IsInside(Vector2 p, int edge, float bound) => edge switch
	{
		0 => p.X >= bound,
		1 => p.X <= bound,
		2 => p.Y >= bound,
		_ => p.Y <= bound,
	};

	private static (Vector2 Pos, Color Col) Intersect((Vector2 Pos, Color Col) a, (Vector2 Pos, Color Col) b, int edge, float bound)
	{
		float t;
		if (edge is 0 or 1)
		{
			float dx = b.Pos.X - a.Pos.X;
			t = MathF.Abs(dx) > 1e-6f ? (bound - a.Pos.X) / dx : 0f;
		}
		else
		{
			float dy = b.Pos.Y - a.Pos.Y;
			t = MathF.Abs(dy) > 1e-6f ? (bound - a.Pos.Y) / dy : 0f;
		}
		t = Math.Clamp(t, 0f, 1f);
		return (a.Pos.Lerp(b.Pos, t), a.Col.Lerp(b.Col, t));
	}

	private static bool RectsOverlap(EgoRect a, EgoRect b) =>
		a.X < b.Right && a.Right > b.X && a.Y < b.Bottom && a.Bottom > b.Y;

	private static bool IsRectFullyInside(EgoRect inner, EgoRect outer) =>
		inner.X >= outer.X && inner.Right <= outer.Right && inner.Y >= outer.Y && inner.Bottom <= outer.Bottom;

	private static Color ToColor(EgoColor c) => new(c.Rf, c.Gf, c.Bf, c.Af);
}
