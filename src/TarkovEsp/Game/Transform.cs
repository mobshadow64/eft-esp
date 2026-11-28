using System.Numerics;
using TarkovEsp.Mem;
using TarkovEsp.Offsets;

namespace TarkovEsp.Game;

/// <summary>
/// Unity native Transform parent-chain walk (v2 skeleton support).
/// Not used in v1 — position comes directly from SimpleCharacterController.currentPosition.
/// </summary>
public sealed class TransformWalker
{
    private readonly IMemory    _mem;
    private readonly OffsetRoot _off;
    private const int MaxParentDepth = 64;

    public TransformWalker(IMemory mem, OffsetRoot off)
    {
        _mem = mem;
        _off = off;
    }

    /// <summary>
    /// Walks the native transform parent chain and returns the accumulated world position.
    /// <paramref name="nativeXform"/> is the native Transform* (not the managed wrapper).
    /// Returns Vector3.Zero if the chain cannot be walked.
    /// </summary>
    public Vector3 GetWorldPosition(ulong nativeXform)
    {
        if (nativeXform == 0) return Vector3.Zero;

        // Accumulate local positions bottom-up, then compose top-down.
        var positions  = new Vector3[MaxParentDepth];
        var rotations  = new Quaternion[MaxParentDepth];
        int depth      = 0;

        var current = nativeXform;
        while (current != 0 && depth < MaxParentDepth)
        {
            positions[depth] = _mem.Read<Vector3>(current + _off.NXform_LocalPosition);
            rotations[depth] = _mem.Read<Quaternion>(current + _off.NXform_LocalRotation);
            depth++;
            current = _mem.ReadPtr(current + _off.NXform_Father);
        }

        // Compose from root down to leaf.
        var worldPos = Vector3.Zero;
        var worldRot = Quaternion.Identity;
        for (var i = depth - 1; i >= 0; i--)
        {
            worldPos = Vector3.Transform(positions[i], worldRot) + worldPos;
            worldRot = Quaternion.Multiply(worldRot, rotations[i]);
        }

        return worldPos;
    }
}
