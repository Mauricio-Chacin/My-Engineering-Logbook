using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Export;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Text;
using MyEngineeringLogbook.Logbook.Tools;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// The washi-tape toolbar across the top of the open logbook. It is laid out in
/// "spread units" (two pages = 1400 wide) and the screen scales it to the book.
/// It only calls into the session (text style, tools); bigger jobs (pictures,
/// Done) are passed up through events.
/// </summary>
public partial class Toolbar : Control
{
    public event Action PictureRequested;
    public event Action DoneRequested;

    private LogbookSession _s;
    private AppSettings _settings;
    private readonly List<AccordionMenu> _menus = new();
    private readonly List<Button> _menuChips = new();   // chip that opens each menu (same order)
    private readonly Dictionary<Tool, Button> _toolButtons = new();
    private Button _bold, _italic, _underline, _font;
    private Label _size;
    private ColorRect _colorSwatch, _highlightSwatch;
    private Control _menuLayer;

    private static readonly string[] Palette =
        { "#29282A", "#A93A38", "#CE6B59", "#D97688", "#2F7690", "#3C89A4", "#3A5849", "#9CA372", "#A68577", "#F3D46B" };

    public void Setup(LogbookSession session, AppSettings settings)
    {
        _s = session;
        _settings = settings;
        Size = new Vector2(1480, 110);
        MouseFilter = MouseFilterEnum.Ignore;

        var tape = new WashiTape { Position = new Vector2(0, 6), Size = new Vector2(1400, 96) };
        AddChild(tape);
        var row = new HBoxContainer { Position = new Vector2(26, 20), MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 7);
        AddChild(row);
        _menuLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_menuLayer);

        // MAKE
        Button make = Chip(row, "MAKE", "chevron", iconRight: true);
        Menu(make, m =>
        {
            m.AddOption("Title", () => _s.Text.SetKind(BlockKind.Title), () => _s.Text.CaretParagraph.Kind == BlockKind.Title, PaperStyle.Abril, 28);
            m.AddOption("Subtitle", () => _s.Text.SetKind(BlockKind.Subtitle), () => _s.Text.CaretParagraph.Kind == BlockKind.Subtitle, GD.Load<FontFile>(Fonts.Files[FontFace.Hand]), 22);
            m.AddOption("•  List", () => _s.Text.SetKind(BlockKind.List), () => _s.Text.CaretParagraph.Kind == BlockKind.List);
            m.AddOption("Regular text", () => _s.Text.SetKind(BlockKind.Body), () => _s.Text.CaretParagraph.Kind == BlockKind.Body);
        });

        // Font
        _font = Chip(row, "Aa jost", "chevron", iconRight: true);
        Menu(_font, m =>
        {
            m.AddOption("Jost", () => Style(s => s with { Face = FontFace.Jost }), () => _s.Text.TypingStyle.Face == FontFace.Jost, PaperStyle.Jost);
            m.AddOption("Handwriting", () => Style(s => s with { Face = FontFace.Hand }), () => _s.Text.TypingStyle.Face == FontFace.Hand, GD.Load<FontFile>(Fonts.Files[FontFace.Hand]));
        });

