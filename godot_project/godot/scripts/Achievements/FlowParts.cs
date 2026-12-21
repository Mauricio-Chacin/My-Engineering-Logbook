using System;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Achievements;

/// <summary>A paper button drawn in the app's style: rounded, ink border, offset
/// shadow, an optional arrow / rotate icon. Used by the pin flow.</summary>
public partial class FlowButton : Control
{
    public enum Glyph { None, ArrowLeft, ArrowRight, TurnLeft, TurnRight }

    public event Action Pressed;
    public string Text = "";
    public Glyph Icon = Glyph.None;
    public Color Bg = AchArt.Snow, BgHover = AchArt.Gold, Fg = AchArt.Ink, FgHover = AchArt.Ink;
    public int FontSize = 22;
    public Font Font = AchArt.JostSpaced;
    public float Radius = 12, Border = 3;
    public Vector2 ShadowOffset = new(5, 8);
    public bool Stripes, Enabled = true;
    private bool _hover;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => { _hover = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            if (Enabled) Pressed?.Invoke();
        }
    }

    /// <summary>Presses it from code (the demo / tests).</summary>
    public void Press() { if (Enabled) Pressed?.Invoke(); }

    public override void _Draw()
    {
        bool hot = _hover && Enabled;
        var r = new Rect2(Vector2.Zero, Size);
        var sh = new StyleBoxFlat { BgColor = AchArt.Ink };
        sh.SetCornerRadiusAll((int)Radius);
        if (ShadowOffset != Vector2.Zero) DrawStyleBox(sh, new Rect2(ShadowOffset, Size));
        var box = new StyleBoxFlat { BgColor = hot ? BgHover : Bg, BorderColor = AchArt.Ink, AntiAliasing = true };
        box.SetBorderWidthAll((int)Border);
        box.SetCornerRadiusAll((int)Radius);
        DrawStyleBox(box, r);
        if (Stripes)
            for (float x = 10; x < Size.X - 10; x += 18)
                DrawLine(new Vector2(x, 6), new Vector2(x + 10, Size.Y - 6), new Color(1, 1, 1, 0.07f), 5);
        Color fg = hot ? FgHover : Fg;
        float iconRoom = Icon == Glyph.None ? 0 : Size.Y * 0.7f;
        float textW = string.IsNullOrEmpty(Text) ? 0 : Font.GetStringSize(Text, HorizontalAlignment.Left, -1, FontSize).X;
        float total = textW + (textW > 0 && iconRoom > 0 ? iconRoom + 8 : iconRoom);
        float x0 = (Size.X - total) / 2;
        float cy = Size.Y / 2;
        bool iconFirst = Icon is Glyph.ArrowLeft or Glyph.TurnLeft or Glyph.TurnRight;
        float tx = iconFirst && iconRoom > 0 ? x0 + iconRoom + (textW > 0 ? 8 : 0) : x0;
        if (textW > 0) DrawString(Font, new Vector2(tx, cy + FontSize * 0.36f), Text, HorizontalAlignment.Left, -1, FontSize, fg);
        if (Icon == Glyph.None) return;
        float ix = iconFirst ? x0 + iconRoom / 2 : x0 + textW + 8 + iconRoom / 2;
        DrawGlyph(new Vector2(ix, cy), iconRoom * 0.42f, fg);
    }

    public void SetEnabled(bool on)
    {
        Enabled = on;
        Modulate = new Color(1, 1, 1, on ? 1f : 0.45f);
        MouseDefaultCursorShape = on ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    private void DrawGlyph(Vector2 c, float r, Color col)
    {
        float w = Mathf.Max(3, r * 0.28f);
        switch (Icon)
        {
            case Glyph.ArrowRight:
            case Glyph.ArrowLeft:
                float d = Icon == Glyph.ArrowRight ? 1 : -1;
                DrawLine(c - new Vector2(r * d, 0), c + new Vector2(r * d, 0), col, w, true);
                DrawPolyline(new[] { c + new Vector2(r * d * 0.2f, -r * 0.6f), c + new Vector2(r * d, 0), c + new Vector2(r * d * 0.2f, r * 0.6f) }, col, w, true);
                break;
            default:
                bool left = Icon == Glyph.TurnLeft;
                float a0 = left ? -Mathf.Pi * 0.15f : Mathf.Pi * 1.15f, a1 = left ? Mathf.Pi * 1.35f : -Mathf.Pi * 0.35f;
                DrawArc(c, r * 0.85f, a0, a1, 20, col, w, true);
                Vector2 tip = c + Vector2.FromAngle(a1) * r * 0.85f;
                Vector2 tan = Vector2.FromAngle(a1 + (left ? Mathf.Pi / 2 : -Mathf.Pi / 2));
                Vector2 n = tan.Orthogonal();
                DrawColoredPolygon(new[] { tip + tan * r * 0.45f, tip + n * r * 0.38f, tip - n * r * 0.38f }, col);
                break;
        }
    }
}

