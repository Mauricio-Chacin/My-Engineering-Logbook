using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// Help for the color wheels. A wheel is hard to use when you can't tell some
/// colors apart, so the name of the picked color is written under it, and the
/// color mode of the Accessibility settings is used in the popup too: the color
/// on the wheel is the one you will see on the page.
/// </summary>
public static class ColorWords
{
    /// <summary>Call it when a popup with a color wheel is made. box = where the name goes.</summary>
    public static void Help(Window popup, Container box, ColorPicker picker)
    {
        popup.AddChild(new ComfortLayer());                 // a popup is its own small window: the big shader doesn't reach it
        var name = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        name.AddThemeFontOverride("font", PaperStyle.Jost);
        name.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(name);
        void Show(Color c)
        {
            name.Text = Of(c);
            picker.SetMeta(Speaker.SayMeta, name.Text);     // the speaker says it when it changes
        }
        picker.ColorChanged += Show;
        popup.AboutToPopup += () => Show(picker.Color);
    }

    /// <summary>The name of a color, in simple words: "dark red", "light blue", "brown".</summary>
    public static string Of(Color c)
    {
        c.ToHsv(out float hue, out float strong, out float bright);
        hue *= 360;
        if (bright < 0.12f) return "black";
        if (strong < 0.1f) return bright > 0.93f ? "white" : bright > 0.65f ? "light gray" : bright > 0.35f ? "gray" : "dark gray";
        // orange and yellow have their own names when they are dark or soft
        if (hue is >= 15 and < 45 && bright < 0.72f) return bright < 0.4f ? "dark brown" : "brown";
        if (hue is >= 45 and < 75 && bright < 0.72f) return "olive";
        if (hue is >= 15 and < 60 && strong < 0.35f) return "beige";
        if ((hue >= 330 || hue < 15) && strong < 0.55f && bright > 0.7f) return "pink";
        string name = hue switch
        {
            < 15 => "red", < 45 => "orange", < 70 => "yellow", < 165 => "green", < 195 => "turquoise",
            < 255 => "blue", < 290 => "purple", < 345 => "pink", _ => "red",
        };
        return (bright < 0.5f ? "dark " : strong < 0.45f && bright > 0.75f ? "light " : "") + name;
    }
}
