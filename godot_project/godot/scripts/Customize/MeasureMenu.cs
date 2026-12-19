using System;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 1, "Measurements" (2D layer over the top-down mat view):
///   - a horizontal ruler above the book: drag its red handle to set the WIDTH;
///   - a vertical ruler left of the book: drag its handle to set the HEIGHT;
///   - a protractor dial: drag the needle from SHARP to ROUND corners;
///   - size presets (A6, A5, B5, Pocket) on a set square;
///   - a "Current shape" card, Reset, and the DONE seal ("Save shape").
/// The book itself is the real 3D logbook: every change reshapes it live.
/// The rulers are drawn in 2D but follow the book's screen position, so they
/// line up with it at any window size.
/// </summary>
public partial class MeasureMenu : CustomMenu
{
    private const float RulerGap = 0.012f, RulerThick = 0.026f;   // meters on the mat

    private enum Drag { None, Width, Height, Corner }
    private Drag _drag = Drag.None;
    private Drag _hoverHandle = Drag.None;
    private Button _reset;
    private Button[] _presets;

    public override Vector2 BookTopLeft(LogbookLook look) => new(-0.11f, -0.125f);

    public override void _Ready()
    {
        base._Ready();
        AddChild(CustomizeUi.TitleTape("1", "MEASUREMENTS"));
        AddDone("Save shape");
        _reset = CustomizeUi.Chip("↺  Reset", () =>
        {
            Look.WidthCm = LogbookLook.DefaultW;
            Look.HeightCm = LogbookLook.DefaultH;
            Look.CornerMm = LogbookLook.DefaultCorner;
            Changed();
        });
        AddChild(_reset);

        _presets = new Button[LogbookLook.Presets.Length];
        for (int i = 0; i < _presets.Length; i++)
        {
            var (name, w, h) = LogbookLook.Presets[i];
            _presets[i] = CustomizeUi.Chip(name, () => { Look.WidthCm = w; Look.HeightCm = h; Changed(); });
            _presets[i].ToggleMode = true;
            AddChild(_presets[i]);
        }
    }

    public override void Begin() => Changed();

    /// <summary>Apply the look to the 3D book and refresh the 2D layer.</summary>
    private void Changed()
    {
        Hub.ApplyShape(Look);
        string match = Look.SizeName();
        for (int i = 0; i < _presets.Length; i++)
            _presets[i].SetPressedNoSignal(LogbookLook.Presets[i].Name == match);
        QueueRedraw();
    }

    // ------------------------------------------------------------ layout (screen)
    private Vector2 DialCenter => new(Size.X - 270 * S, 225 * S);
    private float DialRadius => 105 * S;
    private Vector2 SquareCorner => new(Size.X - 390 * S, 330 * S);   // top-left corner of the set square

    protected override void Layout(float s)
    {
        if (Look == null) return;
        _reset.Position = new Vector2(Size.X - 300 * s, Size.Y - 62 * s);
        Vector2 sq = SquareCorner;
        float side = 250 * s;
        // chips along the slanted edge of the set square
        for (int i = 0; i < _presets.Length; i++)
        {
            float t = 0.18f + 0.22f * i;
            Vector2 p = sq + new Vector2(side * (1 - t), side * t);
            _presets[i].Position = p - new Vector2(_presets[i].Size.X / 2 - 30 * s, _presets[i].Size.Y / 2);
            _presets[i].Scale = Vector2.One * s;
        }
        _reset.Scale = Vector2.One * s;

        // hover feedback for the handles
        Vector2 m = GetLocalMousePosition();
        _hoverHandle = _drag != Drag.None ? _drag
            : WidthHandle().Grow(6).HasPoint(m) ? Drag.Width
            : HeightHandle().Grow(6).HasPoint(m) ? Drag.Height
            : InDial(m) ? Drag.Corner : Drag.None;
        MouseDefaultCursorShape = _hoverHandle switch
        {
            Drag.Width => CursorShape.Hsize,
            Drag.Height => CursorShape.Vsize,
            Drag.Corner => CursorShape.PointingHand,
            _ => CursorShape.Arrow,
        };
    }

