using System;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// Small paper hints for turning the chair:
///   at the desk:        [D] bookshelf ›   (right edge)
///   facing the shelf:   ‹ [A] desk        (left edge)
/// and, on a first launch (no logbooks yet), a sticky note telling the user
/// to turn to the bookshelf and add one. The hints can be clicked too.
/// </summary>
public partial class DeskHints : Control
{
    public enum Mode { None, Desk, Shelf }
    public Mode Showing = Mode.None;
    public bool FirstLaunch;
    public event Action TurnRight, TurnLeft;

    private static readonly Font Hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private float S => Mathf.Min(Size.X / 1920f, Size.Y / 1080f);
    private Rect2 Chip => Showing == Mode.Desk
        ? new Rect2(new Vector2(Size.X - 260 * S, Size.Y * 0.47f), new Vector2(230, 64) * S)
        : new Rect2(new Vector2(30 * S, Size.Y * 0.47f), new Vector2(200, 64) * S);

    public override bool _HasPoint(Vector2 p) => Showing != Mode.None && Chip.HasPoint(p);

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (Showing == Mode.Desk) TurnRight?.Invoke();
            else if (Showing == Mode.Shelf) TurnLeft?.Invoke();
            AcceptEvent();
        }
    }

    public void Show(Mode m)
    {
        Showing = m;
        MouseFilter = m == Mode.None ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        Modulate = new Color(1, 1, 1, 0);
        if (m != Mode.None) CreateTween().TweenProperty(this, "modulate:a", 1f, 0.3f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Showing == Mode.None) return;
        float s = S;
        Rect2 r = Chip;
        var box = PaperStyle.Box(PaperStyle.Paper, 2, 4);
        box.SetCornerRadiusAll((int)(8 * s));
        DrawStyleBox(box, r);
        bool desk = Showing == Mode.Desk;
        string label = desk ? "bookshelf" : "desk";
        // key cap
        Rect2 key = new(r.Position + new Vector2(desk ? r.Size.X - 64 * s : 52 * s, 12 * s), new Vector2(40, 40) * s);
        var cap = PaperStyle.Box(new Color("FFFDF8"), 2, 2);
        cap.SetCornerRadiusAll((int)(6 * s));
        DrawStyleBox(cap, key);
        DrawString(PaperStyle.Jost, key.Position + new Vector2(0, 29 * s), desk ? "D" : "A", HorizontalAlignment.Center, key.Size.X, (int)(22 * s), PaperStyle.Ink);
        float tx = desk ? r.Position.X + 18 * s : key.End.X + 14 * s;
        DrawString(PaperStyle.Jost, new Vector2(tx, r.Position.Y + 41 * s), label, HorizontalAlignment.Left, -1, (int)(22 * s), PaperStyle.Ink);
        // arrow outside the chip, pointing where the chair turns
        float ay = r.GetCenter().Y;
        if (desk)
        {
            Vector2 a = new(r.End.X + 6 * s, ay);
            DrawPolyline(new[] { a + new Vector2(0, -8) * s, a + new Vector2(10, 0) * s, a + new Vector2(0, 8) * s }, CustomizeUi.Chalk, 3 * s, true);
        }
        else
        {
            Vector2 a = new(r.Position.X + 26 * s, ay);
            DrawPolyline(new[] { a + new Vector2(0, -8) * s, a + new Vector2(-10, 0) * s, a + new Vector2(0, 8) * s }, PaperStyle.Ink, 3 * s, true);
        }

        // first launch: a sticky note under the hint
        if (desk && FirstLaunch)
        {
            var note = new Rect2(new Vector2(Size.X - 470 * s, Size.Y * 0.58f), new Vector2(420, 150) * s);
            DrawSetTransform(note.GetCenter(), -0.06f, Vector2.One);
            Rect2 local = new(-note.Size / 2, note.Size);
            DrawRect(new Rect2(local.Position + new Vector2(6, 8) * s, local.Size), new Color(0, 0, 0, 0.3f));
            DrawRect(local, new Color("F3E27A"));
            DrawRect(new Rect2(local.Position + new Vector2(local.Size.X * 0.35f, -14 * s), new Vector2(local.Size.X * 0.3f, 28 * s)), new Color("7FB1BD", 0.75f));
            DrawString(Hand, local.Position + new Vector2(0, 58 * s), "No logbooks yet!", HorizontalAlignment.Center, local.Size.X, (int)(30 * s), PaperStyle.Ink);
            DrawString(PaperStyle.Jost, local.Position + new Vector2(0, 98 * s), "Press D to turn your chair", HorizontalAlignment.Center, local.Size.X, (int)(20 * s), PaperStyle.Ink);
            DrawString(PaperStyle.Jost, local.Position + new Vector2(0, 124 * s), "to the bookshelf and add one.", HorizontalAlignment.Center, local.Size.X, (int)(20 * s), PaperStyle.Ink);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }
}
