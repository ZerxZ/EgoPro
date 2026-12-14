using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

/// <summary>
/// 20-byte packed vertex 1:1 binary-compatible with Dear ImGui <c>ImDrawVert</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct EgoDrawVertex
{
    public float X;
    public float Y;
    public float U;
    public float V;
    public uint Rgba;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoDrawVertex(float x, float y, float u, float v, EgoColor color)
    {
        X = x;
        Y = y;
        U = u;
        V = v;
        Rgba = color.PackedRgba;
    }
}

[Flags]
public enum EgoShaderFlags : uint
{
    None = 0,
    SolidOrTexture = 0,
    SdfRect = 1 << 0,
    MsdfText = 1 << 1,
    BackdropBlur = 1 << 2,
}

public enum EgoBlendMode : byte
{
    Normal = 0,
    Additive = 1,
    Multiply = 2,
    Screen = 3,
}

[Flags]
public enum EgoMeshFlags : byte
{
    None = 0,
    PremultipliedAlpha = 1 << 0,
    TwoColorTint = 1 << 1,
}

[StructLayout(LayoutKind.Sequential)]
public struct EgoDrawBatch
{
    public EgoRect ClipRect;
    public ulong TextureId;
    public int IndexOffset;
    public int IndexCount;
    public EgoShaderFlags ShaderFlags;
    public EgoBlendMode BlendMode;
    public EgoMeshFlags MeshFlags;
    public EgoColor DarkColor;
}

public enum EgoDrawCmdKind : byte
{
    SdfRect = 0,
    Text = 1,
    Image = 2,
    Line = 3,
    PushClip = 4,
    PopClip = 5,
    TexturedMesh = 6,
    OrbitalRing = 7,
    OrbitalPanel = 8,
}

public enum EgoOrbitalRingMode : byte
{
    SolidCircle = 0,
    HollowRing = 1,
    ProgressArc = 2,
    SegmentedTicks = 3,
    OrbitalDashed = 4,
}

/// <summary>
/// Unmanaged flat draw command for high-level SDF backends (Godot CanvasItem Shader / Standalone GPU / ImGui Callback).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EgoDrawCmd
{
    public EgoDrawCmdKind Kind;
    public EgoRect Rect;
    public EgoColor FillColor;
    public EgoColor GradientEndColor;
    public float GradientAngleDeg;
    public EgoColor BorderColor;
    public float BorderWidth;
    public EgoCornerRadii Radius;
    public EgoCornerRadii Chamfer;
    public EgoShadow Shadow;
    public EgoTextSlice Text;
    public float FontSize;
    public bool Bold;
    public bool Monospace;
    public EgoFontRole FontRole;
    public EgoAlign TextAlign;
    public EgoTextOverflow TextOverflow;
    public byte MaxLines;
    public ulong TextureId;
    public float RotationDeg;
    public int ZIndex;
    public int MeshVertexOffset;
    public int MeshVertexCount;
    public int MeshIndexOffset;
    public int MeshIndexCount;
    public EgoBlendMode BlendMode;
    public EgoMeshFlags MeshFlags;
    public EgoColor DarkColor;
    // Orbital Ring & Frosted Obsidian Panel SDF parameters (unmanaged, 0 GC)
    public EgoOrbitalRingMode OrbitalRingMode;
    public float RingOuterRadiusRatio;
    public float RingStartAngleRad;
    public float RingFillRatio;
    public float RingSegmentCount;
    public float RingDashRatio;
    public float HoverProgress;
    public float PressProgress;
    public float RippleProgress;
    public float RippleOriginX;
    public float RippleOriginY;
    public float FrostStrength;
    public float GrainAmount;
    public float SweepSpeed;
    public float SweepIntensity;
    public byte FoilRarity;
}

/// <summary>
/// Dual-mode flat draw buffer: emits both high-level SDF commands AND Dear ImGui-compatible 20-byte triangle batches.
/// Reset() is O(1) with 0 heap allocations in steady state.
/// </summary>
public sealed class EgoDrawBuffer
{
    private EgoDrawCmd[] _commands;
    private int _commandCount;

    private EgoDrawVertex[] _vertices;
    private int _vertexCount;

    private uint[] _indices;
    private int _indexCount;

