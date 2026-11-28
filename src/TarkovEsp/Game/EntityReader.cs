using System.Numerics;
using TarkovEsp.Mem;
using TarkovEsp.Offsets;

namespace TarkovEsp.Game;

/// <summary>
/// Builds an entity snapshot from a resolved GameWorld pointer.
/// </summary>
public sealed class EntityReader
{
    private readonly IMemory    _mem;
    private readonly OffsetRoot _off;

    public EntityReader(IMemory mem, OffsetRoot off)
    {
        _mem = mem;
        _off = off;
    }

    /// <summary>
    /// Returns a list of live player entities from AllAlivePlayersList.
    /// <paramref name="localPlayer"/> is the MainPlayer pointer used for self-skip.
    /// </summary>
    public List<Ent> Read(ulong gameWorld, ulong localPlayer, Vector3 localPos, float maxDistance)
    {
        var result = new List<Ent>(64);

        var lstPtr = _mem.ReadPtr(gameWorld + _off.GW_AllAlivePlayersList);
        if (lstPtr == 0) return result;

        var size = _mem.Read<int>(lstPtr + _off.Unity_ListSize);
        if (size is <= 0 or > 512) return result;

        var arr = _mem.ReadPtr(lstPtr + _off.Unity_ListItems);
        if (arr == 0) return result;

        for (var i = 0; i < size; i++)
        {
            var p = _mem.ReadPtr(arr + _off.Unity_ArrayFirst + (ulong)i * 8);
            if (p == 0) continue;

            var cc = _mem.ReadPtr(p + _off.Plr_CharacterController);
            if (cc == 0) continue;

            var pos = _mem.Read<Vector3>(cc + _off.SCC_CurrentPosition);
            if (pos == Vector3.Zero) continue;

            var dist = Vector3.Distance(localPos, pos);
            if (dist > maxDistance) continue;

            var name = ReadNickname(p);
            var self = p == localPlayer;

            result.Add(new Ent(p, pos, name, dist, self));
        }

        return result;
    }

    // ── private ───────────────────────────────────────────────────────────────

    private string ReadNickname(ulong player)
    {
        var profile  = _mem.ReadPtr(player + _off.Plr_Profile);
        if (profile == 0) return string.Empty;

        var info     = _mem.ReadPtr(profile + _off.Prof_Info);
        if (info == 0) return string.Empty;

        var namePtr  = _mem.ReadPtr(info + _off.ProfInfo_Nickname);
        return namePtr == 0 ? string.Empty : _mem.ReadUtf16(namePtr, 64);
    }
}
