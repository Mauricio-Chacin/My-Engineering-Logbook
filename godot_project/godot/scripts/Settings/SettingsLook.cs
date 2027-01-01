using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// The pieces of the Settings menu: colors, letters and small controls
/// (switch, choices, drop-down, slider, key). They are normal Godot controls
/// with our paper look, so Tab, the arrows, Space and Enter work by themselves.
/// Sizes are for a 1920 x 1080 window; the whole menu is scaled at once.
/// </summary>
public static partial class SettingsLook
{
    public static readonly Color Cream = new("F5EAD4"), Paper = new("FFFDF6"), Sand = new("D6B395"), Teal = new("2F7690"),
        Teal2 = new("3C89A4"), Fern = new("3A5849"), Coral = new("CE6B59"), Gold = new("F4E27A"), Brick = new("733230"),
        Smoke = new("897D92"), Mute = new("6B5A4C"), Ink = PaperStyle.Ink, Red = PaperStyle.Red, Shade = new(0.12f, 0.06f, 0.05f, 0.45f);

    public static Font Body => PaperStyle.Jost;
    public static Font Bold => AchArt.JostBold;
    public static Font Title => Letters.Of(PaperStyle.Abril);

    /// <summary>A letter size, or the smallest one the user picked if that is bigger.</summary>
    public static int T(int size) => Mathf.Max(size, Prefs.Now.Access.TextSize);

    // ------------------------------------------------------------ boxes

    public static StyleBoxFlat Box(Color back, int border = 3, int radius = 10, Vector2? shadow = null, int padX = 0, int padY = 0)
    {
        var b = new StyleBoxFlat { BgColor = back, BorderColor = Ink, ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY };
        b.SetBorderWidthAll(border);
        b.SetCornerRadiusAll(radius);
        if (shadow is { } s) { b.ShadowColor = Shade; b.ShadowSize = 1; b.ShadowOffset = s; }
        return b;
    }

    private static StyleBoxFlat Focus(int radius)
    {
        StyleBoxFlat b = Box(Colors.Transparent, 5, radius + 4);
        b.DrawCenter = false;
        b.BorderColor = Teal2;
        b.SetExpandMarginAll(6);
        return b;
    }

    /// <summary>Gives a button its look: normal, under the mouse, pressed, and picked with the keyboard.</summary>
    private static void Dress(Button b, Color back, Color ink, Color hover, Color hoverInk, int border, int radius, Vector2? shadow, int padX, int padY)
    {
        b.AddThemeStyleboxOverride("normal", Box(back, border, radius, shadow, padX, padY));
        b.AddThemeStyleboxOverride("disabled", Box(back, border, radius, shadow, padX, padY));
        b.AddThemeStyleboxOverride("hover", Box(hover, border, radius, shadow, padX, padY));
        b.AddThemeStyleboxOverride("pressed", Box(hover, border, radius, null, padX, padY));
        b.AddThemeStyleboxOverride("hover_pressed", Box(hover, border, radius, null, padX, padY));
        b.AddThemeStyleboxOverride("focus", Focus(radius));
        foreach (string n in new[] { "font_color", "font_focus_color", "icon_normal_color", "icon_focus_color", "font_disabled_color" }) b.AddThemeColorOverride(n, ink);
        foreach (string n in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" }) b.AddThemeColorOverride(n, hoverInk);
    }

    // ------------------------------------------------------------ text and buttons

    public static Label Text(string text, int size, Color color, Font font = null, bool wrap = false)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", font ?? Body);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeConstantOverride("line_spacing", 0);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    /// <summary>A button. say = what the speaker reads (its text if empty).</summary>
    public static Button Plain(string text, Action pressed, string say = "")
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.All, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (say != "") b.SetMeta(Speaker.SayMeta, say);
        b.Pressed += pressed;
        return b;
    }

    private static Button Lettered(Button b, Font font, int size)
    {
        b.AddThemeFontOverride("font", font);
        b.AddThemeFontSizeOverride("font_size", size);
        return b;
    }

