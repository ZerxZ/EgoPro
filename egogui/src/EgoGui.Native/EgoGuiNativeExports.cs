using System.Runtime.InteropServices;
using System.Text;
using EgoGui.Core;

namespace EgoGui.Native;

[StructLayout(LayoutKind.Sequential)]
public struct EgoCInputFrame
{
    public float ViewportWidth;
    public float ViewportHeight;
    public float DeltaTime;
    public float DpiScale;

    public float PointerX;
    public float PointerY;
    public float PointerDeltaX;
    public float PointerDeltaY;
    public float ScrollDeltaX;
    public float ScrollDeltaY;

    public byte PointerDown;
    public byte PointerPressed;
    public byte PointerReleased;
    public byte RightPointerDown;
    public byte RightPointerPressed;
    public byte PressedKey;
    public byte Modifiers;
    public byte _Pad0;
    public uint TypedCodepoint;
}

[StructLayout(LayoutKind.Sequential)]
public struct EgoCBoxDesc
{
    public byte Display;        // 0=Flex, 1=Grid, 2=None
    public byte FlexDirection;  // 0=Row, 1=Column
    public byte FlexWrap;       // 0=NoWrap, 1=Wrap
    public byte Overflow;       // 0=Visible, 1=Hidden, 2=Scroll

    public float Width;         // <= 0 means Auto
    public float Height;        // <= 0 means Auto
    public float FlexGrow;
    public float Gap;
    public float Padding;
    public float Radius;
    public float ChamferTopRight;
    public float BorderWidth;

    public uint BackgroundRgba;
    public uint BorderRgba;
    public int GridColumns;     // > 0 activates repeat(N, 1fr)
    public int ZIndex;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct EgoCDrawBufferView
{
    public EgoDrawVertex* Vertices;
    public int VertexCount;
    public uint* Indices;
    public int IndexCount;
    public EgoDrawBatch* Batches;
    public int BatchCount;
    public EgoDrawCmd* Commands;
    public int CommandCount;
    public byte WantCaptureMouse;
    public byte WantCaptureKeyboard;
    public byte IsIdle;
    public byte _Pad0;
}

/// <summary>
/// Core C99 ABI implementation shared by <see cref="EgoGuiNativeExports"/> ([UnmanagedCallersOnly]) and managed C ABI tests.
/// </summary>
public static unsafe class EgoGuiNativeApi
{
    public const uint AbiVersion = 0x00010000;

    internal sealed class NativeContextHolder
    {
        public readonly EgoUi Ui = new();
        public EgoDrawVertex[] LastVerts = Array.Empty<EgoDrawVertex>();
        public uint[] LastIndices = Array.Empty<uint>();
        public EgoDrawBatch[] LastBatches = Array.Empty<EgoDrawBatch>();
        public EgoDrawCmd[] LastCmds = Array.Empty<EgoDrawCmd>();
        public GCHandle PinVerts;
        public GCHandle PinIndices;
        public GCHandle PinBatches;
        public GCHandle PinCmds;

        public void ReleasePins()
        {
            if (PinVerts.IsAllocated) PinVerts.Free();
            if (PinIndices.IsAllocated) PinIndices.Free();
            if (PinBatches.IsAllocated) PinBatches.Free();
            if (PinCmds.IsAllocated) PinCmds.Free();
        }
    }

    public static nint Create() => GCHandle.ToIntPtr(GCHandle.Alloc(new NativeContextHolder()));

    public static void Destroy(nint ctx)
    {
        if (ctx == 0) return;
        var handle = GCHandle.FromIntPtr(ctx);
        if (handle.Target is NativeContextHolder holder)
            holder.ReleasePins();
        handle.Free();
    }

