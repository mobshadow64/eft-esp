using System.Numerics;

namespace TarkovEsp.Game;

/// <summary>
/// Immutable per-frame record for one player entity.
/// </summary>
public readonly record struct Ent(
    ulong   Addr,
    Vector3 Pos,
    string  Name,
    float   Distance,
    bool    Self
);

/// <summary>
/// Immutable snapshot published by the reader thread and consumed by the render thread.
/// </summary>
public sealed class Snapshot
{
    public static readonly Snapshot Empty = new(Array.Empty<Ent>(), Array.Empty<float>(), Array.Empty<float>());

    public IReadOnlyList<Ent>  Entities   { get; }
    /// <summary>Column-major view matrix (16 floats).</summary>
    public IReadOnlyList<float> ViewMatrix { get; }
    /// <summary>Column-major projection matrix (16 floats).</summary>
    public IReadOnlyList<float> ProjMatrix { get; }

    public Snapshot(IReadOnlyList<Ent> entities, IReadOnlyList<float> view, IReadOnlyList<float> proj)
    {
        Entities   = entities;
        ViewMatrix = view;
        ProjMatrix = proj;
    }
}
