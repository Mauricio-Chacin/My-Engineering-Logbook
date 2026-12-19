using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// 2D layer drawn over the top-down mat view of <see cref="CustomizeHub"/>:
///   - rough sketch loops around each tool (they "boil" and turn coral on hover),
///   - numbered badges 1..4 and the hover label card,
///   - dashed flow arrows 1 -> 2 -> 3 -> 4 with hand-written "then" / "last",
///   - the CUSTOMIZE washi-tape title and the "Back to desk" button.
/// Everything is drawn in _Draw() from the tools' screen rectangles, so it
/// follows the 3D models at any window size.
/// </summary>
public partial class HubOverlay : Control
{
    public event Action BackPressed;
    public event Action<int> ToolClicked;

    private static readonly Color Chalk = new(0.96f, 0.92f, 0.83f);   // light sketch lines
    private static readonly Font Hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
    private static readonly FontVariation Serif = new()
    {
        BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"),
        VariationTransform = new Transform2D(1, 0, 0.22f, 1, 0, 0),   // fake italic slant
        VariationEmbolden = 0.5f,
    };

    private readonly CustomizeHub _hub;
    private readonly float[][] _phases;   // random wobble phases per tool (fixed seed = stable shape)
    private int _hover = -1, _forced = -1;
    private float _time;
    private string _noteText = "";
    private float _noteUntil = -1f;

    public HubOverlay() { }   // Godot needs an empty constructor; not used

    public HubOverlay(CustomizeHub hub)
    {
        _hub = hub;
        var rng = new RandomNumberGenerator { Seed = 7 };
        _phases = new float[4][];
        for (int i = 0; i < 4; i++)
        {
            _phases[i] = new float[12];
            for (int k = 0; k < 12; k++) _phases[i][k] = rng.RandfRange(0, Mathf.Tau);
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);   // fill the whole window
        MouseFilter = MouseFilterEnum.Stop;

        // Title: "CUSTOMIZE" on a strip of washi tape, top center.
        var tape = new WashiTape { Name = "Title", Size = new Vector2(380, 58) };
        tape.SetAnchorsPreset(LayoutPreset.CenterTop);
        tape.Position = new Vector2(-190, 14);
        AddChild(tape);
        var title = new Label
        {
            Text = "CUSTOMIZE",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Size = tape.Size,
        };
        title.AddThemeFontOverride("font", new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 7, VariationEmbolden = 0.6f });
        title.AddThemeFontSizeOverride("font_size", 28);
        title.AddThemeColorOverride("font_color", new Color("F3E9D6"));
        tape.AddChild(title);

