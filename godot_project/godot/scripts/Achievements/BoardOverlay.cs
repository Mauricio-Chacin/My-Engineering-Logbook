using System;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// The 2D parts of the achievements board, drawn over the 3D board:
///   - the "My Achievements | 2026" plaque with the year arrows (top);
///   - the [D / Esc] back to desk chip (bottom left);
///   - the zoomed reading view of one achievement: its story paper, the
///     polaroid stapled at the bottom of the paper, and the "Logbook Stats"
///     card that slides in from the side (it is not on the real board).
/// Everything is designed for a 1920 x 1080 window and scaled (S), centered.
/// </summary>
public partial class BoardOverlay : Control
{
    private readonly BoardScreen _board;
    private Button _back, _backZoom;
    private Achievement _zoom;
    private float _zoomK;                     // 0..1: the reading view fading / sliding in
    private Tween _zoomTween;
    private bool _hoverPrev, _hoverNext, _hoverRead;

    public BoardOverlay(BoardScreen board) => _board = board;

    public float S
    {
        get
        {
            Vector2 v = GetViewportRect().Size;
            return Mathf.Min(v.X / 1920f, v.Y / 1080f);
        }
    }
    private Vector2 Off => (Size - new Vector2(1920, 1080) * S) / 2;
    /// <summary>Screen point to design (1920 x 1080) coordinates.</summary>
    private Vector2 Design(Vector2 p) => (p - Off) / S;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _back = CustomizeUi.KeyChip("D / Esc", "back to desk", () => _board.Close());
        AddChild(_back);
        _backZoom = CustomizeUi.KeyChip("Esc", "back to the board", () => _board.Unzoom());
        _backZoom.Visible = false;
        AddChild(_backZoom);
    }

    public void Appear()
    {
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.25f);
    }

    // ------------------------------------------------------------ layout (design coordinates)

    private static readonly Rect2 Plaque = new(960 - 410, 34, 820, 96);
    private static Rect2 PrevArrow => new(Plaque.Position.X - 130, Plaque.Position.Y, 100, 96);
    private static Rect2 NextArrow => new(Plaque.End.X + 30, Plaque.Position.Y, 100, 96);
    private static readonly Rect2 PaperRect = new(250, 40, 620, 868);
    private static readonly Vector2 PolaroidPos = new(452, 610);
    private const float PolaroidW = 330;
    private static readonly Rect2 CardRect = new(1110, 150, 640, 740);
    private static Rect2 ReadButton => new(CardRect.Position.X + 36, CardRect.End.Y - 92, CardRect.Size.X - 72, 62);

    public override void _Process(double delta)
    {
        if (!_board.IsOpen) return;
        float s = S;
        _back.Scale = Vector2.One * s * 1.25f;
        _back.Position = Off + new Vector2(30, 1030) * s;
        _back.Visible = _zoom == null;
        _backZoom.Scale = Vector2.One * s * 1.25f;
        _backZoom.Position = Off + new Vector2(30, 18) * s;

        Vector2 m = GetLocalMousePosition();
        Vector2 d = Design(m);
        bool prev = _hoverPrev, next = _hoverNext, read = _hoverRead;
        _hoverPrev = _zoom == null && _board.HasPrev && PrevArrow.HasPoint(d);
        _hoverNext = _zoom == null && _board.HasNext && NextArrow.HasPoint(d);
        _hoverRead = _zoom != null && _zoomK > 0.9f && ReadButton.HasPoint(d);
        int hover = _zoom == null ? _board.UpdateHover(m) : -1;
        MouseDefaultCursorShape = hover >= 0 || _hoverPrev || _hoverNext || _hoverRead ? CursorShape.PointingHand : CursorShape.Arrow;
        if (prev != _hoverPrev || next != _hoverNext || read != _hoverRead) QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        Vector2 d = Design(mb.Position);
        AcceptEvent();
        if (_zoom != null)
        {
            if (_hoverRead) _board.Read(_zoom);
            else if (!CardRect.HasPoint(d) && !PaperRect.Grow(20).HasPoint(d)) _board.Unzoom();   // click outside: back
            return;
        }
        if (PrevArrow.HasPoint(d) && _board.HasPrev) { _board.ShowYear(_board.Year - 1); return; }
        if (NextArrow.HasPoint(d) && _board.HasNext) { _board.ShowYear(_board.Year + 1); return; }
        int i = _board.UpdateHover(mb.Position);
        if (i >= 0) _board.ZoomTo(i);
    }

    public void ShowZoom(Achievement a)
    {
        _zoom = a;
        _backZoom.Visible = true;
        _zoomTween?.Kill();
        _zoomTween = CreateTween();
        _zoomTween.TweenMethod(Callable.From<float>(k => { _zoomK = k; QueueRedraw(); }), 0f, 1f, 0.45f)
                  .SetDelay(0.2f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    public void HideZoom(bool instant = false)
    {
        _backZoom.Visible = false;
        _zoomTween?.Kill();
        if (instant || _zoom == null) { _zoom = null; _zoomK = 0; QueueRedraw(); return; }
        _zoomTween = CreateTween();
        _zoomTween.TweenMethod(Callable.From<float>(k => { _zoomK = k; QueueRedraw(); }), _zoomK, 0f, 0.25f);
        _zoomTween.TweenCallback(Callable.From(() => { _zoom = null; QueueRedraw(); }));
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        if (!_board.IsOpen) return;
        float s = S;
        DrawSetTransformMatrix(new Transform2D(0, Vector2.One * s, 0, Off));
        DrawPlaque();
        if (_zoom != null) DrawZoom(_zoom, _zoomK);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>"My Achievements | 2026" on a cream plaque hung from two strings,
    /// with arrows to the year before / after.</summary>
    private void DrawPlaque()
    {
        Rect2 r = Plaque;
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X;
        DrawLine(new Vector2(x + 90, y + 10), new Vector2(x + 150, y - 40), AchArt.Ink, 2.5f, true);
        DrawLine(new Vector2(x + w - 90, y + 10), new Vector2(x + w - 150, y - 40), AchArt.Ink, 2.5f, true);
        AchArt.Card(this, r, AchArt.Snow, 10, 4, new Vector2(10, 12), 0.4f);
        var inner = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = AchArt.Red };
        inner.SetBorderWidthAll(2);
        inner.SetCornerRadiusAll(6);
        DrawStyleBox(inner, r.Grow(-10));
        DrawString(PaperStyle.Abril, new Vector2(x, y + 66), "My Achievements", HorizontalAlignment.Center, w - 280, 46, AchArt.Ink);
        for (float yy = y + 28; yy < y + 72; yy += 8) DrawLine(new Vector2(x + w - 255, yy), new Vector2(x + w - 255, yy + 4), AchArt.Red, 2);
        DrawString(PaperStyle.Abril, new Vector2(x + w - 255, y + 68), _board.Year.ToString(), HorizontalAlignment.Center, 230, 50, AchArt.Red);
        DrawArrow(PrevArrow, -1, _board.HasPrev, _hoverPrev);
        DrawArrow(NextArrow, 1, _board.HasNext, _hoverNext);
        if (_board.HasPrev) DrawString(AchArt.JostSpaced, new Vector2(PrevArrow.Position.X - 110, y + 58), (_board.Year - 1).ToString(), HorizontalAlignment.Center, 100, 18, new Color(AchArt.Snow, 0.85f));
        if (_board.HasNext) DrawString(AchArt.JostSpaced, new Vector2(NextArrow.End.X + 10, y + 58), (_board.Year + 1).ToString(), HorizontalAlignment.Center, 100, 18, new Color(AchArt.Snow, 0.85f));
    }

    private void DrawArrow(Rect2 r, int dir, bool on, bool hover)
    {
        float cx = r.GetCenter().X, y = r.Position.Y;
        Vector2[] pts = dir < 0
            ? new[] { new Vector2(cx + 34, y + 26), new Vector2(cx - 4, y + 26), new Vector2(cx - 4, y + 8), new Vector2(cx - 44, y + 48), new Vector2(cx - 4, y + 88), new Vector2(cx - 4, y + 70), new Vector2(cx + 34, y + 70) }
            : new[] { new Vector2(cx - 34, y + 26), new Vector2(cx + 4, y + 26), new Vector2(cx + 4, y + 8), new Vector2(cx + 44, y + 48), new Vector2(cx + 4, y + 88), new Vector2(cx + 4, y + 70), new Vector2(cx - 34, y + 70) };
        float a = on ? 1f : 0.35f;
        var shadow = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) shadow[i] = pts[i] + new Vector2(5, 7);
        DrawColoredPolygon(shadow, new Color(AchArt.Ink, 0.4f * a));
        DrawColoredPolygon(pts, new Color(hover ? AchArt.Gold : on ? AchArt.Coral : AchArt.Snow, a));
        var outline = new Vector2[pts.Length + 1];
        pts.CopyTo(outline, 0);
        outline[^1] = pts[0];
        DrawPolyline(outline, new Color(AchArt.Ink, a), 3.5f, true);
    }

    /// <summary>The reading view: paper (big enough to read), the polaroid
    /// stapled at its bottom, and the stats card sliding in from the right.</summary>
    private void DrawZoom(Achievement a, float k)
    {
        Vector2 off = Off;
        float s = S;
        Transform2D design = new(0, Vector2.One * s, 0, off);
        // dim the board behind (whole window)
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(AchArt.Ink, 0.6f * k));
        float rise = (1 - k) * 60;

        // the story paper, a little turned, with the red pin on top
        Vector2 pc = PaperRect.GetCenter() + new Vector2(0, rise);
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(-1.2f), pc));
        var local = new Rect2(-PaperRect.Size / 2, PaperRect.Size);
        AchArt.Sheet(this, local, a.Story, 2.5f);
        if (a.Story == null)
        {
            DrawString(AchArt.Hand, local.Position + new Vector2(90, 120), a.Title, HorizontalAlignment.Left, -1, 34, AchArt.Teal);
            AchArt.Scribble(this, local.Position + new Vector2(90, 170), 440, 14, 34, a.Pages + 3);
        }
        AchArt.Pushpin(this, new Vector2(0, local.Position.Y + 22), 1.4f);

        // the polaroid, stapled at the bottom of the paper
        var (_, _, ph) = AchArt.PolaroidSize(PolaroidW);
        Vector2 polC = PolaroidPos + new Vector2(PolaroidW / 2, ph / 2 + rise * 1.3f);
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(2), polC));
        AchArt.Polaroid(this, new Vector2(-PolaroidW / 2, -ph / 2), PolaroidW, a.Photo, a.Title, 40);
        AchArt.Staple(this, new Vector2(0, -ph / 2 + 10), 70);

        // the stats card slides in from the side
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(0.8f), new Vector2((1 - k) * 700, 0)));
        DrawStatsCard(a);
        DrawSetTransformMatrix(design);
        DrawString(AchArt.Hand, new Vector2(CardRect.Position.X, CardRect.End.Y + 70), "pinned on your board", HorizontalAlignment.Center, CardRect.Size.X, 26, new Color(AchArt.Snow, 0.75f * k));
    }

    private void DrawStatsCard(Achievement a)
    {
        Rect2 r = CardRect;
        AchArt.Card(this, r, AchArt.Snow, 26, 4, new Vector2(12, 14), 0.4f);
        // teal header with the brass lock
        var head = new StyleBoxFlat { BgColor = AchArt.Teal, BorderColor = AchArt.Ink };
        head.SetBorderWidthAll(4);
        head.CornerRadiusTopLeft = head.CornerRadiusTopRight = 26;
        DrawStyleBox(head, new Rect2(r.Position, new Vector2(r.Size.X, 96)));
        for (float x = r.Position.X + 30; x < r.End.X - 30; x += 22)
            DrawLine(new Vector2(x, r.Position.Y + 8), new Vector2(x + 14, r.Position.Y + 88), new Color(1, 1, 1, 0.06f), 6);
        DrawString(PaperStyle.Abril, r.Position + new Vector2(38, 64), "Logbook Stats", HorizontalAlignment.Left, -1, 40, AchArt.Snow);
        AchArt.Padlock(this, new Vector2(r.End.X - 70, r.Position.Y + 52), 0.42f, false, false);

        float x0 = r.Position.X + 36, w = r.Size.X - 72, y = r.Position.Y + 150;
        DrawString(AchArt.JostBold, new Vector2(x0, y), a.Book?.Name ?? "", HorizontalAlignment.Left, w, 30, AchArt.Ink);
        DrawString(PaperStyle.Jost, new Vector2(x0, y + 34), "locked · read only", HorizontalAlignment.Left, -1, 20, AchArt.Brown);
        y += 62;
        void Row(string label, string sub, string value, bool small = false)
        {
            DrawLine(new Vector2(x0, y), new Vector2(x0 + w, y), new Color(AchArt.Ink, 0.25f), 2);
            DrawString(AchArt.JostSpaced, new Vector2(x0, y + 34), label, HorizontalAlignment.Left, w * 0.62f, 17, AchArt.Ink);
            if (sub != null) DrawString(AchArt.FrauncesItalic, new Vector2(x0, y + 60), sub, HorizontalAlignment.Left, -1, 18, AchArt.Brown);
            DrawString(PaperStyle.Abril, new Vector2(x0, y + (small ? 62 : 66)), value, HorizontalAlignment.Right, w, small ? 34 : 52, AchArt.Red);
            y += 82;
        }
        Row("ENTRIES", null, a.Entries.ToString());
        Row("PAGES", null, a.Pages.ToString());
        Row("LONGEST LOGGING STREAK", "days in a row", a.Streak.ToString());
        Row("TIMES YOU WROTE \u201CPROBLEM\u201D", a.Problems > 0 ? "and you beat them all" : "smooth sailing", a.Problems.ToString());
        Row("PINNED ON", null, a.PinnedOn.ToString("MMM d, yyyy"), true);

        Rect2 b = ReadButton;
        var box = new StyleBoxFlat { BgColor = _hoverRead ? AchArt.Gold : AchArt.Paper, BorderColor = AchArt.Ink };
        box.SetBorderWidthAll(3);
        box.SetCornerRadiusAll(12);
        DrawStyleBox(box, b);
        DrawString(AchArt.JostBold, b.Position + new Vector2(0, 41), "Read the logbook", HorizontalAlignment.Center, b.Size.X, 26, AchArt.Ink);
    }
}
