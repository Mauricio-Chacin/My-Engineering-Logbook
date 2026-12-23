using System;
using Godot;
using MyEngineeringLogbook.Logbook.Pages;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 1, "Measurements" (everything on the cutting mat):
///   - a horizontal ruler above the book: drag its red handle to set the WIDTH;
///   - a vertical ruler left of the book: drag its handle to set the HEIGHT;
///   - a protractor: drag the needle from SHARP to ROUND front corners
///     (the two corners on the spine always stay square);
///   - size presets (A6, A5, B5, Pocket) on a set square;
///   - a "Page area" card: how many lines a page holds, how long they are,
///     and how the Log screen will show the pages.
/// The book itself is the real 3D logbook: every change reshapes it live.
/// </summary>
public partial class MeasureMenu : CustomMenu
{
    protected override string Number => "1";
    protected override string Title => "MEASUREMENTS";
    protected override int Step => 0;

    private const float RulerGap = 0.012f, RulerThick = 0.026f;   // meters on the mat

    private enum Drag { None, Width, Height, Corner }
    private Drag _drag = Drag.None;
    private Drag _hoverHandle = Drag.None;
    private Button[] _presets;

    public override Vector2 BookTopLeft(LogbookLook look) => new(-0.23f, -0.112f);   // far left: even the biggest book keeps clear of the protractor

    /// <summary>Narrow window: frame the biggest possible book plus the two rulers,
    /// so dragging the size never runs off the screen.</summary>
    public override Rect2 FocusRect(LogbookLook look)
    {
        Vector2 tl = BookTopLeft(look);
        return new Rect2(tl - new Vector2(0.12f, 0.05f), new Vector2(LogbookLook.MaxW / 100f + 0.165f, LogbookLook.MaxH / 100f + 0.07f));
    }   // low enough that the width ruler clears the title

    public override void _Ready()
    {
        base._Ready();
        // narrow window: protractor, presets and the Page area card slide in from the right
        _drawer = AddDrawer(+1, "SIZE & CORNERS", () =>
        {
            Vector2 d = DialAt, q = SquareAt, c = CardAt;
            var r = new Rect2(d - new Vector2(DialRadius + 70 * S, DialRadius + 30 * S), new Vector2(2 * DialRadius + 140 * S, DialRadius + 90 * S));
            r = r.Merge(new Rect2(q - new Vector2(0, 24 * S), new Vector2(SquareSide + 70 * S, SquareSide + 30 * S)));
            return r.Merge(new Rect2(c, new Vector2(205, 250) * S));
        });
        _presets = new Button[LogbookLook.Presets.Length];
        for (int i = 0; i < _presets.Length; i++)
        {
            var (name, w, h) = LogbookLook.Presets[i];
            _presets[i] = CustomizeUi.Chip(name, () => { Hub.Checkpoint(); Look.WidthCm = w; Look.HeightCm = h; Changed(); });
            _presets[i].ToggleMode = true;
            AddChild(_presets[i]);
        }
    }

    public override void Begin() => Changed();
    public override void Restored() => Changed();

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
    private int _drawer = -1;
    // where the parts sit when shown. Narrow windows stack them in one slim
    // column on the right (protractor, presets, card), so the drawer leaves
    // as much room as possible for the book beside it.
    private Vector2 DialAt => Narrow ? M(0.80f, 0.245f) : M(0.74f, 0.27f);
    private Vector2 SquareAt => Narrow ? M(0.69f, 0.31f) : M(0.62f, 0.5f);
    private Vector2 CardAt => Narrow ? M(0.74f, 0.55f) : M(0.8f, 0.47f);
    private Vector2 DialCenter => DialAt + Shift(_drawer);
    private float DialRadius => 92 * S;
    private Vector2 SquareCorner => SquareAt + Shift(_drawer);   // top-left corner of the set square
    private float SquareSide => 200 * S;

    protected override void Layout(float s)
    {
        if (Look == null) return;
        Vector2 sq = SquareCorner;
        for (int i = 0; i < _presets.Length; i++)
        {
            float t = 0.2f + 0.22f * i;               // chips along the slanted edge
            Vector2 p = sq + new Vector2(SquareSide * (1 - t), SquareSide * t);
            _presets[i].Scale = Vector2.One * s;
            _presets[i].Position = p - new Vector2(_presets[i].Size.X / 2 - 26, _presets[i].Size.Y / 2) * s;
        }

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
            if (_drag != Drag.None)
            {
                Hub.Checkpoint();            // one undo step per drag
                DragTo(mb.Position);
            }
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
    public void StartDrag(string which)
    {
        Hub.Checkpoint();
        _drag = which switch { "w" => Drag.Width, "h" => Drag.Height, _ => Drag.Corner };
    }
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
        DrawCommon(s);
        DrawRulers(s);
        DrawDial(s);
        DrawSetSquare(s);
        DrawPageCard(s);
    }

