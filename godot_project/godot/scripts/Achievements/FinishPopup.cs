using System;
using Godot;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// "Finish this logbook?" — the confirm step after the padlock DONE button on
/// the bookshelf. It says what locking means (still readable, never writable,
/// next: write its story and pin it) and has [Esc] keep logging and
/// LOCK &amp; CONTINUE. Full window: it dims the shelf behind it.
/// </summary>
public partial class FinishPopup : Control
{
    public event Action<ShelfBook> Confirmed;

    private ShelfBook _book;
    private bool _hoverLock, _hoverCancel;
    private static readonly Rect2 Card = new(960 - 390, 170, 780, 600);
    private static Rect2 LockButton => new(Card.End.X - 370, Card.End.Y - 116, 322, 74);
    private static Rect2 CancelButton => new(Card.Position.X + 40, Card.End.Y - 100, 240, 50);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    private float S => Mathf.Min(Size.X / 1920f, Size.Y / 1080f);
    private Vector2 Off => (Size - new Vector2(1920, 1080) * S) / 2;
    private Vector2 Design(Vector2 p) => (p - Off) / S;

    public void Open(ShelfBook b)
    {
        _book = b;
        Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.18f);
        QueueRedraw();
    }

    public void Close() => Visible = false;

    /// <summary>LOCK &amp; CONTINUE (also used by the demo).</summary>
    public void Confirm()
    {
        if (!Visible) return;
        Visible = false;
        Confirmed?.Invoke(_book);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 d = Design(GetLocalMousePosition());
        bool l = LockButton.HasPoint(d), c = CancelButton.HasPoint(d);
        if (l != _hoverLock || c != _hoverCancel) { _hoverLock = l; _hoverCancel = c; QueueRedraw(); }
        MouseDefaultCursorShape = l || c ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        Vector2 d = Design(mb.Position);
        if (LockButton.HasPoint(d)) Confirm();
        else if (CancelButton.HasPoint(d) || !Card.HasPoint(d)) Close();
    }

    public override void _Draw()
    {
        if (_book == null) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(AchArt.Ink, 0.62f));
        DrawSetTransformMatrix(new Transform2D(0, Vector2.One * S, 0, Off));
        Rect2 r = Card;
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X;
        AchArt.Card(this, r, AchArt.Snow, 30, 4, new Vector2(12, 14), 0.4f);
        AchArt.Padlock(this, new Vector2(x + 110, y + 110), 1.15f);
        this.Write(PaperStyle.Abril, new Vector2(x + 210, y + 92), "Finish this logbook?", HorizontalAlignment.Left, -1, 44, AchArt.Ink, scale: S);
        this.Write(AchArt.JostBold, new Vector2(x + 212, y + 132), _book.Name, HorizontalAlignment.Left, w - 250, 24, AchArt.Teal, scale: S);
        DrawLine(new Vector2(x + 44, y + 188), new Vector2(x + w - 44, y + 188), AchArt.Red, 2);

        (string kind, string text)[] rows =
        {
            ("ok", "You can still open it and read every page."),
            ("no", "No new entries or pages, ever. This can't be undone."),
            ("pin", "Next: write its story and pin it to your board."),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            float ry = y + 250 + i * 70, cx = x + 70;
            Vector2 c = new(cx, ry - 8);
            if (rows[i].kind == "ok")
            {
                DrawCircle(c, 20, AchArt.Fern);
                DrawArc(c, 20, 0, Mathf.Tau, 24, AchArt.Ink, 2.5f, true);
                DrawPolyline(new[] { c + new Vector2(-9, 0), c + new Vector2(-3, 7), c + new Vector2(9, -7) }, AchArt.Snow, 4, true);
            }
            else if (rows[i].kind == "no")
            {
                DrawCircle(c, 20, AchArt.Red);
                DrawArc(c, 20, 0, Mathf.Tau, 24, AchArt.Ink, 2.5f, true);
                DrawLine(c + new Vector2(-8, -8), c + new Vector2(8, 8), AchArt.Snow, 4, true);
                DrawLine(c + new Vector2(8, -8), c + new Vector2(-8, 8), AchArt.Snow, 4, true);
            }
            else AchArt.Pushpin(this, c, 1.2f);
            bool no = rows[i].kind == "no";
            this.Write(no ? AchArt.JostBold : PaperStyle.Jost, new Vector2(x + 110, ry), rows[i].text, HorizontalAlignment.Left, w - 140, 25, no ? AchArt.Red : AchArt.Ink, scale: S);
        }

        // [Esc] keep logging
        Rect2 cb = CancelButton;
        var cap = PaperStyle.Box(PaperStyle.Paper, 2, 2);
        DrawStyleBox(cap, new Rect2(cb.Position + new Vector2(0, 10), new Vector2(52, 30)));
        this.Write(PaperStyle.Jost, cb.Position + new Vector2(0, 31), Shortcuts.Label("back"), HorizontalAlignment.Center, 52, 15, AchArt.Ink, scale: S);
        this.Write(AchArt.JostSpaced, cb.Position + new Vector2(64, 32), "keep logging", HorizontalAlignment.Left, -1, 18, _hoverCancel ? AchArt.Ink : AchArt.Brown, scale: S);

        // LOCK & CONTINUE (brass)
        Rect2 lb = LockButton;
        var sh = new StyleBoxFlat { BgColor = AchArt.Ink };
        sh.SetCornerRadiusAll(14);
        DrawStyleBox(sh, new Rect2(lb.Position + new Vector2(4, 8), lb.Size));
        AchArt.BrassBox(this, lb, 14, 3);
        if (_hoverLock) DrawRect(lb.Grow(-4), new Color(1, 1, 1, 0.15f));
        this.Write(AchArt.JostSpaced, lb.Position + new Vector2(0, 47), "LOCK & CONTINUE", HorizontalAlignment.Center, lb.Size.X, 23, AchArt.Ink, scale: S);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