    /// <summary>A paper button with a shadow (red = the one we recommend).</summary>
    public static Button Push(string text, Action pressed, bool red = false, string say = "")
    {
        Button b = Lettered(Plain(text, pressed, say), Bold, T(20));
        Dress(b, red ? Red : Paper, red ? Colors.White : Ink, red ? Coral : Gold, Ink, 3, 10, new Vector2(4, 5), 20, 6);
        b.CustomMinimumSize = new Vector2(0, 48);
        return b;
    }

    /// <summary>A link: only red words.</summary>
    public static Button Link(string text, Action pressed)
    {
        Button b = Lettered(Plain(text, pressed), Bold, T(20));
        Dress(b, Colors.Transparent, Red, Colors.Transparent, Ink, 0, 4, null, 0, 6);
        return b;
    }

    public static Button Tab(string text, string icon, bool on, Action pressed, int size)
    {
        Button b = Lettered(Plain(text, pressed, text + " tab"), on ? Bold : Body, size);
        Dress(b, on ? Cream : Sand, Ink, on ? Cream : Gold, Ink, 4, 12, null, 24, on ? 14 : 10);
        foreach (string n in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var box = (StyleBoxFlat)b.GetThemeStylebox(n);
            box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = box.BorderWidthBottom = 0;
            if (on) box.ExpandMarginBottom = 4;              // covers the line under the tabs
        }
        b.Icon = Icon(icon);
        b.AddThemeConstantOverride("icon_max_width", 30);
        b.AddThemeConstantOverride("h_separation", 12);
        b.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        return b;
    }

    /// <summary>A small square button with an icon.</summary>
    public static Button IconButton(string icon, Action pressed, string say, bool framed)
    {
        Button b = Plain("", pressed, say);
        Dress(b, framed ? Cream : Colors.Transparent, framed ? Ink : Red, framed ? Gold : Colors.Transparent, Ink, framed ? 3 : 0, 8, null, framed ? 9 : 5, framed ? 9 : 5);
        b.Icon = Icon(icon);
        b.ExpandIcon = true;
        b.IconAlignment = HorizontalAlignment.Center;
        b.CustomMinimumSize = framed ? new Vector2(46, 46) : new Vector2(40, 42);
        b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return b;
    }

    /// <summary>A keyboard key. dashed = an empty place.</summary>
    public static Button Key(string text, Action pressed, string say, bool dashed = false, bool lost = false)
    {
        Button b = Lettered(Plain(text, pressed, say), lost ? Bold : Body, T(20));
        Dress(b, dashed ? Colors.Transparent : Paper, lost ? Red : dashed ? Mute : Ink, Gold, Ink, 3, 8, dashed ? null : new Vector2(0, 4), 11, 3);
        if (dashed)
            foreach (string n in new[] { "normal" }) ((StyleBoxFlat)b.GetThemeStylebox(n)).BorderColor = lost ? Red : new Color(Mute, 0.55f);
        b.CustomMinimumSize = new Vector2(42, 42);
        return b;
    }

    /// <summary>A key that can't be changed.</summary>
    public static Control FixedKey(string text, Color back)
    {
        Label l = Text(text, T(20), Ink);
        l.AddThemeStyleboxOverride("normal", Box(back, 3, 8, null, 11, 3));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.CustomMinimumSize = new Vector2(42, 42);
        return l;
    }

    // ------------------------------------------------------------ choices

    /// <summary>On / Off.</summary>
    public static Button Switch(bool on, Action<bool> changed, string say) => new SwitchButton(on, changed, say);

    private partial class SwitchButton : Button
    {
        private readonly bool _on;
        public SwitchButton() { }                    // Godot needs an empty constructor; not used
        public SwitchButton(bool on, Action<bool> changed, string say)
        {
            _on = on;
            MouseDefaultCursorShape = CursorShape.PointingHand;
            CustomMinimumSize = new Vector2(98 + Body.GetStringSize("Off", HorizontalAlignment.Left, -1, T(21)).X + 6, Mathf.Max(56, T(21) + 16));
            SetMeta(Speaker.SayMeta, $"{say}: {(on ? "on" : "off")}");
            foreach (string n in new[] { "normal", "hover", "pressed", "hover_pressed" }) AddThemeStyleboxOverride(n, new StyleBoxEmpty());
            AddThemeStyleboxOverride("focus", Focus(10));
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            Pressed += () => changed(!_on);
        }

