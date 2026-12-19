using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 3, "Paint":
///   - a tilted paint palette (left): click a paint blob to pick its color, or
///     the color wheel for a custom color;
///   - the logbook in the middle: paint on the cover with the mouse;
///   - a tray at the bottom with 3 tools: brush (3 sizes), paint bucket
///     (fill one area, or the whole cover), eraser;
///   - Flip cover (front / back), and DONE.
/// The mouse pointer becomes a paintbrush whose tip shows the chosen color.
///
/// Paint goes into the cover's paint picture (<see cref="CoverPaint"/>): one
/// transparent RGBA picture per cover. The bucket's "whole cover" mode sets the
/// cover's base color instead, so it never hides brush strokes.
/// </summary>
public partial class PaintMenu : CustomMenu
{
    private enum PaintTool { Brush, Bucket, Eraser }

    // Palette colors (project palette) and where each blob sits on the palette
    // (angle around its rim, in degrees).
    private static readonly string[] Paints =
        { "3A5849", "A93A38", "CE6B59", "D9A93C", "3C89A4", "9CA372", "D97688", "29282A", "F5EAD4", "2F7690", "897D92" };
    private static readonly float[] BrushCm = { 0.15f, 0.4f, 0.9f };   // brush radius on the cover

    private PaintTool _tool = PaintTool.Brush;
    private int _brush = 1;
    private bool _bucketWhole;
    private Color _color = new("A93A38");
    private Color _custom = new("7C5CC4");
    private int _picked = 1;                 // palette blob index, or -1 = custom color
    private bool _painting;
    private Vector2 _lastPx;
    private PopupPanel _pickerPopup;
    private ColorPicker _picker;

    public override Vector2 BookTopLeft(LogbookLook look)
        => new(-look.WidthCm / 200f + 0.02f, -look.HeightCm / 200f - 0.02f);

    public override void _Ready()
    {
        base._Ready();
        AddChild(CustomizeUi.TitleTape("3", "PAINT"));
        AddDone("Save & exit");
        AddFlip();

        // Custom color: a color wheel in a small popup.
        _picker = new ColorPicker { PickerShape = ColorPicker.PickerShapeType.HsvWheel, EditAlpha = false, Color = _custom };
        _picker.ColorChanged += c => { _custom = c; _color = c; _picked = -1; };
        _pickerPopup = new PopupPanel();
        _pickerPopup.AddChild(_picker);
        AddChild(_pickerPopup);
    }

    public override void Begin()
    {
        base.Begin();
        Input.MouseMode = Input.MouseModeEnum.Hidden;     // we draw the brush instead
    }

