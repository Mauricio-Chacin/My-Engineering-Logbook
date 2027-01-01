using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>Shared look of the toolbar: paper chips with an ink border and offset shadow.</summary>
public static class PaperStyle
{
    public static readonly Color Ink = new("29282A");
    public static readonly Color Paper = new("F3E9D6");
    public static readonly Color PaperDark = new("E2D2B6");
    public static readonly Color Coral = new("CE6B59");
    public static readonly Color Red = new("A93A38");

    public static Font Jost => _jost ??= GD.Load<FontFile>("res://assets/fonts/Jost-Variable.ttf");
    public static Font Abril => _abril ??= GD.Load<FontFile>("res://assets/fonts/AbrilFatface-Regular.ttf");
    private static Font _jost, _abril;

    public static StyleBoxFlat Box(Color bg, int border = 2, int shadow = 3) => new()
    {
        BgColor = bg,
        BorderColor = Ink,
        BorderWidthLeft = border, BorderWidthRight = border, BorderWidthTop = border, BorderWidthBottom = border,
        CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
        ShadowColor = new Color(Ink, 0.35f),
        ShadowSize = 0,
        ShadowOffset = new Vector2(shadow, shadow),
        ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4,
    };

    /// <summary>Applies the chip look to a Button (normal / hover / pressed / toggled).</summary>
    public static void Chip(Button b)
    {
        b.AddThemeStyleboxOverride("normal", Box(Paper));
        b.AddThemeStyleboxOverride("hover", Box(new Color("FFF6E6")));
        b.AddThemeStyleboxOverride("pressed", Box(Coral));
        b.AddThemeStyleboxOverride("hover_pressed", Box(Coral));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.AddThemeFontOverride("font", Jost);
        b.AddThemeFontSizeOverride("font_size", 22);
        foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            b.AddThemeColorOverride(c, Ink);
        b.AddThemeColorOverride("icon_normal_color", Ink);
        b.AddThemeConstantOverride("icon_max_width", 34);
        b.FocusMode = Control.FocusModeEnum.None;     // keep keyboard focus on the page
        b.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    }

    /// <summary>The little texts that appear when the mouse waits on something: on paper,
    /// and always big enough to read (a half-screen window shrinks everything else).</summary>
    public static void Tooltips(Window window)
    {
        if (window.Theme == null)
        {
            window.Theme = new Theme();
            window.Theme.SetStylebox("panel", "TooltipPanel", Box(new Color("FFF6E6")));
            window.Theme.SetColor("font_color", "TooltipLabel", Ink);
            window.Theme.SetFont("font", "TooltipLabel", Jost);
        }
        int size = Mathf.RoundToInt(Mathf.Max(20, Prefs.Now.Access.TextSize) * Letters.Unit(window.GetVisibleRect().Size));
        if (window.Theme.GetFontSize("font_size", "TooltipLabel") != size) window.Theme.SetFontSize("font_size", "TooltipLabel", size);
    }

    public static Texture2D Icon(string name) => GD.Load<Texture2D>($"res://assets/ui/icons/{name}.png");
}
