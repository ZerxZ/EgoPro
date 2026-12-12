using System.Runtime.InteropServices;

namespace EgoGui.Core;

public enum EgoKey : byte
{
    None = 0,
    Tab,
    Enter,
    Escape,
    Backspace,
    Delete,
    Space,
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    PageUp,
    PageDown,
    A, C, D, F, G, H, S, V, X, Y, Z,
    Slash,
    BracketLeft,
    BracketRight,
    Equal,
    Minus,
    F3,
}

[Flags]
public enum EgoKeyModifiers : byte
{
    None = 0,
    Shift = 1 << 0,
    Ctrl = 1 << 1,
    Alt = 1 << 2,
    Super = 1 << 3,
}

/// <summary>Responsive viewport size tier shared across all EgoGui hosts and widgets.</summary>
public enum EgoBreakpoint : byte
{
    /// <summary>Phones / compact landscape (&lt;960px wide or &lt;540px tall).</summary>
    Compact = 0,
    /// <summary>720p laptops / tablets (960..1439px wide).</summary>
    Medium = 1,
    /// <summary>Standard desktop 16:9 (1440..1919px wide).</summary>
    Wide = 2,
    /// <summary>Ultrawide / 2K+ monitors (&gt;=1920px wide).</summary>
    Ultrawide = 3,
}

/// <summary>Active primary user input device for adaptive hit targets and glyph hints.</summary>
public enum EgoInputModality : byte
{
    MouseKeyboard = 0,
    Touch = 1,
    Gamepad = 2,
}

/// <summary>Device-agnostic directional navigation intent (keyboard arrows / gamepad D-pad &amp; left stick).</summary>
public enum EgoNavDir : byte
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 3,
    Right = 4,
}

[StructLayout(LayoutKind.Sequential)]
public struct EgoInputFrame
{
    public EgoVec2 ViewportSize;
    public float DeltaTime;
    public float DpiScale;

    /// <summary>Display safe-area insets (cutouts, notches, gesture bars) in logical canvas pixels.</summary>
    public EgoEdges SafeArea;
    public EgoInputModality Modality;

    public EgoVec2 PointerPos;
    public EgoVec2 PointerDelta;
    public EgoVec2 ScrollDelta;

    public bool PointerDown;
    public bool PointerPressed;
    public bool PointerReleased;
    public bool DoubleClicked;
    public bool RightPointerDown;
    public bool RightPointerPressed;
    public bool RightPointerReleased;
    public bool MiddlePointerPressed;
    public bool MiddlePointerReleased;

    public EgoKey PressedKey;
    public EgoKeyModifiers Modifiers;

    /// <summary>Device-agnostic navigation intent (arrows / D-Pad / left stick).</summary>
    public EgoNavDir NavDir;
    /// <summary>Primary confirm action (Enter / Space / Gamepad A).</summary>
    public bool NavAccept;
    /// <summary>Cancel / back action (Escape / Gamepad B / Android system Back).</summary>
    public bool NavCancel;
    /// <summary>Page / shoulder step (-1 for LB/PageUp, +1 for RB/PageDown).</summary>
    public sbyte NavPageDelta;
    /// <summary>Accessibility preference: minimize camera shake, flash, and bounce animations.</summary>
    public bool ReducedMotion;

    /// <summary>
    /// Optional single typed UTF-16 character (for 0-alloc single-frame input without string allocations).
    /// </summary>
    public char TypedChar;

    public static EgoBreakpoint ResolveBreakpoint(float width, float height)
    {
        if (width < 960f || height < 540f) return EgoBreakpoint.Compact;
        if (width < 1440f) return EgoBreakpoint.Medium;
        if (width < 1920f) return EgoBreakpoint.Wide;
        return EgoBreakpoint.Ultrawide;
    }

    public readonly EgoBreakpoint Breakpoint => ResolveBreakpoint(ViewportSize.X, ViewportSize.Y);
    public readonly bool IsTouchMode => Modality == EgoInputModality.Touch;
    public readonly bool IsGamepadMode => Modality == EgoInputModality.Gamepad;

    /// <summary>Safe viewport rectangle inset by <see cref="SafeArea"/>.</summary>
    public readonly EgoRect SafeViewportRect => new(
        SafeArea.Left,
        SafeArea.Top,
        MathF.Max(1f, ViewportSize.X - SafeArea.Horizontal),
        MathF.Max(1f, ViewportSize.Y - SafeArea.Vertical));

    /// <summary>
    /// Computes an ergonomic centered shell inside <see cref="SafeViewportRect"/> so ultrawide (21:9 / 32:9)
    /// prose and modals cap their max width while phones / 720p screens respect display cutouts &amp; edge margins.
    /// </summary>
    public readonly EgoRect ResolveSafeCenteredShell(float maxWidth, float minHorizontalPad = 0f, float minVerticalPad = 0f)
    {
        float padL = SafeArea.Left + minHorizontalPad;
        float padR = SafeArea.Right + minHorizontalPad;
        float padT = SafeArea.Top + minVerticalPad;
        float padB = SafeArea.Bottom + minVerticalPad;
        float availW = MathF.Max(1f, ViewportSize.X - padL - padR);
        float availH = MathF.Max(1f, ViewportSize.Y - padT - padB);
        float shellW = maxWidth > 0f ? MathF.Min(maxWidth, availW) : availW;
        float shellX = padL + (availW - shellW) * 0.5f;
        return new EgoRect(shellX, padT, shellW, availH);
    }