    public static void BeginFrame(nint ctx, EgoCInputFrame* input)
    {
        var holder = Resolve(ctx);
        if (holder is null || input is null) return;
        holder.ReleasePins();

        var frame = new EgoInputFrame
        {
            ViewportSize = new EgoVec2(MathF.Max(1f, input->ViewportWidth), MathF.Max(1f, input->ViewportHeight)),
            DeltaTime = input->DeltaTime > 0f ? input->DeltaTime : 1f / 60f,
            DpiScale = input->DpiScale > 0f ? input->DpiScale : 1f,
            PointerPos = new EgoVec2(input->PointerX, input->PointerY),
            PointerDelta = new EgoVec2(input->PointerDeltaX, input->PointerDeltaY),
            ScrollDelta = new EgoVec2(input->ScrollDeltaX, input->ScrollDeltaY),
            PointerDown = input->PointerDown != 0,
            PointerPressed = input->PointerPressed != 0,
            PointerReleased = input->PointerReleased != 0,
            RightPointerDown = input->RightPointerDown != 0,
            RightPointerPressed = input->RightPointerPressed != 0,
            PressedKey = (EgoKey)input->PressedKey,
            Modifiers = (EgoKeyModifiers)input->Modifiers,
            TypedChar = input->TypedCodepoint is > 0 and <= char.MaxValue ? (char)input->TypedCodepoint : '\0',
        };

        holder.Ui.BeginFrame(frame);
    }

    public static void EndFrame(nint ctx, EgoCDrawBufferView* outView)
    {
        var holder = Resolve(ctx);
        if (holder is null) return;

        var status = holder.Ui.EndFrame();
        if (outView is null) return;

        var buf = holder.Ui.DrawBuffer;
        holder.ReleasePins();

        EnsureAndCopy(buf.Vertices, ref holder.LastVerts);
        EnsureAndCopy(buf.Indices, ref holder.LastIndices);
        EnsureAndCopy(buf.Batches, ref holder.LastBatches);
        EnsureAndCopy(buf.Commands, ref holder.LastCmds);

        holder.PinVerts = GCHandle.Alloc(holder.LastVerts, GCHandleType.Pinned);
        holder.PinIndices = GCHandle.Alloc(holder.LastIndices, GCHandleType.Pinned);
        holder.PinBatches = GCHandle.Alloc(holder.LastBatches, GCHandleType.Pinned);
        holder.PinCmds = GCHandle.Alloc(holder.LastCmds, GCHandleType.Pinned);

        outView->Vertices = buf.VertexCount > 0 ? (EgoDrawVertex*)holder.PinVerts.AddrOfPinnedObject() : null;
        outView->VertexCount = buf.VertexCount;
        outView->Indices = buf.IndexCount > 0 ? (uint*)holder.PinIndices.AddrOfPinnedObject() : null;
        outView->IndexCount = buf.IndexCount;
        outView->Batches = buf.BatchCount > 0 ? (EgoDrawBatch*)holder.PinBatches.AddrOfPinnedObject() : null;
        outView->BatchCount = buf.BatchCount;
        outView->Commands = buf.CommandCount > 0 ? (EgoDrawCmd*)holder.PinCmds.AddrOfPinnedObject() : null;
        outView->CommandCount = buf.CommandCount;
        outView->WantCaptureMouse = holder.Ui.WantCaptureMouse ? (byte)1 : (byte)0;
        outView->WantCaptureKeyboard = holder.Ui.WantCaptureKeyboard ? (byte)1 : (byte)0;
        outView->IsIdle = status == EgoFrameStatus.Idle ? (byte)1 : (byte)0;
    }

    public static void BoxOpen(nint ctx, byte* utf8Id, int idLen, EgoCBoxDesc* desc)
    {
        var holder = Resolve(ctx);
        if (holder is null) return;

        Span<char> idBuf = stackalloc char[Math.Clamp(idLen, 0, 128)];
        var scope = holder.Ui.Div(DecodeUtf8(utf8Id, idLen, idBuf));
        if (desc is not null)
        {
            ref var s = ref holder.Ui.Arena.Get(scope.NodeIndex).Style;
            s.Display = (EgoDisplay)desc->Display;
            s.FlexDirection = (EgoFlexDirection)desc->FlexDirection;
            s.FlexWrap = (EgoFlexWrap)desc->FlexWrap;
            s.Overflow = (EgoOverflow)desc->Overflow;
            if (desc->Width > 0f) s.Width = EgoLength.Px(desc->Width);
            if (desc->Height > 0f) s.Height = EgoLength.Px(desc->Height);
            if (desc->FlexGrow > 0f) s.FlexGrow = desc->FlexGrow;
            if (desc->Gap > 0f) s.Gap = desc->Gap;
            if (desc->Padding > 0f) s.Padding = EgoEdges.All(desc->Padding);
            if (desc->Radius > 0f) s.Radius = EgoCornerRadii.All(desc->Radius);
            if (desc->ChamferTopRight > 0f) s.Chamfer = new EgoCornerRadii(0f, desc->ChamferTopRight, 0f, 0f);
            if (desc->BorderWidth > 0f) { s.BorderWidth = desc->BorderWidth; s.BorderColor = new EgoColor(desc->BorderRgba); }
            if (desc->BackgroundRgba != 0) s.Background = new EgoColor(desc->BackgroundRgba);
            if (desc->GridColumns > 0) { s.Display = EgoDisplay.Grid; s.GridColumns = EgoGridTemplate.RepeatFr(desc->GridColumns); }
            s.ZIndex = desc->ZIndex;
        }
    }