    private EgoDrawBatch[] _batches;
    private int _batchCount;

    private EgoRect[] _clipStack;
    private int _clipDepth;

    private float[] _opacityStack;
    private int _opacityDepth;

    public bool EmitTessellatedMesh { get; set; } = true;

    public EgoDrawBuffer(int initialCommands = 512, int initialVertices = 4096, int initialIndices = 8192)
    {
        _commands = new EgoDrawCmd[initialCommands];
        _vertices = new EgoDrawVertex[initialVertices];
        _indices = new uint[initialIndices];
        _batches = new EgoDrawBatch[64];
        _clipStack = new EgoRect[32];
        _opacityStack = new float[32];
        _opacityStack[0] = 1f;
        _opacityDepth = 1;
    }

    public ReadOnlySpan<EgoDrawCmd> Commands => _commands.AsSpan(0, _commandCount);
    public ReadOnlySpan<EgoDrawVertex> Vertices => _vertices.AsSpan(0, _vertexCount);
    public ReadOnlySpan<uint> Indices => _indices.AsSpan(0, _indexCount);
    public ReadOnlySpan<EgoDrawBatch> Batches => _batches.AsSpan(0, _batchCount);

    public int CommandCount => _commandCount;
    public int VertexCount => _vertexCount;
    public int IndexCount => _indexCount;
    public int BatchCount => _batchCount;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset(EgoRect viewportClip)
    {
        _commandCount = 0;
        _vertexCount = 0;
        _indexCount = 0;
        _batchCount = 0;
        _clipDepth = 1;
        _clipStack[0] = viewportClip;
        _opacityDepth = 1;
        _opacityStack[0] = 1f;
    }

    public EgoRect CurrentClip => _clipDepth > 0 ? _clipStack[_clipDepth - 1] : EgoRect.Empty;
    public float CurrentOpacity => _opacityDepth > 0 ? _opacityStack[_opacityDepth - 1] : 1f;

    /// <summary>Zero-allocation disposable scope returned by <see cref="PushOpacityScope"/>.</summary>
    public readonly ref struct EgoOpacityScope
    {
        private readonly EgoDrawBuffer _buffer;
        internal EgoOpacityScope(EgoDrawBuffer buffer) => _buffer = buffer;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => _buffer.PopOpacity();
    }

    /// <summary>
    /// Multiplies the active hierarchical draw opacity by <paramref name="opacity"/> (clamped 0..1)
    /// for all subsequent draw commands until <see cref="PopOpacity"/> or scope disposal.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PushOpacity(float opacity)
    {
        float next = CurrentOpacity * Math.Clamp(opacity, 0f, 1f);
        if (_opacityDepth >= _opacityStack.Length)
            Array.Resize(ref _opacityStack, _opacityStack.Length * 2);
        _opacityStack[_opacityDepth++] = next;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PopOpacity()
    {
        if (_opacityDepth > 1)
            _opacityDepth--;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoOpacityScope PushOpacityScope(float opacity)
    {
        PushOpacity(opacity);
        return new EgoOpacityScope(this);
    }

    public void PushClip(EgoRect rect)
    {
        var intersected = _clipDepth > 0 ? CurrentClip.Intersect(rect) : rect;
        if (_clipDepth >= _clipStack.Length)
            Array.Resize(ref _clipStack, _clipStack.Length * 2);
        _clipStack[_clipDepth++] = intersected;

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.PushClip,
            Rect = intersected,
        });
    }

