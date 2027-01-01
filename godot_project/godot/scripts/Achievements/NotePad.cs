using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Achievements;

/// <summary>The pad of blue sticky notes next to the board. A click takes the top note,
/// to write a small achievement on it (SmallWinTag). It is drawn again only when it moves.</summary>
public partial class NotePad : Button
{
    private const int Sheets = 6;
    private static readonly Vector2 Sheet = new(190, 184);
    public static readonly Color Blue = new("AED6F1"), Glue = new("93C3E3");

    private float _lift;                       // 0..1: the corner of the top note goes up under the mouse
    private bool _taken;

    /// <summary>The top note is being written: the next one is empty.</summary>
    public bool Taken
    {
        get => _taken;
        set { if (_taken == value) return; _taken = value; QueueRedraw(); }
    }

    /// <summary>Where the top note is, in the overlay.</summary>
    public Rect2 TopNote => new(Position + new Vector2(0, 14) * Scale, Sheet * Scale);

    public NotePad()
    {
        Size = CustomMinimumSize = new Vector2(Sheet.X + 14, Sheet.Y + 38);
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = "Take a note: write a small achievement";
        foreach (string look in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(look, new StyleBoxEmpty());
    }

    public override void _Process(double delta)
    {
        float to = IsHovered() && !Taken ? 1 : 0;
        if (_lift == to) return;
        _lift = Mathf.MoveToward(_lift, to, (float)delta * 7);
        QueueRedraw();
    }

    /// <summary>A sheet with its glue on top and one corner up. Also the paper of SmallWinTag.</summary>
    public static void DrawSheet(CanvasItem c, Rect2 r, float corner, float border)
    {
        Vector2 a = r.Position, b = r.End;
        Vector2 right = new(b.X, b.Y - corner), low = new(b.X - corner, b.Y);
        c.DrawColoredPolygon(new[] { a, new Vector2(b.X, a.Y), right, low, new Vector2(a.X, b.Y) }, Blue);
        c.DrawRect(new Rect2(a, new Vector2(r.Size.X, r.Size.Y * 0.13f)), Glue);
        c.DrawPolyline(new[] { a, new Vector2(b.X, a.Y), right, low, new Vector2(a.X, b.Y), a }, AchArt.Ink, border, true);
        Vector2 tip = b - Vector2.One * corner * 0.94f;
        c.DrawColoredPolygon(new[] { right, low, tip }, new Color("DDF0FB"));
        c.DrawPolyline(new[] { right, tip, low }, AchArt.Ink, border, true);
    }

    public override void _Draw()
    {
        var top = new Rect2(new Vector2(0, 14), Sheet);
        DrawRect(new Rect2(top.Position + new Vector2(14, 20), Sheet), new Color(AchArt.Ink, 0.35f));
        for (int i = Sheets; i > 0; i--)
        {
            var under = new Rect2(top.Position + new Vector2(i % 2 * 3, i * 3), Sheet);
            DrawRect(under, i % 2 == 0 ? Glue : Blue);
            DrawRect(under, AchArt.Ink, false, 2);
        }
        if (!Taken)
        {
            DrawSheet(this, top, 24 + 26 * _lift, 2.5f);
            this.Write(AchArt.Hand, new Vector2(8, 88), "Small", HorizontalAlignment.Center, Sheet.X - 16, 29, AchArt.Ink);
            this.Write(AchArt.Hand, new Vector2(8, 124), "achievement", HorizontalAlignment.Center, Sheet.X - 16, 29, AchArt.Ink);
            Vector2 plus = new(Sheet.X / 2, 164);
            DrawLine(plus - new Vector2(11, 0), plus + new Vector2(11, 0), AchArt.Red, 5);
            DrawLine(plus - new Vector2(0, 11), plus + new Vector2(0, 11), AchArt.Red, 5);
        }
        else DrawRect(new Rect2(top.Position + new Vector2(3, 3), new Vector2(Sheet.X, Sheet.Y * 0.13f)), Glue);
        AchArt.Pushpin(this, new Vector2(Sheet.X / 2, 22), 0.9f, AchArt.Teal);
    }
}