        // "Back to desk" chip, bottom center.
        var back = new Button { Text = "◀  Back to desk", Name = "Back" };
        PaperStyle.Chip(back);
        back.SetAnchorsPreset(LayoutPreset.CenterBottom);
        back.Size = new Vector2(220, 46);
        back.Position = new Vector2(-110, -66);
        back.Pressed += () => BackPressed?.Invoke();
        AddChild(back);

    }

    public void Show(CanvasLayer layer)
    {
        layer.Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.35f);
    }

    public void HideNow(CanvasLayer layer)
    {
        _hover = _forced = -1;
        layer.Visible = false;
    }

    /// <summary>Shows a short message above the Back button for 2 seconds.</summary>
    public void Note(string text)
    {
        _noteText = text;
        _noteUntil = _time + 2f;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += (float)delta;

        // Which tool is under the mouse? (inside its hover ellipse)
        Vector2 mouse = GetLocalMousePosition();
        int hover = -1;
        for (int i = 0; i < _hub.Tools.Length; i++)
        {
            Rect2 r = _hub.ScreenRect(_hub.Tools[i]);
            Vector2 d = (mouse - r.GetCenter()) / (r.Size / 2f);
            if (d.LengthSquared() <= 1f) hover = i;
        }
        _hover = _forced >= 0 ? _forced : hover;
        MouseDefaultCursorShape = hover >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && _hover >= 0)
            ToolClicked?.Invoke(_hover);
    }

    /// <summary>For the demo / tests: pretend the mouse is over tool i.</summary>
    public void ForceHover(int i) => _forced = i;

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10) return;                     // not laid out yet
        var tools = _hub.Tools;
        var rects = new Rect2[tools.Length];
        for (int i = 0; i < tools.Length; i++) rects[i] = _hub.ScreenRect(tools[i]);
        float s = Size.Y / 720f;                     // UI scale: 1 at 720 p

        DrawArrows(rects, _hub.BookScreenRect(), s);
        for (int i = 0; i < tools.Length; i++)
        {
            bool on = i == _hover;
            DrawLoops(rects[i], _phases[i], on, s);
            DrawHatch(rects[i], s);
            DrawBadge(BadgePos(rects[i], i, s), i + 1, s, filled: false);
        }

        // "start here" next to badge 1.
        Vector2 b1 = BadgePos(rects[0], 0, s);
        DrawString(Hand, b1 + new Vector2(18, -24) * s, "start here", HorizontalAlignment.Left, -1, (int)(18 * s), Chalk);
        DrawPolyline(new[] { b1 + new Vector2(30, -20) * s, b1 + new Vector2(14, -2) * s }, Chalk, 1.6f * s, true);
        DrawPolyline(new[] { b1 + new Vector2(14, -10) * s, b1 + new Vector2(14, -2) * s, b1 + new Vector2(22, -4) * s }, Chalk, 1.6f * s, true);

        if (_hover >= 0) DrawLabel(rects[_hover], _hover, s);

        // Short note card above the Back button.
        if (_time < _noteUntil)
        {
            int fs = (int)(18 * s);
            float w = PaperStyle.Jost.GetStringSize(_noteText, HorizontalAlignment.Left, -1, fs).X + 32 * s;
            var box = new Rect2(Size.X / 2 - w / 2, Size.Y - 120 * s, w, 36 * s);
            DrawStyleBox(PaperStyle.Box(PaperStyle.Paper), box);
            DrawString(PaperStyle.Jost, box.Position + new Vector2(16 * s, 24 * s), _noteText, HorizontalAlignment.Left, -1, fs, PaperStyle.Ink);
        }
    }

    /// <summary>Three wobbly, overshooting ellipses: the "courtroom sketch" loop.</summary>
    private void DrawLoops(Rect2 r, float[] ph, bool on, float s)
    {
        Vector2 c = r.GetCenter(), rad = r.Size / 2f;
        // Hovered loops redraw with new wobble ~8 times a second ("boiling" lines).
        float boil = on ? Mathf.Floor(_time * 8f) * 0.9f : 0f;
        Color col = on ? PaperStyle.Coral : new Color(Chalk, 0.55f);
        float width = (on ? 3.0f : 1.6f) * s;
        for (int loop = 0; loop < 3; loop++)
        {
            var pts = new List<Vector2>();
            float start = ph[loop] + boil * (loop + 1) * 0.37f;
            float span = Mathf.Tau + 0.35f + 0.1f * loop;          // a bit more than a full turn
            const int n = 56;
            for (int k = 0; k <= n; k++)
            {
                float a = start + span * k / n;
                // radius wobble: two slow sine waves, different for every loop
                float wob = 1f + 0.045f * Mathf.Sin(a * 2f + ph[3 + loop] + boil)
                               + 0.03f * Mathf.Sin(a * 3f + ph[6 + loop]);
                float grow = 1f + 0.05f * loop + 0.03f * k / n;   // spiral out slightly
                pts.Add(c + new Vector2(Mathf.Cos(a) * rad.X, Mathf.Sin(a) * rad.Y) * wob * grow);
            }
            DrawPolyline(pts.ToArray(), col, width * (loop == 0 ? 1f : 0.75f), true);
        }
    }

    /// <summary>Little "////" hatch marks outside a loop (sketch decoration).</summary>
    private void DrawHatch(Rect2 r, float s)
    {
        Vector2 p = new Vector2(r.End.X, r.Position.Y) + new Vector2(-18, -4) * s;
        for (int k = 0; k < 4; k++)
            DrawLine(p + new Vector2(k * 6, 10) * s, p + new Vector2(k * 6 + 8, 0) * s, new Color(Chalk, 0.45f), 1.4f * s, true);
    }

    private static Vector2 BadgePos(Rect2 r, int i, float s)
    {
        // badges sit outside the outer corner of each loop (left side for 1/3, right for 2/4)
        bool left = i % 2 == 0;
        return new Vector2(left ? r.Position.X + 6 * s : r.End.X - 6 * s, r.Position.Y + 8 * s);
    }

    private void DrawBadge(Vector2 c, int number, float s, bool filled)
    {
        float rad = 15f * s;
        if (filled) DrawCircle(c, rad, PaperStyle.Red);
        DrawArc(c, rad, 0, Mathf.Tau, 28, filled ? PaperStyle.Ink : Chalk, 2f * s, true);
        int fs = (int)(18 * s);
        DrawString(Serif, c + new Vector2(-rad, fs * 0.36f), number.ToString(), HorizontalAlignment.Center, 2 * rad, fs,
                   filled ? new Color("F3E9D6") : Chalk);
    }

    /// <summary>Paper label card under (top row) or over (bottom row) the hovered tool.</summary>
    private void DrawLabel(Rect2 r, int i, float s)
    {
        string text = _hub.Tools[i].Label;
        int fs = (int)(22 * s);
        float textW = Serif.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X;
        var size = new Vector2(textW + 70 * s, 44 * s);
        bool top = i < 2;
        var pos = new Vector2(r.GetCenter().X - size.X / 2, top ? r.End.Y + 6 * s : r.Position.Y - size.Y - 6 * s);
        pos.X = Mathf.Clamp(pos.X, 8, Size.X - size.X - 8);
        // keep it on screen vertically too
        pos.Y = Mathf.Clamp(pos.Y, 8, Size.Y - size.Y - 8);
        DrawSetTransform(pos + size / 2, -0.012f, Vector2.One);  // a tiny tilt, like a stuck-on label
        var box = new Rect2(-size / 2, size);
        DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 2, 3), box);
        DrawBadge(box.Position + new Vector2(24 * s, size.Y / 2), i + 1, s * 0.85f, filled: true);
        DrawString(Serif, box.Position + new Vector2(46 * s, size.Y / 2 + fs * 0.34f), text, HorizontalAlignment.Left, -1, fs, PaperStyle.Ink);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>Dashed flow arrows: 1 -> 2 over the top ("then"), 2 -> 3 behind
    /// the book (the dashes hide where the book is), 3 -> 4 along the bottom ("last").</summary>
    private void DrawArrows(Rect2[] r, Rect2 book, float s)
    {
        Rect2 hide = book.Grow(10 * s);
        Color col = new(Chalk, 0.85f);

        // 1 -> 2 : arc over the top
        Vector2 a = new(r[0].End.X + 6 * s, r[0].GetCenter().Y - r[0].Size.Y * 0.15f);
        Vector2 b = new(r[1].Position.X - 6 * s, r[1].GetCenter().Y - r[1].Size.Y * 0.15f);
        Vector2 ctl = new((a.X + b.X) / 2, Mathf.Min(a.Y, b.Y) - 70 * s);
        DashedCurve(a, ctl, b, col, s, hide);
        DrawString(Hand, Bezier(a, ctl, b, 0.5f) + new Vector2(-20, -14) * s, "then", HorizontalAlignment.Left, -1, (int)(18 * s), Chalk);

        // 2 -> 3 : diagonal, behind the book
        a = new Vector2(r[1].Position.X + 8 * s, r[1].End.Y - 4 * s);
        b = new Vector2(r[2].End.X - 8 * s, r[2].Position.Y + 4 * s);
        ctl = (a + b) / 2 + new Vector2(0, -20 * s);
        DashedCurve(a, ctl, b, col, s, hide);

        // 3 -> 4 : arc along the bottom
        a = new Vector2(r[2].End.X + 6 * s, r[2].GetCenter().Y + r[2].Size.Y * 0.3f);
        b = new Vector2(r[3].Position.X - 6 * s, r[3].GetCenter().Y + r[3].Size.Y * 0.3f);
        ctl = new Vector2((a.X + b.X) / 2, Mathf.Max(a.Y, b.Y) + 60 * s);
        DashedCurve(a, ctl, b, col, s, hide);
        DrawString(Hand, Bezier(a, ctl, b, 0.5f) + new Vector2(-16, -12) * s, "last", HorizontalAlignment.Left, -1, (int)(18 * s), Chalk);
    }

    private static Vector2 Bezier(Vector2 a, Vector2 c, Vector2 b, float t)
        => a.Lerp(c, t).Lerp(c.Lerp(b, t), t);

    /// <summary>Quadratic curve drawn as dashes, with an arrow head at the end.
    /// Dashes inside <paramref name="hide"/> are skipped.</summary>
    private void DashedCurve(Vector2 a, Vector2 c, Vector2 b, Color col, float s, Rect2 hide)
    {
        const int n = 60;
        for (int k = 0; k < n; k += 2)          // every other segment = dashes
        {
            Vector2 p = Bezier(a, c, b, (float)k / n), q = Bezier(a, c, b, (float)(k + 1) / n);
            if (hide.HasPoint(p) || hide.HasPoint(q)) continue;
            DrawLine(p, q, col, 2f * s, true);
        }
        Vector2 dir = (b - Bezier(a, c, b, 0.95f)).Normalized();
        Vector2 side = new(-dir.Y, dir.X);
        DrawPolyline(new[] { b - dir * 12 * s + side * 7 * s, b, b - dir * 12 * s - side * 7 * s }, col, 2.2f * s, true);
    }
}
