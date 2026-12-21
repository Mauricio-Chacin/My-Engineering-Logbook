using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// Everything pinned on the cork: each achievement is the story paper and the
/// polaroid held together by one red pin, and the pins are joined by the red
/// thread (a sine wave, see <see cref="SineThread"/>). A dashed tail shows where
/// the next pin will land. Hover: the pair glows and its title shows above it.
///
/// It is drawn in board pixels (<see cref="Size"/>) inside a SubViewport whose
/// picture is put on the 3D cork board, so the pins are on the real board in the
/// room too. It only redraws when something changed.
/// </summary>
public partial class BoardCanvas : Control
{
    public static readonly Vector2 Px = new(1900, 1200);      // board pixels (the cork is 1.22 x 0.77 m)
    private const float PairScale = 1.3f;                      // pairs a bit bigger than in the 1684 px mockup

    public List<Achievement> Items = new();
    public int Year = DateTime.Now.Year;
    public SineThread Wave { get; private set; }

    private int _hover = -1;
    private float _land = 1f;                // 0..1 while the newest pin lands (PlayLanding)
    private int _landing = -1;

    public override void _Ready()
    {
        Size = Px;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureRepeat = TextureRepeatEnum.Enabled;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public int Hover
    {
        get => _hover;
        set { if (value != _hover) { _hover = value; QueueRedraw(); } }
    }

    /// <summary>Shows the pins of one year.</summary>
    public void SetItems(int year, List<Achievement> items)
    {
        Year = year;
        Items = items;
        _hover = -1;
        _landing = -1;
        _land = 1f;
        var pages = new List<int>();
        foreach (Achievement a in items) pages.Add(a.Pages);
        Wave = new SineThread(pages, items.Count > 0 ? items[0].PinnedOn.Month : 1, 170, 1740, 560, 100, 290);
        QueueRedraw();
    }

    /// <summary>The newest pin drops onto the board, then the thread grows to it.</summary>
    public Tween PlayLanding(int index)
    {
        _landing = index;
        _land = 0f;
        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(k => { _land = k; QueueRedraw(); }), 0f, 1f, 1.8f);
        t.TweenCallback(Callable.From(() => _landing = -1));
        return t;
    }

    private float PairSc => PairScale * Mathf.Min(1f, Wave.Spacing / 300f);

    /// <summary>The pair under a board point (the top one), or -1.</summary>
    public int HitTest(Vector2 p)
    {
        if (Wave == null) return -1;
        float sc = PairSc;
        for (int i = Items.Count - 1; i >= 0; i--)
        {
            Vector2 pin = Wave.Pins[i];
            var r = new Rect2(pin + new Vector2(-160, -40) * sc, new Vector2(330, 245) * sc);
            if (r.HasPoint(p)) return i;
        }
        return -1;
    }

    public Vector2 PinOf(int i) => Wave.Pins[i];

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        DrawTextureRect(AchArt.CorkTexture(), new Rect2(Vector2.Zero, Px), true);
        DrawRect(new Rect2(0, 0, Px.X, 26), new Color(0, 0, 0, 0.15f));      // shade under the frame's top edge
        if (Wave == null) return;
        if (Items.Count == 0) { DrawEmpty(); return; }

        float sc = PairSc;
        // pairs first (the thread passes over them), the hovered one on top
        for (int i = 0; i < Items.Count; i++)
            if (i != _hover) DrawPair(i, sc, false);
        if (_hover >= 0) DrawPair(_hover, sc, true);