    public static void BoxClose(nint ctx) => Resolve(ctx)?.Ui.CloseOpenScope();
    public static void KeyPush(nint ctx, long key) => Resolve(ctx)?.Ui.Key(key);
    public static void KeyPop(nint ctx) => Resolve(ctx)?.Ui.CloseOpenScope();

    public static int UseStateI32(nint ctx, int initial, int setValue, byte shouldSet)
    {
        var holder = Resolve(ctx);
        if (holder is null) return initial;
        var st = holder.Ui.UseState(initial);
        if (shouldSet != 0) st.Value = setValue;
        return st.Value;
    }

    public static float UseStateF32(nint ctx, float initial, float setValue, byte shouldSet)
    {
        var holder = Resolve(ctx);
        if (holder is null) return initial;
        var st = holder.Ui.UseState(initial);
        if (shouldSet != 0) st.Value = setValue;
        return st.Value;
    }

    public static void LabelUtf8(nint ctx, byte* id, int idLen, byte* text, int textLen, float fontSize, uint rgba, byte bold)
    {
        var holder = Resolve(ctx);
        if (holder is null) return;
        Span<char> idBuf = stackalloc char[Math.Clamp(idLen, 0, 128)];
        Span<char> txtBuf = stackalloc char[Math.Clamp(textLen, 0, 512)];
        var lbl = holder.Ui.Label(DecodeUtf8(id, idLen, idBuf), DecodeUtf8(text, textLen, txtBuf));
        if (fontSize > 0f) lbl.FontSize(fontSize);
        if (rgba != 0) lbl.Color(new EgoColor(rgba));
        if (bold != 0) lbl.Bold();
    }

    public static byte ButtonUtf8(nint ctx, byte* id, int idLen, byte* label, int labelLen)
    {
        var holder = Resolve(ctx);
        if (holder is null) return 0;
        Span<char> idBuf = stackalloc char[Math.Clamp(idLen, 0, 128)];
        Span<char> txtBuf = stackalloc char[Math.Clamp(labelLen, 0, 256)];
        return holder.Ui.Button(DecodeUtf8(id, idLen, idBuf), DecodeUtf8(label, labelLen, txtBuf)).Clicked() ? (byte)1 : (byte)0;
    }

    public static void ProgressBar(nint ctx, byte* id, int idLen, float normalized01, float height, uint fillRgba)
    {
        var holder = Resolve(ctx);
        if (holder is null) return;
        Span<char> idBuf = stackalloc char[Math.Clamp(idLen, 0, 128)];
        var bar = holder.Ui.ProgressBar(DecodeUtf8(id, idLen, idBuf), normalized01);
        if (height > 0f) bar.Height(height);
        if (fillRgba != 0) bar.Fill(new EgoColor(fillRgba));
    }

    public static byte SliderF32(nint ctx, byte* id, int idLen, float* value, float minV, float maxV)
    {
        var holder = Resolve(ctx);
        if (holder is null || value is null) return 0;
        Span<char> idBuf = stackalloc char[Math.Clamp(idLen, 0, 128)];
        var v = *value;
        var changed = holder.Ui.Slider(DecodeUtf8(id, idLen, idBuf), ref v, minV, maxV);
        *value = v;
        return changed ? (byte)1 : (byte)0;
    }

    private static NativeContextHolder? Resolve(nint ctx) =>
        ctx == 0 ? null : GCHandle.FromIntPtr(ctx).Target as NativeContextHolder;

    private static ReadOnlySpan<char> DecodeUtf8(byte* ptr, int len, Span<char> dst)
    {
        if (ptr is null || len <= 0 || dst.IsEmpty)
            return ReadOnlySpan<char>.Empty;
        var src = new ReadOnlySpan<byte>(ptr, Math.Min(len, dst.Length));
        var written = Encoding.UTF8.GetChars(src, dst);
        return dst[..written];
    }