    public void PopClip()
    {
        if (_clipDepth > 1)
            _clipDepth--;

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.PopClip,
            Rect = CurrentClip,
        });
    }

    public void AddRect(in EgoDrawCmd cmd)
    {
        AddCommand(cmd);

        if (!EmitTessellatedMesh || cmd.Rect.IsEmpty)
            return;

        if (cmd.FillColor.A > 0)
        {
            if (cmd.Chamfer.IsZero)
                EmitQuad(cmd.Rect, cmd.FillColor, 0UL, EgoShaderFlags.SolidOrTexture);
            else
                EmitChamferedQuad(cmd.Rect, cmd.Chamfer, cmd.FillColor, 0UL);
        }

        if (cmd.BorderWidth > 0f && cmd.BorderColor.A > 0)
        {
            var bw = cmd.BorderWidth;
            var r = cmd.Rect;
            EmitQuad(new EgoRect(r.X, r.Y, r.Width, bw), cmd.BorderColor, 0UL, EgoShaderFlags.SolidOrTexture);
            EmitQuad(new EgoRect(r.X, r.Bottom - bw, r.Width, bw), cmd.BorderColor, 0UL, EgoShaderFlags.SolidOrTexture);
            EmitQuad(new EgoRect(r.X, r.Y + bw, bw, MathF.Max(0f, r.Height - bw * 2f)), cmd.BorderColor, 0UL, EgoShaderFlags.SolidOrTexture);
            EmitQuad(new EgoRect(r.Right - bw, r.Y + bw, bw, MathF.Max(0f, r.Height - bw * 2f)), cmd.BorderColor, 0UL, EgoShaderFlags.SolidOrTexture);
        }
    }

    public void AddImage(
        EgoRect rect,
        ulong textureId,
        EgoColor tint,
        EgoCornerRadii radius = default,
        int zIndex = 0,
        float rotationDeg = 0f,
        byte foilRarity = 0,
        EgoColor foilTint = default,
        bool foilIsSquare = false,
        float foilTiltX = 0f,
        float foilTiltY = 0f)
    {
        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.Image,
            Rect = rect,
            FillColor = tint,
            TextureId = textureId,
            Radius = radius,
            RotationDeg = rotationDeg,
            ZIndex = zIndex,
            FoilRarity = foilRarity,
            DarkColor = foilTint,
            FrostStrength = foilIsSquare ? 1f : 0f,
            RippleOriginX = foilTiltX,
            RippleOriginY = foilTiltY,
        });

        if (EmitTessellatedMesh && !rect.IsEmpty && tint.A > 0)
            EmitQuad(rect, tint, textureId, EgoShaderFlags.SolidOrTexture);
    }

    public void AddText(
        EgoRect rect,
        EgoTextSlice text,
        float fontSize,
        EgoColor color,
        bool bold = false,
        int zIndex = 0,
        EgoAlign textAlign = EgoAlign.Auto,
        EgoTextOverflow textOverflow = EgoTextOverflow.Wrap,
        byte maxLines = 0,
        bool monospace = false,
        EgoFontRole fontRole = EgoFontRole.Default)
    {
        if (text.IsEmpty || color.A == 0)
            return;

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.Text,
            Rect = rect,
            Text = text,
            FontSize = fontSize,
            FillColor = color,
            Bold = bold,
            Monospace = monospace,
            FontRole = fontRole,
            TextAlign = textAlign,
            TextOverflow = textOverflow,
            MaxLines = maxLines,
            ZIndex = zIndex,
        });
    }

    public void AddLine(EgoVec2 from, EgoVec2 to, float thickness, EgoColor color, int zIndex = 0)
    {
        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.Line,
            Rect = new EgoRect(from.X, from.Y, to.X - from.X, to.Y - from.Y),
            BorderWidth = thickness,
            FillColor = color,
            ZIndex = zIndex,
        });

        if (!EmitTessellatedMesh || color.A == 0 || thickness <= 0f)
            return;

        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;

        var nx = -dy / len * (thickness * 0.5f);
        var ny = dx / len * (thickness * 0.5f);

        var baseVertex = ReserveVertices(4);
        var baseIndex = ReserveIndices(6);
        _vertices[baseVertex + 0] = new EgoDrawVertex(from.X + nx, from.Y + ny, 0f, 0f, color);
        _vertices[baseVertex + 1] = new EgoDrawVertex(to.X + nx, to.Y + ny, 1f, 0f, color);
        _vertices[baseVertex + 2] = new EgoDrawVertex(to.X - nx, to.Y - ny, 1f, 1f, color);
        _vertices[baseVertex + 3] = new EgoDrawVertex(from.X - nx, from.Y - ny, 0f, 1f, color);

        WriteQuadIndices(baseIndex, (uint)baseVertex);
        AppendToBatch(CurrentClip, 0UL, EgoShaderFlags.SolidOrTexture, baseIndex, 6);
    }

    /// <summary>
    /// Appends an arbitrary indexed textured triangle mesh (e.g. Spine skeletal sub-batch) into the draw stream
    /// in strict painter's order. Input <paramref name="localIndices"/> are 0-based relative to <paramref name="vertices"/>.
    /// Always stores vertices/indices regardless of <see cref="EmitTessellatedMesh"/> so high-level backends can
    /// read <see cref="EgoDrawCmd.MeshVertexOffset"/> / <see cref="EgoDrawCmd.MeshIndexOffset"/> directly with 0 allocations.
    /// </summary>
    public void AddTexturedMesh(
        ReadOnlySpan<EgoDrawVertex> vertices,
        ReadOnlySpan<uint> localIndices,
        ulong textureId,
        EgoRect bounds,
        EgoBlendMode blendMode = EgoBlendMode.Normal,
        EgoMeshFlags meshFlags = EgoMeshFlags.None,
        EgoColor darkColor = default,
        int zIndex = 0)
    {
        if (vertices.IsEmpty || localIndices.IsEmpty)
            return;

        var baseVertex = ReserveVertices(vertices.Length);
        var baseIndex = ReserveIndices(localIndices.Length);

        vertices.CopyTo(_vertices.AsSpan(baseVertex, vertices.Length));

        var bv = (uint)baseVertex;
        for (var i = 0; i < localIndices.Length; i++)
            _indices[baseIndex + i] = bv + localIndices[i];

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.TexturedMesh,
            Rect = bounds,
            TextureId = textureId,
            ZIndex = zIndex,
            MeshVertexOffset = baseVertex,
            MeshVertexCount = vertices.Length,
            MeshIndexOffset = baseIndex,
            MeshIndexCount = localIndices.Length,
            BlendMode = blendMode,
            MeshFlags = meshFlags,
            DarkColor = darkColor,
        });

        if (EmitTessellatedMesh)
            AppendToBatch(CurrentClip, textureId, EgoShaderFlags.SolidOrTexture, baseIndex, localIndices.Length, blendMode, meshFlags, darkColor);
    }

    /// <summary>
    /// Appends an untextured vertex-colored triangle mesh (used by 2D HSV color squares, rainbow hue bars,
    /// checkerboards, filled parameter curve charts, and stat radar polygons).
    /// </summary>
    public void AddColoredMesh(
        ReadOnlySpan<EgoDrawVertex> vertices,
        ReadOnlySpan<uint> localIndices,
        EgoRect bounds,
        int zIndex = 0)
        => AddTexturedMesh(vertices, localIndices, 0UL, bounds, EgoBlendMode.Normal, EgoMeshFlags.None, default, zIndex);

    /// <summary>
    /// Appends a zero-GC analytical SDF Orbital Ring / Progress Arc / Segmented Tick Ring command.
    /// Automatically degrades to polygonal low-level geometry when <c>LowEffectsMode</c> is enabled on the backend.
    /// </summary>
    public void AddOrbitalRing(
        EgoRect bounds,
        EgoOrbitalRingMode mode,
        EgoColor fillColor,
        EgoColor trackColor,
        EgoColor glowColor,
        float outerRadiusRatio = 0.46f,
        float thicknessPx = 5f,
        float startAngleRad = -1.5707963f,
        float fillRatio = 1f,
        float segmentCount = 24f,
        float dashRatio = 0.56f,
        float rotationAngleRad = 0f,
        float sweepSpeed = 0.85f,
        float sweepIntensity = 0.42f,
        float hoverGlow = 0f,
        float rippleProgress = 0f,
        int zIndex = 0)
    {
        if (bounds.IsEmpty)
            return;

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.OrbitalRing,
            Rect = bounds,
            FillColor = fillColor,
            GradientEndColor = trackColor,
            BorderColor = glowColor,
            BorderWidth = thicknessPx,
            OrbitalRingMode = mode,
            RingOuterRadiusRatio = outerRadiusRatio,
            RingStartAngleRad = startAngleRad,
            RingFillRatio = fillRatio,
            RingSegmentCount = segmentCount,
            RingDashRatio = dashRatio,
            RotationDeg = rotationAngleRad,
            SweepSpeed = sweepSpeed,
            SweepIntensity = sweepIntensity,
            HoverProgress = hoverGlow,
            RippleProgress = rippleProgress,
            ZIndex = zIndex,
        });
    }

    /// <summary>
    /// Appends a zero-GC analytical SDF Frosted Obsidian Rounded Panel / Pill command.
    /// Automatically degrades to batched polygonal rounded geometry when <c>LowEffectsMode</c> is enabled.
    /// </summary>
    public void AddOrbitalPanel(
        EgoRect bounds,
        EgoCornerRadii radius,
        EgoColor fillColor,
        EgoColor gradEndColor,
        EgoColor borderColor,
        EgoColor glowColor,
        float borderWidth = 1f,
        float gradAngleDeg = 90f,
        float frostStrength = 0.16f,
        float grainAmount = 0.022f,
        float hoverProgress = 0f,
        float pressProgress = 0f,
        float rippleProgress = 0f,
        float rippleOriginX = 0.5f,
        float rippleOriginY = 0.5f,
        int zIndex = 0)
    {
        if (bounds.IsEmpty)
            return;

        AddCommand(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.OrbitalPanel,
            Rect = bounds,
            Radius = radius,
            FillColor = fillColor,
            GradientEndColor = gradEndColor,
            GradientAngleDeg = gradAngleDeg,
            BorderColor = borderColor,
            BorderWidth = borderWidth,
            DarkColor = glowColor,
            FrostStrength = frostStrength,
            GrainAmount = grainAmount,
            HoverProgress = hoverProgress,
            PressProgress = pressProgress,
            RippleProgress = rippleProgress,
            RippleOriginX = rippleOriginX,
            RippleOriginY = rippleOriginY,
            ZIndex = zIndex,
        });
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AddCommand(in EgoDrawCmd cmd)
    {
        float op = CurrentOpacity;
        if (op < 0.999f && cmd.Kind is not (EgoDrawCmdKind.PushClip or EgoDrawCmdKind.PopClip))
        {
            if (op <= 0.001f)
                return;

            var scaled = cmd;
            scaled.FillColor = cmd.FillColor.ScaleAlpha(op);
            scaled.GradientEndColor = cmd.GradientEndColor.ScaleAlpha(op);
            scaled.BorderColor = cmd.BorderColor.ScaleAlpha(op);
            scaled.DarkColor = cmd.DarkColor.ScaleAlpha(op);
            if (cmd.Shadow.IsVisible)
            {
                scaled.Shadow = new EgoShadow(
                    cmd.Shadow.OffsetX,
                    cmd.Shadow.OffsetY,
                    cmd.Shadow.Blur,
                    cmd.Shadow.Spread,
                    cmd.Shadow.Color.ScaleAlpha(op));
            }
            if (_commandCount >= _commands.Length)
                Array.Resize(ref _commands, _commands.Length * 2);
            _commands[_commandCount++] = scaled;
            return;
        }

        if (_commandCount >= _commands.Length)
            Array.Resize(ref _commands, _commands.Length * 2);
        _commands[_commandCount++] = cmd;
    }

    private void EmitQuad(EgoRect r, EgoColor color, ulong textureId, EgoShaderFlags flags)
    {
        color = color.ScaleAlpha(CurrentOpacity);
        if (color.A == 0)
            return;

        var baseVertex = ReserveVertices(4);
        var baseIndex = ReserveIndices(6);

        _vertices[baseVertex + 0] = new EgoDrawVertex(r.X, r.Y, 0f, 0f, color);
        _vertices[baseVertex + 1] = new EgoDrawVertex(r.Right, r.Y, 1f, 0f, color);
        _vertices[baseVertex + 2] = new EgoDrawVertex(r.Right, r.Bottom, 1f, 1f, color);
        _vertices[baseVertex + 3] = new EgoDrawVertex(r.X, r.Bottom, 0f, 1f, color);

        WriteQuadIndices(baseIndex, (uint)baseVertex);
        AppendToBatch(CurrentClip, textureId, flags, baseIndex, 6);
    }

    private void EmitChamferedQuad(EgoRect r, EgoCornerRadii ch, EgoColor color, ulong textureId)
    {
        color = color.ScaleAlpha(CurrentOpacity);
        if (color.A == 0)
            return;
        var maxCh = MathF.Min(r.Width, r.Height) * 0.5f;
        var tl = Math.Clamp(ch.TopLeft, 0f, maxCh);
        var tr = Math.Clamp(ch.TopRight, 0f, maxCh);
        var br = Math.Clamp(ch.BottomRight, 0f, maxCh);
        var bl = Math.Clamp(ch.BottomLeft, 0f, maxCh);

        // 8-vertex octagon fan (triangle fan from vertex 0)
        var baseVertex = ReserveVertices(8);
        var baseIndex = ReserveIndices(18); // 6 triangles

        _vertices[baseVertex + 0] = new EgoDrawVertex(r.X + tl, r.Y, 0f, 0f, color);
        _vertices[baseVertex + 1] = new EgoDrawVertex(r.Right - tr, r.Y, 1f, 0f, color);
        _vertices[baseVertex + 2] = new EgoDrawVertex(r.Right, r.Y + tr, 1f, 0f, color);
        _vertices[baseVertex + 3] = new EgoDrawVertex(r.Right, r.Bottom - br, 1f, 1f, color);
        _vertices[baseVertex + 4] = new EgoDrawVertex(r.Right - br, r.Bottom, 1f, 1f, color);
        _vertices[baseVertex + 5] = new EgoDrawVertex(r.X + bl, r.Bottom, 0f, 1f, color);
        _vertices[baseVertex + 6] = new EgoDrawVertex(r.X, r.Bottom - bl, 0f, 1f, color);
        _vertices[baseVertex + 7] = new EgoDrawVertex(r.X, r.Y + tl, 0f, 0f, color);

        var bv = (uint)baseVertex;
        for (var i = 0; i < 6; i++)
        {
            _indices[baseIndex + i * 3 + 0] = bv;
            _indices[baseIndex + i * 3 + 1] = bv + (uint)(i + 1);
            _indices[baseIndex + i * 3 + 2] = bv + (uint)(i + 2);
        }

        AppendToBatch(CurrentClip, textureId, EgoShaderFlags.SolidOrTexture, baseIndex, 18);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteQuadIndices(int baseIndex, uint baseVertex)
    {
        _indices[baseIndex + 0] = baseVertex + 0;
        _indices[baseIndex + 1] = baseVertex + 1;
        _indices[baseIndex + 2] = baseVertex + 2;
        _indices[baseIndex + 3] = baseVertex + 0;
        _indices[baseIndex + 4] = baseVertex + 2;
        _indices[baseIndex + 5] = baseVertex + 3;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int ReserveVertices(int count)
    {
        var start = _vertexCount;
        var required = start + count;
        if (required > _vertices.Length)
            Array.Resize(ref _vertices, Math.Max(_vertices.Length * 2, required));
        _vertexCount = required;
        return start;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int ReserveIndices(int count)
    {
        var start = _indexCount;
        var required = start + count;
        if (required > _indices.Length)
            Array.Resize(ref _indices, Math.Max(_indices.Length * 2, required));
        _indexCount = required;
        return start;
    }

    private void AppendToBatch(
        EgoRect clip,
        ulong textureId,
        EgoShaderFlags flags,
        int indexOffset,
        int indexCount,
        EgoBlendMode blendMode = EgoBlendMode.Normal,
        EgoMeshFlags meshFlags = EgoMeshFlags.None,
        EgoColor darkColor = default)
    {
        if (_batchCount > 0)
        {
            ref var last = ref _batches[_batchCount - 1];
            if (last.TextureId == textureId &&
                last.ShaderFlags == flags &&
                last.ClipRect == clip &&
                last.BlendMode == blendMode &&
                last.MeshFlags == meshFlags &&
                last.DarkColor.PackedRgba == darkColor.PackedRgba &&
                last.IndexOffset + last.IndexCount == indexOffset)
            {
                last.IndexCount += indexCount;
                return;
            }
        }

        if (_batchCount >= _batches.Length)
            Array.Resize(ref _batches, _batches.Length * 2);

        _batches[_batchCount++] = new EgoDrawBatch
        {
            ClipRect = clip,
            TextureId = textureId,
            IndexOffset = indexOffset,
            IndexCount = indexCount,
            ShaderFlags = flags,
            BlendMode = blendMode,
            MeshFlags = meshFlags,
            DarkColor = darkColor,
        };
    }
}
