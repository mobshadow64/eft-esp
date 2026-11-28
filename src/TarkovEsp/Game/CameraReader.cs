using TarkovEsp.Mem;
using TarkovEsp.Offsets;

namespace TarkovEsp.Game;

/// <summary>
/// Reads the view and projection matrices from the native camera object.
/// All reads happen on the reader thread — never called from render.
/// </summary>
public sealed class CameraReader
{
    private readonly IMemory    _mem;
    private readonly OffsetRoot _off;

    public CameraReader(IMemory mem, OffsetRoot off)
    {
        _mem = mem;
        _off = off;
    }

    /// <summary>
    /// Walks CameraManager → Camera → native component and reads
    /// the 4×4 view and projection matrices as column-major float[16].
    /// Returns false if any pointer in the chain is invalid.
    /// </summary>
    public bool TryRead(ulong cameraManager, out float[] view, out float[] proj)
    {
        view = new float[16];
        proj = new float[16];

        var cam    = _mem.ReadPtr(cameraManager + _off.CamMgr_Camera);
        if (cam == 0) return false;

        var native = _mem.ReadPtr(cam + _off.CamComp_Native);
        if (native == 0) return false;

        var vBytes = new byte[64];
        var pBytes = new byte[64];

        if (!_mem.TryRead(native + _off.NativeCam_View, vBytes)) return false;
        if (!_mem.TryRead(native + _off.NativeCam_Proj, pBytes)) return false;

        Buffer.BlockCopy(vBytes, 0, view, 0, 64);
        Buffer.BlockCopy(pBytes, 0, proj, 0, 64);
        return true;
    }
}