        // the thread: solid up to a quarter wave past the last pin, then a faint dashed tail
        float cut = Wave.LastPinX;
        if (_landing >= 0)
        {
            float from = _landing > 0 ? Wave.Pins[_landing - 1].X : Wave.Points[0].X;
            cut = Mathf.Lerp(from, cut, Mathf.SmoothStep(0.35f, 1f, _land));
        }
        var solid = new List<Vector2>();
        var rest = new List<Vector2>();
        foreach (Vector2 p in Wave.Points)
        {
            if (p.X <= cut + 1) solid.Add(p);
            if (p.X >= Wave.LastPinX - 1) rest.Add(p);
        }
        DrawThread(solid);
        if (rest.Count > 1 && _landing < 0)
        {
            DrawDashed(rest, new Color(AchArt.Snow, 0.8f), 3f, 2f, 10f);
            Vector2 end = rest[^1];
            DrawDashedCircle(end, 16, new Color(AchArt.Snow, 0.9f));
        }
        AchArt.Pushpin(this, Wave.Points[0], 0.7f, AchArt.Gold);     // the knot where the thread starts
        for (int i = 0; i < Items.Count; i++)
        {
            if (i == _landing && _land < 0.3f) continue;
            AchArt.Pushpin(this, Wave.Pins[i], sc * (i == _landing ? Mathf.Lerp(1.6f, 1f, Mathf.Clamp((_land - 0.3f) / 0.15f, 0, 1)) : 1f));
        }
        if (_hover >= 0) DrawTitleTip(_hover);
    }

    /// <summary>Paper + polaroid hanging from the pin (as in the approved mockup).</summary>
    private void DrawPair(int i, float sc, bool hover)
    {
        Achievement a = Items[i];
        Vector2 pin = Wave.Pins[i];
        float drop = 0f, grow = 1f;
        if (i == _landing)
        {
            float k = Mathf.Clamp(_land / 0.3f, 0, 1);
            drop = (1 - k) * -90f;
            grow = Mathf.Lerp(1.25f, 1f, k);
        }
        var baseXf = new Transform2D(0, Vector2.One * sc * grow, 0, pin + new Vector2(0, drop));
        if (hover)
        {
            DrawSetTransformMatrix(baseXf);
            var glow = new StyleBoxFlat { BgColor = new Color(AchArt.Gold, 0.35f), ShadowColor = new Color(AchArt.Gold, 0.3f), ShadowSize = 18 };
            glow.SetCornerRadiusAll(26);
            DrawStyleBox(glow, new Rect2(-160, -55, 330, 260));
        }
        // the story sheet, turned -5 degrees
        DrawSetTransformMatrix(baseXf * new Transform2D(Mathf.DegToRad(-5), Vector2.Zero));
        var sheet = new Rect2(-138, -22, 152, 152 * 980f / 700f);      // the story page's shape
        AchArt.Sheet(this, sheet, a.Story, 1.5f);
        if (a.Story == null)
        {
            DrawString(AchArt.Hand, new Vector2(-104, 10), a.Title, HorizontalAlignment.Left, 110, 15, AchArt.Teal);
            AchArt.Scribble(this, new Vector2(-104, 36), 104, 8, 19, a.Pages + 7);
        }
        // the polaroid, turned +6 degrees around its middle
        var (_, _, ph) = AchArt.PolaroidSize(150);
        Vector2 polCenter = new(-14 + 75, -30 + ph / 2);
        DrawSetTransformMatrix(baseXf * new Transform2D(Mathf.DegToRad(6), polCenter) * new Transform2D(0, -polCenter));
        AchArt.Polaroid(this, new Vector2(-14, -30), 150, a.Photo, a.Title, 15);
        if (hover)
        {
            DrawSetTransformMatrix(baseXf);
            DrawArc(new Vector2(90, 142), 98, 0, Mathf.Tau, 40, new Color("F0A08C"), 4, true);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void DrawThread(List<Vector2> pts)
    {
        if (pts.Count < 2) return;
        var shadow = new Vector2[pts.Count];
        for (int i = 0; i < pts.Count; i++) shadow[i] = pts[i] + new Vector2(3, 5);
        DrawPolyline(shadow, new Color(AchArt.Ink, 0.25f), 6.5f, true);
        DrawPolyline(pts.ToArray(), AchArt.Red, 5f, true);
    }

    private void DrawDashed(List<Vector2> pts, Color col, float width, float dash, float gap)
    {
        float carry = 0;
        bool on = true;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1], b = pts[i];
            float len = a.DistanceTo(b), pos = 0;
            while (pos < len)
            {
                float step = Mathf.Min((on ? dash : gap) - carry, len - pos);
                Vector2 p0 = a.Lerp(b, pos / len), p1 = a.Lerp(b, (pos + step) / len);
                if (on) DrawLine(p0, p1, col, width, true);
                pos += step;
                carry += step;
                if (carry >= (on ? dash : gap) - 0.01f) { carry = 0; on = !on; }
            }
        }
    }

    private void DrawDashedCircle(Vector2 c, float r, Color col)
    {
        for (int k = 0; k < 12; k++)
            DrawArc(c, r, Mathf.Tau * k / 12f, Mathf.Tau * (k + 0.5f) / 12f, 4, col, 3, true);
    }

    /// <summary>Title tag above the hovered pair: project title + logbook name + pin date.</summary>
    private void DrawTitleTip(int i)
    {
        Achievement a = Items[i];
        Vector2 pin = Wave.Pins[i];
        string sub = $"{a.Book?.Name} · pinned {a.PinnedOn:MMM d}";
        float tw = Mathf.Max(AchArt.Hand.GetStringSize(a.Title, HorizontalAlignment.Left, -1, 38).X,
                             AchArt.JostBold.GetStringSize(sub, HorizontalAlignment.Left, -1, 17).X) + 70;
        tw = Mathf.Max(300, tw);
        bool below = pin.Y - 170 < 10;
        float ty = below ? pin.Y + 40 : pin.Y - 170;
        float tx = Mathf.Clamp(pin.X - tw / 2, 10, Px.X - tw - 10);
        var r = new Rect2(tx, ty, tw, 96);
        AchArt.Card(this, r, AchArt.Snow, 16, 3, new Vector2(7, 9), 0.4f);
        // little pointer toward the pin
        float py = below ? ty : ty + 94;
        float d = below ? -24 : 24;
        DrawColoredPolygon(new[] { new Vector2(pin.X - 14, py), new Vector2(pin.X, py + d), new Vector2(pin.X + 14, py) }, AchArt.Snow);
        DrawPolyline(new[] { new Vector2(pin.X - 14, py), new Vector2(pin.X, py + d), new Vector2(pin.X + 14, py) }, AchArt.Ink, 3, true);
        AchArt.DrawFitted(this, AchArt.Hand, a.Title, new Vector2(tx + 20, ty + 52), tw - 40, 38, AchArt.Ink);
        DrawString(AchArt.JostBold, new Vector2(tx, ty + 80), sub, HorizontalAlignment.Center, tw, 17, AchArt.Brown);
    }

    /// <summary>No pins this year: a sticky note and a loose bit of thread.</summary>
    private void DrawEmpty()
    {
        // loose thread curl on the left, tied to a gold pin
        var curl = new List<Vector2>();
        for (int k = 0; k <= 40; k++)
        {
            float t = k / 40f;
            curl.Add(new Vector2(70 + t * 90 + Mathf.Sin(t * 9f) * 26, 620 + Mathf.Cos(t * 9f) * 26 - t * 20));
        }
        DrawThread(curl);
        AchArt.Pushpin(this, curl[0], 0.7f, AchArt.Gold);

        bool thisYear = Year == DateTime.Now.Year;
        var note = new Rect2(Px.X / 2 - 270, Px.Y / 2 - 140, 540, 250);
        DrawSetTransformMatrix(new Transform2D(-0.04f, note.GetCenter()));
        var local = new Rect2(-note.Size / 2, note.Size);
        DrawRect(new Rect2(local.Position + new Vector2(10, 12), local.Size), new Color(0, 0, 0, 0.3f));
        DrawRect(local, new Color("F4E27A"));
        DrawRect(local, AchArt.Ink, false, 3);
        DrawString(AchArt.Hand, local.Position + new Vector2(0, 92), thisYear ? "Nothing pinned yet!" : $"Nothing pinned in {Year}", HorizontalAlignment.Center, local.Size.X, 44, AchArt.Ink);
        if (thisYear)
        {
            DrawString(Logbook.UI.PaperStyle.Jost, local.Position + new Vector2(0, 150), "Finish a logbook on the bookshelf", HorizontalAlignment.Center, local.Size.X, 26, AchArt.Ink);
            DrawString(Logbook.UI.PaperStyle.Jost, local.Position + new Vector2(0, 186), "with its padlock DONE button, and it", HorizontalAlignment.Center, local.Size.X, 26, AchArt.Ink);
            DrawString(Logbook.UI.PaperStyle.Jost, local.Position + new Vector2(0, 222), "gets pinned here.", HorizontalAlignment.Center, local.Size.X, 26, AchArt.Ink);
        }
        AchArt.Pushpin(this, new Vector2(0, local.Position.Y + 6), 1.1f);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
