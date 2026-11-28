using System.Numerics;

namespace TarkovEsp.Render;

/// <summary>
/// World-to-screen projection using column-major Unity matrices.
/// </summary>
public static class W2S
{
    /// <summary>
    /// Projects <paramref name="world"/> to screen coordinates using the supplied
    /// view and projection matrices (both column-major, 16 floats each).
    /// Returns false when w &lt; 0.01 or the result leaves the screen rectangle.
    /// </summary>
    public static bool Project(
        Vector3     world,
        float[]     view,
        float[]     proj,
        int         screenW,
        int         screenH,
        out Vector2 screen)
    {
        screen = default;

        // Apply view matrix.
        float vx = view[0]*world.X + view[4]*world.Y + view[8] *world.Z + view[12];
        float vy = view[1]*world.X + view[5]*world.Y + view[9] *world.Z + view[13];
        float vz = view[2]*world.X + view[6]*world.Y + view[10]*world.Z + view[14];
        float vw = view[3]*world.X + view[7]*world.Y + view[11]*world.Z + view[15];

        // Apply projection matrix.
        float cx = proj[0]*vx + proj[4]*vy + proj[8] *vz + proj[12]*vw;
        float cy = proj[1]*vx + proj[5]*vy + proj[9] *vz + proj[13]*vw;
        // float cz = proj[2]*vx + proj[6]*vy + proj[10]*vz + proj[14]*vw;
        float cw = proj[3]*vx + proj[7]*vy + proj[11]*vz + proj[15]*vw;

        if (cw < 0.01f) return false;

        float ndcX =  cx / cw;
        float ndcY = -cy / cw;   // Unity Y-flip

        float sx = (ndcX + 1.0f) * 0.5f * screenW;
        float sy = (ndcY + 1.0f) * 0.5f * screenH;

        if (sx < 0 || sx > screenW || sy < 0 || sy > screenH) return false;

        screen = new Vector2(sx, sy);
        return true;
    }
}