    private Vector2 MP(float x, float y) => Hub.MatToScreen(new Vector2(x, y), Hub.BookTop);

    private void DrawRulers(float s)
    {
        Vector2 tl = Hub.MenuBookTopLeft;
        Font f = PaperStyle.Jost;
        int fs = (int)(10 * s);

        // --- horizontal (width) ruler, 0..22 cm, above the book
        float y0 = tl.Y - RulerGap - RulerThick, y1 = tl.Y - RulerGap;
        Vector2 a = MP(tl.X, y0), b = MP(tl.X + 0.22f, y1);
        DrawRuler(new Rect2(a, b - a), true, s);
        for (int cm = 1; cm <= 21; cm++)
        {
            Vector2 p = MP(tl.X + cm / 100f, y0);         // numbers along the top edge, ticks along the bottom
            this.Write(f, p + new Vector2(-8 * s, fs + 1 * s), cm.ToString(), HorizontalAlignment.Center, 16 * s, fs, PaperStyle.Ink);
        }
        Marker(MP(tl.X + LogbookLook.MinW / 100f, y0), "MIN 9", true, s);
        Marker(MP(tl.X + LogbookLook.MaxW / 100f, y0), "MAX 21", true, s);
        Rect2 wh = WidthHandle();
        Vector2 bookTR = MP(tl.X + Look.WidthCm / 100f, tl.Y);
        DrawDashedLine(new Vector2(bookTR.X, wh.End.Y), bookTR, new Color(1, 1, 1, 0.6f), 1.5f * s, 6 * s);
        Handle(wh, _hoverHandle == Drag.Width, true, s);
        CustomizeUi.Tag(this, new Vector2(MP(tl.X + 0.22f, 0).X + 56 * s, wh.GetCenter().Y), $"W {Look.WidthCm:0.0} cm", s);

        // --- vertical (height) ruler, 0..30 cm, left of the book
        float x0 = tl.X - RulerGap - RulerThick, x1 = tl.X - RulerGap;
        a = MP(x0, tl.Y); b = MP(x1, tl.Y + 0.30f);
        DrawRuler(new Rect2(a, b - a), false, s);
        for (int cm = 1; cm <= 29; cm++)
        {
            Vector2 p = MP(x0, tl.Y + cm / 100f);         // numbers along the left edge, ticks along the right
            this.Write(f, p + new Vector2(2 * s, fs * 0.35f), cm.ToString(), HorizontalAlignment.Left, -1, fs, PaperStyle.Ink);
        }
        Marker(MP(x0, tl.Y + LogbookLook.MinH / 100f), "MIN 12", false, s);
        Marker(MP(x0, tl.Y + LogbookLook.MaxH / 100f), "MAX 29.7", false, s);
        Rect2 hh = HeightHandle();
        Vector2 bookBL = MP(tl.X, tl.Y + Look.HeightCm / 100f);
        DrawDashedLine(new Vector2(hh.End.X, bookBL.Y), bookBL, new Color(1, 1, 1, 0.6f), 1.5f * s, 6 * s);
        Handle(hh, _hoverHandle == Drag.Height, false, s);
        CustomizeUi.Tag(this, new Vector2(hh.Position.X - 52 * s, hh.GetCenter().Y), $"H {Look.HeightCm:0.0} cm", s);

        // which corners the dial changes
        var hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
        Vector2 fc = MP(tl.X + Look.WidthCm / 100f, tl.Y);
        this.Write(hand, fc + new Vector2(10, 22) * s, "front corners", HorizontalAlignment.Left, -1, (int)(12 * s), CustomizeUi.Chalk);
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
        Color c = CustomizeUi.Chalk;
        if (horizontal)
        {
            DrawColoredPolygon(new[] { p + new Vector2(-5, -12) * s, p + new Vector2(5, -12) * s, p + new Vector2(0, -3) * s }, PaperStyle.Coral);
            this.Write(f, p + new Vector2(-30 * s, -16 * s), text, HorizontalAlignment.Center, 60 * s, fs, c);
        }
        else
        {
            DrawColoredPolygon(new[] { p + new Vector2(-12, -5) * s, p + new Vector2(-12, 5) * s, p + new Vector2(-3, 0) * s }, PaperStyle.Coral);
            this.Write(f, p + new Vector2(-80 * s, 4 * s), text, HorizontalAlignment.Right, 64 * s, fs, c);
        }
    }

