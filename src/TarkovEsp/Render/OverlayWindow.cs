using System.Runtime.InteropServices;
using TarkovEsp.Mem;

namespace TarkovEsp.Render;

/// <summary>
/// Full-screen click-through always-on-top overlay window.
/// Runs its own message pump on a background thread.
/// </summary>
public sealed class OverlayWindow : IDisposable
{
    public nint Handle { get; private set; }
    public int  Width  { get; private set; }
    public int  Height { get; private set; }

    private const string ClassName = "TarkovEspOverlay";
    private const nuint  TopTimer  = 1;
    private const uint   TimerMs   = 1000;

    private Thread? _msgThread;
    private bool    _disposed;
    private bool    _visible;

    // Keep delegate alive — GC must not collect it
    private readonly Native.WndProcDelegate _wndProc;

    public OverlayWindow()
    {
        _wndProc = WndProc;
        Width    = Native.GetSystemMetrics(Native.SM_CXSCREEN);
        Height   = Native.GetSystemMetrics(Native.SM_CYSCREEN);

        var ready   = new ManualResetEventSlim(false);
        nint created = 0;

        _msgThread = new Thread(() =>
        {
            var hInst = Native.GetModuleHandleW(0);

            var wc = new Native.WNDCLASSEX
            {
                cbSize        = (uint)Marshal.SizeOf<Native.WNDCLASSEX>(),
                style         = 0,
                lpfnWndProc   = Marshal.GetFunctionPointerForDelegate(_wndProc),
                cbClsExtra    = 0,
                cbWndExtra    = 0,
                hInstance     = hInst,
                hIcon         = 0,
                hCursor       = Native.LoadCursorW(0, (nint)32512),
                hbrBackground = 0,
                lpszMenuName  = 0,
                lpszClassName = ClassName,
                hIconSm       = 0,
            };
            Native.RegisterClassExW(ref wc);

            uint exStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT
                         | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW;

            var hwnd = Native.CreateWindowEx(
                exStyle, ClassName, "TarkovEsp",
                Native.WS_POPUP,
                0, 0, Width, Height,
                0, 0, hInst, 0);

            if (hwnd == 0)
            {
                ready.Set();
                return;
            }

            var margins = new Native.MARGINS { cyTopHeight = -1 };
            Native.DwmExtendFrameIntoClientArea(hwnd, ref margins);

            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

            Native.SetTimer(hwnd, TopTimer, TimerMs, 0);

            created = hwnd;
            ready.Set();

            while (Native.GetMessageW(out var msg, 0, 0, 0))
            {
                Native.TranslateMessage(in msg);
                Native.DispatchMessageW(in msg);
            }
        })
        { IsBackground = true, Name = "OverlayMsgPump" };

        _msgThread.SetApartmentState(ApartmentState.STA);
        _msgThread.Start();
        ready.Wait();

        Handle = created;
        if (Handle == 0)
            throw new InvalidOperationException("Failed to create overlay window.");
    }

    private nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == Native.WM_NCHITTEST)
            return Native.HTTRANSPARENT;

        if (msg == Native.WM_CLOSE)
        {
            Native.DestroyWindow(hwnd);
            return 0;
        }

        if (msg == Native.WM_TIMER && (nuint)wParam == TopTimer)
        {
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            return 0;
        }
        if (msg == Native.WM_DESTROY)
        {
            Native.KillTimer(hwnd, TopTimer);
            Native.PostQuitMessage(0);
            return 0;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    public void SetVisible(bool visible)
    {
        if (_disposed || Handle == 0 || _visible == visible) return;

        Native.ShowWindow(Handle,
            visible ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
        _visible = visible;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (Handle != 0)
        {
            // The window belongs to the message-pump thread; ask that thread
            // to destroy it instead of calling DestroyWindow cross-thread.
            Native.PostMessageW(Handle, Native.WM_CLOSE, 0, 0);
            Handle = 0;
        }
        _msgThread?.Join(2000);
        _msgThread = null;
    }
}
