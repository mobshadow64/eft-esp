namespace TarkovEsp.Mem;

/// <summary>
/// Driver swap point. Nothing outside Mem\ may P/Invoke kernel32.
/// </summary>
public interface IMemory : IDisposable
{
    ulong ModuleBase { get; }
    ulong ModuleSize { get; }
    string ModulePath { get; }
    int   Pid        { get; }

    /// <summary>Reads <paramref name="destination"/>.Length bytes. Returns false on failure.</summary>
    bool TryRead(ulong address, Span<byte> destination);

    /// <summary>Returns default(T) on failure, never throws.</summary>
    T Read<T>(ulong address) where T : unmanaged;

    /// <summary>
    /// Reads an 8-byte pointer. Returns 0 when the value fails the sanity check
    /// (range 0x10000–0x7FFF_FFFF_FFFF, 8-byte aligned).
    /// </summary>
    ulong ReadPtr(ulong address);

    /// <summary>
    /// Reads a managed Il2Cpp string. Length at +0x10, chars at +0x14.
    /// Returns empty string on any failure.
    /// </summary>
    string ReadUtf16(ulong address, int maxChars = 128);
}
