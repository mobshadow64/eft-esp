using System.Numerics;
using TarkovEsp.Game;
using TarkovEsp.Render;

namespace TarkovEsp.Esp;

public static class Features
{
    public static void Draw(
        Snapshot  snap,
        Painter   painter,
        int       screenW,
        int       screenH,
        AppConfig cfg)
    {
        if (snap.Entities.Count == 0)    return;
        if (snap.ViewMatrix.Count != 16) return;
        if (snap.ProjMatrix.Count != 16) return;

        var view = (float[])snap.ViewMatrix;
        var proj = (float[])snap.ProjMatrix;

        foreach (var ent in snap.Entities)
        {
            if (ent.Self && !cfg.Features.Self) continue;

            if (!W2S.Project(ent.Pos, view, proj, screenW, screenH, out var bottomScreen))
                continue;

            // v1 uses a fixed player-height estimate. A distance-scaled world
            // offset makes boxes collapse at long range.
            var topWorld = ent.Pos + new Vector3(0, 1.8f, 0);
            if (!W2S.Project(topWorld, view, proj, screenW, screenH, out var topScreen))
                continue;

            float boxW = MathF.Abs(bottomScreen.X - topScreen.X) + 20f;
            var tl = new Vector2(topScreen.X    - boxW * 0.5f, topScreen.Y);
            var br = new Vector2(bottomScreen.X + boxW * 0.5f, bottomScreen.Y);

            if (cfg.Features.Box)
                painter.DrawCornerBox(tl, br);

            if (cfg.Features.Name && !string.IsNullOrEmpty(ent.Name))
                painter.DrawText(ent.Name, topScreen, above: true);

            if (cfg.Features.Distance)
                painter.DrawText($"{ent.Distance:F1}m", bottomScreen, above: false);
        }
    }
}
