using System.Runtime.CompilerServices;
using EgoGui.Core;

namespace EgoGui.Spine;

/// <summary>
/// Contiguous triangulated sub-batch sharing identical texture, blend mode, mesh flags, and dark tint.
/// Consumed directly by <see cref="EgoDrawBuffer"/>, Godot 2D <c>RenderingServer</c>, or Godot 3D <c>ArrayMesh</c>.
/// </summary>
public struct SpineMeshSubBatch
{
    public ulong TextureId;
    public EgoBlendMode BlendMode;
    public EgoMeshFlags MeshFlags;
    public EgoColor DarkColor;
    public int VertexOffset;
    public int VertexCount;
    public int IndexOffset;
    public int IndexCount;
    public EgoRect Bounds;
    public int SlotIndex;
}

/// <summary>
/// Zero-GC pooled Spine mesh batcher. Reuses vertex, index, scratch, and sub-batch arrays across frames.
/// </summary>
public sealed class EgoSpineMeshBuilder
{
    private EgoDrawVertex[] _vertices;
    private int _vertexCount;

    private uint[] _indices;
    private int _indexCount;

    private SpineMeshSubBatch[] _batches;
    private int _batchCount;

    private float[] _worldVertScratch;

    public EgoSpineMeshBuilder(int initialVertices = 2048, int initialIndices = 4096, int initialBatches = 32)
    {
        _vertices = new EgoDrawVertex[Math.Max(64, initialVertices)];
        _indices = new uint[Math.Max(128, initialIndices)];
        _batches = new SpineMeshSubBatch[Math.Max(8, initialBatches)];
        _worldVertScratch = new float[1024];
    }

    public ReadOnlySpan<EgoDrawVertex> Vertices => _vertices.AsSpan(0, _vertexCount);
    public ReadOnlySpan<uint> Indices => _indices.AsSpan(0, _indexCount);
    public ReadOnlySpan<SpineMeshSubBatch> Batches => _batches.AsSpan(0, _batchCount);
    public int VertexCount => _vertexCount;
    public int IndexCount => _indexCount;
    public int BatchCount => _batchCount;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float[] EnsureWorldVertexScratch(int floatCount)
    {
        if (floatCount > _worldVertScratch.Length)
            Array.Resize(ref _worldVertScratch, Math.Max(_worldVertScratch.Length * 2, floatCount));
        return _worldVertScratch;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void BeginFrame()
    {
        _vertexCount = 0;
        _indexCount = 0;
        _batchCount = 0;
    }

    /// <summary>
    /// Appends one slot's world-space vertices/UVs/triangles, transforming into target coordinates
    /// and coalescing with the previous sub-batch whenever material state matches.
    /// </summary>
    public void AppendSlotMesh(
        ulong textureId,
        EgoBlendMode blendMode,
        EgoMeshFlags meshFlags,
        EgoColor lightColor,
        EgoColor darkColor,
        ReadOnlySpan<float> worldXY,
        ReadOnlySpan<float> uvs,
        ReadOnlySpan<int> triangles,
        int triangleCount,
        in SpineMeshTransform transform,
        int slotIndex,
        bool allowBatchMerge = true)
    {
        var vertCount = worldXY.Length >> 1;
        if (vertCount <= 0 || triangleCount <= 0 || textureId == 0UL)
            return;

        if ((meshFlags & EgoMeshFlags.TwoColorTint) == 0)
            darkColor = default;

        var canMerge = allowBatchMerge && _batchCount > 0;
        if (canMerge)
        {
            ref readonly var prev = ref _batches[_batchCount - 1];
            canMerge = prev.TextureId == textureId &&
                       prev.BlendMode == blendMode &&
                       prev.MeshFlags == meshFlags &&
                       prev.DarkColor.PackedRgba == darkColor.PackedRgba;
        }

        int batchVertexBase;
        if (canMerge)
        {
            ref var batch = ref _batches[_batchCount - 1];
            batchVertexBase = batch.VertexOffset;
        }
        else
        {
            if (_batchCount >= _batches.Length)
                Array.Resize(ref _batches, _batches.Length * 2);

            batchVertexBase = _vertexCount;
            _batches[_batchCount++] = new SpineMeshSubBatch
            {
                TextureId = textureId,
                BlendMode = blendMode,
                MeshFlags = meshFlags,
                DarkColor = darkColor,
                VertexOffset = _vertexCount,
                VertexCount = 0,
                IndexOffset = _indexCount,
                IndexCount = 0,
                Bounds = EgoRect.Empty,
                SlotIndex = slotIndex,
            };
        }

        var vertStart = ReserveVertices(vertCount);
        var idxStart = ReserveIndices(triangleCount);
        var localOffset = (uint)(vertStart - batchVertexBase);

        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        var ox = transform.OffsetX;
        var oy = transform.OffsetY;
        var sx = transform.ScaleX;
        var sy = transform.ScaleY;
        var flipY = transform.FlipY;
        var packedRgba = lightColor.PackedRgba;

        for (var i = 0; i < vertCount; i++)
        {
            var i2 = i << 1;
            var px = ox + worldXY[i2] * sx;
            var py = flipY
                ? oy - worldXY[i2 + 1] * sy
                : oy + worldXY[i2 + 1] * sy;

            if (px < minX) minX = px;
            if (py < minY) minY = py;
            if (px > maxX) maxX = px;
            if (py > maxY) maxY = py;

            _vertices[vertStart + i] = new EgoDrawVertex
            {
                X = px,
                Y = py,
                U = uvs[i2],
                V = uvs[i2 + 1],
                Rgba = packedRgba,
            };
        }

        for (var i = 0; i < triangleCount; i++)
            _indices[idxStart + i] = localOffset + (uint)triangles[i];

        ref var cur = ref _batches[_batchCount - 1];
        cur.VertexCount += vertCount;
        cur.IndexCount += triangleCount;

        var slotBounds = new EgoRect(minX, minY, MathF.Max(0f, maxX - minX), MathF.Max(0f, maxY - minY));
        cur.Bounds = cur.Bounds.IsEmpty ? slotBounds : Union(cur.Bounds, slotBounds);
    }

    public void FlushToDrawBuffer(EgoDrawBuffer drawBuffer, int zIndex)
    {
        for (var i = 0; i < _batchCount; i++)
        {
            ref readonly var b = ref _batches[i];
            if (b.VertexCount <= 0 || b.IndexCount <= 0)
                continue;

            drawBuffer.AddTexturedMesh(
                _vertices.AsSpan(b.VertexOffset, b.VertexCount),
                _indices.AsSpan(b.IndexOffset, b.IndexCount),
                b.TextureId,
                b.Bounds,
                b.BlendMode,
                b.MeshFlags,
                b.DarkColor,
                zIndex);
        }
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static EgoRect Union(EgoRect a, EgoRect b)
    {
        var x1 = MathF.Min(a.X, b.X);
        var y1 = MathF.Min(a.Y, b.Y);
        var x2 = MathF.Max(a.Right, b.Right);
        var y2 = MathF.Max(a.Bottom, b.Bottom);
        return new EgoRect(x1, y1, MathF.Max(0f, x2 - x1), MathF.Max(0f, y2 - y1));
    }
}
