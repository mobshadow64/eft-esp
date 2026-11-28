using System.Buffers.Binary;
using TarkovEsp.Mem;
using TarkovEsp.Offsets;

namespace TarkovEsp.Game;

/// <summary>
/// Brute-force GameObjectManager resolver.
/// Scans the first 32 MiB of GameAssembly.dll for a pointer whose
/// +0x10 dereferences to an object whose klass name is a known Unity type.
/// Result is cached for the process lifetime and re-resolved after
/// 30 consecutive read failures.
/// </summary>
public sealed class GomResolver
{
    private readonly IMemory    _mem;
    private readonly OffsetRoot _off;

    private ulong _gom;
    private int   _failStreak;
    private const int MaxFailStreak  = 30;
    private const int ScanWindowSize = 0x200_0000; // 32 MiB
    private const int ScanChunkSize  = 0x100_000;  // 1 MiB per read

    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal)
    {
        "GameObject", "Camera", "Transform"
    };

    public GomResolver(IMemory mem, OffsetRoot off)
    {
        _mem = mem;
        _off = off;
    }

    public ulong Gom => _gom;

    /// <summary>
    /// Returns the GOM address, finding it first if necessary.
    /// Returns 0 if the scan fails to locate it.
    /// </summary>
    public ulong Resolve()
    {
        if (_gom != 0) return _gom;
        return Find();
    }

    /// <summary>
    /// Called when a downstream read fails. After 30 failures the cached
    /// GOM is cleared and re-resolved on the next Resolve() call.
    /// </summary>
    public void RecordFailure()
    {
        if (++_failStreak >= MaxFailStreak)
        {
            _gom       = 0;
            _failStreak = 0;
        }
    }

    public void RecordSuccess() => _failStreak = 0;

    // ── private ───────────────────────────────────────────────────────────────

    private ulong Find()
    {
        var scanLength = Math.Min((ulong)ScanWindowSize, _mem.ModuleSize);
        var end = _mem.ModuleBase + scanLength;
        var buffer = new byte[ScanChunkSize];

        // Reading one pointer at a time turns this into millions of kernel
        // calls. Read the module in chunks and inspect the pointers locally.
        for (var chunkBase = _mem.ModuleBase; chunkBase < end;)
        {
            var remaining = end - chunkBase;
            var chunkBytes = (int)Math.Min((ulong)ScanChunkSize, remaining);
            if (chunkBytes < sizeof(ulong)) break;

            var span = buffer.AsSpan(0, chunkBytes);
            if (_mem.TryRead(chunkBase, span))
            {
                for (var offset = 0; offset <= chunkBytes - sizeof(ulong); offset += sizeof(ulong))
                {
                    var gom = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(offset, sizeof(ulong)));
                    if (!IsValidPtr(gom)) continue;

                    var obj = _mem.ReadPtr(gom + 0x10);
                    if (obj == 0) continue;

                    var name = ClassName(obj);
                    if (KnownTypes.Contains(name))
                    {
                        _gom        = gom;
                        _failStreak = 0;
                        return gom;
                    }
                }
            }

            chunkBase += (ulong)chunkBytes;
        }

        return 0;
    }

    private static bool IsValidPtr(ulong value)
        => value >= 0x10000UL && value <= 0x7FFF_FFFF_FFFFUL && (value & 7) == 0;

    private string ClassName(ulong obj)
    {
        var klass = _mem.Read<ulong>(obj);
        if (klass == 0) return string.Empty;

        var namePtr = _mem.ReadPtr(klass + _off.Unity_KlassName);
        return namePtr == 0 ? string.Empty : _mem.ReadUtf16(namePtr, 64);
    }
}