/// <summary>The big red "Pin It!" button with a gold thumbtack. It lights up
/// once the polaroid has a photo and a title.</summary>
public partial class PinItButton : Control
{
    public event Action Pressed;
    public bool Enabled;
    private bool _hover;

    public override void _Ready()
    {
        Size = new Vector2(330, 110);
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { _hover = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; QueueRedraw(); };
        Modulate = new Color(1, 1, 1, Enabled ? 1f : 0.45f);
    }

    public void SetEnabled(bool on)
    {
        if (on == Enabled) return;
        Enabled = on;
        Modulate = new Color(1, 1, 1, on ? 1f : 0.45f);
        MouseDefaultCursorShape = on ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            if (Enabled) Pressed?.Invoke();
        }
    }

    public void Press() { if (Enabled) Pressed?.Invoke(); }

    public override void _Draw()
    {
        var sh = new StyleBoxFlat { BgColor = AchArt.Ink };
        sh.SetCornerRadiusAll(18);
        DrawStyleBox(sh, new Rect2(new Vector2(6, 9), Size));
        var box = new StyleBoxFlat { BgColor = _hover && Enabled ? AchArt.Coral : AchArt.Red, BorderColor = AchArt.Ink, AntiAliasing = true };
        box.SetBorderWidthAll(4);
        box.SetCornerRadiusAll(18);
        DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        // dashed inner stitch
        var inner = new Rect2(8, 8, Size.X - 16, Size.Y - 16);
        for (float x = inner.Position.X; x < inner.End.X; x += 12)
        {
            DrawLine(new Vector2(x, inner.Position.Y), new Vector2(Mathf.Min(x + 6, inner.End.X), inner.Position.Y), new Color(AchArt.Snow, 0.6f), 2);
            DrawLine(new Vector2(x, inner.End.Y), new Vector2(Mathf.Min(x + 6, inner.End.X), inner.End.Y), new Color(AchArt.Snow, 0.6f), 2);
        }
        // the thumbtack
        var xf = new Transform2D(Mathf.DegToRad(-25), new Vector2(66, 56));
        DrawSetTransformMatrix(xf);
        DrawLine(new Vector2(0, 18), new Vector2(0, 50), AchArt.Ink, 5, true);
        Vector2[] head = { new(-22, -26), new(22, -26), new(14, -4), new(26, 14), new(-26, 14), new(-14, -4) };
        DrawColoredPolygon(head, AchArt.Gold);
        DrawPolyline(new[] { head[0], head[1], head[2], head[3], head[4], head[5], head[0] }, AchArt.Ink, 3, true);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        DrawString(AchArt.Hand, new Vector2(110, 74), "Pin It!", HorizontalAlignment.Center, 190, 46, AchArt.Snow);
    }
}

