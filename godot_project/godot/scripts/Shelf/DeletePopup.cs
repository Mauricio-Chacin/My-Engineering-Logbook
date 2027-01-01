using System;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>"Delete this logbook?": the confirm step after the trash can on the bookshelf.</summary>
public partial class DeletePopup : ConfirmCard
{
    public event Action<ShelfBook> Confirmed;

    public void Open(ShelfBook b) => Ask("Delete this logbook?", b.Name,
        new[] { b.Pinned ? "Its pages and its pin on your board go with it." : "All of its pages go with it." },
        "keep it", "DELETE", (c, at, scale) => TrashCan(c, at, 1.5f * scale, AchArt.Red), () => Confirmed?.Invoke(b));

    /// <summary>A small trash can centered on c (about 40 x 46 at sc = 1).</summary>
    public static void TrashCan(CanvasItem ci, Vector2 c, float sc, Color fill)
    {
        Vector2 P(float x, float y) => c + new Vector2(x, y) * sc;
        Color ink = AchArt.Ink;
        float line = 2.6f * sc;
        // handle, lid
        ci.DrawPolyline(new[] { P(-7, -17), P(-6, -23), P(6, -23), P(7, -17) }, ink, line, true);
        Vector2[] lid = { P(-20, -17), P(20, -17), P(20, -11), P(-20, -11), P(-20, -17) };
        ci.DrawColoredPolygon(lid[..4], fill);
        ci.DrawPolyline(lid, ink, line, true);
        // can with three ribs
        Vector2[] can = { P(-16, -11), P(16, -11), P(13, 22), P(-13, 22), P(-16, -11) };
        ci.DrawColoredPolygon(can[..4], fill);
        ci.DrawPolyline(can, ink, line, true);
        foreach (float x in new[] { -6.5f, 0f, 6.5f })
            ci.DrawLine(P(x, -4), P(x * 0.85f, 15), ink, line * 0.8f, true);
    }
}
