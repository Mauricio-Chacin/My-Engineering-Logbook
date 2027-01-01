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
    private NotePad _pad;
    /// <summary>The tag to write a small achievement.</summary>
    public SmallWinTag Tag { get; private set; }
    public bool Writing => Tag.Visible;
    /// <summary>Small achievements go on this year's board, if there is a logbook to put them on.</summary>
    public bool CanAdd { get; private set; }
    private Achievement _zoom;
    private float _zoomK;                     // 0..1: the reading view fading / sliding in
    private Tween _zoomTween;
    private bool _hoverPrev, _hoverNext, _hoverRead, _hoverAloud, _reading;

    private static bool SpeakerOn => Prefs.Now.Access.Speaker;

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
        _back = CustomizeUi.KeyChip("back to desk", () => _board.Close(), "right", "back");
        AddChild(_back);
        _backZoom = CustomizeUi.KeyChip("back to the board", () => _board.Unzoom(), "back");
        _backZoom.Visible = false;
        AddChild(_backZoom);
        _pad = new NotePad();
        _pad.Pressed += () => { if (!Writing) Tag.Take(_pad.TopNote); };
        AddChild(_pad);
        Tag = new SmallWinTag { Visible = false };
        Tag.Changed += _board.Refresh;
        AddChild(Tag);
    }

    public void Appear()
    {
        CanAdd = SmallWins.OpenBooks.Count > 0;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.25f);
    }

    // ------------------------------------------------------------ layout (design coordinates)

    private static readonly Rect2 Plaque = new(960 - 410, 34, 820, 96);
    private static Rect2 PrevArrow => new(Plaque.Position.X - 130, Plaque.Position.Y, 100, 96);
    private static Rect2 NextArrow => new(Plaque.End.X + 30, Plaque.Position.Y, 100, 96);

    /// <summary>Where the parts of the reading view go, for the shape of the window.</summary>
    private readonly record struct ZoomLayout(bool Tall, Rect2 Paper, Vector2 Polaroid, float PolaroidW, Rect2 Card, Rect2 Read, Rect2 Aloud);

    /// <summary>
    /// The paper is as tall as the window allows, so the story is easy to read,
    /// and the polaroid is stapled to its side, never over the writing.
    ///   Wide window:              paper | stats card
    ///   Tall window (split screen): bigger paper | narrow stats card, polaroid under it
    /// </summary>
    private ZoomLayout Layout()
    {
        const float pageShape = 700f / 980f;
        Vector2 window = Size / S;                              // the whole window in design units
        float top = -Off.Y / S, bottom = top + window.Y;
        if (window.Y > window.X * 0.9f)
        {
            float h = Mathf.Min(window.Y - 190, 1260 / pageShape), w = h * pageShape;
            float y = (top + 110 + bottom - 50 - h) / 2, x = 50 + (1260 - w) / 2;
            var card = new Rect2(x + w + 40, y + 140, 500, Mathf.Min(1060, h - 770));     // under Loria's phone
            var button = new Rect2(card.Position.X + 30, card.End.Y - 120, card.Size.X - 60, 90);
            var above = new Rect2(button.Position - new Vector2(0, 108), button.Size);
            return new ZoomLayout(true, new Rect2(x, y, w, h), new Vector2(x + w - 62, y + h - 590), 480,
                                  card, SpeakerOn ? above : button, SpeakerOn ? button : default);
        }
        float ph = window.Y - 50, pw = ph * pageShape;
        if (pw > 760) { pw = 760; ph = pw / pageShape; }
        float py = (top + bottom - ph) / 2;
        var stats = new Rect2(1235, 172, 640, 740);
        return new ZoomLayout(false, new Rect2(275, py, pw, ph), new Vector2(275 + pw - 52, py + ph - 370), 250,
                              stats, new Rect2(stats.Position.X + 36, stats.End.Y - 92, stats.Size.X - 72, 62),
                              SpeakerOn ? new Rect2(stats.Position.X + 36, stats.End.Y + 26, stats.Size.X - 72, 62) : default);
    }

    public override void _Process(double delta)
    {
        if (!_board.IsOpen) return;
        float s = S;
        bool tall = Layout().Tall;                                             // half a window: bigger letters
        float big = s * (tall ? 2f : 1.25f), low = tall ? Off.Y + 1180 * s : Off.Y + 1030 * s;
        _back.Scale = _backZoom.Scale = Vector2.One * big;
        _back.Position = new Vector2(Off.X + 30 * s, low);
        _back.Visible = _zoom == null;
        // the pad: on the wall at the right of the board, or under it in half a window
        _pad.Visible = _zoom == null && CanAdd && _board.Year == DateTime.Now.Year;
        _pad.Taken = Tag.IsNew;
        _pad.Scale = Vector2.One * s * (tall ? 1.3f : 1);
        _pad.Position = new Vector2(Size.X - Off.X - 32 * s, tall ? Mathf.Min(Off.Y + 1225 * s + _pad.Size.Y * _pad.Scale.Y, Size.Y - 10 * s) : Off.Y + 1040 * s) - _pad.Size * _pad.Scale;
        Tag.Place(s * (tall ? 1.7f : 1), Size);
        _backZoom.Position = new Vector2(Off.X + 30 * s, 18 * s);

        Vector2 m = GetLocalMousePosition();
        Vector2 d = Design(m);
        bool prev = _hoverPrev, next = _hoverNext, read = _hoverRead, aloud = _hoverAloud, reading = _reading;
        _hoverPrev = _zoom == null && !Writing && _board.HasPrev && PrevArrow.HasPoint(d);
        _hoverNext = _zoom == null && !Writing && _board.HasNext && NextArrow.HasPoint(d);
        _hoverRead = _zoom != null && _zoomK > 0.9f && Layout().Read.HasPoint(d);
        _hoverAloud = _zoom != null && _zoomK > 0.9f && Layout().Aloud.HasPoint(d);
        _reading = SpeakerOn && Speaker.Now.Reading;
        int hover = _zoom == null ? _board.UpdateHover(m) : -1;
        MouseDefaultCursorShape = hover >= 0 || (_zoom == null && _board.Canvas.HoverNote != null) || _hoverPrev || _hoverNext || _hoverRead || _hoverAloud ? CursorShape.PointingHand : CursorShape.Arrow;
        if (prev != _hoverPrev || next != _hoverNext || read != _hoverRead || aloud != _hoverAloud || reading != _reading) QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (_board.UseKey(ev)) { AcceptEvent(); return; }           // a mouse button or the wheel can be a shortcut
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        Vector2 d = Design(mb.Position);
        AcceptEvent();
        if (Writing) return;
        if (_zoom != null)
        {
            if (_hoverRead) _board.Read(_zoom);
            else if (_hoverAloud) ReadOutLoud();
            else if (Layout() is var l && !l.Card.HasPoint(d) && !l.Paper.Grow(20).HasPoint(d)) _board.Unzoom();   // click outside: back
            return;
        }
        if (PrevArrow.HasPoint(d) && _board.HasPrev) { _board.ShowYear(_board.Year - 1); return; }
        if (NextArrow.HasPoint(d) && _board.HasNext) { _board.ShowYear(_board.Year + 1); return; }
        int i = _board.UpdateHover(mb.Position);
        if (_board.Canvas.HoverNote is { } note) Tag.Open(note);
        else if (i >= 0) _board.ZoomTo(i);
    }

    /// <summary>The speaker reads the story of the zoomed achievement; again = stop.</summary>
    public void ReadOutLoud()
    {
        if (_zoom is not { } a) return;
        if (Speaker.Now.Reading) Speaker.Now.StopReading();
        else Speaker.Now.Read(a.Words(), () => _zoom == a);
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
        this.Write(PaperStyle.Abril, new Vector2(x, y + 66), "My Achievements", HorizontalAlignment.Center, w - 280, 46, AchArt.Ink, scale: S);
        for (float yy = y + 28; yy < y + 72; yy += 8) DrawLine(new Vector2(x + w - 255, yy), new Vector2(x + w - 255, yy + 4), AchArt.Red, 2);
        this.Write(PaperStyle.Abril, new Vector2(x + w - 255, y + 68), _board.Year.ToString(), HorizontalAlignment.Center, 230, 50, AchArt.Red, scale: S);
        DrawArrow(PrevArrow, -1, _board.HasPrev, _hoverPrev);
        DrawArrow(NextArrow, 1, _board.HasNext, _hoverNext);
        if (_board.HasPrev) this.Write(AchArt.JostSpaced, new Vector2(PrevArrow.Position.X - 110, y + 58), (_board.Year - 1).ToString(), HorizontalAlignment.Center, 100, 18, new Color(AchArt.Snow, 0.85f), scale: S);
        if (_board.HasNext) this.Write(AchArt.JostSpaced, new Vector2(NextArrow.End.X + 10, y + 58), (_board.Year + 1).ToString(), HorizontalAlignment.Center, 100, 18, new Color(AchArt.Snow, 0.85f), scale: S);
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
        ZoomLayout l = Layout();

        // the story paper, a little turned, with the red pin on top
        Vector2 pc = l.Paper.GetCenter() + new Vector2(0, rise);
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(-0.5f), pc));
        var local = new Rect2(-l.Paper.Size / 2, l.Paper.Size);
        AchArt.Sheet(this, local, a.Story, 2.5f);
        if (a.Story == null)
        {
            float u = local.Size.X / 620;
            this.Write(AchArt.Hand, local.Position + new Vector2(90, 120) * u, a.Title, HorizontalAlignment.Left, -1, (int)(34 * u), AchArt.Teal, scale: S);
            AchArt.Scribble(this, local.Position + new Vector2(90, 170) * u, 440 * u, 14, 34 * u, a.Pages + 3);
        }
        AchArt.Pushpin(this, new Vector2(0, local.Position.Y + 22), 1.4f);

        // the polaroid, stapled by its left edge to the bottom of the paper's side
        float pol = l.PolaroidW;
        var (_, _, ph) = AchArt.PolaroidSize(pol);
        Vector2 polC = l.Polaroid + new Vector2(pol / 2, ph / 2 + rise * 1.3f);
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(2), polC));
        AchArt.Polaroid(this, new Vector2(-pol / 2, -ph / 2), pol, a.Photo, a.Title, pol * 0.12f);
        AchArt.Staple(this, new Vector2(-pol / 2 + pol * 0.09f, -ph / 2 + 12), pol * 0.2f);

        // the stats card slides in from the side
        DrawSetTransformMatrix(design * new Transform2D(Mathf.DegToRad(0.8f), new Vector2((1 - k) * 700, 0)));
        if (l.Tall) DrawTallStatsCard(a, l);
        else DrawStatsCard(a, l);
        DrawSetTransformMatrix(design);
        if (!l.Tall) this.Write(AchArt.Hand, new Vector2(l.Card.Position.X, l.Card.End.Y + (SpeakerOn ? 130 : 70)), "pinned on your board", HorizontalAlignment.Center, l.Card.Size.X, 26, new Color(AchArt.Snow, 0.75f * k), scale: S);
    }

    /// <summary>The stats card of a split-screen window: narrow, with big letters
    /// (the window is half as wide, so everything is shown at half size).</summary>
    private void DrawTallStatsCard(Achievement a, ZoomLayout l)
    {
        Rect2 r = l.Card;
        AchArt.Card(this, r, AchArt.Snow, 30, 5, new Vector2(12, 14), 0.4f);
        var head = new StyleBoxFlat { BgColor = AchArt.Teal, BorderColor = AchArt.Ink };
        head.SetBorderWidthAll(5);
        head.CornerRadiusTopLeft = head.CornerRadiusTopRight = 30;
        DrawStyleBox(head, new Rect2(r.Position, new Vector2(r.Size.X, 116)));
        this.Write(PaperStyle.Abril, r.Position + new Vector2(0, 78), "Logbook Stats", HorizontalAlignment.Center, r.Size.X, 54, AchArt.Snow, scale: S);

        float x = r.Position.X + 32, w = r.Size.X - 64, y = r.Position.Y + 176;
        AchArt.DrawFitted(this, AchArt.JostBold, a.Book?.Name ?? "", new Vector2(x, y), w, 40, AchArt.Ink);
        y += 26;
        (string label, string value)[] rows =
        {
            ("ENTRIES", a.Entries.ToString()), ("PAGES", a.Pages.ToString()), ("BEST STREAK", a.Streak.ToString()),
            ("\u201CPROBLEM\u201D", a.Problems.ToString()), ("PINNED", a.PinnedOn.ToString("MMM d, yyyy")),
        };
        float gap = (l.Read.Position.Y - 20 - y) / rows.Length;
        foreach (var (label, value) in rows)
        {
            DrawLine(new Vector2(x, y), new Vector2(x + w, y), new Color(AchArt.Ink, 0.25f), 3);
            float line = y + gap * 0.62f;
            this.Write(AchArt.JostSpaced, new Vector2(x, line), label, HorizontalAlignment.Left, -1, 27, AchArt.Ink, scale: S);
            this.Write(PaperStyle.Abril, new Vector2(x, line + 6), value, HorizontalAlignment.Right, w, value.Length > 6 ? 38 : 64, AchArt.Red, scale: S);
            y += gap;
        }
        DrawButton(l.Read, 36, "Read the logbook", _hoverRead);
        if (SpeakerOn) DrawButton(l.Aloud, 36, AloudText, _hoverAloud);
    }

    private string AloudText => _reading ? "Stop reading" : "Read it out loud";

    private void DrawButton(Rect2 b, int size, string text, bool hover)
    {
        var box = new StyleBoxFlat { BgColor = hover ? AchArt.Gold : AchArt.Paper, BorderColor = AchArt.Ink };
        box.SetBorderWidthAll(3);
        box.SetCornerRadiusAll(12);
        DrawStyleBox(box, b);
        this.Write(AchArt.JostBold, b.Position + new Vector2(0, b.Size.Y / 2 + size * 0.38f), text, HorizontalAlignment.Center, b.Size.X, size, AchArt.Ink, scale: S);
    }

    private void DrawStatsCard(Achievement a, ZoomLayout l)
    {
        Rect2 r = l.Card;
        AchArt.Card(this, r, AchArt.Snow, 26, 4, new Vector2(12, 14), 0.4f);
        // teal header with the brass lock
        var head = new StyleBoxFlat { BgColor = AchArt.Teal, BorderColor = AchArt.Ink };
        head.SetBorderWidthAll(4);
        head.CornerRadiusTopLeft = head.CornerRadiusTopRight = 26;
        DrawStyleBox(head, new Rect2(r.Position, new Vector2(r.Size.X, 96)));
        for (float x = r.Position.X + 30; x < r.End.X - 30; x += 22)
            DrawLine(new Vector2(x, r.Position.Y + 8), new Vector2(x + 14, r.Position.Y + 88), new Color(1, 1, 1, 0.06f), 6);
        this.Write(PaperStyle.Abril, r.Position + new Vector2(38, 64), "Logbook Stats", HorizontalAlignment.Left, -1, 40, AchArt.Snow, scale: S);
        AchArt.Padlock(this, new Vector2(r.End.X - 70, r.Position.Y + 52), 0.42f, false, false);

        float x0 = r.Position.X + 36, w = r.Size.X - 72, y = r.Position.Y + 150;
        this.Write(AchArt.JostBold, new Vector2(x0, y), a.Book?.Name ?? "", HorizontalAlignment.Left, w, 30, AchArt.Ink, scale: S);
        this.Write(PaperStyle.Jost, new Vector2(x0, y + 34), "locked · read only", HorizontalAlignment.Left, -1, 20, AchArt.Brown, scale: S);
        y += 62;
        void Row(string label, string sub, string value, bool small = false)
        {
            DrawLine(new Vector2(x0, y), new Vector2(x0 + w, y), new Color(AchArt.Ink, 0.25f), 2);
            this.Write(AchArt.JostSpaced, new Vector2(x0, y + 34), label, HorizontalAlignment.Left, w * 0.62f, 17, AchArt.Ink, scale: S);
            if (sub != null) this.Write(AchArt.FrauncesItalic, new Vector2(x0, y + 60), sub, HorizontalAlignment.Left, -1, 18, AchArt.Brown, scale: S);
            this.Write(PaperStyle.Abril, new Vector2(x0, y + (small ? 62 : 66)), value, HorizontalAlignment.Right, w, small ? 34 : 52, AchArt.Red, scale: S);
            y += 82;
        }
        Row("ENTRIES", null, a.Entries.ToString());
        Row("PAGES", null, a.Pages.ToString());
        Row("LONGEST LOGGING STREAK", "days in a row", a.Streak.ToString());
        Row("TIMES YOU WROTE \u201CPROBLEM\u201D", a.Problems > 0 ? "and you beat them all" : "smooth sailing", a.Problems.ToString());
        Row("PINNED ON", null, a.PinnedOn.ToString("MMM d, yyyy"), true);

        DrawButton(l.Read, 26, "Read the logbook", _hoverRead);
        if (SpeakerOn) DrawButton(l.Aloud, 26, AloudText, _hoverAloud);
    }
}
