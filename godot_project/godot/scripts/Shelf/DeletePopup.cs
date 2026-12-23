using System;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// "Delete this logbook?" — the confirm step after the trash can on the
/// bookshelf: the logbook's name, one line on what is lost, [Esc] keep it and
/// DELETE. Full window: it dims the shelf behind it.
/// </summary>
public partial class DeletePopup : Control
{
    public event Action<ShelfBook> Confirmed;

    private static readonly Vector2 CardSize = new(720, 350);
    private static readonly Rect2 DeleteButton = new(CardSize.X - 290, CardSize.Y - 108, 246, 68);
    private static readonly Rect2 KeepButton = new(36, CardSize.Y - 100, 210, 54);

    private ShelfBook _book;
    private bool _hoverDelete, _hoverKeep;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    /// <summary>Card scale: in a narrow window (split screen) it takes more of the width.</summary>
    private float S => Mathf.Min(Size.X / 1200f, Size.Y / 1080f);
    private Vector2 Origin => new((Size.X - CardSize.X * S) / 2, Size.Y * 0.4f - CardSize.Y * S / 2);
    private Vector2 Design(Vector2 p) => (p - Origin) / S;

    public void Open(ShelfBook b)
    {
        _book = b;
        Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.18f);
        QueueRedraw();
    }

    public void Close() => Visible = false;

    /// <summary>DELETE (also used by the developer screenshots).</summary>
    public void Confirm()
    {
        if (!Visible) return;
        Close();
        Confirmed?.Invoke(_book);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 d = Design(GetLocalMousePosition());
        bool del = DeleteButton.HasPoint(d), keep = KeepButton.HasPoint(d);
        if (del != _hoverDelete || keep != _hoverKeep) { _hoverDelete = del; _hoverKeep = keep; QueueRedraw(); }
        MouseDefaultCursorShape = del || keep ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        Vector2 d = Design(mb.Position);
        if (DeleteButton.HasPoint(d)) Confirm();
        else if (KeepButton.HasPoint(d) || !new Rect2(Vector2.Zero, CardSize).HasPoint(d)) Close();
    }

    public override void _Draw()
    {
        if (_book == null) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(AchArt.Ink, 0.62f));
        DrawSetTransform(Origin, 0, Vector2.One * S);
        AchArt.Card(this, new Rect2(Vector2.Zero, CardSize), AchArt.Snow, 26, 4, new Vector2(10, 12), 0.4f);

        TrashCan(this, new Vector2(92, 98), 1.5f, AchArt.Red);
        float x = 166, w = CardSize.X - x - 40;
        this.Write(PaperStyle.Abril, new Vector2(x, 88), "Delete this logbook?", HorizontalAlignment.Left, -1, 42, AchArt.Ink, scale: S);
        this.Write(AchArt.JostBold, new Vector2(x + 2, 132), _book.Name, HorizontalAlignment.Left, w, 26, AchArt.Teal, scale: S);
        string loss = _book.Pinned ? "Its pages and its pin on your board go with it." : "All of its pages go with it.";
        this.Write(PaperStyle.Jost, new Vector2(x + 2, 180), loss, HorizontalAlignment.Left, w, 24, AchArt.Ink, scale: S);

        // [Esc] keep it
        DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 2, 2), new Rect2(KeepButton.Position + new Vector2(8, 9), new Vector2(58, 36)));
        this.Write(PaperStyle.Jost, KeepButton.Position + new Vector2(8, 34), Shortcuts.Label("back"), HorizontalAlignment.Center, 58, 19, AchArt.Ink, scale: S);
        this.Write(AchArt.JostSpaced, KeepButton.Position + new Vector2(80, 35), "keep it", HorizontalAlignment.Left, -1, 21, _hoverKeep ? AchArt.Ink : AchArt.Brown, scale: S);

        // DELETE
        AchArt.Card(this, DeleteButton, _hoverDelete ? AchArt.Coral : AchArt.Red, 14, 3, new Vector2(4, 7), 1f);
        this.Write(AchArt.JostSpaced, DeleteButton.Position + new Vector2(0, 44), "DELETE", HorizontalAlignment.Center, DeleteButton.Size.X, 25, AchArt.Snow, scale: S);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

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