/// <summary>
/// The photo inside the polaroid window: zoom (1 = just covers the square),
/// quarter turns and an offset (fractions of the window). It clips itself to
/// its square (ClipContents). Drag to move, mouse wheel to zoom.
/// The same drawing is used to bake polaroid.png at Pin It!.
/// </summary>
public partial class PhotoView : Control
{
    public Texture2D Photo;
    public float Zoom = 1f;
    public int Turns;                       // quarter turns, clockwise
    public Vector2 Offset;                  // fraction of the window side
    public bool Editable = true;
    public event Action ChooseRequested;    // click on the empty window: pick a file
    public event Action Changed;
    private bool _drag, _hover;

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { _hover = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; QueueRedraw(); };
    }

    /// <summary>Scale that makes the (turned) photo just cover the square.</summary>
    private float Cover()
    {
        Vector2 s = Photo.GetSize();
        if (Turns % 2 == 1) s = new Vector2(s.Y, s.X);
        return Mathf.Max(Size.X / s.X, Size.Y / s.Y);
    }

    /// <summary>Keeps the photo covering the whole window.</summary>
    public void Clamp()
    {
        if (Photo == null) return;
        Vector2 s = Photo.GetSize();
        if (Turns % 2 == 1) s = new Vector2(s.Y, s.X);
        Vector2 drawn = s * Cover() * Zoom;
        Vector2 max = (drawn - Size) / 2 / Size.X;
        Offset = new Vector2(Mathf.Clamp(Offset.X, -max.X, max.X), Mathf.Clamp(Offset.Y, -max.Y, max.Y));
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (!Editable) return;
        if (ev is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed && Photo == null) { ChooseRequested?.Invoke(); AcceptEvent(); return; }
                _drag = mb.Pressed && Photo != null;
                AcceptEvent();
            }
            else if (mb.Pressed && Photo != null && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                Zoom = Mathf.Clamp(Zoom * (mb.ButtonIndex == MouseButton.WheelUp ? 1.08f : 1 / 1.08f), 1f, 4f);
                Clamp();
                Changed?.Invoke();
                QueueRedraw();
                AcceptEvent();
            }
        }
        else if (ev is InputEventMouseMotion mm && _drag)
        {
            Offset += mm.Relative / Size.X;
            Clamp();
            Changed?.Invoke();
            QueueRedraw();
            AcceptEvent();
        }
        MouseDefaultCursorShape = Photo == null ? CursorShape.PointingHand : _drag ? CursorShape.Drag : CursorShape.Move;
    }

    public override void _Draw()
    {
        if (Photo == null) return;
        float k = Cover() * Zoom;
        Vector2 c = Size / 2 + Offset * Size.X;
        DrawSetTransformMatrix(new Transform2D(Turns * Mathf.Pi / 2, Vector2.One * k, 0, c));
        Vector2 s = Photo.GetSize();
        DrawTextureRect(Photo, new Rect2(-s / 2, s), false);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        if (!Editable) return;
        // edit frame: dashed line inside the window, and "drag to move" while hovered
        var r = new Rect2(Vector2.Zero, Size).Grow(-6);
        DashedRect(r, AchArt.Snow);
        if (_hover && !_drag)
        {
            Vector2 m = Size * new Vector2(0.5f, 0.45f);
            DrawCircle(m, 40, new Color(AchArt.Ink, 0.45f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(i * Mathf.Pi / 2);
                DrawLine(m, m + d * 22, AchArt.Snow, 3.5f, true);
                DrawPolyline(new[] { m + d * 22 + d.Orthogonal() * 7 - d * 8, m + d * 22, m + d * 22 - d.Orthogonal() * 7 - d * 8 }, AchArt.Snow, 3.5f, true);
            }
            DrawString(AchArt.JostBold, m + new Vector2(-100, 68), "drag to move · wheel to zoom", HorizontalAlignment.Center, 200, 18, AchArt.Snow);
        }
    }

    private void DashedRect(Rect2 r, Color col)
    {
        Vector2[] c = { r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y) };
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = c[i], b = c[(i + 1) % 4];
            float len = a.DistanceTo(b);
            for (float t = 0; t < len; t += 18)
                DrawLine(a.Lerp(b, t / len), a.Lerp(b, Mathf.Min(t + 10, len) / len), col, 3);
        }
    }
}

/// <summary>Renders a Control once in an off-screen SubViewport and returns the
/// picture (the story sheet and the fitted photo are baked this way at Pin It!).</summary>
public static class Snapshot
{
    public static async Task<Image> Render(Node host, Control content, Vector2I size, Color background)
    {
        var vp = new SubViewport
        {
            Size = size,
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.LinearWithMipmaps,
        };
        vp.AddChild(new ColorRect { Color = background, Size = size });
        vp.AddChild(content);
        host.AddChild(vp);
        for (int i = 0; i < 3; i++)
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image img = vp.GetTexture().GetImage();
        vp.QueueFree();
        return img;
    }
}
