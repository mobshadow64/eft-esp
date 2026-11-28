using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace TarkovEsp.Render;

/// <summary>
/// Drawing helpers. All colours are premultiplied alpha.
/// Text is rendered via D2D DrawText with a simple built-in system font fallback.
/// </summary>
public sealed class Painter : IDisposable
{
    private readonly ID2D1DeviceContext _ctx;
    private readonly AppConfig          _cfg;
    private readonly IDWriteFactory     _writeFactory;

    private ID2D1SolidColorBrush _boxBrush;
    private ID2D1SolidColorBrush _textBrush;
    private IDWriteTextFormat    _textFormat;

    private const float StrokeWidth = 1.5f;
    private const float CornerFrac  = 0.25f;

    public Painter(ID2D1DeviceContext ctx, AppConfig cfg)
    {
        _ctx = ctx;
        _cfg = cfg;
        _writeFactory = DWrite.DWriteCreateFactory<IDWriteFactory>(Vortice.DirectWrite.FactoryType.Shared);
        _textFormat = _writeFactory.CreateTextFormat(
            "Segoe UI", null,
            FontWeight.Normal, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal,
            14f, "en-us");

        _boxBrush  = ctx.CreateSolidColorBrush(ParseColor(cfg.Colors.Box));
        _textBrush = ctx.CreateSolidColorBrush(ParseColor(cfg.Colors.Text));
    }

    // ── public draw calls ─────────────────────────────────────────────────────

    public void DrawCornerBox(Vector2 tl, Vector2 br)
    {
        float w  = br.X - tl.X;
        float h  = br.Y - tl.Y;
        float cw = w * CornerFrac;
        float ch = h * CornerFrac;

        // top-left
        Line(tl.X,       tl.Y,       tl.X + cw,  tl.Y);
        Line(tl.X,       tl.Y,       tl.X,        tl.Y + ch);
        // top-right
        Line(br.X,       tl.Y,       br.X - cw,  tl.Y);
        Line(br.X,       tl.Y,       br.X,        tl.Y + ch);
        // bottom-left
        Line(tl.X,       br.Y,       tl.X + cw,  br.Y);
        Line(tl.X,       br.Y,       tl.X,        br.Y - ch);
        // bottom-right
        Line(br.X,       br.Y,       br.X - cw,  br.Y);
        Line(br.X,       br.Y,       br.X,        br.Y - ch);
    }

    public void DrawText(string text, Vector2 pos, bool above)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        const float width = 320f;
        const float height = 22f;
        var left = pos.X - width * 0.5f;
        var top = above ? pos.Y - height : pos.Y;
        var rect = new Rect(left, top, left + width, top + height);
        _ctx.DrawText(text, _textFormat, rect, _textBrush);
    }

    public void Reinitialize()
    {
        _boxBrush.Dispose();
        _textBrush.Dispose();
        _boxBrush  = _ctx.CreateSolidColorBrush(ParseColor(_cfg.Colors.Box));
        _textBrush = _ctx.CreateSolidColorBrush(ParseColor(_cfg.Colors.Text));
    }

    public void Dispose()
    {
        _boxBrush.Dispose();
        _textBrush.Dispose();
        _textFormat.Dispose();
        _writeFactory.Dispose();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private void Line(float x0, float y0, float x1, float y1)
        => _ctx.DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), _boxBrush, StrokeWidth);

    private static Color4 ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        uint v = Convert.ToUInt32(hex, 16);
        float r = ((v >> 16) & 0xFF) / 255f;
        float g = ((v >> 8)  & 0xFF) / 255f;
        float b = (v         & 0xFF) / 255f;
        return new Color4(r, g, b, 1f);
    }
}
