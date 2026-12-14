using System.Runtime.InteropServices;
using EgoGui.Core;

namespace EgoGui.Backend.ImGui;

/// <summary>
/// Zero-dependency snapshot of Dear ImGui's <c>ImGuiIO</c> / current window region.
/// Populate in ~10 lines from ImGui.NET, Hexa.NET.ImGui, Silk.NET.ImGui, or C++ ImGui via C ABI.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EgoImGuiIoSnapshot
{
    /// <summary>Origin of the host Dear ImGui window/content region in screen pixels (usually ImGui.GetCursorScreenPos()).</summary>
    public EgoVec2 WindowOrigin;
    /// <summary>Available width & height of the embedded region (usually ImGui.GetContentRegionAvail()).</summary>
    public EgoVec2 RegionSize;
    public float DeltaTime;
    public float DisplayFramebufferScale;

    /// <summary>Screen-space pointer position (ImGuiIO.MousePos).</summary>
    public EgoVec2 MousePosScreen;
    public EgoVec2 MouseDelta;
    public EgoVec2 MouseWheel;
    public bool MouseDownLeft;
    public bool MouseClickedLeft;
    public bool MouseReleasedLeft;
    public bool MouseDownRight;
    public bool MouseClickedRight;

    public EgoKey PressedKey;
    public EgoKeyModifiers Modifiers;
    public char TypedChar;
}

/// <summary>
/// Thin adapter over Dear ImGui's <c>ImDrawList</c> (works with ImGui.NET, Hexa.NET.ImGui, C++ ImDrawList, or headless mocks).
/// </summary>
public interface IEgoImGuiDrawList
{
    void PushClipRect(float minX, float minY, float maxX, float maxY, bool intersectWithCurrentClipRect = true);
    void PopClipRect();
    void AddRectFilled(float minX, float minY, float maxX, float maxY, uint rgba, float rounding = 0f);
    void AddRect(float minX, float minY, float maxX, float maxY, uint rgba, float rounding = 0f, float thickness = 1f);
    void AddConvexPolyFilled(ReadOnlySpan<EgoVec2> points, uint rgba);
    void AddLine(float x1, float y1, float x2, float y2, uint rgba, float thickness);
    void AddImage(ulong textureId, float minX, float minY, float maxX, float maxY, uint tintRgba);
    void AddText(float x, float y, float fontSize, uint rgba, ReadOnlySpan<char> text, bool bold = false);

    /// <summary>
    /// Optional fast path: submit pre-tessellated 20-byte <see cref="EgoDrawVertex"/> (1:1 binary match with <c>ImDrawVert</c>)
    /// + triangle indices directly into ImDrawList's vertex/index buffers or an SDF <c>ImDrawCallback</c>.
    /// </summary>
    void SubmitRawMeshBatch(
        in EgoDrawBatch batch,
        ReadOnlySpan<EgoDrawVertex> vertices,
        ReadOnlySpan<uint> indices,
        EgoVec2 originOffset)
    {
        // Default no-op; command-mode submission handles standard ImDrawList calls automatically.
    }

    /// <summary>
    /// Optional SDF Uber-Shader callback hook (corresponds to <c>ImDrawList::AddCallback</c>).
    /// Return true if the backend handled this SDF rect in-shader; false falls back to standard ImDrawList geometry.
    /// </summary>
    bool TryAddSdfRectCallback(in EgoDrawCmd cmd, EgoVec2 originOffset) => false;
}

public enum EgoImGuiSubmitMode : byte
{
    /// <summary>Translates high-level EgoDrawCmds into ImDrawList calls (supports optional SDF callbacks + crisp ImGui text).</summary>
    Commands = 0,
    /// <summary>Blits pre-tessellated 20-byte ImDrawVert-compatible batches + text/image commands for maximum throughput.</summary>
    RawMeshBatches = 1,
}

