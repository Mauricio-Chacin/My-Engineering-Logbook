using System;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// Draws the round rubber "DONE" stamp: double ring, "LOGBOOK ENTRY" and the
/// entry number around the edge, a big DONE with a check mark, the date, and
/// little gaps in the ink like a real rubber stamp. Used by the stamp
/// animation and by the page itself (the stamp stays on the last page).
/// </summary>
public static class StampArt
{
    public static readonly Color Ink = new("B8332F");
    private static readonly Color Paper = new("FBF6EA");

    /// <summary>Center c, radius r, rotation rot (radians). "seed" keeps the ink gaps the same every time.</summary>
    public static void Draw(CanvasItem ci, Vector2 c, float r, float rot, int entryId, DateTime date, float alpha = 1f, int seed = 7)
    {
        Color ink = Ink with { A = 0.92f * alpha };
        Font title = PaperStyle.Abril, small = PaperStyle.Jost;
        var outer = new Transform2D(rot, c);
        ci.DrawSetTransformMatrix(outer);

        // Scalloped outer edge + rings.
        var pts = new Vector2[72];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = i * Mathf.Tau / pts.Length, rr = r * (i % 2 == 0 ? 1f : 0.965f);
            pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        ci.DrawPolyline(Close(pts), ink, r * 0.035f, true);
        ci.DrawArc(Vector2.Zero, r * 0.86f, 0, Mathf.Tau, 64, ink, r * 0.05f, true);
        ci.DrawArc(Vector2.Zero, r * 0.60f, 0, Mathf.Tau, 64, ink, r * 0.025f, true);

        // Text around the ring: top and bottom.
        ArcText(ci, outer, small, "LOGBOOK  ENTRY", r * 0.73f, -Mathf.Pi / 2, (int)(r * 0.15f), ink, top: true);
        ArcText(ci, outer, small, $"No. {entryId:000}  *  COMPLETE", r * 0.73f, Mathf.Pi / 2, (int)(r * 0.13f), ink, top: false);
        ci.DrawSetTransformMatrix(outer);

        // Center: DONE, a check mark and the date.
        int big = (int)(r * 0.36f);
        Vector2 s = title.GetStringSize("DONE", HorizontalAlignment.Left, -1, big);
        ci.DrawString(title, new Vector2(-s.X / 2, r * 0.08f), "DONE", HorizontalAlignment.Left, -1, big, ink);
        ci.DrawPolyline(new[] { new Vector2(-r * 0.16f, -r * 0.33f), new Vector2(-r * 0.04f, -r * 0.22f), new Vector2(r * 0.2f, -r * 0.47f) },
                        ink, r * 0.06f, true);
        string d = date.ToString("MMM d yyyy").ToUpper();
        int ds = (int)(r * 0.12f);
        Vector2 dsz = small.GetStringSize(d, HorizontalAlignment.Left, -1, ds);
        ci.DrawString(small, new Vector2(-dsz.X / 2, r * 0.32f), d, HorizontalAlignment.Left, -1, ds, ink);

        // Rubber-stamp texture: small paper-colored gaps in the ink.
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 7919 + entryId) };
        for (int i = 0; i < 70; i++)
        {
            float a = rng.Randf() * Mathf.Tau, rr = Mathf.Sqrt(rng.Randf()) * r;
            ci.DrawCircle(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr, r * rng.RandfRange(0.006f, 0.022f), Paper with { A = 0.85f * alpha });
        }
        ci.DrawSetTransform(Vector2.Zero, 0);
    }

    /// <summary>Writes text along a circle, centered on angle "at".</summary>
    private static void ArcText(CanvasItem ci, Transform2D outer, Font f, string text, float radius, float at, int size, Color ink, bool top)
    {
        float total = 0;
        foreach (char ch in text) total += f.GetCharSize(ch, size).X;
        float span = total / radius;                       // radians the text covers
        float a = top ? at - span / 2 : at + span / 2;
        foreach (char ch in text)
        {
            float w = f.GetCharSize(ch, size).X / radius;
            float mid = top ? a + w / 2 : a - w / 2;
            Vector2 p = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * radius;
            // Letters stand up on the top arc and hang upright on the bottom arc.
            float rot = top ? mid + Mathf.Pi / 2 : mid - Mathf.Pi / 2;
            var xf = new Transform2D(rot, p);
            ci.DrawSetTransformMatrix(outer * xf);
            ci.DrawChar(f, new Vector2(-f.GetCharSize(ch, size).X / 2, top ? size * 0.35f : size * 0.35f), ch.ToString(), size, ink);
            a = top ? a + w : a - w;
        }
    }

    private static Vector2[] Close(Vector2[] p)
    {
        var r = new Vector2[p.Length + 1];
        p.CopyTo(r, 0);
        r[^1] = p[0];
        return r;
    }
}