    // ----------------------------------------------------------------- input
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _drag = mb.Pressed ? _hoverHandle : Drag.None;
            if (_drag != Drag.None) DragTo(mb.Position);
        }
        else if (ev is InputEventMouseMotion mm && _drag != Drag.None)
            DragTo(mm.Position);
    }

    /// <summary>Moves the dragged handle to a screen point (also used by the demo).</summary>
    public void DragTo(Vector2 screen)
    {
        Vector2 p = Hub.ScreenToMat(screen, Hub.BookTop);   // point on the mat, meters
        Vector2 tl = Hub.MenuBookTopLeft;
        switch (_drag)
        {
            case Drag.Width:
                Look.WidthCm = Snap((p.X - tl.X) * 100f, LogbookLook.MinW, LogbookLook.MaxW, 0.1f);
                break;
            case Drag.Height:
                Look.HeightCm = Snap((p.Y - tl.Y) * 100f, LogbookLook.MinH, LogbookLook.MaxH, 0.1f);
                break;
            case Drag.Corner:
                Vector2 d = screen - DialCenter;
                float a = Mathf.Clamp(Mathf.Atan2(-d.Y, d.X), 0f, Mathf.Pi);   // 0 = right, PI = left
                Look.CornerMm = Snap((1f - a / Mathf.Pi) * LogbookLook.MaxCorner, 0f, LogbookLook.MaxCorner, 0.5f);
                break;
        }
        Changed();
    }

    /// <summary>For the demo: start dragging a handle by name ("w", "h", "corner").</summary>
    public void StartDrag(string which) => _drag = which switch { "w" => Drag.Width, "h" => Drag.Height, _ => Drag.Corner };
    public void EndDrag() => _drag = Drag.None;
    /// <summary>Screen point on the dial for a given corner radius (demo helper).</summary>
    public Vector2 DialPoint(float mm)
    {
        float a = (1f - mm / LogbookLook.MaxCorner) * Mathf.Pi;
        return DialCenter + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * DialRadius * 0.8f;
    }

    private static float Snap(float v, float min, float max, float step)
        => Mathf.Clamp(Mathf.Round(v / step) * step, min, max);

    private bool InDial(Vector2 m)
    {
        Vector2 d = m - DialCenter;
        return d.Length() < DialRadius + 10 * S && d.Y < 10 * S;
    }

    // Screen rectangles of the two ruler handles.
    private Rect2 WidthHandle()
    {
        Vector2 tl = Hub.MenuBookTopLeft;
        float x = tl.X + Look.WidthCm / 100f, y = tl.Y - RulerGap - RulerThick / 2;
        Vector2 c = Hub.MatToScreen(new Vector2(x, y), Hub.BookTop);
        float s = S;
        return new Rect2(c - new Vector2(10, 22) * s, new Vector2(20, 44) * s);
    }

    private Rect2 HeightHandle()
    {
        Vector2 tl = Hub.MenuBookTopLeft;
        float x = tl.X - RulerGap - RulerThick / 2, y = tl.Y + Look.HeightCm / 100f;
        Vector2 c = Hub.MatToScreen(new Vector2(x, y), Hub.BookTop);
        float s = S;
        return new Rect2(c - new Vector2(22, 10) * s, new Vector2(44, 20) * s);
    }

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Look == null || Size.Y < 10) return;
        float s = S;
        CustomizeUi.DrawSteps(this, 0, s);
        DrawRulers(s);
        DrawDial(s);
        DrawSetSquare(s);
        DrawShapeCard(s);
    }

    private Vector2 M(float x, float y) => Hub.MatToScreen(new Vector2(x, y), Hub.BookTop);

    private void DrawRulers(float s)
    {
        Vector2 tl = Hub.MenuBookTopLeft;
        Font f = PaperStyle.Jost;
        int fs = (int)(10 * s);

        // --- horizontal (width) ruler, 0..22 cm, above the book
        float y0 = tl.Y - RulerGap - RulerThick, y1 = tl.Y - RulerGap;
        Vector2 a = M(tl.X, y0), b = M(tl.X + 0.22f, y1);
        DrawRuler(new Rect2(a, b - a), true, s);
        for (int cm = 1; cm <= 21; cm++)
        {
            Vector2 p = M(tl.X + cm / 100f, y0);         // numbers along the top edge, ticks along the bottom
            DrawString(f, p + new Vector2(-8 * s, fs + 1 * s), cm.ToString(), HorizontalAlignment.Center, 16 * s, fs, PaperStyle.Ink);
        }
        Marker(M(tl.X + LogbookLook.MinW / 100f, y0), "MIN 9", true, s);
        Marker(M(tl.X + LogbookLook.MaxW / 100f, y0), "MAX 21", true, s);
        Rect2 wh = WidthHandle();
        Vector2 bookTR = M(tl.X + Look.WidthCm / 100f, tl.Y);
        DrawDashedLine(new Vector2(bookTR.X, wh.End.Y), bookTR, new Color(1, 1, 1, 0.6f), 1.5f * s, 6 * s);
        Handle(wh, _hoverHandle == Drag.Width, true, s);
        CustomizeUi.Tag(this, new Vector2(wh.GetCenter().X, wh.Position.Y - 40 * s), $"W {Look.WidthCm:0.0} cm", s);

        // --- vertical (height) ruler, 0..30 cm, left of the book
        float x0 = tl.X - RulerGap - RulerThick, x1 = tl.X - RulerGap;
        a = M(x0, tl.Y); b = M(x1, tl.Y + 0.30f);
        DrawRuler(new Rect2(a, b - a), false, s);
        for (int cm = 1; cm <= 29; cm++)
        {
            Vector2 p = M(x0, tl.Y + cm / 100f);         // numbers along the left edge, ticks along the right
            DrawString(f, p + new Vector2(2 * s, fs * 0.35f), cm.ToString(), HorizontalAlignment.Left, -1, fs, PaperStyle.Ink);
        }
        Marker(M(x0, tl.Y + LogbookLook.MinH / 100f), "MIN 12", false, s);
        Marker(M(x0, tl.Y + LogbookLook.MaxH / 100f), "MAX 29.7", false, s);
        Rect2 hh = HeightHandle();
        Vector2 bookBL = M(tl.X, tl.Y + Look.HeightCm / 100f);
        DrawDashedLine(new Vector2(hh.End.X, bookBL.Y), bookBL, new Color(1, 1, 1, 0.6f), 1.5f * s, 6 * s);
        Handle(hh, _hoverHandle == Drag.Height, false, s);
        CustomizeUi.Tag(this, new Vector2(hh.Position.X - 52 * s, hh.GetCenter().Y), $"H {Look.HeightCm:0.0} cm", s);
    }

    /// <summary>Wooden ruler body with mm / cm ticks.</summary>
    private void DrawRuler(Rect2 r, bool horizontal, float s)
    {
        DrawRect(new Rect2(r.Position + new Vector2(3, 4) * s, r.Size), new Color(0, 0, 0, 0.25f));
        DrawRect(r, new Color("D6B395"));
        DrawRect(r, PaperStyle.Ink, false, 1.5f * s);
        float len = horizontal ? r.Size.X : r.Size.Y;
        float cmPx = len / (horizontal ? 22f : 30f);
        for (int mm = 1; mm < (horizontal ? 220 : 300); mm++)
        {
            float t = mm * cmPx / 10f;
            float tick = (mm % 10 == 0 ? 0.4f : mm % 5 == 0 ? 0.28f : 0.16f) * (horizontal ? r.Size.Y : r.Size.X);
            if (horizontal)
                DrawLine(new Vector2(r.Position.X + t, r.End.Y), new Vector2(r.Position.X + t, r.End.Y - tick), PaperStyle.Ink, 1f);
            else
                DrawLine(new Vector2(r.End.X, r.Position.Y + t), new Vector2(r.End.X - tick, r.Position.Y + t), PaperStyle.Ink, 1f);
        }
    }

    /// <summary>Small red triangle + label marking a limit.</summary>
    private void Marker(Vector2 p, string text, bool horizontal, float s)
    {
        Font f = PaperStyle.Jost;
        int fs = (int)(11 * s);
        Color c = new("F3E9D6");
        if (horizontal)
        {
            DrawColoredPolygon(new[] { p + new Vector2(-5, -12) * s, p + new Vector2(5, -12) * s, p + new Vector2(0, -3) * s }, PaperStyle.Coral);
            DrawString(f, p + new Vector2(-30 * s, -16 * s), text, HorizontalAlignment.Center, 60 * s, fs, c);
        }
        else
        {
            DrawColoredPolygon(new[] { p + new Vector2(-12, -5) * s, p + new Vector2(-12, 5) * s, p + new Vector2(-3, 0) * s }, PaperStyle.Coral);
            DrawString(f, p + new Vector2(-80 * s, 4 * s), text, HorizontalAlignment.Right, 64 * s, fs, c);
        }
    }

    /// <summary>Red slider handle with grip lines.</summary>
    private void Handle(Rect2 r, bool hot, bool vertical, float s)
    {
        var box = PaperStyle.Box(hot ? PaperStyle.Coral : new Color("C65A4A"), 2, 3);
        box.CornerRadiusTopLeft = box.CornerRadiusTopRight = box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = (int)(6 * s);
        DrawStyleBox(box, r);
        Vector2 c = r.GetCenter();
        for (int k = -1; k <= 1; k++)
        {
            if (vertical) DrawLine(c + new Vector2(k * 4, -9) * s, c + new Vector2(k * 4, 9) * s, PaperStyle.Ink, 1.2f * s);
            else DrawLine(c + new Vector2(-9, k * 4) * s, c + new Vector2(9, k * 4) * s, PaperStyle.Ink, 1.2f * s);
        }
    }

    /// <summary>Protractor: 0 (sharp, left) to 20 mm (round, right), with a needle.</summary>
    private void DrawDial(float s)
    {
        Vector2 c = DialCenter;
        float r = DialRadius;
        var fan = new Vector2[34];
        fan[0] = c;
        for (int i = 0; i <= 32; i++)
        {
            float a = Mathf.Pi * i / 32f;
            fan[i + 1] = c + new Vector2(-Mathf.Cos(a), -Mathf.Sin(a)) * r;
        }
        DrawColoredPolygon(Array.ConvertAll(fan, p => p + new Vector2(4, 5) * s), new Color(0, 0, 0, 0.25f));
        DrawColoredPolygon(fan, new Color("3C89A4"));
        DrawPolyline(fan, PaperStyle.Ink, 2f * s, true);
        DrawLine(fan[1], fan[^1], PaperStyle.Ink, 2f * s);
        DrawCircle(c, r * 0.38f, new Color("2F7690"));
        Font f = PaperStyle.Jost;
        for (int mm = 0; mm <= 20; mm++)
        {
            float a = (1f - mm / 20f) * Mathf.Pi;
            Vector2 dir = new(Mathf.Cos(a), -Mathf.Sin(a));
            float tick = mm % 5 == 0 ? 14 : 7;
            DrawLine(c + dir * r, c + dir * (r - tick * s), PaperStyle.Ink, 1.5f * s);
            if (mm % 5 == 0)
                DrawString(f, c + dir * (r - 28 * s) + new Vector2(-10, 5) * s, mm.ToString(), HorizontalAlignment.Center, 20 * s, (int)(13 * s), PaperStyle.Ink);
        }
        float na = (1f - Look.CornerMm / LogbookLook.MaxCorner) * Mathf.Pi;
        Vector2 tip = c + new Vector2(Mathf.Cos(na), -Mathf.Sin(na)) * (r + 4 * s);
        DrawLine(c, tip, PaperStyle.Red, 3f * s, true);
        DrawCircle(tip, (_hoverHandle == Drag.Corner ? 10 : 8) * s, PaperStyle.Coral);
        DrawArc(tip, (_hoverHandle == Drag.Corner ? 10 : 8) * s, 0, Mathf.Tau, 20, PaperStyle.Ink, 1.5f * s, true);
        DrawCircle(c, 7 * s, PaperStyle.Coral);

        // SHARP / ROUND labels with tiny corner icons
        Color chalk = new("F3E9D6");
        Vector2 l = c + new Vector2(-r - 46 * s, 0), rr = c + new Vector2(r + 30 * s, 0);
        DrawPolyline(new[] { l + new Vector2(10, 8) * s, l + new Vector2(10, -16) * s, l + new Vector2(32, -16) * s }, chalk, 2.5f * s);
        DrawArc(rr + new Vector2(16, 8) * s, 22 * s, -Mathf.Pi, -Mathf.Pi / 2, 10, chalk, 2.5f * s, true);
        DrawString(f, l + new Vector2(-8, 30) * s, "SHARP", HorizontalAlignment.Left, -1, (int)(12 * s), chalk);
        DrawString(f, rr + new Vector2(-6, 30) * s, "ROUND", HorizontalAlignment.Left, -1, (int)(12 * s), chalk);
        CustomizeUi.Tag(this, c + new Vector2(0, 30 * s), $"Corner radius · {Look.CornerMm:0.#} mm", s);
    }

    private void DrawSetSquare(float s)
    {
        Vector2 sq = SquareCorner;
        float side = 250 * s;
        var tri = new[] { sq, sq + new Vector2(side, 0), sq + new Vector2(0, side) };
        DrawColoredPolygon(Array.ConvertAll(tri, p => p + new Vector2(4, 5) * s), new Color(0, 0, 0, 0.25f));
        DrawColoredPolygon(tri, new Color(0.61f, 0.64f, 0.45f, 0.75f));
        DrawPolyline(new[] { tri[0], tri[1], tri[2], tri[0] }, PaperStyle.Ink, 2f * s, true);
        var hole = new[] { sq + new Vector2(40, 40) * s, sq + new Vector2(side * 0.55f, 40 * s), sq + new Vector2(40 * s, side * 0.55f) };
        DrawColoredPolygon(hole, new Color("3A5849"));
        DrawPolyline(new[] { hole[0], hole[1], hole[2], hole[0] }, PaperStyle.Ink, 1.5f * s, true);
        for (int i = 1; i < 25; i++)
            DrawLine(sq + new Vector2(i * 10 * s, 0), sq + new Vector2(i * 10 * s, (i % 5 == 0 ? 9 : 5) * s), PaperStyle.Ink, 1f);
        DrawString(PaperStyle.Jost, sq + new Vector2(0, -10 * s), "SIZE PRESETS", HorizontalAlignment.Left, -1, (int)(14 * s), new Color("F3E9D6"));
    }

    /// <summary>Graph-paper card bottom-left with the current numbers.</summary>
    private void DrawShapeCard(float s)
    {
        var r = new Rect2(new Vector2(36, Size.Y - 170) * new Vector2(s, 1) + new Vector2(0, 0), new Vector2(240, 124) * s);
        r.Position = new Vector2(28 * s, Size.Y - 160 * s);
        DrawSetTransform(r.GetCenter(), -0.03f, Vector2.One);
        var box = new Rect2(-r.Size / 2, r.Size);
        DrawRect(new Rect2(box.Position + new Vector2(4, 5) * s, box.Size), new Color(0, 0, 0, 0.3f));
        DrawRect(box, new Color("FBF6EC"));
        for (float x = box.Position.X + 12 * s; x < box.End.X; x += 12 * s) DrawLine(new Vector2(x, box.Position.Y), new Vector2(x, box.End.Y), new Color(0.5f, 0.7f, 0.75f, 0.25f), 1);
        for (float y = box.Position.Y + 12 * s; y < box.End.Y; y += 12 * s) DrawLine(new Vector2(box.Position.X, y), new Vector2(box.End.X, y), new Color(0.5f, 0.7f, 0.75f, 0.25f), 1);
        DrawRect(box, PaperStyle.Ink, false, 1.5f * s);
        var serif = new FontVariation
        {
            BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"),
            VariationTransform = new Transform2D(1, 0, 0.22f, 1, 0, 0),
        };
        Vector2 p = box.Position + new Vector2(16, 32) * s;
        DrawString(serif, p, "Current shape", HorizontalAlignment.Left, -1, (int)(22 * s), PaperStyle.Red);
        string name = Look.SizeName();
        string corners = Look.CornerMm < 0.25f ? "sharp" : $"{Look.CornerMm:0.#} mm round";
        DrawString(PaperStyle.Jost, p + new Vector2(0, 32 * s), $"{Look.WidthCm:0.0} × {Look.HeightCm:0.0} cm{(name != "" ? $" ({name})" : "")}", HorizontalAlignment.Left, -1, (int)(17 * s), PaperStyle.Ink);
        DrawString(PaperStyle.Jost, p + new Vector2(0, 58 * s), $"Corners: {corners}", HorizontalAlignment.Left, -1, (int)(17 * s), PaperStyle.Ink);
        DrawString(PaperStyle.Jost, p + new Vector2(0, 80 * s), "Log pages keep their size for now", HorizontalAlignment.Left, -1, (int)(11 * s), PaperStyle.Coral);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
