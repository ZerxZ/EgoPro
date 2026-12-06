using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using EgoGui.Core;

namespace EgoGui.Backend.Standalone;

/// <summary>
/// Zero-dependency Native Win32 Desktop Host for EgoGui (Windows x64/arm64).
/// Uses pure user32/gdi32 P/Invoke, double-buffered BGRA32 SDF DIB presentation, and 0-CPU <c>WaitMessage</c> idle sleep!
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class Win32StandaloneHost : IEgoStandaloneHost
{
    private const uint WmDestroy = 0x0002;
    private const uint WmSize = 0x0005;
    private const uint WmPaint = 0x000F;
    private const uint WmKeyDown = 0x0100;
    private const uint WmChar = 0x0102;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmRButtonDown = 0x0204;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmMouseWheel = 0x020A;
    private const uint WsOverlappedWindow = 0x00CF0000;
    private const uint WsVisible = 0x10000000;
    private const uint PmRemove = 0x0001;

    private readonly string _title;
    private readonly EgoSoftwareSdfRenderer _renderer = new();
    private readonly WndProcDelegate _wndProc;

    private nint _hwnd;
    private bool _running;
    private bool _needsRender = true;
    private EgoInputFrame _input;
    private EgoVec2 _prevPointer;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public EgoColor ClearColor { get; set; } = EgoColor.FromHex("#0F131C");

    public Win32StandaloneHost(string title, int width = 1360, int height = 820)
    {
        _title = title;
        Width = width;
        Height = height;
        _wndProc = HandleWndProc;
        _input = EgoInputFrame.Create(width, height);
    }

    public void Run(EgoUi ui, Action<EgoUi> renderFrame)
    {
        CreateNativeWindow();
        _running = true;
        var lastTick = Stopwatch.GetTimestamp();

        while (_running)
        {
            while (PeekMessageW(out var msg, 0, 0, 0, PmRemove))
            {
                if (msg.message == 0x0012) // WM_QUIT
                {
                    _running = false;
                    break;
                }
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
                _needsRender = true;
            }

            if (!_running) break;

            var now = Stopwatch.GetTimestamp();
            var dt = (float)Math.Clamp(Stopwatch.GetElapsedTime(lastTick, now).TotalSeconds, 0.001, 0.05);
            lastTick = now;

            if (_needsRender)
            {
                _input.ViewportSize = new EgoVec2(Width, Height);
                _input.DeltaTime = dt;
                _input.PointerDelta = _input.PointerPos - _prevPointer;
                _prevPointer = _input.PointerPos;

                ui.BeginFrame(_input);
                renderFrame(ui);
                var status = ui.EndFrame();

                _input.PointerPressed = false;
                _input.PointerReleased = false;
                _input.RightPointerPressed = false;
                _input.ScrollDelta = EgoVec2.Zero;
                _input.PressedKey = EgoKey.None;
                _input.TypedChar = '\0';

                _renderer.Render(ui, ClearColor);
                PresentDib();

                // True 0-CPU sleep when EgoGui reports Idle (no input events, no active springs, no dirty state)
                _needsRender = status != EgoFrameStatus.Idle;
            }

            if (!_needsRender)
                WaitMessage();
        }
    }

    private void CreateNativeWindow()
    {
        var hInst = GetModuleHandleW(null);
        const string className = "EgoGuiStandaloneWindowClass";

        var wc = new WndClassExW
        {
            cbSize = (uint)sizeof(WndClassExW),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInst,
            lpszClassName = Marshal.StringToHGlobalUni(className),
        };
        RegisterClassExW(ref wc);

        _hwnd = CreateWindowExW(
            0, className, _title, WsOverlappedWindow | WsVisible,
            100, 80, Width, Height, 0, 0, hInst, 0);

        Marshal.FreeHGlobal(wc.lpszClassName);
    }

    private void PresentDib()
    {
        if (_hwnd == 0) return;
        var hdc = GetDC(_hwnd);
        if (hdc == 0) return;
        try
        {
            var bmi = new BitmapInfoHeader
            {
                biSize = (uint)sizeof(BitmapInfoHeader),
                biWidth = _renderer.Width,
                biHeight = -_renderer.Height, // top-down DIB
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0, // BI_RGB
            };

            fixed (uint* pPixels = _renderer.PixelsBgra)
            {
                StretchDIBits(hdc, 0, 0, Width, Height, 0, 0, _renderer.Width, _renderer.Height, pPixels, ref bmi, 0, 0x00CC0020);
            }
        }
        finally
        {
            ReleaseDC(_hwnd, hdc);
        }
    }

    private nint HandleWndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case WmDestroy:
                PostQuitMessage(0);
                _running = false;
                return 0;
            case WmSize:
                Width = Math.Max(1, (int)(lParam & 0xFFFF));
                Height = Math.Max(1, (int)((lParam >> 16) & 0xFFFF));
                _needsRender = true;
                return 0;
            case WmPaint:
                _needsRender = true;
                break;
            case WmMouseMove:
                _input.PointerPos = new EgoVec2((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF));
                _needsRender = true;
                return 0;
            case WmLButtonDown:
                _input.PointerPos = new EgoVec2((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF));
                _input.PointerDown = true;
                _input.PointerPressed = true;
                _needsRender = true;
                return 0;
            case WmLButtonUp:
                _input.PointerPos = new EgoVec2((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF));
                _input.PointerDown = false;
                _input.PointerReleased = true;
                _needsRender = true;
                return 0;
            case WmRButtonDown:
                _input.RightPointerDown = true;
                _input.RightPointerPressed = true;
                _needsRender = true;
                return 0;
            case WmRButtonUp:
                _input.RightPointerDown = false;
                _needsRender = true;
                return 0;
            case WmMouseWheel:
                var wheelDelta = (short)((wParam >> 16) & 0xFFFF) / 120f;
                _input.ScrollDelta = new EgoVec2(0f, wheelDelta);
                _needsRender = true;
                return 0;
            case WmKeyDown:
                _input.PressedKey = MapVirtualKey((int)wParam);
                _needsRender = true;
                return 0;
            case WmChar:
                if (wParam >= 32 && wParam <= char.MaxValue)
                    _input.TypedChar = (char)wParam;
                _needsRender = true;
                return 0;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private static EgoKey MapVirtualKey(int vk) => vk switch
    {
        0x09 => EgoKey.Tab,
        0x0D => EgoKey.Enter,
        0x1B => EgoKey.Escape,
        0x08 => EgoKey.Backspace,
        0x2E => EgoKey.Delete,
        0x20 => EgoKey.Space,
        0x25 => EgoKey.Left,
        0x26 => EgoKey.Up,
        0x27 => EgoKey.Right,
        0x28 => EgoKey.Down,
        _ => EgoKey.None,
    };

    public void Dispose()
    {
        if (_hwnd != 0)
        {
            DestroyWindow(_hwnd);
            _hwnd = 0;
        }
    }

    private delegate nint WndProcDelegate(nint hwnd, uint msg, nuint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassExW
    {
        public uint cbSize, style;
        public nint lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground, lpszMenuName, lpszClassName, hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMsg { public nint hwnd; public uint message; public nuint wParam; public nint lParam; public uint time; public int ptX, ptY; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? lpModuleName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WndClassExW lpwcx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint hwnd, uint msg, nuint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int exitCode);
    [DllImport("user32.dll")] private static extern bool PeekMessageW(out NativeMsg lpMsg, nint hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool WaitMessage();
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref NativeMsg lpMsg);
    [DllImport("user32.dll")] private static extern nint DispatchMessageW(ref NativeMsg lpMsg);
    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint hdc);
    [DllImport("gdi32.dll")] private static extern int StretchDIBits(nint hdc, int dx, int dy, int dw, int dh, int sx, int sy, int sw, int sh, void* bits, ref BitmapInfoHeader bmi, uint usage, uint rop);
}
