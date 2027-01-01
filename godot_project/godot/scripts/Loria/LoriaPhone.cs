using System;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Loria;

/// <summary>
/// The phone at the top right of every menu, with Loria on the screen: click it
/// and they explain the menu. It rings the first time you open a menu, and
/// Loria falls asleep on it when nothing happens for a while.
/// </summary>
public partial class LoriaPhone : Control
{
    public event Action Pressed;
    public bool Ringing;
    public bool Asleep;

    private static readonly Vector2 Drawn = new(96, 140);     // the size it was designed at
    private LoriaSprite _face;
    private Control _screen;
    private float _time, _hover;
    private bool _mouse;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _screen = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_screen);
        _face = new LoriaSprite { View = LoriaSprite.Face };
        _screen.AddChild(_face);
        MouseEntered += () => _mouse = true;
        MouseExited += () => _mouse = false;
    }

    /// <summary>u = scale of the window (see LoriaBox.U).</summary>
    public void Place(Vector2 window, float u, bool narrow)
    {
        Size = (narrow ? new Vector2(82, 120) : new Vector2(98, 143)) * u;
        PivotOffset = Size * new Vector2(0.5f, 0.6f);
        Position = new Vector2(window.X - 16 * u - Size.X, 14 * u);
        float k = Size.X / Drawn.X;
        _screen.Position = new Vector2(14.3f, 23.3f) * k;
        _screen.Size = new Vector2(67.4f, 87.4f) * k;
        _face.Size = _screen.Size;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) { _mouse = false; return; }
        _time += (float)delta;
        _hover = Mathf.MoveToward(_hover, _mouse ? 1 : 0, (float)delta * 8);
        _face.Mood = _mouse ? Mood.SuperHappy : Ringing ? Mood.Surprised : Asleep ? Mood.Sleep : Mood.Normal;
        _face.Talking = Ringing && !_mouse;
        float turn = -3 * _hover;
        if (Ringing && !_mouse) turn = 5 * Mathf.Sin(_time * Mathf.Tau * 2);
        else if (!_mouse && !Asleep && _time % 9 > 8.2f) turn = 7 * Mathf.Sin((_time % 9 - 8.2f) / 0.8f * Mathf.Tau * 2);   // a small shake now and then
        RotationDegrees = Prefs.Now.Access.Still ? 0 : turn;
        Scale = Vector2.One * (1 + 0.12f * _hover);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        AcceptEvent();
        Pressed?.Invoke();
    }

    public override void _Draw()
    {
        float k = Size.X / Drawn.X;
        void Card(Rect2 r, Color bg, float radius, float border)
        {
            var box = new StyleBoxFlat { BgColor = bg, BorderColor = PaperStyle.Ink };
            box.SetCornerRadiusAll((int)(radius * k));
            box.SetBorderWidthAll((int)Mathf.Round(border * k));
            DrawStyleBox(box, new Rect2(r.Position * k, r.Size * k));
        }
        if (Ringing)
            for (int i = 0; i < 2; i++)
            {
                float t = (_time / 1.4f + i * 0.5f) % 1;
                DrawArc(new Vector2(48, 68) * k, (40 + 45 * t) * k, 0, Mathf.Tau, 48, new Color(AchArt.Gold, 1 - t), 4 * k, true);
            }
        Card(new Rect2(9, 10, 86, 130), new Color(PaperStyle.Ink, 0.4f), 16, 0);
        Card(new Rect2(4, 4, 88, 132), AchArt.Snow, 17, 3.5f);
        Card(new Rect2(12, 21, 72, 92), AchArt.Pale, 7, 2.5f);
        Card(new Rect2(37, 12, 22, 4.5f), PaperStyle.Ink, 2, 0);
        DrawCircle(new Vector2(48, 123) * k, 6 * k, PaperStyle.Coral);
        DrawArc(new Vector2(48, 123) * k, 6 * k, 0, Mathf.Tau, 24, PaperStyle.Ink, 2 * k, true);
        if (_hover > 0)
        {
            int size = (int)(27 * k);
            float w = AchArt.Hand.GetStringSize("Need help?", HorizontalAlignment.Left, -1, size).X + 34 * k;
            var r = new Rect2((-10 + 8 * (1 - _hover)) * k - w, 46 * k, w, 52 * k);
            var box = PaperStyle.Box(new Color(AchArt.Snow, _hover), (int)(3 * k), 0);
            box.SetCornerRadiusAll((int)(10 * k));
            box.BorderColor = new Color(PaperStyle.Ink, _hover);
            DrawStyleBox(box, r);
            this.Write(AchArt.Hand, r.Position + new Vector2(0, 36 * k), "Need help?", HorizontalAlignment.Center, w, size, new Color(PaperStyle.Ink, _hover));
        }
    }
}