    public override void End()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _painting = false;
    }

    // ----------------------------------------------------------- screen layout
    private Vector2 PaletteCenter => new(220 * S, Size.Y * 0.52f);
    private const float PaletteTilt = -0.32f;                 // radians: the palette is turned a bit

    /// <summary>Screen point of a point given in palette space (untilted, centered).</summary>
    private Vector2 Pal(Vector2 p) => PaletteCenter + p.Rotated(PaletteTilt) * S;

    private Vector2 BlobPos(int i)
    {
        float a = Mathf.DegToRad(-120 + i * 26);
        return Pal(new Vector2(Mathf.Cos(a) * 120, Mathf.Sin(a) * 200));
    }

    private Vector2 WheelPos => Pal(new Vector2(-20, 30));
    private Rect2 Tray => new(new Vector2(Size.X / 2 - 270 * S, Size.Y - 150 * S), new Vector2(540, 128) * S);
    private Rect2 TrayCard(int i) => new(Tray.Position + new Vector2(12 + i * 176, 12) * S, new Vector2(164, 104) * S);
    private Vector2 SizeDot(int i) => TrayCard(0).Position + new Vector2(42 + i * 40, 58) * S;
    private Rect2 WholeToggle => new(TrayCard(1).Position + new Vector2(8, 74) * S, new Vector2(148, 24) * S);

    // ------------------------------------------------------------------ input
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (!mb.Pressed) { _painting = false; return; }
            if (ClickUi(mb.Position)) return;
            Vector2 uv = Hub.ScreenToCover(mb.Position);
            if (!OnCover(uv)) return;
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

    /// <summary>Palette, tray and toggle clicks. Returns true if one was hit.</summary>
    private bool ClickUi(Vector2 p)
    {
        for (int i = 0; i < Paints.Length; i++)
            if (p.DistanceTo(BlobPos(i)) < 26 * S) { _picked = i; _color = new Color(Paints[i]); if (_tool == PaintTool.Eraser) _tool = PaintTool.Brush; return true; }
        if (p.DistanceTo(WheelPos) < 34 * S)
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
            if (side == 0) Look.FrontColor = "#" + _color.ToHtml(false);
            else Look.BackColor = "#" + _color.ToHtml(false);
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
    public void DemoPick(int blob) { _picked = blob; _color = new Color(Paints[blob]); _tool = PaintTool.Brush; }
    public void DemoTool(int tool, int brush = 1, bool whole = false) { _tool = (PaintTool)tool; _brush = brush; _bucketWhole = whole; }
    public void DemoStroke(Vector2 uvA, Vector2 uvB) => Stamp(ToPx(uvA), ToPx(uvB));
    public void DemoBucket(Vector2 uv) => Bucket(uv);

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10 || Look == null) return;
        float s = S;
        CustomizeUi.DrawSteps(this, 2, s);
        DrawPalette(s);
        DrawTray(s);
        DrawSidePills(s);
        DrawCursor(GetLocalMousePosition(), s);
    }

    private void DrawPalette(float s)
    {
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
        DrawCircle(Pal(new Vector2(-70, -150)), 26 * s, new Color("3A5849"));
        DrawArc(Pal(new Vector2(-70, -150)), 26 * s, 0, Mathf.Tau, 24, PaperStyle.Ink, 2.5f * s, true);
        // wood grain
        DrawPolyline(new[] { Pal(new Vector2(-20, -220)), Pal(new Vector2(10, -60)), Pal(new Vector2(-5, 120)), Pal(new Vector2(15, 230)) }, new Color(0.55f, 0.4f, 0.3f, 0.35f), 2f * s, true);

        for (int i = 0; i < Paints.Length; i++)
        {
            Vector2 c = BlobPos(i);
            var blob = Blob(c, 21 * s, i);
            DrawColoredPolygon(blob, new Color(Paints[i]));
            DrawPolyline(Append(blob), PaperStyle.Ink, 2f * s, true);
            if (i == _picked) SketchLoop(c, 34 * s, i);
        }
        // custom color wheel
        Vector2 w = WheelPos;
        for (int k = 0; k < 36; k++)
        {
            float a0 = Mathf.Tau * k / 36f, a1 = Mathf.Tau * (k + 1) / 36f;
            DrawColoredPolygon(new[] { w, w + Vector2.FromAngle(a0) * 30 * s, w + Vector2.FromAngle(a1) * 30 * s }, Color.FromHsv(k / 36f, 0.75f, 0.9f));
        }
        DrawCircle(w, 16 * s, _custom);
        DrawArc(w, 30 * s, 0, Mathf.Tau, 36, PaperStyle.Ink, 2f * s, true);
        DrawLine(w + new Vector2(-7, 0) * s, w + new Vector2(7, 0) * s, Colors.White, 3 * s);
        DrawLine(w + new Vector2(0, -7) * s, w + new Vector2(0, 7) * s, Colors.White, 3 * s);
        if (_picked == -1) SketchLoop(w, 42 * s, 99);
        DrawSetTransform(w + new Vector2(10, 60) * s, PaletteTilt + 0.1f, Vector2.One);
        CustomizeUi.Tag(this, Vector2.Zero, "Custom colour", s * 0.9f);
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
        Rect2 t = Tray;
        var box = PaperStyle.Box(new Color("D6B395"), 3, 5);
        box.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(box, t);
        string[] names = { "BRUSH SIZE", "PAINT BUCKET", "ERASER" };
        for (int i = 0; i < 3; i++)
        {
            Rect2 c = TrayCard(i);
            bool on = (int)_tool == i;
            var cb = PaperStyle.Box(on ? PaperStyle.Paper : new Color("C9A98C"), on ? 3 : 2, 0);
            if (on) cb.BorderColor = PaperStyle.Coral;
            cb.SetCornerRadiusAll((int)(6 * s));
            DrawStyleBox(cb, c);
            // numbered badge
            Vector2 b = c.Position + new Vector2(16, 16) * s;
            if (on) DrawCircle(b, 10 * s, PaperStyle.Red);
            DrawArc(b, 10 * s, 0, Mathf.Tau, 20, PaperStyle.Ink, 1.5f * s, true);
            DrawString(PaperStyle.Abril, b + new Vector2(-10, 5) * s, (i + 1).ToString(), HorizontalAlignment.Center, 20 * s, (int)(13 * s), on ? CustomizeUi.Chalk : PaperStyle.Ink);
            DrawString(PaperStyle.Jost, new Vector2(c.Position.X, c.End.Y - 8 * s), names[i], HorizontalAlignment.Center, c.Size.X, (int)(12 * s), PaperStyle.Ink);
        }
        // 1: three brush dots
        for (int i = 0; i < 3; i++)
        {
            float r = (5 + i * 6) * s;
            DrawCircle(SizeDot(i), r, i == _brush ? _color : PaperStyle.Ink);
            if (i == _brush && _tool == PaintTool.Brush) DrawArc(SizeDot(i), r + 4 * s, 0, Mathf.Tau, 24, PaperStyle.Coral, 2f * s, true);
        }
        // 2: bucket icon + Area / Whole cover toggle
        Vector2 bc = TrayCard(1).Position + new Vector2(82, 44) * s;
        DrawBucket(bc, 0.9f * s, _color);
        if (_tool == PaintTool.Bucket)
        {
            Rect2 tg = WholeToggle;
            DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 1, 0), tg);
            DrawString(PaperStyle.Jost, tg.Position + new Vector2(0, 17 * s), _bucketWhole ? "Whole cover  ⇄" : "One area  ⇄", HorizontalAlignment.Center, tg.Size.X, (int)(13 * s), PaperStyle.Ink);
        }
        // 3: eraser icon
        DrawEraser(TrayCard(2).Position + new Vector2(82, 48) * s, s);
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

    /// <summary>The mouse pointer: a brush with a colored tip, the bucket, or the eraser.</summary>
    private void DrawCursor(Vector2 m, float s)
    {
        if (!GetRect().HasPoint(m)) return;
        if (_pickerPopup.Visible) return;
        switch (_tool)
        {
            case PaintTool.Brush:
            {
                // brush lies diagonally, tip exactly at the mouse
                Vector2 dir = new Vector2(1, -1).Normalized();
                float tipR = Mathf.Max(3f, BrushCm[_brush] * 9f) * s;
                DrawLine(m + dir * 30 * s, m + dir * 120 * s, new Color("D6B395"), 9 * s, true);
                DrawLine(m + dir * 30 * s, m + dir * 120 * s, PaperStyle.Ink, 1.5f * s, true);
                DrawLine(m + dir * 14 * s, m + dir * 32 * s, new Color("897D92"), 10 * s, true);
                DrawColoredPolygon(new[] { m, m + dir * 16 * s + dir.Orthogonal() * (tipR + 2 * s), m + dir * 16 * s - dir.Orthogonal() * (tipR + 2 * s) }, _color);
                DrawPolyline(new[] { m + dir * 16 * s + dir.Orthogonal() * (tipR + 2 * s), m, m + dir * 16 * s - dir.Orthogonal() * (tipR + 2 * s) }, PaperStyle.Ink, 1.5f * s, true);
                break;
            }
            case PaintTool.Bucket:
                DrawBucket(m + new Vector2(-20, -22) * s, 0.8f * s, _color);
                DrawCircle(m, 2.5f * s, PaperStyle.Ink);
                break;
            default:
                DrawEraser(m + new Vector2(18, -10) * s, s * 0.8f);
                DrawArc(m, 0.6f * 9f * s, 0, Mathf.Tau, 16, PaperStyle.Ink, 1.2f * s, true);
                break;
        }
    }
}