    public static EgoInputFrame Create(float width, float height, float deltaTime = 1f / 60f, float dpiScale = 1f) =>
        new()
        {
            ViewportSize = new EgoVec2(width, height),
            DeltaTime = deltaTime > 0f ? deltaTime : 1f / 60f,
            DpiScale = dpiScale > 0f ? dpiScale : 1f,
        };

    public readonly bool HasInteractionEvent =>
        PointerPressed || PointerReleased || DoubleClicked ||
        RightPointerPressed || RightPointerReleased ||
        MiddlePointerPressed || MiddlePointerReleased ||
        PointerDelta.X != 0f || PointerDelta.Y != 0f ||
        ScrollDelta.X != 0f || ScrollDelta.Y != 0f ||
        PressedKey != EgoKey.None || TypedChar != '\0' ||
        NavDir != EgoNavDir.None || NavAccept || NavCancel || NavPageDelta != 0;
}

/// <summary>
/// Thin backend contract #2: OS clipboard integration for native TextInput/TextArea copy/cut/paste.
/// </summary>
public interface IEgoClipboard
{
    string GetText();
    void SetText(ReadOnlySpan<char> text);
}

public sealed class InMemoryClipboard : IEgoClipboard
{
    private string _text = string.Empty;
    public string GetText() => _text;
    public void SetText(ReadOnlySpan<char> text) => _text = text.IsEmpty ? string.Empty : text.ToString();
}

/// <summary>
/// Thin backend contract #3: OS IME (CJK / mobile virtual keyboard) bridge for native EgoGui text widgets.
/// </summary>
public interface IEgoImeBridge
{
    void BeginTextInput(EgoId ownerId, EgoRect caretRect, bool multiline = false);
    void UpdateCaretRect(EgoId ownerId, EgoRect caretRect);
    void EndTextInput(EgoId ownerId);
}

public sealed class NullImeBridge : IEgoImeBridge
{
    public static readonly NullImeBridge Instance = new();
    public void BeginTextInput(EgoId ownerId, EgoRect caretRect, bool multiline = false) { }
    public void UpdateCaretRect(EgoId ownerId, EgoRect caretRect) { }
    public void EndTextInput(EgoId ownerId) { }
}

/// <summary>
/// Thin backend contract #1: text measurement.
/// Backends plug in Godot HarfBuzz / FreeType, MSDF font metrics, or ImGui font metrics.
/// </summary>
public interface IEgoTextMeasurer
{
    EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth = float.PositiveInfinity);

    EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, bool monospace) =>
        MeasureText(text, fontSize, bold, maxWidth);

    EgoVec2 MeasureStyledText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, EgoFontRole role) =>
        MeasureText(text, fontSize, bold, maxWidth);

    float MeasureStyledLineHeight(ReadOnlySpan<char> text, float fontSize, bool bold, EgoFontRole role) =>
        MeasureStyledText("M", fontSize, bold, float.PositiveInfinity, role).Y;
}

/// <summary>
/// Deterministic zero-allocation fallback text measurer (CJK wide glyph aware) for headless tests and benchmarks.
/// </summary>
public sealed class DefaultTextMeasurer : IEgoTextMeasurer
{
    public static readonly DefaultTextMeasurer Instance = new();

    public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth = float.PositiveInfinity)
    {
        if (text.IsEmpty)
            return new EgoVec2(0f, fontSize * 1.25f);

        var lineHeight = fontSize * 1.3f;
        var asciiAdvance = fontSize * (bold ? 0.62f : 0.58f);
        var cjkAdvance = fontSize * (bold ? 1.04f : 1.0f);

        var maxLineW = 0f;
        var curW = 0f;
        var lines = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '\n')
            {
                if (curW > maxLineW) maxLineW = curW;
                curW = 0f;
                lines++;
                continue;
            }
            if (ch == '\r') continue;

            var adv = IsWideGlyph(ch) ? cjkAdvance : asciiAdvance;
            if (curW > 0f && curW + adv > maxWidth)
            {
                if (curW > maxLineW) maxLineW = curW;
                curW = adv;
                lines++;
            }
            else
            {
                curW += adv;
            }
        }

        if (curW > maxLineW) maxLineW = curW;
        return new EgoVec2(maxLineW, lines * lineHeight);
    }

    private static bool IsWideGlyph(char ch) =>
        (ch >= 0x2E80 && ch <= 0x9FFF) ||
        (ch >= 0xAC00 && ch <= 0xD7AF) ||
        (ch >= 0xF900 && ch <= 0xFAFF) ||
        (ch >= 0xFF00 && ch <= 0xFF60);
}
