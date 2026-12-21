using System;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// Drawing helpers shared by the achievements parts (board, pin flow, shelf
/// lock button): push pins, staples, the brass padlock "DONE" button, paper
/// sheets and polaroids. Everything is drawn with plain 2D calls in the
/// caller's coordinates (set a transform first to move / turn / scale it).
/// Colors are the project palette (same names as the mockups).
/// </summary>
public static class AchArt
{
    public static readonly Color Ink = new("29282A"), Red = new("A93A38"), Gold = new("E2B65A"),
        Snow = new("F5EAD4"), White = new("FFFDF8"), Teal = new("2F7690"), Coral = new("CE6B59"),
        Paper = new("E8D9C0"), Taupe = new("A68577"), Fern = new("3A5849"), Pale = new("7FB1BD"),
        Pink = new("D97688"), Sand = new("D6B395"), Wall = new("AF5343"), Wood = new("8B5A3C"),
        WoodDark = new("6B3F2C"), Brown = new("7A6A58"), Cork = new("C99B6E"), Steel = new("C9CDD2"),
        BrassLight = new("F0CB72"), BrassDark = new("B98A35"), DeepTeal = new("225A6E");

    public static Font Hand => _hand ??= GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
    public static Font Fraunces => _fraunces ??= GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf");
    public static Font FrauncesItalic => _frauncesI ??= new FontVariation
    {
        BaseFont = Fraunces, VariationTransform = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero),
    };
    public static Font JostItalic => _jostItalic ??= new FontVariation
    {
        BaseFont = PaperStyle.Jost, VariationTransform = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero),
    };
    private static Font _jostItalic;
    public static Font JostBold => _jostBold ??= new FontVariation { BaseFont = PaperStyle.Jost, VariationEmbolden = 0.6f };
    public static Font JostSpaced => _jostSpaced ??= new FontVariation { BaseFont = PaperStyle.Jost, VariationEmbolden = 0.6f, SpacingGlyph = 4 };
    private static Font _hand, _fraunces, _frauncesI, _jostBold, _jostSpaced;

    /// <summary>A round push pin (red by default), with its shadow, at p.</summary>
    public static void Pushpin(CanvasItem c, Vector2 p, float sc = 1f, Color? color = null)
    {
        Color col = color ?? Red;
        DrawEllipse(c, p + new Vector2(5, 9) * sc, new Vector2(13, 7) * sc, new Color(Ink, 0.35f));
        c.DrawCircle(p, 14 * sc, col);
        c.DrawArc(p, 14 * sc, 0, Mathf.Tau, 24, Ink, 2.6f * sc, true);
        c.DrawCircle(p, 7 * sc, new Color(0, 0, 0, 0.15f));
        c.DrawCircle(p + new Vector2(-4, -5) * sc, 4 * sc, new Color(1, 1, 1, 0.55f));
    }

    /// <summary>A metal staple, centered on p.</summary>
    public static void Staple(CanvasItem c, Vector2 p, float w = 60f)
    {
        c.DrawRect(new Rect2(p.X - w / 2 + 3, p.Y - 3, w, 8), new Color(Ink, 0.3f));
        var box = new StyleBoxFlat { BgColor = Steel, BorderColor = Ink };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(3);
        c.DrawStyleBox(box, new Rect2(p.X - w / 2, p.Y - 6, w, 8));
        c.DrawRect(new Rect2(p.X - w / 2 + 4, p.Y - 5, w - 8, 2), new Color(1, 1, 1, 0.8f));
    }

    public static void DrawEllipse(CanvasItem c, Vector2 center, Vector2 radius, Color col)
    {
        var pts = new Vector2[20];
        for (int i = 0; i < pts.Length; i++)
            pts[i] = center + new Vector2(Mathf.Cos(Mathf.Tau * i / pts.Length) * radius.X, Mathf.Sin(Mathf.Tau * i / pts.Length) * radius.Y);
        c.DrawColoredPolygon(pts, col);
    }

    /// <summary>Rounded box with an ink border and an offset shadow.</summary>
    public static void Card(CanvasItem c, Rect2 r, Color bg, float radius, float border = 3f, Vector2? shadow = null, float shadowAlpha = 0.35f)
    {
        Vector2 sh = shadow ?? new Vector2(8, 10);
        var s = new StyleBoxFlat { BgColor = new Color(Ink, shadowAlpha) };
        s.SetCornerRadiusAll((int)radius);
        c.DrawStyleBox(s, new Rect2(r.Position + sh, r.Size));
        var b = new StyleBoxFlat { BgColor = bg, BorderColor = Ink, AntiAliasing = true };
        b.SetBorderWidthAll((int)Mathf.Max(1, border));
        b.SetCornerRadiusAll((int)radius);
        c.DrawStyleBox(b, r);
    }

    /// <summary>The finish-a-logbook button: a brass padlock with a teal
    /// "DONE" ribbon (the entry DONE is a round red wax seal: easy to tell apart).
    /// Center = middle of the lock body; about 130 x 120 at sc = 1.</summary>
    public static void Padlock(CanvasItem c, Vector2 center, float sc = 1f, bool hover = false, bool ribbon = true)
    {
        Vector2 P(float x, float y) => center + new Vector2(x, y) * sc;
        if (hover) c.DrawCircle(P(0, 6), 70 * sc, new Color(Gold, 0.35f));
        // shackle
        var arc = new System.Collections.Generic.List<Vector2> { P(-26, -8), P(-26, -30) };
        for (int i = 0; i <= 12; i++) arc.Add(P(-26 * Mathf.Cos(Mathf.Pi * i / 12f), -30 - 26 * Mathf.Sin(Mathf.Pi * i / 12f)));
        arc.Add(P(26, -8));
        c.DrawPolyline(arc.ToArray(), Ink, 16 * sc, true);
        c.DrawPolyline(arc.ToArray(), Steel, 9 * sc, true);
        // body
        var shadow = new StyleBoxFlat { BgColor = new Color(Ink, 0.4f) };
        shadow.SetCornerRadiusAll((int)(12 * sc));
        c.DrawStyleBox(shadow, new Rect2(P(-36, -6), new Vector2(80, 64) * sc));
        BrassBox(c, new Rect2(P(-42, -12), new Vector2(84, 66) * sc), 12 * sc, 3.5f * sc);
        c.DrawCircle(P(0, 12), 7 * sc, Ink);
        c.DrawColoredPolygon(new[] { P(-3, 14), P(-5, 30), P(5, 30), P(3, 14) }, Ink);
        foreach (var (x, y) in new[] { (-34f, -4f), (34f, -4f), (-34f, 46f), (34f, 46f) })
            c.DrawCircle(P(x, y), 2.6f * sc, new Color(Ink, 0.6f));
        if (!ribbon) return;
        // teal ribbon with DONE across the body
        c.DrawColoredPolygon(new[] { P(-66, 24), P(-52, 26), P(-52, 50), P(-66, 52), P(-58, 38) }, DeepTeal);
        c.DrawColoredPolygon(new[] { P(66, 24), P(52, 26), P(52, 50), P(66, 52), P(58, 38) }, DeepTeal);
        c.DrawPolyline(new[] { P(-66, 24), P(-52, 26), P(-52, 50), P(-66, 52), P(-58, 38), P(-66, 24) }, Ink, 2.5f * sc, true);
        c.DrawPolyline(new[] { P(66, 24), P(52, 26), P(52, 50), P(66, 52), P(58, 38), P(66, 24) }, Ink, 2.5f * sc, true);
        var band = new StyleBoxFlat { BgColor = Teal, BorderColor = Ink };
        band.SetBorderWidthAll((int)Mathf.Max(1, 2.8f * sc));
        band.SetCornerRadiusAll((int)(3 * sc));
        c.DrawStyleBox(band, new Rect2(P(-54, 22), new Vector2(108, 30) * sc));
        c.DrawString(JostSpaced, P(-54, 44), "DONE", HorizontalAlignment.Center, 108 * sc, (int)(19 * sc), Snow);
    }

    /// <summary>A brass plate: gold with a light top and a dark bottom.</summary>
    public static void BrassBox(CanvasItem c, Rect2 r, float radius, float border)
    {
        var b = new StyleBoxFlat { BgColor = Gold, BorderColor = Ink, AntiAliasing = true };
        b.SetBorderWidthAll((int)Mathf.Max(1, border));
        b.SetCornerRadiusAll((int)radius);
        c.DrawStyleBox(b, r);
        float inset = Mathf.Max(border, radius * 0.5f);
        c.DrawRect(new Rect2(r.Position + new Vector2(inset, border), new Vector2(r.Size.X - 2 * inset, r.Size.Y * 0.18f)), new Color(BrassLight, 0.8f));
        c.DrawRect(new Rect2(r.Position + new Vector2(inset, r.Size.Y * 0.78f), new Vector2(r.Size.X - 2 * inset, r.Size.Y * 0.22f - border)), new Color(BrassDark, 0.55f));
    }

    /// <summary>A sheet of logbook paper (lined, pink margin) with a shadow.
    /// If story is given, the drawn story page is used for the paper.</summary>
    public static void Sheet(CanvasItem c, Rect2 r, Texture2D story = null, float border = 2f)
    {
        c.DrawRect(new Rect2(r.Position + new Vector2(r.Size.X * 0.025f, r.Size.X * 0.03f), r.Size), new Color(Ink, 0.3f));
        if (story != null) c.DrawTextureRect(story, r, false);
        else
        {
            c.DrawRect(r, White);
            float gap = r.Size.Y / 32f;
            for (float y = r.Position.Y + gap * 3; y < r.End.Y - gap; y += gap)
                c.DrawLine(new Vector2(r.Position.X, y), new Vector2(r.End.X, y), new Color("B9CDD3"), Mathf.Max(1, gap * 0.06f));
            c.DrawLine(new Vector2(r.Position.X + r.Size.X * 0.11f, r.Position.Y), new Vector2(r.Position.X + r.Size.X * 0.11f, r.End.Y), Pink, Mathf.Max(1, r.Size.X * 0.004f));
        }
        c.DrawRect(r, Ink, false, Mathf.Max(1, border));
    }

    /// <summary>Size of a polaroid of width w: margin, photo side, total height.</summary>
    public static (float m, float side, float h) PolaroidSize(float w)
    {
        float m = w * 0.065f, side = w - 2 * m;
        return (m, side, m + side + w * 0.27f);
    }

    /// <summary>A polaroid with its top-left corner at pos. photo = null draws
    /// the empty grey photo area. The title is written on the white base.</summary>
    public static void Polaroid(CanvasItem c, Vector2 pos, float w, Texture2D photo, string title, float titleSize = 0, bool placeholder = false)
    {
        var (m, side, h) = PolaroidSize(w);
        c.DrawRect(new Rect2(pos + new Vector2(w * 0.03f, w * 0.04f), new Vector2(w, h)), new Color(Ink, 0.32f));
        c.DrawRect(new Rect2(pos, new Vector2(w, h)), White);
        c.DrawRect(new Rect2(pos, new Vector2(w, h)), Ink, false, Mathf.Max(1.5f, w * 0.006f));
        var ph = new Rect2(pos + new Vector2(m, m), new Vector2(side, side));
        if (photo != null) c.DrawTextureRect(photo, ph, false);
        else c.DrawRect(ph, new Color("DCCFB7"));
        c.DrawRect(ph, new Color(Ink, 0.5f), false, Mathf.Max(1, w * 0.004f));
        float ts = titleSize > 0 ? titleSize : w * 0.1f;
        float ty = pos.Y + m + side + w * 0.17f;
        if (!string.IsNullOrEmpty(title))
            DrawFitted(c, Hand, title, new Vector2(pos.X + m, ty), side, ts, Ink);
        else if (placeholder)
            c.DrawString(Hand, new Vector2(pos.X, ty), "Write the project's title…", HorizontalAlignment.Center, w, (int)(ts * 0.8f), new Color("B5A58E"));
    }

    /// <summary>Centered text that shrinks to fit the width.</summary>
    public static void DrawFitted(CanvasItem c, Font f, string text, Vector2 leftBaseline, float width, float size, Color col)
    {
        float tw = f.GetStringSize(text, HorizontalAlignment.Left, -1, (int)size).X;
        if (tw > width) size *= width / tw;
        c.DrawString(f, leftBaseline, text, HorizontalAlignment.Center, width, Math.Max(6, (int)size), col);
    }

    /// <summary>Scribbled handwriting lines (for papers too small to read).</summary>
    public static void Scribble(CanvasItem c, Vector2 p, float w, int n, float gap, int seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        for (int i = 0; i < n; i++)
        {
            float ww = w * (i == n - 1 ? 0.55f : 0.85f + rng.Randf() * 0.15f);
            var pts = new Vector2[11];
            for (int k = 0; k <= 10; k++) pts[k] = p + new Vector2(ww * k / 10f, i * gap + rng.RandfRange(-2.2f, 2.2f));
            c.DrawPolyline(pts, new Color("555566", 0.75f), 2, true);
        }
    }

    /// <summary>A small cork texture (tiles): sand-brown with light and dark specks.</summary>
    public static Texture2D CorkTexture()
    {
        if (_cork != null) return _cork;
        var img = Image.CreateEmpty(180, 180, false, Image.Format.Rgb8);
        img.Fill(Cork);
        var rng = new RandomNumberGenerator { Seed = 41 };
        for (int i = 0; i < 260; i++)
        {
            int cx = rng.RandiRange(0, 179), cy = rng.RandiRange(0, 179);
            float r = 0.8f + rng.Randf() * 1.8f;
            Color col = (rng.Randf() < 0.5f ? new Color("A0795A") : new Color("E6C9A8")).Lerp(Cork, 0.5f - rng.Randf() * 0.4f);
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    if (x * x + y * y <= r * r)
                        img.SetPixel((cx + x + 180) % 180, (cy + y + 180) % 180, col);
        }
        img.GenerateMipmaps();
        return _cork = ImageTexture.CreateFromImage(img);
    }
    private static Texture2D _cork;
}
