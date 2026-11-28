using System.Runtime.InteropServices;

namespace TarkovEsp.Mem;

/// <summary>
/// All Win32 P/Invoke declarations live here and nowhere else.
/// </summary>
internal static partial class Native
{
    // ── process ───────────────────────────────────────────────────────────────
    internal const uint PROCESS_VM_READ           = 0x0010;
    internal const uint PROCESS_QUERY_INFORMATION = 0x0400;

    [LibraryImport("kernel32", SetLastError = true)]
    internal static partial nint OpenProcess(uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint hObject);

    [DllImport("kernel32", SetLastError = true)]
    internal static extern unsafe bool ReadProcessMemory(
        nint  hProcess, nint lpBaseAddress, void* lpBuffer,
        nint  nSize, out nint lpNumberOfBytesRead);

    // ── hotkeys ───────────────────────────────────────────────────────────────
    [LibraryImport("user32", SetLastError = true)]
    internal static partial int RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32", SetLastError = true)]
    internal static partial int UnregisterHotKey(nint hWnd, int id);

    // ── window creation ───────────────────────────────────────────────────────
    internal const uint WS_POPUP          = 0x80000000;
    internal const uint WS_EX_LAYERED     = 0x00080000;
    internal const uint WS_EX_TRANSPARENT = 0x00000020;
    internal const uint WS_EX_TOPMOST     = 0x00000008;
    internal const uint WS_EX_TOOLWINDOW  = 0x00000080;

    internal const int SM_CXSCREEN = 0;
    internal const int SM_CYSCREEN = 1;

    internal const int  SWP_NOMOVE       = 0x0002;
    internal const int  SWP_NOSIZE       = 0x0001;
    internal const int  SWP_NOACTIVATE   = 0x0010;
    internal const nint HWND_TOPMOST     = -1;
    internal const int  SW_HIDE          = 0;
    internal const int  SW_SHOWNOACTIVATE = 4;

    internal const uint WM_DESTROY = 0x0002;
    internal const uint WM_CLOSE   = 0x0010;
    internal const uint WM_NCHITTEST = 0x0084;
    internal const uint WM_TIMER   = 0x0113;
    internal const nint HTTRANSPARENT = -1;

    [StructLayout(LayoutKind.Sequential)]
    internal struct WNDCLASSEX
    {
        public uint    cbSize, style;
        public nint    lpfnWndProc;
        public int     cbClsExtra, cbWndExtra;
        public nint    hInstance, hIcon, hCursor, hbrBackground;
        public nint    lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszClassName;
        public nint    hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam, lParam;
        public uint time;
        public int  ptX, ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MARGINS
    {
        public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight;
    }

    [DllImport("user32", SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern nint CreateWindowEx(uint dwExStyle,
        string lpClassName, string lpWindowName, uint dwStyle,
        int X, int Y, int nWidth, int nHeight,
        nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyWindow(nint hWnd);

    [LibraryImport("user32")]
    internal static partial nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32", SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern ushort RegisterClassExW(ref WNDCLASSEX lpwcx);

    [LibraryImport("user32")]
    internal static partial void PostQuitMessage(int nExitCode);

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32")]
    internal static partial nint GetForegroundWindow();

    [LibraryImport("user32")]
    internal static partial uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ShowWindow(nint hWnd, int nCmdShow);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetMessageW(out MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TranslateMessage(in MSG lpMsg);

    [LibraryImport("user32")]
    internal static partial nint DispatchMessageW(in MSG lpMsg);

    [LibraryImport("user32")]
    internal static partial int GetSystemMetrics(int nIndex);

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(nint hWnd, nint hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [LibraryImport("user32", SetLastError = true)]
    internal static partial nuint SetTimer(nint hWnd, nuint nIDEvent,
        uint uElapse, nint lpTimerFunc);

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool KillTimer(nint hWnd, nuint uIDEvent);

    [LibraryImport("kernel32", SetLastError = true)]
    internal static partial nint GetModuleHandleW(nint lpModuleName);  // null → current exe

    [LibraryImport("user32")]
    internal static partial nint LoadCursorW(nint hInstance, nint lpCursorName);

    // ── delegate for WndProc ─────────────────────────────────────────────────
    internal delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    // ── DWM ───────────────────────────────────────────────────────────────────
    [DllImport("dwmapi")]
    internal static extern int DwmExtendFrameIntoClientArea(nint hWnd, ref MARGINS pMarInset);
}