/// <summary>
/// Bidirectional Dear ImGui bridge:
/// 1. Feeds <see cref="EgoImGuiIoSnapshot"/> into <see cref="EgoUi.BeginFrame"/> (converting screen coords to local region coords).
/// 2. Submits <see cref="EgoUi.DrawBuffer"/> straight into any Dear ImGui <c>ImDrawList</c> with zero new GPU renderer code.
/// </summary>
public sealed class EgoImGuiBridge
{
    private readonly EgoVec2[] _chamferScratch = new EgoVec2[8];
    private EgoVec2 _lastOrigin;

    public EgoImGuiSubmitMode SubmitMode { get; set; } = EgoImGuiSubmitMode.Commands;

    public void BeginFrame(EgoUi ui, in EgoImGuiIoSnapshot io)
    {
        _lastOrigin = io.WindowOrigin;

        var input = new EgoInputFrame
        {
            ViewportSize = new EgoVec2(MathF.Max(1f, io.RegionSize.X), MathF.Max(1f, io.RegionSize.Y)),
            DeltaTime = io.DeltaTime > 0f ? io.DeltaTime : 1f / 60f,
            DpiScale = io.DisplayFramebufferScale > 0f ? io.DisplayFramebufferScale : 1f,
            PointerPos = new EgoVec2(io.MousePosScreen.X - io.WindowOrigin.X, io.MousePosScreen.Y - io.WindowOrigin.Y),
            PointerDelta = io.MouseDelta,
            ScrollDelta = io.MouseWheel,
            PointerDown = io.MouseDownLeft,
            PointerPressed = io.MouseClickedLeft,
            PointerReleased = io.MouseReleasedLeft,
            RightPointerDown = io.MouseDownRight,
            RightPointerPressed = io.MouseClickedRight,
            PressedKey = io.PressedKey,
            Modifiers = io.Modifiers,
            TypedChar = io.TypedChar,
        };

        ui.BeginFrame(input);
    }

    public EgoFrameStatus EndFrameAndSubmit(EgoUi ui, IEgoImGuiDrawList drawList)
    {
        var status = ui.EndFrame();
        Submit(ui, drawList, _lastOrigin);
        return status;
    }