    /// <summary>Red slider handle with grip lines.</summary>
    private void Handle(Rect2 r, bool hot, bool vertical, float s)
    {
        var box = PaperStyle.Box(hot ? PaperStyle.Coral : new Color("C65A4A"), 2, 3);
        box.SetCornerRadiusAll((int)(6 * s));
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
                this.Write(f, c + dir * (r - 28 * s) + new Vector2(-10, 5) * s, mm.ToString(), HorizontalAlignment.Center, 20 * s, (int)(13 * s), PaperStyle.Ink);
        }
        float na = (1f - Look.CornerMm / LogbookLook.MaxCorner) * Mathf.Pi;
        Vector2 tip = c + new Vector2(Mathf.Cos(na), -Mathf.Sin(na)) * (r + 4 * s);
        DrawLine(c, tip, PaperStyle.Red, 3f * s, true);
        float knob = (_hoverHandle == Drag.Corner ? 10 : 8) * s;
        DrawCircle(tip, knob, PaperStyle.Coral);
        DrawArc(tip, knob, 0, Mathf.Tau, 20, PaperStyle.Ink, 1.5f * s, true);
        DrawCircle(c, 7 * s, PaperStyle.Coral);

        // SHARP / ROUND labels with tiny corner icons
        Color chalk = CustomizeUi.Chalk;
        Vector2 l = c + new Vector2(-r - 46 * s, 0), rr = c + new Vector2(r + 30 * s, 0);
        DrawPolyline(new[] { l + new Vector2(10, 8) * s, l + new Vector2(10, -16) * s, l + new Vector2(32, -16) * s }, chalk, 2.5f * s);
        DrawArc(rr + new Vector2(16, 8) * s, 22 * s, -Mathf.Pi, -Mathf.Pi / 2, 10, chalk, 2.5f * s, true);
        this.Write(f, l + new Vector2(-8, 30) * s, "SHARP", HorizontalAlignment.Left, -1, (int)(12 * s), chalk);
        this.Write(f, rr + new Vector2(-6, 30) * s, "ROUND", HorizontalAlignment.Left, -1, (int)(12 * s), chalk);
        CustomizeUi.Tag(this, c + new Vector2(0, (Letters.Changed ? 56 : 30) * s), $"Front corners · {Look.CornerMm:0.#} mm", s);
    }

    private void DrawSetSquare(float s)
    {
        Vector2 sq = SquareCorner;
        float side = SquareSide;
        var tri = new[] { sq, sq + new Vector2(side, 0), sq + new Vector2(0, side) };
        DrawColoredPolygon(Array.ConvertAll(tri, p => p + new Vector2(4, 5) * s), new Color(0, 0, 0, 0.25f));
        DrawColoredPolygon(tri, new Color(0.61f, 0.64f, 0.45f, 0.75f));
        DrawPolyline(new[] { tri[0], tri[1], tri[2], tri[0] }, PaperStyle.Ink, 2f * s, true);
        var hole = new[] { sq + new Vector2(34, 34) * s, sq + new Vector2(side * 0.55f, 34 * s), sq + new Vector2(34 * s, side * 0.55f) };
        DrawColoredPolygon(hole, new Color("3A5849"));
        DrawPolyline(new[] { hole[0], hole[1], hole[2], hole[0] }, PaperStyle.Ink, 1.5f * s, true);
        for (int i = 1; i < 20; i++)
            DrawLine(sq + new Vector2(i * 10 * s, 0), sq + new Vector2(i * 10 * s, (i % 5 == 0 ? 9 : 5) * s), PaperStyle.Ink, 1f);
        this.Write(PaperStyle.Jost, sq + new Vector2(0, -10 * s), "SIZE PRESETS", HorizontalAlignment.Left, -1, (int)(13 * s), CustomizeUi.Chalk);
    }

    /// <summary>"Page area" card: lines per page, line length, and the log view.</summary>
    private void DrawPageCard(float s)
    {
        var r = new Rect2(CardAt + Shift(_drawer), new Vector2(205, 250) * s);
        DrawSetTransform(r.GetCenter(), 0.02f, Vector2.One);
        var box = new Rect2(-r.Size / 2, r.Size);
        DrawRect(new Rect2(box.Position + new Vector2(4, 5) * s, box.Size), new Color(0, 0, 0, 0.3f));
        DrawRect(box, new Color("FBF6EC"));
        DrawRect(box, PaperStyle.Ink, false, 1.5f * s);
        var serif = new FontVariation
        {
            BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"),
            VariationTransform = new Transform2D(1, 0, 0.22f, 1, 0, 0),
        };
        Vector2 p = box.Position + new Vector2(14, 28) * s;
        this.Write(serif, p, "Page area", HorizontalAlignment.Left, -1, (int)(19 * s), PaperStyle.Red);

        // Same rules as PageGeometry: units per cm stay the same, margins too.
        float wu = Mathf.Round((Look.WidthCm - PageGeometry.CoverOverhangW) * PageGeometry.UnitsPerCmX);
        float hu = Mathf.Round((Look.HeightCm - PageGeometry.CoverOverhangH) * PageGeometry.UnitsPerCmY);
        int lines = (int)Mathf.Floor((hu - 140f - PageGeometry.FirstRuleY) / PageGeometry.Rule);
        float lineCm = (wu - 48f - PageGeometry.TextLeft) / PageGeometry.UnitsPerCmX;

        // mini page with its ruled lines (same shape as the real page)
        float ph = 92 * s, pw = ph * wu / hu;
        if (pw > 72 * s) { pw = 72 * s; ph = pw * hu / wu; }
        var page = new Rect2(p + new Vector2(0, 12 * s), new Vector2(pw, ph));
        DrawRect(page, Colors.White);
        for (int i = 1; i <= lines; i++)
        {
            float y = page.Position.Y + ph * (PageGeometry.FirstRuleY + i * PageGeometry.Rule) / hu;
            DrawLine(new Vector2(page.Position.X + 3, y), new Vector2(page.End.X - 3, y), new Color(0.5f, 0.69f, 0.74f), 1f);
        }
        DrawRect(page, PaperStyle.Ink, false, 1.2f * s);
        Vector2 q = p + new Vector2(88 * s, 36 * s);
        this.Write(PaperStyle.Abril, q, lines.ToString(), HorizontalAlignment.Left, -1, (int)(22 * s), PaperStyle.Ink);
        this.Write(PaperStyle.Jost, q + new Vector2(0, 14 * s), "LINES / PAGE", HorizontalAlignment.Left, -1, (int)(9 * s), PaperStyle.Ink);
        this.Write(PaperStyle.Abril, q + new Vector2(0, 46 * s), $"{lineCm:0.0} cm", HorizontalAlignment.Left, -1, (int)(18 * s), PaperStyle.Ink);
        this.Write(PaperStyle.Jost, q + new Vector2(0, 60 * s), "LINE LENGTH", HorizontalAlignment.Left, -1, (int)(9 * s), PaperStyle.Ink);
        Vector2 v = box.Position + new Vector2(14, 176) * s;
        DrawLine(v + new Vector2(0, -14 * s), v + new Vector2(box.Size.X - 28 * s, -14 * s), new Color(0, 0, 0, 0.2f), 1);
        this.Write(PaperStyle.Jost, v, "LOG VIEW", HorizontalAlignment.Left, -1, (int)(9 * s), PaperStyle.Ink);
        this.Write(PaperStyle.Jost, v + new Vector2(0, 18 * s), LogView(wu, hu), HorizontalAlignment.Left, box.Size.X - 24 * s, (int)(13 * s), PaperStyle.Ink);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>How the Log screen will show pages of this size (16:9 window),
    /// using the same rules as LogbookScreen / BookView.</summary>
    private static string LogView(float wu, float hu)
    {
        float pageW = wu / PageGeometry.UnitsPerCmX, pageH = hu / PageGeometry.UnitsPerCmY;   // cm
        float spreadAspect = 2 * (pageW + 0.2f) / (pageH + 2f);
        const float aspect = 16f / 9f;
        if (spreadAspect > aspect * 1.25f)
            return (pageW + 0.4f) * 1.08f / aspect > (pageH + 2.8f) * 1.2f ? "One page, drag to pan" : "One page at a time";
        float zoom = 29.2f / (2 * (pageW + 0.2f));
        return zoom > 1.05f ? "Two pages, zoomed in" : zoom < 0.95f ? "Two pages, zoomed out" : "Two pages, standard";
    }
}