        public override void _Draw()
        {
            float y = Size.Y / 2;
            DrawStyleBox(Box(_on ? Fern : Sand, 3, 22), new Rect2(0, y - 22, 84, 44));
            var knob = new Vector2(_on ? 62 : 22, y);
            DrawCircle(knob, 19, Ink, true, -1, true);
            DrawCircle(knob, 16, IsHovered() ? Gold : Paper, true, -1, true);
            DrawString(Bold, new Vector2(98, y + T(21) * 0.35f), _on ? "On" : "Off", HorizontalAlignment.Left, -1, T(21), Ink);
        }
    }

    /// <summary>A few choices side by side; the picked one is teal.</summary>
    public static Control Choices<TValue>(TValue now, (TValue Value, string Name)[] all, Action<TValue> changed, string say)
    {
        var frame = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        frame.AddThemeStyleboxOverride("panel", Box(Paper, 3, 10, null, 3, 3));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        frame.AddChild(row);
        foreach (var (value, name) in all)
        {
            bool on = EqualityComparer<TValue>.Default.Equals(value, now);
            Button b = Lettered(Plain(name, () => changed(value), $"{say}: {name}{(on ? ", picked" : "")}"), Body, T(21));
            Dress(b, on ? Teal : Paper, on ? Colors.White : Ink, on ? Teal : Gold, on ? Colors.White : Ink, 0, 7, null, 18, 5);
            b.Name = $"{say} {name}";
            b.CustomMinimumSize = new Vector2(0, 44);
            if (row.GetChildCount() > 0) row.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new Vector2(2, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
            row.AddChild(b);
        }
        return frame;
    }

    /// <summary>The closed drop-down; pressed opens the list (SettingsScreen shows it over everything).</summary>
    public static Button Drop(string now, Action pressed, string say)
    {
        Button b = Lettered(Plain(now, pressed, $"{say}: {now}. Click for the list"), Body, T(21));
        Dress(b, Paper, Ink, Gold, Ink, 3, 10, null, 16, 4);
        b.Alignment = HorizontalAlignment.Left;
        b.Icon = Icon("down");
        b.IconAlignment = HorizontalAlignment.Right;
        b.AddThemeConstantOverride("icon_max_width", 20);
        b.CustomMinimumSize = new Vector2(310, 50);
        b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return b;
    }

    public static Button DropItem(string name, bool on, Action pressed)
    {
        Button b = Lettered(Plain(name, pressed, name), Body, T(21));
        Dress(b, on ? Teal : Paper, on ? Colors.White : Ink, Gold, Ink, 0, 6, null, 12, 8);
        b.Alignment = HorizontalAlignment.Left;
        return b;
    }

    /// <summary>A slider. moving = while you drag (cheap), changed = when you let go.</summary>
    public static Control Slider(float now, float min, float max, float step, Func<float, string> show, Action<float> changed, string say)
    {
        var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddThemeConstantOverride("separation", 16);
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = now, CustomMinimumSize = new Vector2(270, 44), Name = say };
        s.SetMeta(Speaker.SayMeta, $"{say}: {show(now)}");
        var line = new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 3, ContentMarginBottom = 3 };
        line.SetCornerRadiusAll(3);
        s.AddThemeStyleboxOverride("slider", line);
        s.AddThemeStyleboxOverride("grabber_area", line);
        s.AddThemeStyleboxOverride("grabber_area_highlight", line);
        s.AddThemeStyleboxOverride("focus", Focus(8));
        Texture2D knob = Svg("<rect x='2' y='2' width='26' height='36' rx='7' fill='#CE6B59' stroke='#29282A' stroke-width='3'/>", 30, 40, 2);
        s.AddThemeIconOverride("grabber", knob);
        s.AddThemeIconOverride("grabber_highlight", Svg("<rect x='2' y='2' width='26' height='36' rx='7' fill='#F4E27A' stroke='#29282A' stroke-width='3'/>", 30, 40, 2));
        Label value = Text(show(now), T(21), Ink, Bold);
        value.CustomMinimumSize = new Vector2(84, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        bool dragging = false;
        s.DragStarted += () => dragging = true;
        s.DragEnded += _ => { dragging = false; changed((float)s.Value); };
        s.ValueChanged += v => { value.Text = show((float)v); if (!dragging) changed((float)v); };
        row.AddChild(s);
        row.AddChild(value);
        return row;
    }

