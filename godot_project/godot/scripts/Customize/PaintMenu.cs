using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 3, "Paint" (everything on the cutting mat):
///   - a tilted paint palette (left): click a paint blob to pick its color, or
///     the color wheel for a custom color;
///   - the logbook in the middle: paint on the cover with the mouse;
///   - a column of 3 tools on the right: brush (3 sizes), paint bucket
///     (fill one area, or the whole cover), eraser;
///   - the COVER SIDE switch (FRONT | BACK) flips the book.
/// The mouse pointer is the paintbrush (its tip shows the chosen color).
///
/// Paint goes into the cover's paint picture (<see cref="CoverPaint"/>): one
/// transparent RGBA picture per cover. The bucket's "whole cover" mode repaints the
/// cover color itself (and clears the brush paint); the eraser removes brush
/// paint only, so erasing shows the cover color again.
/// </summary>
public partial class PaintMenu : CustomMenu
{
    protected override string Number => "3";
    protected override string Title => "PAINT";
    protected override int Step => 2;
    protected override bool HasSideSwitch => true;
    protected override Vector2 SideSwitchAt => Narrow ? new(0.85f, 0.2f) : new(0.865f, 0.2f);

    private enum PaintTool { Brush, Bucket, Eraser }

    // Palette colors (project palette).
    private static readonly string[] Paints =
        { "3A5849", "A93A38", "CE6B59", "D9A93C", "3C89A4", "9CA372", "D97688", "29282A", "F5EAD4", "2F7690", "897D92" };
    private static readonly float[] BrushCm = { 0.15f, 0.4f, 0.9f };   // brush radius on the cover

    private PaintTool _tool = PaintTool.Brush;
    private int _brush = 1;
    private bool _bucketWhole;
    // Paint layer note: painted pixels are fully opaque, erased / unpainted ones are
    // (0,0,0,0). The cover shader blends them as "premultiplied" colors, so the
    // soft edge between the two never turns dark (that looked like smudging).
    private Color _color = new("A93A38");
    private Color _custom = new("7C5CC4");
    private int _picked = 1;                 // palette blob index, or -1 = custom color
    private bool _painting;
    private Vector2 _lastPx;
    private PopupPanel _pickerPopup;
    private ColorPicker _picker;

    /// <summary>The book sits in the middle of the mat.</summary>
    public override Vector2 BookTopLeft(LogbookLook look)
        => new(-look.WidthCm / 200f - 0.01f, -look.HeightCm / 200f);

    public override void _Ready()
    {
        base._Ready();
        // narrow window: the palette slides in from the left, tools + side from the right
        _palDrawer = AddDrawer(-1, "PALETTE", () =>
        {
            Vector2 c = PaletteAt;
            return new Rect2(c - new Vector2(170, 225) * S, new Vector2(340, 450) * S);
        });
        _toolDrawer = AddDrawer(+1, "TOOLS & SIDE", () =>
        {
            Vector2 a = M(SideSwitchAt.X, SideSwitchAt.Y);
            Rect2 cards = new(TrayAt, new Vector2(220, 94 + 2 * 104) * S);
            return cards.Merge(new Rect2(a - new Vector2(100, 40) * S, new Vector2(200, 90) * S));
        });
        // Custom color: a color wheel in a small popup.
        _picker = new ColorPicker { PickerShape = ColorPicker.PickerShapeType.HsvWheel, EditAlpha = false, Color = _custom };
        _picker.ColorChanged += c => { _custom = c; _color = c; _picked = -1; UpdateCursor(); };
        _pickerPopup = new PopupPanel();
        var box = new VBoxContainer();
        box.AddChild(_picker);
        ColorWords.Help(_pickerPopup, box, _picker);
        _pickerPopup.AddChild(box);
        AddChild(_pickerPopup);
    }

    public override void Begin()
    {
        base.Begin();
        UpdateCursor();
    }

    public override void End()
    {
        base.End();
        _painting = false;
    }

    /// <summary>The pointer: the paintbrush with the chosen color on its tip, or the
    /// eraser while the eraser is picked (the bucket shows a small bucket next to the brush).</summary>
    private void UpdateCursor()
    {
        if (_tool == PaintTool.Eraser) Cursors.Eraser();     // the eraser replaces the brush
        else Cursors.Brush(_color);
    }

