using System;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>Small drawing helpers shared by the 4 Customize menus.</summary>
public static class CustomizeUi
{
    public static readonly Color Chalk = new("F3E9D6");
    private static readonly string[] StepNames = { "MEASURE", "STICKERS", "PAINT", "MATERIALS" };

    /// <summary>Washi-tape title, top-left: a numbered badge + the menu name.</summary>
    public static Control TitleTape(string number, string text)
    {
        var tape = new WashiTape { Name = "Title", Size = new Vector2(380, 56), Position = new Vector2(24, 16), Rotation = -0.012f };
        var badge = new Label
        {
            Text = number, Size = new Vector2(34, 34), Position = new Vector2(22, 11),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var round = new StyleBoxFlat { BgColor = Chalk, BorderColor = PaperStyle.Red };
        round.SetBorderWidthAll(3);
        round.SetCornerRadiusAll(17);
        badge.AddThemeStyleboxOverride("normal", round);
        badge.AddThemeFontOverride("font", PaperStyle.Abril);
        badge.AddThemeFontSizeOverride("font_size", 18);
        badge.AddThemeColorOverride("font_color", PaperStyle.Red);
        tape.AddChild(badge);
        var label = new Label { Text = text, Position = new Vector2(68, 8), Size = new Vector2(300, 40), VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 6, VariationEmbolden = 0.6f });
        label.AddThemeFontSizeOverride("font_size", 24);
        label.AddThemeColorOverride("font_color", Chalk);
        tape.AddChild(label);
        return tape;
    }

    /// <summary>A paper chip button that runs an action when pressed.</summary>
    public static Button Chip(string text, Action pressed)
    {
        var b = new Button { Text = text };
        PaperStyle.Chip(b);
        b.AddThemeFontSizeOverride("font_size", 18);
        b.Pressed += pressed;
        return b;
    }

    /// <summary>Small paper tag with text, centered on a point.</summary>
    public static void Tag(CanvasItem c, Vector2 center, string text, float s)
    {
        int fs = (int)(16 * s);
        fs = Letters.Size(c, fs);                         // the paper grows with its letters
        Vector2 size = PaperStyle.Jost.GetStringSize(text, HorizontalAlignment.Left, -1, fs) + new Vector2(24, 12) * s;
        var r = new Rect2(center - size / 2, size);
        c.DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 2, 3), r);
        c.Write(PaperStyle.Jost, r.Position + new Vector2(12 * s, size.Y / 2 + fs * 0.35f), text, HorizontalAlignment.Left, -1, fs, PaperStyle.Ink);
    }

    /// <summary>A chip that shows a keyboard key and what it does, e.g. [Esc] back to hub.
    /// It is also clickable. shortcuts = the actions whose keys it shows.</summary>
    public static Button KeyChip(string text, Action pressed, params string[] shortcuts)
    {
        var b = new Button();
        var box = PaperStyle.Box(new Color(0, 0, 0, 0), 0, 0);
        b.AddThemeStyleboxOverride("normal", box);
        var hover = PaperStyle.Box(new Color(1, 1, 1, 0.08f), 0, 0);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", box);
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.AddThemeFontOverride("font", PaperStyle.Jost);
        b.AddThemeFontSizeOverride("font_size", 15);
        foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color" })
            b.AddThemeColorOverride(c, Chalk);
        b.FocusMode = Control.FocusModeEnum.None;
        b.Pressed += pressed;
        // the key cap: a small paper key with the key name in dark ink
        var cap = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(4, 5),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        cap.AddThemeStyleboxOverride("normal", PaperStyle.Box(PaperStyle.Paper, 2, 2));
        cap.AddThemeFontOverride("font", PaperStyle.Jost);
        cap.AddThemeFontSizeOverride("font_size", 12);
        cap.AddThemeColorOverride("font_color", PaperStyle.Ink);
        b.AddChild(cap);
        void ShowKeys()
        {
            string key = string.Join(" / ", shortcuts.Where(id => Shortcuts.KeysOf(id).Count > 0).Select(Shortcuts.Label));
            b.Text = text;
            cap.Text = key;
            FitCap();
        }
        // the cap is as wide as its key, and the text of the button starts after it
        void FitCap()
        {
            cap.Size = new Vector2(cap.GetMinimumSize().X + 8, 24);
            box.ContentMarginLeft = hover.ContentMarginLeft = cap.Position.X + cap.Size.X + 10;
        }
        cap.MinimumSizeChanged += FitCap;
        ShowKeys();
        Prefs.Changed += ShowKeys;            // (these chips live as long as the app)
        return b;
    }

    /// <summary>Step indicator 1 -> 2 -> 3 -> 4; the current step is red.
    /// topRight = the top-right corner where it ends.</summary>
    public static void DrawSteps(Control c, int current, float s, Vector2 topRight)
    {
        Vector2 start = topRight + new Vector2(-300 * s, 4 * s);
        float gap = 90 * s, rad = 14 * s;
        Font f = PaperStyle.Jost;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = start + new Vector2(i * gap, 0);
            bool on = i == current;
            if (on) c.DrawCircle(p, rad, PaperStyle.Red);
            c.DrawArc(p, rad, 0, Mathf.Tau, 24, Chalk, 2f * s, true);
            c.Write(PaperStyle.Abril, p + new Vector2(-rad, 6 * s), (i + 1).ToString(), HorizontalAlignment.Center, 2 * rad, (int)(15 * s), Chalk);
            c.Write(f, p + new Vector2(-45 * s, 32 * s), StepNames[i], HorizontalAlignment.Center, 90 * s, (int)(10 * s), Chalk);
            if (i < 3)
            {
                Vector2 a = p + new Vector2(rad + 6 * s, 0), b = p + new Vector2(gap - rad - 6 * s, 0);
                c.DrawLine(a, b, Chalk, 1.5f * s, true);
                c.DrawPolyline(new[] { b + new Vector2(-6, -5) * s, b, b + new Vector2(-6, 5) * s }, Chalk, 1.5f * s, true);
            }
        }
    }
}

/// <summary>A small Control that draws itself with a callback (used for the
/// sample squares inside the Materials buttons).</summary>
public partial class DrawBox : Control
{
    public Action<DrawBox> OnDraw;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Draw() => OnDraw?.Invoke(this);
    public override void _Process(double delta) => QueueRedraw();
}