    // ------------------------------------------------------------ icons

    private static readonly Dictionary<string, string> Drawings = new()
    {
        ["gear"] = "<path d='M12 8.2a3.8 3.8 0 100 7.6 3.8 3.8 0 000-7.6zM10.3 2h3.4l.5 2.7 1.9.8 2.3-1.6 2.4 2.4-1.6 2.3.8 1.9 2.7.5v3.4l-2.7.5-.8 1.9 1.6 2.3-2.4 2.4-2.3-1.6-1.9.8-.5 2.7h-3.4l-.5-2.7-1.9-.8-2.3 1.6-2.4-2.4 1.6-2.3-.8-1.9L2 13.7v-3.4l2.7-.5.8-1.9-1.6-2.3 2.4-2.4 2.3 1.6 1.9-.8z'/>",
        ["graphics"] = "<rect x='2.5' y='4' width='19' height='13' rx='1.5'/><path d='M8.5 21h7M12 17v4M5.5 14l4-5 3 3.5 2-2 4 3.5'/>",
        ["controls"] = "<rect x='1.5' y='6' width='21' height='12.5' rx='2'/><path d='M5 10h.1M8.5 10h.1M12 10h.1M15.5 10h.1M19 10h.1M5 14.5h.1M8.5 14.5h7M19 14.5h.1'/>",
        ["access"] = "<circle cx='12' cy='12' r='10'/><path d='M12 6.3h.1M6.5 9.5l5.5 1.2 5.5-1.2M12 10.7v3.8l-2.5 4.5M12 14.5l2.5 4.5'/>",
        ["sync"] = "<path d='M20.5 9A9 9 0 004.3 7.2M3.5 15a9 9 0 0016.2 1.8M4 2.5v5h5M20 21.5v-5h-5'/>",
        ["discord"] = "<path d='M4 4.5h16a1.5 1.5 0 011.5 1.5v10a1.5 1.5 0 01-1.5 1.5h-7l-5 4v-4H4A1.5 1.5 0 012.5 16V6A1.5 1.5 0 014 4.5z'/><path d='M8.5 9.5v2M15.5 9.5v2' stroke-width='2.6'/>",
        ["x"] = "<path d='M4 4l16 16M20 4L4 20' stroke-width='3.5'/>",
        ["down"] = "<path d='M4 8l8 8 8-8' stroke-width='3'/>",
        ["undo"] = "<path d='M4 4v6h6M4.5 10a8.5 8.5 0 112 8.5' stroke-width='2.6'/>",
    };
    private static readonly Dictionary<string, Texture2D> Made = new();

    /// <summary>A white line icon; the button tints it.</summary>
    public static Texture2D Icon(string name)
        => Svg($"<g fill='none' stroke='#FFFFFF' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{Drawings[name]}</g>", 24, 24, 4);

    private static Texture2D Svg(string shapes, int w, int h, float detail)
    {
        if (Made.TryGetValue(shapes, out Texture2D done)) return done;
        var img = new Image();
        img.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='{w}' height='{h}' viewBox='0 0 {w} {h}'>{shapes}</svg>", detail);
        img.GenerateMipmaps();
        var tex = ImageTexture.CreateFromImage(img);
        if (w != h) tex.SetSizeOverride(new Vector2I(w, h));          // the slider's knob is used at its own size
        return Made[shapes] = tex;
    }
}