        // Size down / value / up
        Chip(row, null, "size_down").Pressed += () => Style(s => s with { Size = Math.Max(10, s.Size - 2) });
        _size = new Label { CustomMinimumSize = new Vector2(40, 56), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _size.AddThemeStyleboxOverride("normal", PaperStyle.Box(PaperStyle.Paper));
        _size.AddThemeFontOverride("font", PaperStyle.Jost);
        _size.AddThemeFontSizeOverride("font_size", 22);
        _size.AddThemeColorOverride("font_color", PaperStyle.Ink);
        row.AddChild(_size);
        Chip(row, null, "size_up").Pressed += () => Style(s => s with { Size = Math.Min(64, s.Size + 2) });

        Gap(row);
        _bold = Toggle(row, "B", () => Style(s => s with { Bold = !s.Bold }));
        _italic = Toggle(row, "I", () => Style(s => s with { Italic = !s.Italic }));
        _underline = Toggle(row, "U", () => Style(s => s with { Underline = !s.Underline }));
        Gap(row);

        // Colors (color-wheel pickers)
        Button color = Chip(row, null, "text_color");
        _colorSwatch = Swatch(color);
        color.Pressed += () => PickColor(color, _s.Text.TypingStyle.Color, c => Style(s => s with { Color = c }), false);
        Button hl = Chip(row, null, "highlight");
        _highlightSwatch = Swatch(hl);
        hl.Pressed += () => PickColor(hl, _s.Text.TypingStyle.Highlight ?? "#F3D46B", c => Style(s => s with { Highlight = c }), true);

        // Align
        Button align = Chip(row, null, "align_left");
        Menu(align, m =>
        {
            m.AddOption("Align left", () => _s.Text.SetAlign(TextAlign.Left), () => _s.Text.CaretParagraph.Align == TextAlign.Left);
            m.AddOption("Center", () => _s.Text.SetAlign(TextAlign.Center), () => _s.Text.CaretParagraph.Align == TextAlign.Center);
            m.AddOption("Align right", () => _s.Text.SetAlign(TextAlign.Right), () => _s.Text.CaretParagraph.Align == TextAlign.Right);
        });
        Gap(row);

        Chip(row, null, "picture").Pressed += () => PictureRequested?.Invoke();
        ToolChip(row, Tool.Draw, "draw");
        ToolChip(row, Tool.Eraser, "eraser");
        ToolChip(row, Tool.Select, "select");
        Gap(row);

        Button sticker = ToolChip(row, Tool.Sticker, "sticker", toggles: false);
        Menu(sticker, m =>
        {
            m.AddOption("\"It works!\" seal", () => UseTool(Tool.Sticker, () => _s.Items.StickerId = "it_works"));
            m.AddOption("\"Tested\" stamp", () => UseTool(Tool.Sticker, () => _s.Items.StickerId = "tested"));
        });
        Button line = ToolChip(row, Tool.Line, "line", toggles: false);
        Menu(line, m =>
        {
            m.AddOption("Line", () => UseTool(Tool.Line, () => _s.Items.Arrow = false));
            m.AddOption("Arrow", () => UseTool(Tool.Line, () => _s.Items.Arrow = true));
        });
        Button shape = ToolChip(row, Tool.Shape, "shape", toggles: false);
        Menu(shape, m =>
        {
            foreach (ShapeKind k in Enum.GetValues<ShapeKind>())
                m.AddOption(k.ToString(), () => UseTool(Tool.Shape, () => _s.Items.Shape = k), () => _s.Items.Current == Tool.Shape && _s.Items.Shape == k);
        });
        Gap(row);

        Button git = Chip(row, null, "git", iconRight: false);
        Menu(git, BuildGitMenu);

        var done = new DoneSeal { Position = new Vector2(1370, -18) };
        done.Pressed += () => DoneRequested?.Invoke();
        AddChild(done);

        Refresh();
    }

    /// <summary>Updates toggles and labels from the current style and tool.</summary>
    public void Refresh()
    {
        TextStyle t = _s.Text.TypingStyle;
        _bold.SetPressedNoSignal(t.Bold);
        _italic.SetPressedNoSignal(t.Italic);
        _underline.SetPressedNoSignal(t.Underline);
        _size.Text = t.Size.ToString();
        _font.Text = t.Face == FontFace.Hand ? "Aa hand" : t.Face == FontFace.Abril ? "Aa title" : "Aa jost";
        _colorSwatch.Color = new Color(t.Color);
        _highlightSwatch.Color = t.Highlight == null ? new Color(0, 0, 0, 0) : new Color(t.Highlight);
        foreach (var (tool, b) in _toolButtons)
            b.SetPressedNoSignal(_s.Items.Current == tool);
    }

    public void CloseMenus()
    {
        foreach (AccordionMenu m in _menus) m.Close();
    }

    /// <summary>Opens menu number i as if its chip was clicked (used by the demo).</summary>
    public void OpenMenu(int i) => _menuChips[i].EmitSignal(BaseButton.SignalName.Pressed);

    public bool AnyMenuOpen() => _menus.Exists(m => m.Visible);

    // ---- Building helpers -------------------------------------------------------

    private void Style(Func<TextStyle, TextStyle> change)
    {
        _s.Items.Current = Tool.Text;                // formatting means we are writing
        _s.Text.ApplyStyle(change);
        Refresh();
    }

    private void UseTool(Tool tool, Action configure)
    {
        configure();
        _s.Items.Current = tool;
        _s.Items.Color = _s.Text.TypingStyle.Color;
        Refresh();
    }

