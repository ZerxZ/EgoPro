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

[StructLayout(LayoutKind.Sequential)]
public struct EgoInputFrame
{
    public EgoVec2 ViewportSize;
    public float DeltaTime;
    public float DpiScale;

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

    /// <summary>
    /// Optional single typed UTF-16 character (for 0-alloc single-frame input without string allocations).
    /// </summary>
    public char TypedChar;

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
        PressedKey != EgoKey.None || TypedChar != '\0';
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