    // ----------------------------------------------------------- screen layout
    private int _palDrawer = -1, _toolDrawer = -1;
    protected override int SideSwitchDrawer => _toolDrawer;
    private Vector2 PaletteAt => M(0.16f, 0.5f);
    private Vector2 PaletteCenter => PaletteAt + Shift(_palDrawer);
    private Vector2 TrayAt => Narrow ? M(0.76f, 0.33f) : M(0.775f, 0.33f);
    private const float PaletteTilt = -0.2f;                  // radians: the palette is turned a bit
    private const float PaletteScale = 0.8f;                  // palette drawing scale (fits on the mat)

    /// <summary>Screen point of a point given in palette space (untilted, centered).</summary>
    private Vector2 Pal(Vector2 p) => PaletteCenter + p.Rotated(PaletteTilt) * S * PaletteScale;

    private Vector2 BlobPos(int i)
    {
        float a = Mathf.DegToRad(-120 + i * 26);
        return Pal(new Vector2(Mathf.Cos(a) * 120, Mathf.Sin(a) * 200));
    }

    private Vector2 WheelPos => Pal(new Vector2(-10, 40));
    private static readonly Vector2 ThumbHole = new(-92, -62);   // palette space
    /// <summary>The 3 tool cards, stacked on the right side of the mat.</summary>
    private Rect2 TrayCard(int i) => new(TrayAt + Shift(_toolDrawer) + new Vector2(0, i * 104) * S, new Vector2(220, 94) * S);
    private Vector2 SizeDot(int i) => TrayCard(0).Position + new Vector2(70 + i * 50, 58) * S;
    private Rect2 WholeToggle => new(TrayCard(1).Position + new Vector2(82, 44) * S, new Vector2(128, 28) * S);

