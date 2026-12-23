using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// The strip of washi tape the toolbar sits on: a teal band with light
/// diagonal stripes, dashed stitching and torn (zig-zag) ends.
/// </summary>
public partial class WashiTape : Control
{
    private static readonly Color Tape = new("2F7690");
    private static readonly Color Stripe = new(1, 1, 1, 0.09f);
    private static readonly Color Stitch = new(0.96f, 0.92f, 0.83f, 0.55f);

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        float w = Size.X, h = Size.Y, tooth = 12f;
        var outline = new System.Collections.Generic.List<Vector2>();
        // left torn edge (top to bottom), then right torn edge (bottom to top)
        for (float y = 0; y <= h; y += tooth) outline.Add(new Vector2(((int)(y / tooth) % 2) * 10f, y));
        for (float y = h; y >= 0; y -= tooth) outline.Add(new Vector2(w - ((int)(y / tooth) % 2) * 10f, y));

        // shadow, then tape
        var shadow = outline.ConvertAll(p => p + new Vector2(5, 6)).ToArray();
        DrawColoredPolygon(shadow, new Color(0.16f, 0.16f, 0.16f, 0.25f));
        DrawColoredPolygon(outline.ToArray(), new Color(Tape, 0.94f));

        for (float x = -h; x < w; x += 26)
        {
            float a = Mathf.Max(x, 6), b = Mathf.Min(x + h, w - 6);      // inside the tape: nothing past the torn ends
            if (b > a) DrawLine(new Vector2(a, h - (a - x)), new Vector2(b, h - (b - x)), Stripe, 9f);
        }
        DrawDashedLine(new Vector2(16, 7), new Vector2(w - 16, 7), Stitch, 2f, 10f);
        DrawDashedLine(new Vector2(16, h - 7), new Vector2(w - 16, h - 7), Stitch, 2f, 10f);
    }
}