    private Button Chip(Container row, string text, string icon, bool iconRight = false)
    {
        var b = new Button { Text = text ?? "", CustomMinimumSize = new Vector2(text == null ? 56 : 0, 56) };
        if (icon != null) b.Icon = PaperStyle.Icon(icon);
        b.IconAlignment = iconRight ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        b.ExpandIcon = false;
        PaperStyle.Chip(b);
        if (text != null && icon == "chevron") b.AddThemeConstantOverride("icon_max_width", 18);
        row.AddChild(b);
        return b;
    }

    private Button Toggle(Container row, string letter, Action onPress)
    {
        Button b = Chip(row, letter, null);
        b.CustomMinimumSize = new Vector2(46, 56);
        b.ToggleMode = true;
        b.AddThemeFontOverride("font", letter == "B" ? new FontVariation { BaseFont = PaperStyle.Jost, VariationEmbolden = 0.8f }
            : letter == "I" ? new FontVariation { BaseFont = PaperStyle.Jost, VariationTransform = new Transform2D(new Vector2(1, 0), new Vector2(0.25f, 1), Vector2.Zero) }
            : PaperStyle.Jost);
        b.Pressed += onPress;
        return b;
    }

    private Button ToolChip(Container row, Tool tool, string icon, bool toggles = true)
    {
        Button b = Chip(row, null, icon);
        b.ToggleMode = true;
        _toolButtons[tool] = b;
        if (toggles)
            b.Pressed += () =>
            {
                // Pressing the active tool again goes back to typing.
                _s.Items.Current = _s.Items.Current == tool ? Tool.Text : tool;
                _s.Items.Color = _s.Text.TypingStyle.Color;
                _s.Items.Select(null);
                Refresh();
            };
        return b;
    }

    private static void Gap(Container row) => row.AddChild(new Control { CustomMinimumSize = new Vector2(6, 0) });

    private static ColorRect Swatch(Button b)
    {
        var r = new ColorRect { Position = new Vector2(10, 46), Size = new Vector2(36, 6), MouseFilter = MouseFilterEnum.Ignore };
        b.AddChild(r);
        return r;
    }

    private void Menu(Button chip, Action<AccordionMenu> fill)
    {
        var m = new AccordionMenu();
        _menuLayer.AddChild(m);
        fill(m);
        _menus.Add(m);
        _menuChips.Add(chip);
        chip.Pressed += () =>
        {
            bool wasOpen = m.Visible;
            CloseMenus();
            if (wasOpen) { Refresh(); return; }
            m.Position = chip.Position + chip.GetParent<Control>().Position + new Vector2(-4, 64);
            float w = Mathf.Max(300, m.GetCombinedMinimumSize().X);
            if (m.Position.X + w > 1400) m.Position = new Vector2(1400 - w, m.Position.Y);   // keep on the book
            m.Open();
            Refresh();
        };
    }

    private void BuildGitMenu(AccordionMenu m)
    {
        var panel = new GitPanel();
        panel.Setup(_settings);
        m.AddStrip(panel);
        m.VisibilityChanged += () => { if (m.Visible) panel.OnOpened(); };
    }

    private void PickColor(Control chip, string current, Action<string> apply, bool allowNone)
    {
        CloseMenus();
        var popup = new PopupPanel();
        var box = new VBoxContainer();
        var picker = new ColorPicker
        {
            Color = new Color(current),
            PickerShape = ColorPicker.PickerShapeType.HsvWheel,
            EditAlpha = false,
            SamplerVisible = false,
            ColorModesVisible = false,
            SlidersVisible = false,
            HexVisible = true,
        };
        foreach (string hex in Palette) picker.AddPreset(new Color(hex));
        picker.ColorChanged += c => { apply("#" + c.ToHtml(false)); Refresh(); };
        box.AddChild(picker);
        if (allowNone)
        {
            var none = new Button { Text = "No highlight" };
            PaperStyle.Chip(none);
            none.Pressed += () => { apply(null); Refresh(); popup.Hide(); };
            box.AddChild(none);
        }
        popup.AddChild(box);
        AddChild(popup);
        popup.PopupHide += popup.QueueFree;
        Rect2 r = chip.GetGlobalRect();
        popup.Popup(new Rect2I((Vector2I)(r.Position + new Vector2(0, r.Size.Y + 6)), new Vector2I(300, 10)));
    }
}
