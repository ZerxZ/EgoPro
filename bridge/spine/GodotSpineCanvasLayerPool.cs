using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Pooled child <c>CanvasItem</c> RID manager for exact painter's-order multi-material rendering
/// inside both <see cref="UI.EgoGuiLowLevelDrawer"/> and <see cref="GodotSpineCanvasNode"/>.
/// Zero RID allocations in steady state and guaranteed cleanup via <see cref="Dispose"/>.
/// </summary>
public sealed class GodotSpineCanvasLayerPool : IDisposable
{
    private readonly List<Rid> _rids = new(8);
    private Rid _parentRid;
    private int _usedCount;
    private Rid _activeRid;
    private Rid _activeMaterialRid;
    private bool _activeHasClip;
    private EgoRect _activeClip;
    private bool _hasActiveLayer;

    public bool HasAnyAllocated => _rids.Count > 0;

    public void BeginFrame(Rid parentRid)
    {
        if (_parentRid != parentRid)
        {
            _parentRid = parentRid;
            for (int i = 0; i < _rids.Count; i++)
                RenderingServer.CanvasItemSetParent(_rids[i], parentRid);
        }

        for (int i = 0; i < _rids.Count; i++)
            RenderingServer.CanvasItemClear(_rids[i]);

        _usedCount = 0;
        _hasActiveLayer = false;
        _activeRid = default;
        _activeMaterialRid = default;
        _activeHasClip = false;
        _activeClip = default;
    }

    public void HideAll()
    {
        for (int i = 0; i < _rids.Count; i++)
        {
            RenderingServer.CanvasItemClear(_rids[i]);
            RenderingServer.CanvasItemSetVisible(_rids[i], false);
        }
        _usedCount = 0;
        _hasActiveLayer = false;
    }

    public Rid AcquireLayer(Rid materialRid, bool enableClip = false, EgoRect clipRect = default)
    {
        if (_hasActiveLayer &&
            _activeMaterialRid == materialRid &&
            _activeHasClip == enableClip &&
            (!enableClip || _activeClip == clipRect))
        {
            return _activeRid;
        }

        Rid rid;
        if (_usedCount < _rids.Count)
        {
            rid = _rids[_usedCount];
        }
        else
        {
            rid = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(rid, _parentRid);
            _rids.Add(rid);
        }

        RenderingServer.CanvasItemSetDrawIndex(rid, _usedCount);
        RenderingServer.CanvasItemSetMaterial(rid, materialRid);
        RenderingServer.CanvasItemSetVisible(rid, true);
        if (enableClip)
        {
            RenderingServer.CanvasItemSetClip(rid, true);
            RenderingServer.CanvasItemSetCustomRect(rid, true, new Rect2(clipRect.X, clipRect.Y, MathF.Max(0f, clipRect.Width), MathF.Max(0f, clipRect.Height)));
        }
        else
        {
            RenderingServer.CanvasItemSetClip(rid, false);
            RenderingServer.CanvasItemSetCustomRect(rid, false, default);
        }

        _usedCount++;
        _hasActiveLayer = true;
        _activeRid = rid;
        _activeMaterialRid = materialRid;
        _activeHasClip = enableClip;
        _activeClip = clipRect;
        return rid;
    }

    public void EndFrame()
    {
        for (int i = _usedCount; i < _rids.Count; i++)
            RenderingServer.CanvasItemSetVisible(_rids[i], false);
    }

    public static void DrawTexturedMesh(
        Rid layerRid,
        Texture2D texture,
        ReadOnlySpan<EgoDrawVertex> vertices,
        ReadOnlySpan<uint> indices,
        int indexBaseOffset)
    {
        if (vertices.IsEmpty || indices.IsEmpty)
            return;

        int vCount = vertices.Length;
        int iCount = indices.Length;

        var points = new Vector2[vCount];
        var uvs = new Vector2[vCount];
        var colors = new Color[vCount];
        for (int i = 0; i < vCount; i++)
        {
            ref readonly var v = ref vertices[i];
            points[i] = new Vector2(v.X, v.Y);
            uvs[i] = new Vector2(v.U, v.V);
            uint rgba = v.Rgba;
            colors[i] = new Color(
                (rgba & 0xFF) / 255f,
                ((rgba >> 8) & 0xFF) / 255f,
                ((rgba >> 16) & 0xFF) / 255f,
                ((rgba >> 24) & 0xFF) / 255f);
        }

        var localIndices = new int[iCount];
        for (int i = 0; i < iCount; i++)
            localIndices[i] = (int)indices[i] - indexBaseOffset;

        RenderingServer.CanvasItemAddTriangleArray(
            layerRid,
            localIndices,
            points,
            colors,
            uvs,
            null,
            null,
            texture.GetRid());
    }

    public static void DrawColoredMesh(
        Rid layerRid,
        ReadOnlySpan<EgoDrawVertex> vertices,
        ReadOnlySpan<uint> indices,
        int indexBaseOffset)
    {
        if (vertices.IsEmpty || indices.IsEmpty)
            return;

        int vCount = vertices.Length;
        int iCount = indices.Length;

        var points = new Vector2[vCount];
        var colors = new Color[vCount];
        for (int i = 0; i < vCount; i++)
        {
            ref readonly var v = ref vertices[i];
            points[i] = new Vector2(v.X, v.Y);
            uint rgba = v.Rgba;
            colors[i] = new Color(
                (rgba & 0xFF) / 255f,
                ((rgba >> 8) & 0xFF) / 255f,
                ((rgba >> 16) & 0xFF) / 255f,
                ((rgba >> 24) & 0xFF) / 255f);
        }

        var localIndices = new int[iCount];
        for (int i = 0; i < iCount; i++)
            localIndices[i] = (int)indices[i] - indexBaseOffset;

        RenderingServer.CanvasItemAddTriangleArray(
            layerRid,
            localIndices,
            points,
            colors);
    }

    public void Dispose()
    {
        for (int i = 0; i < _rids.Count; i++)
        {
            if (_rids[i].IsValid)
                RenderingServer.FreeRid(_rids[i]);
        }
        _rids.Clear();
        _usedCount = 0;
        _hasActiveLayer = false;
    }
}