    public void Submit(EgoUi ui, IEgoImGuiDrawList drawList, EgoVec2 originOffset)
    {
        var buf = ui.DrawBuffer;
        var ox = originOffset.X;
        var oy = originOffset.Y;

        if (SubmitMode == EgoImGuiSubmitMode.RawMeshBatches)
        {
            var batches = buf.Batches;
            var verts = buf.Vertices;
            var indices = buf.Indices;
            for (var i = 0; i < batches.Length; i++)
            {
                ref readonly var b = ref batches[i];
                drawList.PushClipRect(ox + b.ClipRect.X, oy + b.ClipRect.Y, ox + b.ClipRect.Right, oy + b.ClipRect.Bottom);
                drawList.SubmitRawMeshBatch(in b, verts, indices, originOffset);
                drawList.PopClipRect();
            }

            // Still emit crisp text commands on top of raw geometry batches
            var cmds = buf.Commands;
            for (var i = 0; i < cmds.Length; i++)
            {
                ref readonly var cmd = ref cmds[i];
                if (cmd.Kind == EgoDrawCmdKind.PushClip)
                    drawList.PushClipRect(ox + cmd.Rect.X, oy + cmd.Rect.Y, ox + cmd.Rect.Right, oy + cmd.Rect.Bottom);
                else if (cmd.Kind == EgoDrawCmdKind.PopClip)
                    drawList.PopClipRect();
                else if (cmd.Kind == EgoDrawCmdKind.Text)
                    drawList.AddText(ox + cmd.Rect.X, oy + cmd.Rect.Y, cmd.FontSize, cmd.FillColor.PackedRgba, ui.GetText(cmd.Text), cmd.Bold);
            }
            return;
        }

        var commands = buf.Commands;
        for (var i = 0; i < commands.Length; i++)
        {
            ref readonly var cmd = ref commands[i];
            switch (cmd.Kind)
            {
                case EgoDrawCmdKind.PushClip:
                    drawList.PushClipRect(ox + cmd.Rect.X, oy + cmd.Rect.Y, ox + cmd.Rect.Right, oy + cmd.Rect.Bottom);
                    break;

                case EgoDrawCmdKind.PopClip:
                    drawList.PopClipRect();
                    break;

                case EgoDrawCmdKind.SdfRect:
                {
                    if (drawList.TryAddSdfRectCallback(in cmd, originOffset))
                        break;

                    var r = cmd.Rect;
                    var x1 = ox + r.X;
                    var y1 = oy + r.Y;
                    var x2 = ox + r.Right;
                    var y2 = oy + r.Bottom;

                    if (cmd.Shadow.IsVisible)
                    {
                        var sh = cmd.Shadow;
                        var expand = sh.Blur * 0.35f + sh.Spread;
                        drawList.AddRectFilled(
                            x1 + sh.OffsetX - expand,
                            y1 + sh.OffsetY - expand,
                            x2 + sh.OffsetX + expand,
                            y2 + sh.OffsetY + expand,
                            sh.Color.PackedRgba,
                            MathF.Max(cmd.Radius.TopLeft, 4f));
                    }

                    if (cmd.FillColor.A > 0)
                    {
                        if (!cmd.Chamfer.IsZero)
                        {
                            BuildChamferPolygon(x1, y1, x2, y2, cmd.Chamfer, _chamferScratch);
                            drawList.AddConvexPolyFilled(_chamferScratch, cmd.FillColor.PackedRgba);
                        }
                        else
                        {
                            drawList.AddRectFilled(x1, y1, x2, y2, cmd.FillColor.PackedRgba, cmd.Radius.TopLeft);
                        }
                    }

                    if (cmd.BorderWidth > 0f && cmd.BorderColor.A > 0)
                        drawList.AddRect(x1, y1, x2, y2, cmd.BorderColor.PackedRgba, cmd.Radius.TopLeft, cmd.BorderWidth);
                    break;
                }

                case EgoDrawCmdKind.Image:
                    drawList.AddImage(cmd.TextureId, ox + cmd.Rect.X, oy + cmd.Rect.Y, ox + cmd.Rect.Right, oy + cmd.Rect.Bottom, cmd.FillColor.PackedRgba);
                    break;

                case EgoDrawCmdKind.Text:
                    drawList.AddText(ox + cmd.Rect.X, oy + cmd.Rect.Y, cmd.FontSize, cmd.FillColor.PackedRgba, ui.GetText(cmd.Text), cmd.Bold);
                    break;

                case EgoDrawCmdKind.Line:
                    drawList.AddLine(
                        ox + cmd.Rect.X, oy + cmd.Rect.Y,
                        ox + cmd.Rect.X + cmd.Rect.Width, oy + cmd.Rect.Y + cmd.Rect.Height,
                        cmd.FillColor.PackedRgba, cmd.BorderWidth);
                    break;
            }
        }
    }

    /// <summary>
    /// Exposes the 20-byte vertex buffer as raw bytes (1:1 identical to Dear ImGui <c>ImDrawVert</c>) for direct memcpy upload.
    /// </summary>
    public static ReadOnlySpan<byte> AsImDrawVertBytes(EgoDrawBuffer buffer) =>
        MemoryMarshal.AsBytes(buffer.Vertices);

    private static void BuildChamferPolygon(float x1, float y1, float x2, float y2, in EgoCornerRadii ch, EgoVec2[] dst)
    {
        var maxCh = MathF.Min(x2 - x1, y2 - y1) * 0.5f;
        var tl = Math.Clamp(ch.TopLeft, 0f, maxCh);
        var tr = Math.Clamp(ch.TopRight, 0f, maxCh);
        var br = Math.Clamp(ch.BottomRight, 0f, maxCh);
        var bl = Math.Clamp(ch.BottomLeft, 0f, maxCh);

        dst[0] = new EgoVec2(x1 + tl, y1);
        dst[1] = new EgoVec2(x2 - tr, y1);
        dst[2] = new EgoVec2(x2, y1 + tr);
        dst[3] = new EgoVec2(x2, y2 - br);
        dst[4] = new EgoVec2(x2 - br, y2);
        dst[5] = new EgoVec2(x1 + bl, y2);
        dst[6] = new EgoVec2(x1, y2 - bl);
        dst[7] = new EgoVec2(x1, y1 + tl);
    }
}
