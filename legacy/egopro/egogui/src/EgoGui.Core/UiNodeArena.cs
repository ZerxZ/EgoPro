using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

public enum UiNodeKind : byte
{
    Box = 0,
    Text = 1,
    Button = 2,
    Image = 3,
    ProgressBar = 4,
    Slider = 5,
    Toggle = 6,
    Input = 7,
    Scroll = 8,
    Window = 9,
    CustomDraw = 10,
}

[Flags]
public enum UiNodeFlags : ushort
{
    None = 0,
    Interactive = 1 << 0,
    Hovered = 1 << 1,
    Active = 1 << 2,
    Focused = 1 << 3,
    Disabled = 1 << 4,
    Checked = 1 << 5,
    ClipChildren = 1 << 6,
    CapturesPointer = 1 << 7,
    Clicked = 1 << 8,
    Selected = 1 << 9,
    Invalid = 1 << 10,
    FocusVisible = 1 << 11,
    ConsumesWheel = 1 << 12,
    CapturesHorizontalNav = 1 << 13,
    PreferredInitialFocus = 1 << 14,
}

/// <summary>
/// Flat unmanaged DOD node stored linearly inside <see cref="UiNodeArena"/>.
/// Uses int indices instead of object references: 0 GC scanning, O(1) frame reset.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct UiNodeData
{
    public EgoId Id;
    public UiNodeKind Kind;
    public UiNodeFlags Flags;

    public int Parent;
    public int FirstChild;
    public int LastChild;
    public int NextSibling;
    public int ChildCount;

    public EgoNodeStyle Style;

    public EgoTextSlice Text;
    public ulong TextureId;
    public byte FoilRarity;
    public byte FoilIsSquare;
    public EgoColor FoilTint;
    public float FoilTiltX;
    public float FoilTiltY;
    public int CustomDrawHandle;
    public float ScalarValue; // progress [0..1] or slider normalized value
    public EgoColor AccentColor;

    public EgoVec2 ScrollOffset;
    public EgoVec2 ContentSize;
    public EgoVec2 MeasuredSize;
    public EgoRect LayoutRect;
    public EgoRect ClipRect;
}

/// <summary>
/// Flat linear memory arena for UI nodes. Reset() is O(1) with 0 allocations.
/// Also supports subtree snapshotting & replay for React-style <c>Memo</c> subtree skipping.
/// </summary>
public sealed class UiNodeArena
{
    private UiNodeData[] _nodes;
    private int _count;

    public UiNodeArena(int initialCapacity = 1024)
    {
        _nodes = new UiNodeData[Math.Max(64, initialCapacity)];
    }

    public int Count => _count;
    public Span<UiNodeData> Nodes => _nodes.AsSpan(0, _count);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref UiNodeData Get(int index) => ref _nodes[index];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset() => _count = 0;

    public int AllocNode(int parentIndex, EgoId id, UiNodeKind kind, in EgoNodeStyle style)
    {
        var idx = _count;
        if (idx >= _nodes.Length)
            Array.Resize(ref _nodes, _nodes.Length * 2);
        _count++;

        ref var node = ref _nodes[idx];
        node = default;
        node.Id = id;
        node.Kind = kind;
        node.Parent = parentIndex;
        node.FirstChild = -1;
        node.LastChild = -1;
        node.NextSibling = -1;
        node.CustomDrawHandle = -1;
        node.Style = style;

        if (parentIndex >= 0)
            LinkChild(parentIndex, idx);

        return idx;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void LinkChild(int parentIndex, int childIndex)
    {
        ref var parent = ref _nodes[parentIndex];
        _nodes[childIndex].Parent = parentIndex;
        _nodes[childIndex].NextSibling = -1;

        if (parent.FirstChild < 0)
        {
            parent.FirstChild = childIndex;
            parent.LastChild = childIndex;
        }
        else
        {
            _nodes[parent.LastChild].NextSibling = childIndex;
            parent.LastChild = childIndex;
        }
        parent.ChildCount++;
    }

    /// <summary>
    /// Captures a contiguous subtree slice [startIndex .. startIndex+nodeCount) into a pooled destination buffer
    /// with relative parent/child/sibling offsets for zero-cost <c>Memo</c> replay.
    /// </summary>
    public void CaptureSubtree(int startIndex, int nodeCount, ref UiNodeData[] targetBuffer)
    {
        if (targetBuffer.Length < nodeCount)
            targetBuffer = new UiNodeData[nodeCount];

        for (var i = 0; i < nodeCount; i++)
        {
            var src = _nodes[startIndex + i];
            src.Parent = src.Parent >= startIndex ? src.Parent - startIndex : -1;
            src.FirstChild = src.FirstChild >= startIndex ? src.FirstChild - startIndex : -1;
            src.LastChild = src.LastChild >= startIndex ? src.LastChild - startIndex : -1;
            src.NextSibling = src.NextSibling >= startIndex ? src.NextSibling - startIndex : -1;
            targetBuffer[i] = src;
        }
    }

    /// <summary>
    /// Replays a previously captured <c>Memo</c> subtree directly into the current frame Arena in O(n) flat copies.
    /// </summary>
    public int ReplaySubtree(int parentIndex, ReadOnlySpan<UiNodeData> cachedNodes)
    {
        if (cachedNodes.IsEmpty)
            return -1;

        var baseIdx = _count;
        var required = baseIdx + cachedNodes.Length;
        if (required > _nodes.Length)
            Array.Resize(ref _nodes, Math.Max(_nodes.Length * 2, required));
        _count = required;

        for (var i = 0; i < cachedNodes.Length; i++)
        {
            var n = cachedNodes[i];
            n.Parent = n.Parent >= 0 ? baseIdx + n.Parent : -1;
            n.FirstChild = n.FirstChild >= 0 ? baseIdx + n.FirstChild : -1;
            n.LastChild = n.LastChild >= 0 ? baseIdx + n.LastChild : -1;
            n.NextSibling = n.NextSibling >= 0 ? baseIdx + n.NextSibling : -1;
            _nodes[baseIdx + i] = n;
        }

        // Link top-level nodes (those with Parent == -1 inside the captured slice) to parentIndex
        if (parentIndex >= 0)
        {
            for (var i = 0; i < cachedNodes.Length; i++)
            {
                if (cachedNodes[i].Parent < 0)
                    LinkChild(parentIndex, baseIdx + i);
            }
        }

        return baseIdx;
    }
}