/// <summary>A short message from the phone while you write: it does not stop
/// you, and it goes away by itself (or with a click).</summary>
public partial class LoriaBubble : Control
{
    private const float Seconds = 9;
    private LoriaSprite _loria;
    private Control _frame;
    private string _text = "";
    private float _left, _k = 1;

    public bool Open => _left > 0;
    public string Text => _text;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _frame = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_frame);
        _loria = new LoriaSprite { View = new Rect2(-34, -14, 250, 251) };
        _frame.AddChild(_loria);
    }

    public void Say((Mood Mood, string Text)[] line)
    {
        _text = "";
        foreach (var part in line) _text += part.Text;
        _loria.Mood = line[^1].Mood;
        _loria.Restart();
        _left = Seconds;
        Visible = true;
    }

    public void Close() { _left = 0; Visible = false; }

    public void Place(Vector2 window, float u, bool narrow)
    {
        if (!Visible) return;
        _k = u * (narrow ? 0.8f : 1);
        int size = (int)(26 * _k);
        float w = 316 * _k;
        float h = PaperStyle.Jost.GetMultilineStringSize(_text, HorizontalAlignment.Left, w - 44 * _k, size).Y + 34 * _k;
        Size = new Vector2(w, h);
        Position = new Vector2(window.X - 22 * u - w, (narrow ? 152 : 176) * u);
        PivotOffset = new Vector2(w * 0.9f, 0);
        _frame.Position = new Vector2(66 * _k, h - 4 * _k);
        _frame.Size = new Vector2(250, 250) * _k;
        _loria.Size = _frame.Size;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _left -= (float)delta;
        if (_left <= 0) { Close(); return; }
        float age = Seconds - _left;
        _loria.Talking = age < 1.8f;
        Scale = Vector2.One * Mathf.Lerp(0.8f, 1, Mathf.Min(1, age / 0.2f));
        Modulate = new Color(1, 1, 1, Mathf.Min(Mathf.Min(1, age / 0.2f), _left / 0.3f));
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { Close(); AcceptEvent(); }
    }

    public override void _Draw()
    {
        var shadow = new StyleBoxFlat { BgColor = new Color(0.12f, 0.06f, 0.05f, 0.45f) };
        shadow.SetCornerRadiusAll((int)(16 * _k));
        DrawStyleBox(shadow, new Rect2(new Vector2(7, 8) * _k, Size));
        var box = new StyleBoxFlat { BgColor = AchArt.Snow, BorderColor = PaperStyle.Ink };
        box.SetCornerRadiusAll((int)(16 * _k));
        box.SetBorderWidthAll((int)(4 * _k));
        DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        // the little beak, pointing at the phone
        float x = Size.X - 52 * _k;
        DrawColoredPolygon(new[] { new Vector2(x - 20 * _k, 5 * _k), new Vector2(x, -16 * _k), new Vector2(x + 20 * _k, 5 * _k) }, AchArt.Snow);
        DrawPolyline(new[] { new Vector2(x - 19 * _k, 2 * _k), new Vector2(x, -17 * _k), new Vector2(x + 19 * _k, 2 * _k) }, PaperStyle.Ink, 4 * _k, true);
        DrawMultilineString(PaperStyle.Jost, new Vector2(22 * _k, 17 * _k + PaperStyle.Jost.GetAscent((int)(26 * _k))), _text, HorizontalAlignment.Left, Size.X - 44 * _k, (int)(26 * _k), -1, PaperStyle.Ink);
    }
}
