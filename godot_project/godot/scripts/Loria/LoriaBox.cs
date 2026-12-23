using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Loria;

/// <summary>
/// Loria talking: the text box at the bottom of the window with Loria standing
/// on it, and the spotlight (the window gets dark except what they point at,
/// circled by hand). The text is typed letter by letter; a click shows all of
/// it, the next click goes on. While it is open, nothing behind it can be
/// clicked.
/// Sizes are designed for a 1920 x 1080 window; U is the scale. A narrow
/// window (split screen) has its own, bigger scale so the text stays readable.
/// </summary>
public partial class LoriaBox : Control
{
    private const float LettersPerSecond = 42, FacePause = 0.45f;
    private static readonly Color Gold = new("F4E27A"), Muted = new("6B5A4C");

    /// <summary>What a step needs from the room or menu behind the box.</summary>
    public Func<Step, bool> CanShow = _ => true;             // called every frame until true, then while it shows
    public Action<string, List<Rect2>> Lights = (_, _) => { };
    public Func<string> PlayerName = () => "Compai";

    public bool Active { get; private set; }
    public Step Current => Active ? _steps[_index] : null;
    public int Index => _index;
    public int Count => _steps?.Length ?? 0;
    public bool Typed { get; private set; }                 // all the letters are out
    public bool Shown => _shown;                            // the menu behind is ready and the box is on screen

    private Step[] _steps;
    private int _index;
    private Action _done, _skip;
    private Action<bool> _answer;
    private Action<string> _named;
    private bool _canSkip, _shown;
    private float _wait, _clock, _fade, _drawIn;
    private string _text = "";
    private readonly List<Rect2> _lights = new();
    private Rect2 _box;
    private bool _right;                                    // the side Loria stands on now

    private ColorRect _shade;
    private ShaderMaterial _shadeLook;
    private DrawBox _loops, _paper;
    private Control _stage;                                 // Loria and the box (fades in as one)
    private LoriaSprite _loria;
    private Label _say;
    private Button _skipButton, _next, _yes, _no, _ok;
    private LineEdit _name;

    /// <summary>A control that draws with a function (redrawn every frame).</summary>
    private partial class DrawBox : Control
    {
        public Action<DrawBox> OnDraw;
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
        public override void _Process(double delta) { if (IsVisibleInTree()) QueueRedraw(); }
        public override void _Draw() => OnDraw?.Invoke(this);
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        Visible = false;