    private static void EnsureAndCopy<T>(ReadOnlySpan<T> src, ref T[] dst)
    {
        if (dst.Length < src.Length)
            dst = new T[Math.Max(16, src.Length)];
        if (!src.IsEmpty)
            src.CopyTo(dst);
    }
}

/// <summary>
/// Stable C99 NativeAOT symbol exports (<c>egogui_*</c>) matching <c>bindings/c/egogui.h</c>.
/// </summary>
public static unsafe class EgoGuiNativeExports
{
    [UnmanagedCallersOnly(EntryPoint = "egogui_abi_version")]
    public static uint AbiVersion() => EgoGuiNativeApi.AbiVersion;

    [UnmanagedCallersOnly(EntryPoint = "egogui_create")]
    public static nint Create() => EgoGuiNativeApi.Create();

    [UnmanagedCallersOnly(EntryPoint = "egogui_destroy")]
    public static void Destroy(nint ctx) => EgoGuiNativeApi.Destroy(ctx);

    [UnmanagedCallersOnly(EntryPoint = "egogui_begin_frame")]
    public static void BeginFrame(nint ctx, EgoCInputFrame* input) => EgoGuiNativeApi.BeginFrame(ctx, input);

    [UnmanagedCallersOnly(EntryPoint = "egogui_end_frame")]
    public static void EndFrame(nint ctx, EgoCDrawBufferView* outView) => EgoGuiNativeApi.EndFrame(ctx, outView);

    [UnmanagedCallersOnly(EntryPoint = "egogui_box_open")]
    public static void BoxOpen(nint ctx, byte* utf8Id, int idLen, EgoCBoxDesc* desc) => EgoGuiNativeApi.BoxOpen(ctx, utf8Id, idLen, desc);

    [UnmanagedCallersOnly(EntryPoint = "egogui_box_close")]
    public static void BoxClose(nint ctx) => EgoGuiNativeApi.BoxClose(ctx);

    [UnmanagedCallersOnly(EntryPoint = "egogui_key_push")]
    public static void KeyPush(nint ctx, long key) => EgoGuiNativeApi.KeyPush(ctx, key);

    [UnmanagedCallersOnly(EntryPoint = "egogui_key_pop")]
    public static void KeyPop(nint ctx) => EgoGuiNativeApi.KeyPop(ctx);

    [UnmanagedCallersOnly(EntryPoint = "egogui_use_state_i32")]
    public static int UseStateI32(nint ctx, int initial, int setValue, byte shouldSet) => EgoGuiNativeApi.UseStateI32(ctx, initial, setValue, shouldSet);

    [UnmanagedCallersOnly(EntryPoint = "egogui_use_state_f32")]
    public static float UseStateF32(nint ctx, float initial, float setValue, byte shouldSet) => EgoGuiNativeApi.UseStateF32(ctx, initial, setValue, shouldSet);

    [UnmanagedCallersOnly(EntryPoint = "egogui_label_utf8")]
    public static void LabelUtf8(nint ctx, byte* id, int idLen, byte* text, int textLen, float fontSize, uint rgba, byte bold) =>
        EgoGuiNativeApi.LabelUtf8(ctx, id, idLen, text, textLen, fontSize, rgba, bold);

    [UnmanagedCallersOnly(EntryPoint = "egogui_button_utf8")]
    public static byte ButtonUtf8(nint ctx, byte* id, int idLen, byte* label, int labelLen) =>
        EgoGuiNativeApi.ButtonUtf8(ctx, id, idLen, label, labelLen);

    [UnmanagedCallersOnly(EntryPoint = "egogui_progress_bar")]
    public static void ProgressBar(nint ctx, byte* id, int idLen, float normalized01, float height, uint fillRgba) =>
        EgoGuiNativeApi.ProgressBar(ctx, id, idLen, normalized01, height, fillRgba);

    [UnmanagedCallersOnly(EntryPoint = "egogui_slider_f32")]
    public static byte SliderF32(nint ctx, byte* id, int idLen, float* value, float minV, float maxV) =>
        EgoGuiNativeApi.SliderF32(ctx, id, idLen, value, minV, maxV);
}
