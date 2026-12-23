using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// "Smallest text" and "Simple letters" of the Settings menu, for the whole app.
/// The menus draw their text with this.Write(...) instead of DrawString(...):
/// the same, but small letters grow to the size you picked and the fancy fonts
/// can be swapped for the plain one. Buttons and labels are handled by
/// <see cref="Refit"/>. The pages of a logbook never change: what you wrote
/// keeps the size and font you gave it.
/// </summary>
public static class Letters
{
    private const float MostGrowth = 1.7f;           // more than this would not fit in the menus

    private static AccessPrefs A => Prefs.Now.Access;
    public static bool Changed => A.Plain || A.TextSize > AccessPrefs.NormalText;

    /// <summary>1 in a 1920 x 1080 window. A narrow window (split screen) is designed 1080 wide.</summary>
    public static float Unit(Vector2 window) => window.X / Mathf.Max(1, window.Y) < 1.3f ? window.X / 1080 : Mathf.Min(window.X / 1920, window.Y / 1080);

    /// <summary>The size to draw letters of "size" on this item. scale = how much the drawing is stretched.</summary>
    public static int Size(CanvasItem c, int size, float scale = 1)
    {
        if (A.TextSize <= AccessPrefs.NormalText) return size;
        float smallest = A.TextSize * Unit(c.GetViewportRect().Size) / Mathf.Max(0.01f, scale * c.GetGlobalTransformWithCanvas().X.Length());
        return Mathf.RoundToInt(Mathf.Clamp(smallest, size, size * MostGrowth));
    }

    /// <summary>The font, or the plain one when "Simple letters" is on.</summary>
    public static Font Of(Font font)
    {
        if (!A.Plain || font.GetFontName().StartsWith("Jost")) return font;
        return font.GetFontName().StartsWith("Abril") ? Achievements.AchArt.JostBold : PaperStyle.Jost;
    }

    /// <summary>DrawString with the letters the user picked. width > 0: they never grow out of it.</summary>
    public static void Write(this CanvasItem c, Font font, Vector2 at, string text, HorizontalAlignment align, float width, int size, Color color, float scale = 1)
    {
        if (Changed)
        {
            Font first = font;
            font = Of(font);
            int bigger = Size(c, size, scale);
            if (width > 0) bigger = Fit(font, text, width, size, bigger, font == first ? 1 : 0.7f);
            at.Y += (bigger - size) * 0.3f;          // grow around the middle of the line
            size = bigger;
        }
        c.DrawString(font, at, text, align, width, size, color);
    }

    /// <summary>The biggest size, up to "most", that keeps the text inside a width. (The plain
    /// font can be wider than the fancy one, so it may also get a little smaller than "size".)</summary>
    private static int Fit(Font font, string text, float width, int size, int most, float least = 1)
    {
        float wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        return Mathf.Clamp((int)(size * width / Mathf.Max(1, wide)), Mathf.CeilToInt(size * least), most);
    }

    // ------------------------------------------------------------ buttons and labels

    /// <summary>A button with this meta keeps its width: its letters only grow while they fit.</summary>
    public static readonly StringName KeepWidth = "letters_keep_width";

    private static readonly StringName FontSize = "font_size", FontName = "font";
    private static readonly StringName BaseSize = "letters_base", OurSize = "letters_ours", BaseFont = "letters_font", OurFont = "letters_our_font";

    /// <summary>Gives the visible buttons, labels and text fields under a node the letters
    /// the user picked. Remembers their first size and font to put them back.</summary>
    public static void Refit(Node node)
    {
        if (node is Loria.LoriaGuide or SettingsScreen) return;
        if (node is CanvasLayer { Visible: false } or CanvasItem { Visible: false }) return;
        if (node is Button or Label or LineEdit)
        {
            var c = (Control)node;
            if (c.HasThemeFontSizeOverride(FontSize))
            {
                int now = c.GetThemeFontSize(FontSize);
                int first = c.HasMeta(OurSize) && c.GetMeta(OurSize).AsInt32() == now ? c.GetMeta(BaseSize).AsInt32() : now;
                int want = Size(c, first);
                if (want > first && c is Button b && c.HasMeta(KeepWidth)) want = Mathf.Max(first, Fit(Of(c.GetThemeFont(FontName)), b.Text, c.Size.X - 14, first, want));
                if (want != now) { c.AddThemeFontSizeOverride(FontSize, want); c.SetMeta(BaseSize, first); c.SetMeta(OurSize, want); }
            }
            if (c.HasThemeFontOverride(FontName))
            {
                Font now = c.GetThemeFont(FontName);
                Font first = c.HasMeta(OurFont) && c.GetMeta(OurFont).AsGodotObject() == now ? (Font)c.GetMeta(BaseFont).AsGodotObject() : now;
                Font want = Of(first);
                if (want != now) { c.AddThemeFontOverride(FontName, want); c.SetMeta(BaseFont, first); c.SetMeta(OurFont, want); }
            }
        }
        else if (node is Label3D l)
        {
            if (!l.HasMeta(BaseFont) && l.Font != null) l.SetMeta(BaseFont, l.Font);
            if (l.HasMeta(BaseFont)) l.Font = Of((Font)l.GetMeta(BaseFont).AsGodotObject());
        }
        foreach (Node child in node.GetChildren()) Refit(child);
    }
}