        _shadeLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/loria_spotlight.gdshader") };
        _shade = new ColorRect { Material = _shadeLook, MouseFilter = MouseFilterEnum.Ignore };
        _shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_shade);
        _loops = new DrawBox { OnDraw = DrawLoops };
        _loops.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_loops);

        _stage = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_stage);
        _loria = new LoriaSprite();
        _stage.AddChild(_loria);
        _paper = new DrawBox { OnDraw = DrawPaper };
        _paper.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _stage.AddChild(_paper);

        _say = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping, MouseFilter = MouseFilterEnum.Ignore };
        _say.AddThemeFontOverride("font", PaperStyle.Jost);
        _say.AddThemeColorOverride("font_color", PaperStyle.Ink);
        _stage.AddChild(_say);

        _skipButton = Plain("Skip", Muted, () => { if (_canSkip) End(_skip); });
        _next = Plain("Next", PaperStyle.Red, Advance);
        _next.AddThemeFontOverride("font", AchArt.JostBold);
        _yes = Answer("Yes", PaperStyle.Red, () => Reply(true));
        _no = Answer("No", AchArt.Teal, () => Reply(false));
        _ok = Answer("OK", PaperStyle.Red, SubmitName);
        _name = new LineEdit { PlaceholderText = "Write your name", MaxLength = 18, ContextMenuEnabled = false, CaretBlink = true };
        _name.AddThemeFontOverride("font", PaperStyle.Jost);
        _name.AddThemeColorOverride("font_color", PaperStyle.Ink);
        _name.AddThemeColorOverride("caret_color", PaperStyle.Red);
        _name.AddThemeColorOverride("font_placeholder_color", new Color(Muted, 0.7f));
        _name.TextSubmitted += _ => SubmitName();
        _stage.AddChild(_name);
    }

    private Button Plain(string text, Color color, Action pressed)
    {
        var b = new Button { Text = text, Flat = true, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
        foreach (string st in new[] { "normal", "hover", "pressed", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
        b.AddThemeFontOverride("font", PaperStyle.Jost);
        b.AddThemeColorOverride("font_color", color);
        b.AddThemeColorOverride("font_hover_color", PaperStyle.Ink);
        b.AddThemeColorOverride("font_pressed_color", PaperStyle.Ink);
        b.Pressed += pressed;
        _stage.AddChild(b);
        return b;
    }

    private Button Answer(string text, Color color, Action pressed)
    {
        Button b = Plain(text, AchArt.Snow, pressed);
        b.Flat = false;
        b.SetMeta("color", color);
        b.AddThemeFontOverride("font", AchArt.JostBold);
        b.AddThemeColorOverride("font_hover_color", AchArt.Snow);
        b.AddThemeColorOverride("font_pressed_color", AchArt.Snow);
        return b;
    }

    // ------------------------------------------------------------ playing

    /// <summary>Plays some steps. done: after the last one; skip: the Skip button or
    /// Esc (null = no Skip button, Esc does the same as done); answer: Yes / No;
    /// named: the name that was typed.</summary>
    public void Play(Step[] steps, Action done, Action skip = null, Action<bool> answer = null, Action<string> named = null)
    {
        _steps = steps;
        _done = done;
        _skip = skip ?? done;
        _canSkip = skip != null;
        _answer = answer;
        _named = named;
        Active = Visible = true;
        Go(0);
    }

    private void Go(int i)
    {
        if (i >= _steps.Length) { End(_done); return; }
        _index = i;
        Step s = _steps[i];
        _text = "";
        foreach (var (_, text) in s.Says) _text += Fill(text);
        _say.Text = _text;
        _say.VisibleCharacters = 0;
        Typed = _shown = false;
        _wait = _clock = _drawIn = _fade = 0;
        _loria.Mood = s.Says[0].Mood;
        _loria.Restart();
        Refresh();
    }

    /// <summary>"#name" becomes your name and "#key.undo" the key of that shortcut.</summary>
    private string Fill(string text) => Shortcuts.Fill(text.Replace("#name", PlayerName()));

    private void End(Action then)
    {
        Active = Visible = _shown = false;
        _loria.Talking = false;
        _name.ReleaseFocus();
        then?.Invoke();
    }

    /// <summary>Closes without calling anything (the app is leaving).</summary>
    public void Cancel() { if (Active) End(null); }

    /// <summary>A click (or Space / Enter): all the text at once, then the next step.</summary>
    public void Advance()
    {
        if (!Active || !_shown) return;
        if (!Typed) { Finish(); return; }
        if (Current.YesNo || Current.NameField) return;
        Go(_index + 1);
    }

    public void Reply(bool yes)
    {
        if (!Active || !Typed || !Current.YesNo) return;
        Action<bool> answer = _answer;
        End(null);
        answer?.Invoke(yes);
    }

    public void SubmitName()
    {
        if (!Active || !Typed || !Current.NameField) return;
        _named?.Invoke(_name.Text.Trim());
        _name.ReleaseFocus();
        Go(_index + 1);
    }

    /// <summary>What was typed in the name field (also set by the developer test drive).</summary>
    public string TypedName { get => _name.Text; set => _name.Text = value; }

    private void Finish()
    {
        Typed = true;
        _say.VisibleCharacters = -1;
        _loria.Mood = Current.Says[^1].Mood;
        _loria.Talking = false;
        Refresh();
        if (Current.NameField) { _name.GrabFocus(); _name.SelectAll(); }
    }

    private void Refresh()
    {
        Step s = _steps[_index];
        _yes.Visible = _no.Visible = s.YesNo;
        _ok.Visible = _name.Visible = s.NameField;
        _yes.Disabled = _no.Disabled = _ok.Disabled = !Typed;
        _yes.Modulate = _no.Modulate = _ok.Modulate = _name.Modulate = new Color(1, 1, 1, Typed ? 1 : 0);
        _next.Visible = Typed && !s.YesNo && !s.NameField;
        _skipButton.Visible = _canSkip;
    }

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    {
        if (!Active) return;
        float dt = (float)delta;
        bool ready = CanShow(Current);
        if (!Active) return;
        _lights.Clear();
        if (ready || _shown) Lights(Current.Light, _lights);
        _lights.RemoveAll(r => r.Size.X < 2 || r.Size.Y < 2);
        if (!_shown)
        {
            _wait += dt;
            if (!ready && _wait < 4f) { _stage.Modulate = Colors.Transparent; Shade(0); return; }
            _shown = true;
            ChoosePlace();
        }
        _fade = Mathf.Min(1, _fade + dt / 0.18f);
        _drawIn += dt;
        _stage.Modulate = new Color(1, 1, 1, _fade);
        Shade(_index > 0 && _steps[_index - 1].Light != "" ? 1 : _fade);
        Type(dt);
        Place();
        if (Typed && Current.NameField && !_name.HasFocus()) _name.GrabFocus();
    }

    /// <summary>Letters come out one by one; Loria changes face with the text.</summary>
    private void Type(float dt)
    {
        if (Typed) return;
        _clock += dt;
        float t = _clock;
        int n = 0;
        for (int i = 0; i < Current.Says.Length; i++)
        {
            int len = Fill(Current.Says[i].Text).Length;
            float time = len / LettersPerSecond;
            if (t < time)
            {
                _loria.Mood = Current.Says[i].Mood;
                _loria.Talking = true;
                _say.VisibleCharacters = n + (int)(t * LettersPerSecond);
                return;
            }
            n += len;
            t -= time;
            if (i == Current.Says.Length - 1) break;
            if (t < FacePause) { _say.VisibleCharacters = n; _loria.Talking = false; return; }
            t -= FacePause;
        }
        Finish();
    }

    private void Shade(float alpha)
    {
        int n = Mathf.Min(8, _lights.Count);
        _shade.Visible = n > 0 && alpha > 0;
        if (!_shade.Visible) return;
        var v = new Vector4[8];
        for (int i = 0; i < n; i++) v[i] = new Vector4(_lights[i].Position.X, _lights[i].Position.Y, _lights[i].Size.X, _lights[i].Size.Y);
        _shadeLook.SetShaderParameter("size", Size);
        _shadeLook.SetShaderParameter("lights", v);
        _shadeLook.SetShaderParameter("count", n);
        _shadeLook.SetShaderParameter("radius", 24 * U);
        _shade.Color = new Color(1, 1, 1, alpha);
    }

    // ------------------------------------------------------------ layout

    private bool Narrow => Size.X / Mathf.Max(1, Size.Y) < 1.3f;
    /// <summary>1 in a 1920 x 1080 window; a narrow window is designed 960 wide.</summary>
    public float U => Narrow ? Size.X / 960f : Mathf.Min(Size.X / 1920f, Size.Y / 1080f);
    private float BoxWidth => (Narrow ? 900 : 980) * U;
    private float LoriaWidth => (Narrow ? 400 : 560) * U;
    private int TextSize => Mathf.RoundToInt((Narrow ? 28 : 32) * U);
    private float _bottom;                 // distance from the box to the bottom of the window

    private float TextHeight => Mathf.Max((Narrow ? 76 : 86) * U, PaperStyle.Jost.GetMultilineStringSize(_text, HorizontalAlignment.Left, BoxWidth - 76 * U, TextSize).Y + 4 * U);
    private bool Asks => Current.YesNo || Current.NameField;
    private float BoxHeight => TextHeight + (36 + 18 + (Asks ? 82 : 0) + (Asks && !_canSkip ? 12 : 52)) * U;

    private Rect2 BoxAt(bool right, float bottom)
    {
        float side = (Narrow ? 30 : 56) * U, h = BoxHeight;
        return new Rect2(right ? Size.X - side - BoxWidth : side, Size.Y - bottom - h, BoxWidth, h);
    }
    private Rect2 LoriaAt(Rect2 box, bool right)
    {
        var size = new Vector2(LoriaWidth, LoriaWidth * LoriaSprite.Full.Size.Y / LoriaSprite.Full.Size.X);
        return new Rect2(right ? box.End.X + (Narrow ? 0 : 30 * U) - size.X : box.Position.X - 20 * U, box.Position.Y + 8 * U - size.Y, size);
    }

    /// <summary>Loria stands where the script says, unless the box or Loria would
    /// cover what is lit up: then the place that covers the least.</summary>
    private void ChoosePlace()
    {
        bool wanted = Current.Side == Side.Right;
        float low = (Narrow ? 26 : 40) * U, high = (Narrow ? 330 : 352) * U;
        float best = float.MaxValue;
        var heights = new List<float> { Current.High ? high : low, Current.High ? low : high };
        if (Narrow) { heights.Add(Size.Y * 0.4f); heights.Add(Size.Y * 0.55f); }
        foreach (float bottom in heights)
            foreach (bool right in new[] { wanted, !wanted })
            {
                if (LoriaAt(BoxAt(right, bottom), right).Position.Y < 0) continue;      // the head must fit in the window
                float cost = Covered(right, bottom) + (right != wanted ? 0.03f : 0) + 0.02f * heights.IndexOf(bottom);
                if (cost >= best) continue;
                best = cost;
                _right = right;
                _bottom = bottom;
            }
    }

    /// <summary>How much of what is lit up the box and Loria cover (0 = nothing).</summary>
    private float Covered(bool right, float bottom)
    {
        Rect2 box = BoxAt(right, bottom), who = LoriaAt(box, right);
        var body = new Rect2(who.Position + who.Size * new Vector2(0.08f, 0.03f), who.Size * new Vector2(0.6f, 0.97f));
        float worst = 0;
        foreach (Rect2 l in _lights)
            worst = Mathf.Max(worst, (l.Intersection(box).Area + l.Intersection(body).Area) / l.Area);
        return worst;
    }

    /// <summary>For the developer test drive: the same number now, and what is lit up.</summary>
    public float CoveredNow => Covered(_right, _bottom);
    public IReadOnlyList<Rect2> LitUp => _lights;

    private Vector2 _sizeBefore;

    private void Place()
    {
        if (_sizeBefore != Size) { _sizeBefore = Size; ChoosePlace(); }
        float u = U;
        Rect2 b = _box = BoxAt(_right, _bottom);
        Rect2 who = LoriaAt(b, _right);
        _loria.Position = who.Position;
        _loria.Size = who.Size;
        _say.Position = b.Position + new Vector2(38, 34) * u;
        _say.Size = new Vector2(b.Size.X - 76 * u, TextHeight);
        _say.AddThemeFontSizeOverride("font_size", TextSize);

        float foot = b.End.Y - 60 * u, ask = _say.Position.Y + TextHeight + 12 * u;
        Put(_skipButton, new Rect2(b.Position.X + 38 * u, foot, 60 * u, 44 * u), 22 * u);
        Put(_next, new Rect2(b.End.X - 130 * u, foot, 66 * u, 44 * u), 24 * u);
        Put(_yes, new Rect2(b.Position.X + 38 * u, ask, 140 * u, 60 * u), 28 * u);
        Put(_no, new Rect2(b.Position.X + 194 * u, ask, 140 * u, 60 * u), 28 * u);
        Put(_ok, new Rect2(b.End.X - 178 * u, ask, 140 * u, 60 * u), 28 * u);
        _name.Position = new Vector2(b.Position.X + 38 * u, ask);
        _name.Size = new Vector2(b.Size.X - 76 * u - 156 * u, 60 * u);
        _name.AddThemeFontSizeOverride("font_size", (int)(30 * u));
        if (_styledFor != u) Style(u);
    }

    private static void Put(Button b, Rect2 r, float size)
    {
        b.Position = r.Position;
        b.Size = r.Size;
        b.AddThemeFontSizeOverride("font_size", (int)size);
    }

    private float _styledFor;

    private void Style(float u)
    {
        _styledFor = u;
        StyleBoxFlat Card(Color bg, float border, float radius, float shadow)
        {
            var box = new StyleBoxFlat { BgColor = bg, BorderColor = PaperStyle.Ink, ContentMarginLeft = 18 * u, ContentMarginRight = 18 * u };
            box.SetBorderWidthAll((int)Mathf.Max(1, border * u));
            box.SetCornerRadiusAll((int)(radius * u));
            if (shadow > 0) { box.ShadowColor = new Color(0.12f, 0.06f, 0.05f, 0.5f); box.ShadowSize = 1; box.ShadowOffset = new Vector2(shadow, shadow + 1) * u; }
            return box;
        }
        foreach (Button b in new[] { _yes, _no, _ok })
        {
            Color c = b.GetMeta("color").AsColor();
            foreach (string st in new[] { "normal", "disabled" }) b.AddThemeStyleboxOverride(st, Card(c, 3, 10, 4));
            b.AddThemeStyleboxOverride("hover", Card(c.Lightened(0.15f), 3, 10, 4));
            b.AddThemeStyleboxOverride("pressed", Card(c.Darkened(0.15f), 3, 10, 1));
        }
        _name.AddThemeStyleboxOverride("normal", Card(AchArt.White, 3, 10, 0));
        _name.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _paperLook = Card(AchArt.Snow, 4, 16, 10);
    }
    private StyleBoxFlat _paperLook;

    // ------------------------------------------------------------ drawing

    private void DrawPaper(DrawBox c)
    {
        if (!_shown || _paperLook == null) return;
        float u = U;
        Rect2 b = _box;
        c.DrawStyleBox(_paperLook, b);

        // the washi tape with the name
        var size = new Vector2(196, 52) * u;
        c.DrawSetTransform(b.Position + new Vector2(30, -27) * u, Mathf.DegToRad(-2), Vector2.One);
        var tape = new List<Vector2>();
        for (int i = 0; i <= 6; i++) tape.Add(new Vector2(i % 2 * 4 * u, size.Y * i / 6));
        for (int i = 6; i >= 0; i--) tape.Add(new Vector2(size.X - i % 2 * 4 * u, size.Y * i / 6));
        c.DrawColoredPolygon(tape.ToArray(), AchArt.Teal);
        for (float x = 8; x < 180; x += 19)
            c.DrawLine(new Vector2(x, 50) * u, new Vector2(x + 22, 2) * u, new Color("3C89A4"), 5 * u, true);
        c.Write(AchArt.JostSpaced, new Vector2(0, 36) * u, "LORIA", HorizontalAlignment.Center, size.X, (int)(27 * u), AchArt.Snow);
        c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);

        if (_steps.Length > 2)
            c.Write(PaperStyle.Jost, new Vector2(b.Position.X + (_canSkip ? 118 : 38) * u, b.End.Y - 30 * u), $"{_index + 1} of {_steps.Length}", HorizontalAlignment.Left, -1, (int)(22 * u), Muted);
        if (_canSkip)
            c.DrawLine(new Vector2(b.Position.X + 46 * u, b.End.Y - 24 * u), new Vector2(b.Position.X + 90 * u, b.End.Y - 24 * u), Muted, 1.5f * u);
        if (_next.Visible)
        {
            float nudge = (0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 7)) * 6 * u;
            Vector2 a = new(b.End.X - 58 * u + nudge, b.End.Y - 38 * u);
            c.DrawColoredPolygon(new[] { a + new Vector2(0, -8) * u, a + new Vector2(14, 0) * u, a + new Vector2(0, 8) * u }, PaperStyle.Red);
        }
    }

    /// <summary>Hand-drawn loops around the lights (three pen strokes that draw themselves in).</summary>
    private void DrawLoops(DrawBox c)
    {
        if (!_shown) return;
        float u = U;
        for (int l = 0; l < _lights.Count; l++)
        {
            Rect2 r = _lights[l];
            var rng = new RandomNumberGenerator { Seed = (ulong)(_index * 31 + l * 7 + 11) };
            Vector2 radius = r.Size / 2 + new Vector2(10, 10) * u, center = r.GetCenter();
            float square = 2 / Mathf.Clamp(Mathf.Min(r.Size.X, r.Size.Y) / (28 * u), 6, 12);
            for (int pass = 0; pass < 3; pass++)
            {
                const int n = 40;
                float a0 = rng.Randf() * Mathf.Tau, wobble = rng.Randf() * 6;
                float done = Mathf.Clamp((_drawIn - 0.1f - pass * 0.12f) / 0.55f, 0, 1);
                done = 1 - (1 - done) * (1 - done);
                int total = (int)(n * (pass > 0 ? 1.02f : 1.1f));
                var pts = new Vector2[total + 1];
                for (int i = 0; i <= total; i++)
                {
                    float a = a0 + i / (float)n * Mathf.Tau, k = 1 + 0.012f * Mathf.Sin(a * 2 + wobble) + pass * 0.012f;
                    float co = Mathf.Cos(a), si = Mathf.Sin(a);
                    var p = new Vector2(Mathf.Sign(co) * Mathf.Pow(Mathf.Abs(co), square), Mathf.Sign(si) * Mathf.Pow(Mathf.Abs(si), square)) * radius * k;
                    pts[i] = center + p + new Vector2(rng.RandfRange(-2.5f, 2.5f), rng.RandfRange(-2.5f, 2.5f)) * u;
                }
                Vector2[] curve = Smooth(pts);
                int shown = (int)(curve.Length * done);
                if (shown >= 2) c.DrawPolyline(curve[..shown], new Color(Gold, pass > 0 ? 0.7f : 1), (pass > 0 ? 3 : 6) * u, true);
            }
        }
    }

    /// <summary>Rounds a line of points (Catmull-Rom, 5 points per stretch).</summary>
    private static Vector2[] Smooth(Vector2[] p)
    {
        var o = new Vector2[(p.Length - 1) * 5 + 1];
        for (int i = 0; i < p.Length - 1; i++)
            for (int k = 0; k < 5; k++)
                o[i * 5 + k] = p[i].CubicInterpolate(p[i + 1], p[Math.Max(0, i - 1)], p[Math.Min(p.Length - 1, i + 2)], k / 5f);
        o[^1] = p[^1];
        return o;
    }

    // ------------------------------------------------------------ input

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Advance();
        if (ev is InputEventMouseButton) AcceptEvent();
    }

    /// <summary>Keys go to Loria first (the menus behind must not react): the next
    /// line, or skip. Letters reach the name field.</summary>
    public override void _Input(InputEvent ev)
    {
        if (!Active || ev is not (InputEventKey or InputEventMouseButton)) return;
        bool typing = Typed && Current.NameField;
        if (Shortcuts.Hit(ev, "loria.skip") || (typing && ev is InputEventKey { Keycode: Key.Escape }))
        {
            GetViewport().SetInputAsHandled();
            if (Current.NameField) return;
            if (Current.YesNo && !_canSkip) { if (!Typed) Finish(); Reply(false); }
            else End(_skip);
            return;
        }
        if (typing) return;
        bool next = Shortcuts.Hit(ev, "loria.next");
        if (next || ev is InputEventKey) GetViewport().SetInputAsHandled();
        if (next) Advance();
    }
}