    // ------------------------------------------------------------------ input
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (!mb.Pressed) { _painting = false; return; }
            if (ClickSideSwitch(mb.Position)) return;
            if (ClickUi(mb.Position)) { UpdateCursor(); return; }
            Vector2 uv = Hub.ScreenToCover(mb.Position);
            if (!OnCover(uv)) return;
            Hub.Checkpoint();                           // one undo step per stroke / fill
            if (_tool == PaintTool.Bucket) { Bucket(uv); return; }
            _painting = true;
            _lastPx = ToPx(uv);
            Stamp(_lastPx, _lastPx);
        }
        else if (ev is InputEventMouseMotion mm && _painting)
        {
            Vector2 px = ToPx(Hub.ScreenToCover(mm.Position));
            Stamp(_lastPx, px);
            _lastPx = px;
        }
    }

    /// <summary>Palette and tool clicks. Returns true if one was hit.</summary>
    private bool ClickUi(Vector2 p)
    {
        for (int i = 0; i < Paints.Length; i++)
            if (p.DistanceTo(BlobPos(i)) < 22 * S)
            {
                _picked = i; _color = new Color(Paints[i]);
                if (_tool == PaintTool.Eraser) _tool = PaintTool.Brush;
                SetDrawer(-1, false);          // narrow window: palette slides away, ready to paint
                return true;
            }
        if (p.DistanceTo(WheelPos) < 28 * S)
        {
            _pickerPopup.Popup(new Rect2I((Vector2I)(WheelPos + new Vector2(60, -150) * S), new Vector2I(300, 420)));
            _picked = -1;
            _color = _custom;
            return true;
        }
        for (int i = 0; i < 3; i++)
            if (p.DistanceTo(SizeDot(i)) < 18 * S) { _brush = i; _tool = PaintTool.Brush; return true; }
        if (_tool == PaintTool.Bucket && WholeToggle.HasPoint(p)) { _bucketWhole = !_bucketWhole; return true; }
        for (int i = 0; i < 3; i++)
            if (TrayCard(i).HasPoint(p)) { _tool = (PaintTool)i; return true; }
        return false;
    }

    private static bool OnCover(Vector2 uv) => uv.X >= 0 && uv.X <= 1 && uv.Y >= 0 && uv.Y <= 1;

    private static Vector2 ToPx(Vector2 uv) => uv * new Vector2(CoverPaint.W, CoverPaint.H);

    // --------------------------------------------------------------- painting
    /// <summary>Paints (or erases) a line of round dabs from a to b, in paint pixels.</summary>
    private void Stamp(Vector2 a, Vector2 b)
    {
        Image img = Paint.Images[Hub.Side];
        // The picture is stretched over the cover, so a round dab is an ellipse in pixels.
        float rCm = _tool == PaintTool.Eraser ? 0.6f : BrushCm[_brush];
        var r = new Vector2(rCm * CoverPaint.W / Look.WidthCm, rCm * CoverPaint.H / Look.HeightCm);
        Color c = _tool == PaintTool.Eraser ? new Color(0, 0, 0, 0) : new Color(_color, 1f);
        float step = Mathf.Max(1f, Mathf.Min(r.X, r.Y) * 0.4f);
        int n = Mathf.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / step));
        for (int k = 0; k <= n; k++)
            Dab(img, a.Lerp(b, (float)k / n), r, c);
        Paint.Textures[Hub.Side].Update(img);
    }

    private static void Dab(Image img, Vector2 c, Vector2 r, Color col)
    {
        int x0 = Math.Max(0, (int)(c.X - r.X)), x1 = Math.Min(img.GetWidth() - 1, (int)(c.X + r.X) + 1);
        int y0 = Math.Max(0, (int)(c.Y - r.Y)), y1 = Math.Min(img.GetHeight() - 1, (int)(c.Y + r.Y) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x + 0.5f - c.X) / r.X, dy = (y + 0.5f - c.Y) / r.Y;
                if (dx * dx + dy * dy <= 1f) img.SetPixel(x, y, col);
            }
    }

    /// <summary>Paint bucket: fills the area of one color around the click
    /// (what you see: base color + paint), or recolors the whole cover.</summary>
    private void Bucket(Vector2 uv)
    {
        int side = Hub.Side;
        if (_bucketWhole)
        {
            // Whole cover: repaint the whole cover in one color. It becomes the
            // cover color (the bottom layer) and covers all brush paint, so the
            // eraser later only removes brush paint and shows this color again;
            // it can never erase "through" the cover.
            if (side == 0) Look.FrontColor = "#" + _color.ToHtml(false);
            else Look.BackColor = "#" + _color.ToHtml(false);
            Image all = Paint.Images[side];
            all.Fill(new Color(0, 0, 0, 0));
            Paint.Textures[side].Update(all);
            Hub.RefreshBook();
            return;
        }
        Image img = Paint.Images[side];
        int w = img.GetWidth(), h = img.GetHeight();
        byte[] data = img.GetData();                 // RGBA, 4 bytes per pixel
        Color baseCol = new(side == 0 ? Look.FrontColor : Look.BackColor);
        // What each pixel looks like: paint where painted, else the base color.
        Color Seen(int i) => data[i * 4 + 3] > 127
            ? new Color(data[i * 4] / 255f, data[i * 4 + 1] / 255f, data[i * 4 + 2] / 255f)
            : baseCol;
        var start = (Vector2I)ToPx(uv).Clamp(Vector2.Zero, new Vector2(w - 1, h - 1));
        Color target = Seen(start.Y * w + start.X);
        var fill = new Color(_color, 1f);
        if (Close(target, fill)) return;
        var done = new bool[w * h];
        var todo = new Stack<int>();
        todo.Push(start.Y * w + start.X);
        while (todo.Count > 0)
        {
            int i = todo.Pop();
            if (done[i] || !Close(Seen(i), target)) continue;
            done[i] = true;
            int x = i % w, y = i / w;
            if (x > 0) todo.Push(i - 1);
            if (x < w - 1) todo.Push(i + 1);
            if (y > 0) todo.Push(i - w);
            if (y < h - 1) todo.Push(i + w);
        }
        byte r = (byte)(fill.R * 255), g = (byte)(fill.G * 255), b = (byte)(fill.B * 255);
        for (int i = 0; i < done.Length; i++)
            if (done[i]) { data[i * 4] = r; data[i * 4 + 1] = g; data[i * 4 + 2] = b; data[i * 4 + 3] = 255; }
        img.SetData(w, h, false, Image.Format.Rgba8, data);
        Paint.Textures[side].Update(img);
    }

    private static bool Close(Color a, Color b)
        => Mathf.Abs(a.R - b.R) + Mathf.Abs(a.G - b.G) + Mathf.Abs(a.B - b.B) < 0.12f;

    // ----------------------------------------------------- demo / test helpers
    public void DemoPick(int blob) { _picked = blob; _color = new Color(Paints[blob]); _tool = PaintTool.Brush; UpdateCursor(); }
    public void DemoTool(int tool, int brush = 1, bool whole = false) { _tool = (PaintTool)tool; _brush = brush; _bucketWhole = whole; UpdateCursor(); }
    public void DemoStroke(Vector2 uvA, Vector2 uvB) { Hub.Checkpoint(); Stamp(ToPx(uvA), ToPx(uvB)); }
    public void DemoBucket(Vector2 uv) { Hub.Checkpoint(); Bucket(uv); }

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10 || Look == null) return;
        float s = S;
        DrawCommon(s);
        DrawPalette(s);
        DrawTray(s);
        DrawToolHint(GetLocalMousePosition(), s);
    }

    private void DrawPalette(float s)
    {
        float k = s * PaletteScale;
        // Kidney-shaped wooden palette: an ellipse with a dent on the left.
        var pts = new List<Vector2>();
        for (int i = 0; i < 48; i++)
        {
            float a = Mathf.Tau * i / 48f;
            float dent = 1f - 0.22f * Mathf.Exp(-Mathf.Pow((Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi) - Mathf.Pi * 0.98f) / 0.35f, 2))
                            - 0.22f * Mathf.Exp(-Mathf.Pow((Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi) + Mathf.Pi * 0.98f) / 0.35f, 2));
            pts.Add(Pal(new Vector2(Mathf.Cos(a) * 165, Mathf.Sin(a) * 255) * dent));
        }
        var arr = pts.ToArray();
        DrawColoredPolygon(Array.ConvertAll(arr, p => p + new Vector2(6, 8) * s), new Color(0, 0, 0, 0.3f));
        DrawColoredPolygon(arr, new Color("D6B395"));
        DrawPolyline(Append(arr), PaperStyle.Ink, 3f * s, true);
        // thumb hole
        // thumb hole: on the left, clear of the paint blobs
        DrawCircle(Pal(ThumbHole), 24 * k, new Color("3A5849"));
        DrawArc(Pal(ThumbHole), 24 * k, 0, Mathf.Tau, 24, PaperStyle.Ink, 2.5f * s, true);
        // wood grain
        DrawPolyline(new[] { Pal(new Vector2(-20, -220)), Pal(new Vector2(10, -60)), Pal(new Vector2(-5, 120)), Pal(new Vector2(15, 230)) }, new Color(0.55f, 0.4f, 0.3f, 0.35f), 2f * s, true);

        for (int i = 0; i < Paints.Length; i++)
        {
            Vector2 c = BlobPos(i);
            var blob = Blob(c, 19 * s, i);
            DrawColoredPolygon(blob, new Color(Paints[i]));
            DrawPolyline(Append(blob), PaperStyle.Ink, 2f * s, true);
            if (i == _picked) SketchLoop(c, 29 * s, i);
        }
        // custom color wheel
        Vector2 w = WheelPos;
        float wr = 26 * s;
        for (int q = 0; q < 36; q++)
        {
            float a0 = Mathf.Tau * q / 36f, a1 = Mathf.Tau * (q + 1) / 36f;
            DrawColoredPolygon(new[] { w, w + Vector2.FromAngle(a0) * wr, w + Vector2.FromAngle(a1) * wr }, Color.FromHsv(q / 36f, 0.75f, 0.9f));
        }
        DrawCircle(w, 13 * s, _custom);
        DrawArc(w, wr, 0, Mathf.Tau, 36, PaperStyle.Ink, 2f * s, true);
        DrawLine(w + new Vector2(-6, 0) * s, w + new Vector2(6, 0) * s, Colors.White, 3 * s);
        DrawLine(w + new Vector2(0, -6) * s, w + new Vector2(0, 6) * s, Colors.White, 3 * s);
        if (_picked == -1) SketchLoop(w, 36 * s, 99);
        DrawSetTransform(w + new Vector2(6, 50) * s, PaletteTilt + 0.1f, Vector2.One);
        CustomizeUi.Tag(this, Vector2.Zero, "Custom colour", s * 0.85f);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>A wobbly paint blob around c (seeded, so it keeps its shape).</summary>
    private static Vector2[] Blob(Vector2 c, float r, int seed)
    {
        var p = new Vector2[14];
        for (int k = 0; k < 14; k++)
        {
            float a = Mathf.Tau * k / 14f;
            float wob = 1f + 0.12f * Mathf.Sin(a * 3 + seed) + 0.06f * Mathf.Sin(a * 5 + seed * 2);
            p[k] = c + Vector2.FromAngle(a) * r * wob;
        }
        return p;
    }

    private void SketchLoop(Vector2 c, float r, int seed)
    {
        for (int loop = 0; loop < 3; loop++)
        {
            var p = new Vector2[30];
            for (int k = 0; k < 30; k++)
            {
                float a = Mathf.Tau * k / 28f + seed + loop;
                p[k] = c + Vector2.FromAngle(a) * r * (1f + 0.07f * Mathf.Sin(a * 2 + loop * 3) + 0.04f * loop);
            }
            DrawPolyline(p, PaperStyle.Ink, 1.3f * S, true);
        }
    }

    private static Vector2[] Append(Vector2[] a)
    {
        var b = new Vector2[a.Length + 1];
        a.CopyTo(b, 0);
        b[^1] = a[0];
        return b;
    }

    private void DrawTray(float s)
    {
        string[] names = { "BRUSH SIZE", "PAINT BUCKET", "ERASER" };
        for (int i = 0; i < 3; i++)
        {
            Rect2 c = TrayCard(i);
            bool on = (int)_tool == i;
            var cb = PaperStyle.Box(on ? PaperStyle.Paper : new Color("D6B395"), on ? 3 : 2, 4);
            if (on) cb.BorderColor = PaperStyle.Coral;
            cb.SetCornerRadiusAll((int)(8 * s));
            DrawStyleBox(cb, c);
            // numbered badge + name on top of the card
            Vector2 b = c.Position + new Vector2(18, 18) * s;
            if (on) DrawCircle(b, 10 * s, PaperStyle.Red);
            DrawArc(b, 10 * s, 0, Mathf.Tau, 20, PaperStyle.Ink, 1.5f * s, true);
            this.Write(PaperStyle.Abril, b + new Vector2(-10, 5) * s, (i + 1).ToString(), HorizontalAlignment.Center, 20 * s, (int)(13 * s), on ? CustomizeUi.Chalk : PaperStyle.Ink);
            this.Write(PaperStyle.Jost, c.Position + new Vector2(36, 23) * s, names[i], HorizontalAlignment.Left, -1, (int)(13 * s), PaperStyle.Ink);
        }
        // 1: three brush dots
        for (int i = 0; i < 3; i++)
        {
            float r = (5 + i * 6) * s;
            DrawCircle(SizeDot(i), r, i == _brush ? _color : PaperStyle.Ink);
            if (i == _brush && _tool == PaintTool.Brush) DrawArc(SizeDot(i), r + 4 * s, 0, Mathf.Tau, 24, PaperStyle.Coral, 2f * s, true);
        }
        // 2: bucket icon + One area / Whole cover toggle
        DrawBucket(TrayCard(1).Position + new Vector2(40, 60) * s, 0.75f * s, _color);
        Rect2 tg = WholeToggle;
        DrawStyleBox(PaperStyle.Box(_tool == PaintTool.Bucket ? PaperStyle.Paper : new Color("E5CDB4"), 1, 0), tg);
        this.Write(PaperStyle.Jost, tg.Position + new Vector2(0, 19 * s), _bucketWhole ? "Whole cover  ⇄" : "One area  ⇄", HorizontalAlignment.Center, tg.Size.X, (int)(13 * s), PaperStyle.Ink);
        // 3: eraser icon
        DrawEraser(TrayCard(2).Position + new Vector2(110, 60) * s, s * 0.8f);
    }

    private void DrawBucket(Vector2 c, float s, Color paint)
    {
        var body = new[] { c + new Vector2(-18, -14) * s, c + new Vector2(18, -14) * s, c + new Vector2(14, 20) * s, c + new Vector2(-14, 20) * s };
        DrawColoredPolygon(body, new Color("897D92"));
        DrawPolyline(Append(body), PaperStyle.Ink, 2f * s, true);
        DrawArc(c + new Vector2(0, -14) * s, 18 * s, Mathf.Pi, Mathf.Tau, 16, PaperStyle.Ink, 2f * s, true);
        DrawCircle(c + new Vector2(22, 8) * s, 5 * s, paint);
        DrawLine(c + new Vector2(18, -10) * s, c + new Vector2(22, 4) * s, paint, 4 * s);
    }

    private void DrawEraser(Vector2 c, float s)
    {
        DrawSetTransform(c, -0.5f, Vector2.One);
        DrawRect(new Rect2(new Vector2(-30, -12) * s, new Vector2(34, 24) * s), PaperStyle.Coral.Lightened(0.2f));
        DrawRect(new Rect2(new Vector2(4, -12) * s, new Vector2(22, 24) * s), new Color("3C89A4"));
        DrawRect(new Rect2(new Vector2(-30, -12) * s, new Vector2(56, 24) * s), PaperStyle.Ink, false, 2f * s);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>The bucket and eraser show a small icon next to the brush pointer.</summary>
    private void DrawToolHint(Vector2 m, float s)
    {
        if (_pickerPopup.Visible || _tool != PaintTool.Bucket) return;
        if (!OnCover(Hub.ScreenToCover(m))) return;
        DrawBucket(m + new Vector2(30, 26) * s, 0.55f * s, _color);
    }
}
