using System;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// Small paper hints for turning the chair around the room with A / D:
///   ‹ [A] cork board        (left edge)        bookshelf [D] ›   (right edge)
/// Each spot shows where A and D lead (desk → bookshelf → back door → cork
/// board → desk). On a first launch (no logbooks yet) a sticky note at the desk
/// tells the user to turn to the bookshelf and add one. The chips can be clicked.
/// </summary>
public partial class DeskHints : Control
{
    public string Left, Right;        // what A / D turn to (null = hidden)
    public bool AtDesk;
    public bool FirstLaunch;
    public event Action TurnRight, TurnLeft;

    private static readonly Font Hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private float S => Mathf.Min(Size.X / 1920f, Size.Y / 1080f);
    private bool Showing => Left != null || Right != null;

    private Rect2 ChipFor(string label, bool right)
    {
        float s = S;
        float w = 90 + CapWidth(right) + WordWidth(label ?? "");
        return right
            ? new Rect2(new Vector2(Size.X - (w + 30) * s, Size.Y * 0.47f), new Vector2(w, 64) * s)
            : new Rect2(new Vector2(30 * s, Size.Y * 0.47f), new Vector2(w, 64) * s);
    }
    /// <summary>Width of the key: wider for a long name like "Ctrl+D".</summary>
    private float CapWidth(bool right) => Mathf.Max(40, WordWidth(Shortcuts.Label(right ? "right" : "left")) + 20);
    /// <summary>Width of a word on a chip, with the letter size picked in Settings.</summary>
    private float WordWidth(string word)
        => PaperStyle.Jost.GetStringSize(word, HorizontalAlignment.Left, -1, Letters.Size(this, Mathf.Max(1, (int)(22 * S)))).X / Mathf.Max(0.01f, S);
    private Rect2 RightChip => ChipFor(Right, true);
    private Rect2 LeftChip => ChipFor(Left, false);

    public override bool _HasPoint(Vector2 p) => (Right != null && RightChip.HasPoint(p)) || (Left != null && LeftChip.HasPoint(p));

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            if (Right != null && RightChip.HasPoint(mb.Position)) TurnRight?.Invoke();
            else if (Left != null && LeftChip.HasPoint(mb.Position)) TurnLeft?.Invoke();
            AcceptEvent();
        }
    }

    /// <summary>Shows the two chips (left = A, right = D). Nulls hide them.</summary>
    public void Show(string left, string right, bool atDesk = false)
    {
        Left = left;
        Right = right;
        AtDesk = atDesk;
        MouseFilter = Showing ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        Modulate = new Color(1, 1, 1, 0);
        if (Showing) CreateTween().TweenProperty(this, "modulate:a", 1f, 0.3f);
        QueueRedraw();
    }

    public void HideAll() => Show(null, null);

    public override void _Draw()
    {
        if (!Showing) return;
        float s = S;
        if (Right != null) DrawChip(RightChip, Right, Shortcuts.Label("right"), true, s);
        if (Left != null) DrawChip(LeftChip, Left, Shortcuts.Label("left"), false, s);

        // first launch: a sticky note under the bookshelf hint
        if (AtDesk && FirstLaunch)
        {
            var note = new Rect2(new Vector2(Size.X - 470 * s, Size.Y * 0.58f), new Vector2(420, 150) * s);
            DrawSetTransform(note.GetCenter(), -0.06f, Vector2.One);
            Rect2 local = new(-note.Size / 2, note.Size);
            DrawRect(new Rect2(local.Position + new Vector2(6, 8) * s, local.Size), new Color(0, 0, 0, 0.3f));
            DrawRect(local, new Color("F3E27A"));
            DrawRect(new Rect2(local.Position + new Vector2(local.Size.X * 0.35f, -14 * s), new Vector2(local.Size.X * 0.3f, 28 * s)), new Color("7FB1BD", 0.75f));
            this.Write(Hand, local.Position + new Vector2(0, 58 * s), "No logbooks yet!", HorizontalAlignment.Center, local.Size.X, (int)(30 * s), PaperStyle.Ink);
            this.Write(PaperStyle.Jost, local.Position + new Vector2(0, 98 * s), Shortcuts.KeysOf("right").Count > 0 ? $"Press {Shortcuts.Label("right")} to turn your chair" : "Click here to turn your chair", HorizontalAlignment.Center, local.Size.X, (int)(20 * s), PaperStyle.Ink);
            this.Write(PaperStyle.Jost, local.Position + new Vector2(0, 124 * s), "to the bookshelf and add one.", HorizontalAlignment.Center, local.Size.X, (int)(20 * s), PaperStyle.Ink);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }

    private void DrawChip(Rect2 r, string label, string key, bool right, float s)
    {
        var box = PaperStyle.Box(PaperStyle.Paper, 2, 4);
        box.SetCornerRadiusAll((int)(8 * s));
        DrawStyleBox(box, r);
        // key cap
        float wide = CapWidth(right) * s;
        Rect2 cap = new(r.Position + new Vector2(right ? r.Size.X - 24 * s - wide : 52 * s, 12 * s), new Vector2(wide, 40 * s));
        var capBox = PaperStyle.Box(new Color("FFFDF8"), 2, 2);
        capBox.SetCornerRadiusAll((int)(6 * s));
        DrawStyleBox(capBox, cap);
        this.Write(PaperStyle.Jost, cap.Position + new Vector2(0, 29 * s), key, HorizontalAlignment.Center, cap.Size.X, (int)(22 * s), PaperStyle.Ink);
        float tx = right ? r.Position.X + 18 * s : cap.End.X + 14 * s;
        this.Write(PaperStyle.Jost, new Vector2(tx, r.Position.Y + 41 * s), label, HorizontalAlignment.Left, -1, (int)(22 * s), PaperStyle.Ink);
        // arrow pointing where the chair turns
        float ay = r.GetCenter().Y;
        if (right)
        {
            Vector2 a = new(r.End.X + 6 * s, ay);
            DrawPolyline(new[] { a + new Vector2(0, -8) * s, a + new Vector2(10, 0) * s, a + new Vector2(0, 8) * s }, CustomizeUi.Chalk, 3 * s, true);
        }
        else
        {
            Vector2 a = new(r.Position.X + 26 * s, ay);
            DrawPolyline(new[] { a + new Vector2(0, -8) * s, a + new Vector2(-10, 0) * s, a + new Vector2(0, 8) * s }, PaperStyle.Ink, 3 * s, true);
        }
    }
}
