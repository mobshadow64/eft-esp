using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TarkovEsp.Mem;

/// <summary>
/// ReadProcessMemory-based IMemory implementation.
/// </summary>
public sealed unsafe class ProcessMemory : IMemory
{
    // ── sanity bounds for pointers ───────────────────────────────────────────
    private const ulong PtrMin = 0x10000UL;
    private const ulong PtrMax = 0x7FFF_FFFF_FFFFUL;

    private readonly nint _handle;
    private bool _disposed;

    public ulong ModuleBase { get; }
    public ulong ModuleSize { get; }
    public string ModulePath { get; }
    public int   Pid        { get; }

    // string_len / string_chars offsets — kept as literals matching offsets.json
    // These two are structural Unity Il2Cpp constants, not game-specific offsets.
    private const ulong StringLen   = 0x10;
    private const ulong StringChars = 0x14;

    public ProcessMemory(string processName, string moduleName)
    {
        using var proc = Process.GetProcessesByName(processName).FirstOrDefault()
            ?? throw new InvalidOperationException($"Process '{processName}' not found.");

        Pid = proc.Id;

        // Find the target module before opening the process so failures do not
        // leave a process handle behind.
        ProcessModule? mod = null;
        try
        {
            foreach (ProcessModule m in proc.Modules)
            {
                if (m.ModuleName.Equals(moduleName, StringComparison.OrdinalIgnoreCase))
                {
                    mod = m;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            if (ex is Win32Exception { NativeErrorCode: 5 })
            {
                throw new InvalidOperationException(
                    $"Windows denied module enumeration for '{processName}' (PID {Pid}). " +
                    "The game may be protected by anti-cheat or running under a different security context; " +
                    "this reader cannot attach to a protected process.",
                    ex);
            }

            throw new InvalidOperationException(
                $"Attach stage 'module enumeration' failed for process '{processName}' (PID {Pid}) while looking for '{moduleName}'.",
                ex);
        }

        if (mod is null)
            throw new InvalidOperationException($"Module '{moduleName}' not found in process '{processName}'.");

        ModuleBase = (ulong)mod.BaseAddress;
        ModuleSize = (ulong)mod.ModuleMemorySize;
        ModulePath = mod.FileName;

        _handle = Native.OpenProcess(
            Native.PROCESS_VM_READ | Native.PROCESS_QUERY_INFORMATION,
            false, Pid);

        if (_handle == 0)
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            throw new InvalidOperationException(
                $"Attach stage 'OpenProcess' failed for '{processName}' (PID {Pid}) requesting read/query access: {error.Message} (Win32 {error.NativeErrorCode}).",
                error);
        }
    }

    // ── core read ────────────────────────────────────────────────────────────

    public bool TryRead(ulong address, Span<byte> destination)
    {
        if (address == 0 || destination.IsEmpty) return false;
        fixed (byte* p = destination)
        {
            return Native.ReadProcessMemory(
                _handle, (nint)address, p, destination.Length, out var read)
                && read == destination.Length;
        }
    }

    public T Read<T>(ulong address) where T : unmanaged
    {
        T value = default;
        if (address == 0) return default;
        Native.ReadProcessMemory(_handle, (nint)address, &value, sizeof(T), out var read);
        if (read != sizeof(T)) return default;
        return value;   // returns default on failure — never throws
    }

    public ulong ReadPtr(ulong address)
    {
        var v = Read<ulong>(address);
        return IsValidPtr(v) ? v : 0UL;
    }

    public string ReadUtf16(ulong address, int maxChars = 128)
    {
        if (address == 0) return string.Empty;

        var len = Read<int>(address + StringLen);
        if (len <= 0 || len > maxChars) return string.Empty;

        var buf = new byte[len * 2];
        return TryRead(address + StringChars, buf)
            ? Encoding.Unicode.GetString(buf)
            : string.Empty;
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static bool IsValidPtr(ulong v)
        => v >= PtrMin && v <= PtrMax && (v & 7) == 0;

    // ── disposal ─────────────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_handle != 0) Native.CloseHandle(_handle);
    }
}
