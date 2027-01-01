using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.Export;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;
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
    public event Action StickerImportRequested;
    public event Action ZoomRequested;
    public event Action ReadRequested;
    /// <summary>A menu opened (its number, as in <see cref="OpenMenu"/>).</summary>
    public event Action<int> MenuOpened;
    public event Action UploadRequested;
    public event Action SaveFilesRequested;

    private LogbookSession _s;
    private AppSettings _settings;
    private readonly List<AccordionMenu> _menus = new();
    private readonly List<Button> _menuChips = new();   // chip that opens each menu (same order)
    private readonly Dictionary<Tool, Button> _toolButtons = new();
    private Button _bold, _italic, _underline, _font;
    private Label _size;
    private ColorRect _colorSwatch, _highlightSwatch;
    private Control _menuLayer;
    private AccordionMenu _stickerMenu;
    private WashiTape _tape;
    private HFlowContainer _row;
    private Control _done;
    private Button _zoom, _git, _picture, _read;
    private float _width = 1400;        // toolbar width in page units (two pages)

    /// <summary>Soft highlighter colors (drawn see-through, so text stays readable).</summary>
    public static readonly string[] HighlightPalette =
        { "#F7E08A", "#F9C99B", "#F4B6C2", "#D7C4F0", "#AED6F1", "#B9E3C6" };

    public string HighlightPaletteFirst() => HighlightPalette[0];

    private static readonly (string Name, float Width)[] PenSizes = { ("Fine", 1.5f), ("Normal", 3f), ("Thick", 6f), ("Marker", 12f) };

    private static readonly string[] Palette =
        { "#29282A", "#A93A38", "#CE6B59", "#D97688", "#2F7690", "#3C89A4", "#3A5849", "#9CA372", "#A68577", "#F3D46B" };

    /// <summary>Another logbook was opened: the buttons now act on its session.</summary>
    public void SetSession(LogbookSession session)
    {
        _s = session;
        Refresh();
    }

    public void Setup(LogbookSession session, AppSettings settings)
    {
        _s = session;
        _settings = settings;
        Size = new Vector2(1480, 110);
        MouseFilter = MouseFilterEnum.Ignore;

        _tape = new WashiTape { Position = new Vector2(0, 6), Size = new Vector2(1400, 96) };
        AddChild(_tape);
        // A flow container lays the chips out in one row, or in more rows when
        // the toolbar is narrow (one page at a time, see SetCompact).
        var row = new HFlowContainer { Position = new Vector2(26, 20), Size = new Vector2(4000, 56), MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("h_separation", 5);
        row.AddThemeConstantOverride("v_separation", 10);
        row.Resized += FitTape;
        row.SortChildren += FitTape;           // a chip changed width (e.g. "Aa hand")
        _row = row;
        AddChild(row);
        _menuLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_menuLayer);

        // MAKE
        Button make = Chip(row, "MAKE", "chevron", iconRight: true);
        make.SetMeta(Speaker.SayMeta, "Make a title, a subtitle or a list");
        Menu(make, m =>
        {
            m.AddOption("Title", () => _s.Text.MakeNext(BlockKind.Title), () => _s.Text.CaretParagraph.Kind == BlockKind.Title, PaperStyle.Abril, 28);
            m.AddOption("Subtitle", () => _s.Text.MakeNext(BlockKind.Subtitle), () => _s.Text.CaretParagraph.Kind == BlockKind.Subtitle, GD.Load<FontFile>(Fonts.Files[FontFace.Hand]), 22);
            m.AddOption("•  List", () => _s.Text.MakeNext(BlockKind.List), () => _s.Text.CaretParagraph.Kind == BlockKind.List);
            m.AddOption("1.  Numbered list", () => _s.Text.MakeNext(BlockKind.Numbered), () => _s.Text.CaretParagraph.Kind == BlockKind.Numbered);
            m.AddOption("Regular text", () => _s.Text.MakeNext(BlockKind.Body), () => _s.Text.CaretParagraph.Kind == BlockKind.Body);
        });

        // Font
        _font = Chip(row, "Aa jost", "chevron", iconRight: true);
        Menu(_font, m =>
        {
            m.AddOption("Jost", () => Style(s => s with { Face = FontFace.Jost }), () => _s.Text.TypingStyle.Face == FontFace.Jost, PaperStyle.Jost);
            m.AddOption("Handwriting", () => Style(s => s with { Face = FontFace.Hand }), () => _s.Text.TypingStyle.Face == FontFace.Hand, GD.Load<FontFile>(Fonts.Files[FontFace.Hand]));
        });

        // Size down / value / up
        Button smaller = Chip(row, null, "size_down");
        smaller.TooltipText = "Smaller letters";
        smaller.Pressed += () => Style(s => s with { Size = Math.Max(10, s.Size - 2) });
        _size = new Label { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(40, 56), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _size.AddThemeStyleboxOverride("normal", PaperStyle.Box(PaperStyle.Paper));
        _size.AddThemeFontOverride("font", PaperStyle.Jost);
        _size.AddThemeFontSizeOverride("font_size", 22);
        _size.AddThemeColorOverride("font_color", PaperStyle.Ink);
        row.AddChild(_size);
        Button bigger = Chip(row, null, "size_up");
        bigger.TooltipText = "Bigger letters";
        bigger.Pressed += () => Style(s => s with { Size = Math.Min(64, s.Size + 2) });

        Gap(row);
        _bold = Toggle(row, "B", () => Style(s => s with { Bold = !s.Bold }));
        _italic = Toggle(row, "I", () => Style(s => s with { Italic = !s.Italic }));
        _underline = Toggle(row, "U", () => Style(s => s with { Underline = !s.Underline }));
        _underline.AddChild(new ColorRect { Color = PaperStyle.Ink, Position = new Vector2(16, 42), Size = new Vector2(14, 2), MouseFilter = MouseFilterEnum.Ignore });
        Gap(row);

        // Colors (color-wheel pickers)
        Button color = Chip(row, null, "text_color");
        _colorSwatch = Swatch(color);
        color.TooltipText = "Text color (stays until you change it)";
        color.Pressed += () => PickColor(color, _s.Text.TypingStyle.Color, c => { _s.Items.Current = Tool.Text; _s.Text.SetColor(c); }, null, Palette);
        Button hl = Chip(row, null, "highlight");
        _highlightSwatch = Swatch(hl);
        hl.TooltipText = "Highlight (stays until you pick \"No highlight\")";
        hl.Pressed += () => PickColor(hl, _s.Text.TypingStyle.Highlight ?? HighlightPalette[0], c => { _s.Items.Current = Tool.Text; _s.Text.SetHighlight(c); }, "No highlight", HighlightPalette);

        // Align
        Button align = Chip(row, null, "align_left");
        align.TooltipText = "Align the text";
        Menu(align, m =>
        {
            m.AddOption("Align left", () => _s.Text.SetAlign(TextAlign.Left), () => _s.Text.CaretParagraph.Align == TextAlign.Left);
            m.AddOption("Center", () => _s.Text.SetAlign(TextAlign.Center), () => _s.Text.CaretParagraph.Align == TextAlign.Center);
            m.AddOption("Align right", () => _s.Text.SetAlign(TextAlign.Right), () => _s.Text.CaretParagraph.Align == TextAlign.Right);
        });
        Gap(row);

        Button pic = Chip(row, null, "picture");
        _picture = pic;
        pic.Pressed += () => PictureRequested?.Invoke();
        Button draw = ToolChip(row, Tool.Draw, "draw", toggles: false);
        Menu(draw, m =>
        {
            foreach (var (name, width) in PenSizes)
            {
                Button b = m.AddOption(name, () => UseTool(Tool.Draw, () => _s.Items.PenWidth = width), () => _s.Items.PenWidth == width);
                b.Draw += () => b.DrawLine(new Vector2(150, b.Size.Y / 2), new Vector2(b.Size.X - 30, b.Size.Y / 2), PaperStyle.Ink, width, true);
            }
        }, Tool.Draw, picks: true);
        Button eraser = ToolChip(row, Tool.Eraser, "eraser", toggles: false);
        Menu(eraser, m =>
        {
            m.AddOption("Erase whole drawing", () => UseTool(Tool.Eraser, () => _s.Items.ErasePartial = false), () => _s.Items.Current == Tool.Eraser && !_s.Items.ErasePartial);
            m.AddOption("Erase parts", () => UseTool(Tool.Eraser, () => _s.Items.ErasePartial = true), () => _s.Items.Current == Tool.Eraser && _s.Items.ErasePartial);
        }, Tool.Eraser);
        ToolChip(row, Tool.Select, "select");
        Gap(row);

        Button sticker = ToolChip(row, Tool.Sticker, "sticker", toggles: false);
        Menu(sticker, m => { _stickerMenu = m; FillStickerMenu(); }, Tool.Sticker);
        Button line = ToolChip(row, Tool.Line, "line", toggles: false);
        Menu(line, m =>
        {
            foreach (var (name, arrow, dashed) in new[] { ("Line", false, false), ("Arrow", true, false), ("Dashed line", false, true), ("Dashed arrow", true, true) })
                m.AddOption(name, () => UseTool(Tool.Line, () => (_s.Items.Arrow, _s.Items.Dashed) = (arrow, dashed)),
                    () => _s.Items.Current == Tool.Line && _s.Items.Arrow == arrow && _s.Items.Dashed == dashed);
        }, Tool.Line);
        Button shape = ToolChip(row, Tool.Shape, "shape", toggles: false);
        Menu(shape, m =>
        {
            foreach (ShapeKind k in Enum.GetValues<ShapeKind>())
                m.AddOption(k.ToString(), () => UseTool(Tool.Shape, () => _s.Items.Shape = k), () => _s.Items.Current == Tool.Shape && _s.Items.Shape == k);
            Button fill = null;
            fill = m.AddOption("Color inside...", () => PickColor(shape, _s.Items.Fill ?? HighlightPalette[4], c =>
            {
                if (_s.Items.Selected is not ShapeItem) UseTool(Tool.Shape, () => { });
                _s.Items.SetFill(c);
                fill.QueueRedraw();
            }, "Empty inside", HighlightPalette));
            fill.Draw += () =>
            {
                var r = new Rect2(fill.Size.X - 64, 14, 40, fill.Size.Y - 28);
                if (_s.Items.Fill != null) fill.DrawRect(r, new Color(_s.Items.Fill));
                fill.DrawRect(r, PaperStyle.Ink, false, 2);
            };
        }, Tool.Shape);
        Gap(row);

        _zoom = Chip(row, null, "zoom");
        _zoom.ToggleMode = true;
        _zoom.Pressed += () => ZoomRequested?.Invoke();
        _read = Chip(row, null, "speaker");
        _read.ToggleMode = true;
        _read.Pressed += () => ReadRequested?.Invoke();
        Gap(row);

        Button git = Chip(row, null, "git", iconRight: false);
        _git = git;
        git.TooltipText = "GitHub and PDFs";
        Menu(git, BuildGitMenu);

        var done = new DoneSeal { Position = new Vector2(1370, -18) };
        _done = done;
        done.Pressed += () => DoneRequested?.Invoke();
        AddChild(done);

        ShowKeys();
        Prefs.Changed += ShowKeys;
        Refresh();
    }

    // ---- Shortcuts --------------------------------------------------------------

    /// <summary>The chips that have a shortcut, with their action and name.</summary>
    private (string Id, Button Chip, string Name)[] Keyed => new[]
    {
        ("bold", _bold, "Bold"), ("italic", _italic, "Italic"), ("underline", _underline, "Underline"),
        ("tool.picture", _picture, "Insert a picture"), ("tool.draw", _toolButtons[Tool.Draw], "Draw"),
        ("tool.eraser", _toolButtons[Tool.Eraser], "Eraser"), ("tool.select", _toolButtons[Tool.Select], "Select"),
        ("tool.stickers", _toolButtons[Tool.Sticker], "Stickers"), ("tool.line", _toolButtons[Tool.Line], "Line or arrow"),
        ("tool.shapes", _toolButtons[Tool.Shape], "Shapes"), ("tool.lens", _zoom, "Zoom lens"), ("read", _read, "Read the page out loud"),
    };

    /// <summary>Writes the keys of today in the tooltips: "Bold (Ctrl+B)".</summary>
    private void ShowKeys()
    {
        foreach (var (id, chip, name) in Keyed)
            chip.TooltipText = Shortcuts.KeysOf(id).Count > 0 ? $"{name} ({Shortcuts.Label(id)})" : name;
        if (_read.Visible == Prefs.Now.Access.Speaker) return;
        _read.Visible = Prefs.Now.Access.Speaker;      // this chip is only there with the speaker on
        FitTape();
    }

    /// <summary>A shortcut of one of the tools presses its chip; true if this was one.</summary>
    public bool UseKey(InputEvent ev)
    {
        if (Shortcuts.Hit(ev, "tool.write"))
        {
            CloseMenus();
            _s.Items.Current = Tool.Text;
            _s.Items.Select(null);
            Refresh();
            return true;
        }
        foreach (var (id, chip, _) in Keyed)
            if ((id == "read" || id.StartsWith("tool.")) && chip.Visible && Shortcuts.Hit(ev, id))
            {
                chip.EmitSignal(BaseButton.SignalName.Pressed);
                return true;
            }
        return false;
    }

    public override void _ExitTree() => Prefs.Changed -= ShowKeys;

    /// <summary>
    /// Sticker menu: pictures of your saved stickers and of all the ones of the
    /// Customize menu, and "Add sticker" which saves a picture for later.
    /// </summary>
    public void FillStickerMenu()
    {
        _stickerMenu.Clear();
        var grid = new GridContainer { Columns = 4 };
        foreach (string id in Enumerable.Range(0, Stickers.Tabs.Length).SelectMany(Stickers.InTab).Distinct())
        {
            if (id == Stickers.TagId || Stickers.Texture(id) is not { } picture) continue;       // the tag is only for covers
            var b = new Button { Icon = picture, ExpandIcon = true, CustomMinimumSize = new Vector2(66, 66), IconAlignment = HorizontalAlignment.Center };
            PaperStyle.Chip(b);
            b.RemoveThemeColorOverride("icon_normal_color");
            b.AddThemeConstantOverride("icon_max_width", 58);
            b.SetMeta(Speaker.SayMeta, StickerLibrary.IsMine(id) ? "One of my stickers" : $"Sticker: {id.Replace('_', ' ')}");
            b.Pressed += () => { UseSticker(id); CloseMenus(); };
            grid.AddChild(b);
        }
        int rows = Mathf.CeilToInt(grid.GetChildCount() / 4f);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(292, Mathf.Min(rows, 5) * 70), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(grid);
        var sheet = new PanelContainer();
        sheet.AddThemeStyleboxOverride("panel", PaperStyle.Box(PaperStyle.PaperDark));
        sheet.AddChild(scroll);
        _stickerMenu.AddStrip(sheet);
        _stickerMenu.AddOption("+  Add sticker from a file...", () => StickerImportRequested?.Invoke());
        _sharpFor = 0;                                 // new strips: make their text sharp too
    }

    /// <summary>Updates toggles and labels from the current style and tool.</summary>
    public void Refresh()
    {
        TextStyle t = _s.Text.TypingStyle;
        _bold.SetPressedNoSignal(t.Bold);
        _italic.SetPressedNoSignal(t.Italic);
        _underline.SetPressedNoSignal(t.Underline);
        _size.Text = t.Size.ToString();
        _size.SetMeta(Speaker.SayMeta, $"Letter size {t.Size}");
        _font.SetMeta(Speaker.SayMeta, $"Font: {(t.Face == FontFace.Hand ? "handwriting" : t.Face == FontFace.Abril ? "title" : "Jost")}");
        _font.Text = t.Face == FontFace.Hand ? "Aa hand" : t.Face == FontFace.Abril ? "Aa title" : "Aa jost";
        _colorSwatch.Color = new Color(t.Color);
        _highlightSwatch.Color = t.Highlight == null ? new Color(0, 0, 0, 0) : new Color(t.Highlight);
        foreach (var (tool, b) in _toolButtons)
            b.SetPressedNoSignal(_s.Items.Current == tool);
    }

    /// <summary>The toolbar on the story sheet of a finished logbook (pin flow):
    /// the same tools, but no DONE seal, no zoom lens and no GitHub menu.</summary>
    public void StoryMode()
    {
        _done.Visible = false;
        _zoom.Visible = false;
        _git.Visible = false;
        FitTape();
    }

    // ---- Sharp text ------------------------------------------------------------

    private float _sharpFor;            // the size on screen the letters were last drawn for

    /// <summary>The toolbar is stretched to the size of the book: when that size
    /// changes, its letters are redrawn at the new size (see SharpText).</summary>
    public override void _Process(double delta)
    {
        if (_read.Visible) _read.SetPressedNoSignal(Speaker.Now?.Reading == true);
        float now = SharpText.PixelsPerUnit(_row);
        if (Mathf.IsEqualApprox(now, _sharpFor)) return;
        _sharpFor = now;
        SharpText.Apply(this);
        _done.QueueRedraw();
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

    /// <summary>
    /// Compact = one page wide (split screen): the chips wrap onto more rows of
    /// tape and the DONE seal sits at the end of the tape.
    /// </summary>
    /// <summary>compact = one page (chips wrap). widthUnits = toolbar width in page
    /// units: the page (or spread) width, which follows the logbook size.</summary>
    public void SetCompact(bool compact, float widthUnits)
    {
        if (_compact == compact && Mathf.IsEqualApprox(_width, widthUnits) && Mathf.IsEqualApprox(_grow, Grow)) return;
        _compact = compact;
        _width = widthUnits;
        _grow = Grow;
        FitTape();
    }

    private bool _compact;
    private float _grow = 1f;
    private const float SealRoom = 120f;          // the DONE seal sits on the end of the tape
    private float RowRoom => _width - 70;   // space for the chips on the tape (two pages)

    /// <summary>Bigger logbooks get bigger chips (the toolbar uses the extra room):
    /// up to 25 % bigger, so the tape still ends above the first ruled line.</summary>
    private static float Grow => Mathf.Clamp(PageGeometry.Width / 700f, 1f, 1.25f);

    /// <summary>Changes the row width only when it differs (a resize calls FitTape again).</summary>
    private void SetRowWidth(float w)
    {
        if (!Mathf.IsEqualApprox(_row.Size.X, w)) _row.Size = new Vector2(w, 0);
    }

    public void SetZoomed(bool zoomed) => _zoom.SetPressedNoSignal(zoomed);

    private void FitTape()
    {
        float grow = _grow;
        if (!_compact)
        {
            // Two pages: one row that never wraps. Measure it, then grow it (big
            // books) or shrink it (if it is longer than the tape).
            SetRowWidth(4000);
            float used = 0;
            foreach (Node n in _row.GetChildren())
                if (n is Control c && c.Visible) used = Mathf.Max(used, c.Position.X + c.Size.X);
            float k = Mathf.Min(grow, (RowRoom - SealRoom * 0.4f) / Mathf.Max(1f, used));
            _row.Scale = Vector2.One * k;
            _row.Position = new Vector2(26, 20);
            _tape.Size = new Vector2(_width, 56 * k + 40);
            _done.Position = new Vector2(_width - 30, -18);
            Size = new Vector2(_width + 80, 56 * k + 54);
            return;
        }
        // One page: the chips wrap onto more rows. The DONE seal moves INSIDE the
        // tape's end (it used to stick out past the page, out of the window).
        _row.Scale = Vector2.One * grow;
        SetRowWidth((_width - 40 - SealRoom) / grow);
        _row.Position = new Vector2(26, 20);
        float h = Mathf.Max(56, _row.Size.Y) * grow;
        _tape.Size = new Vector2(_width, h + 40);
        _done.Position = new Vector2(_width - SealRoom - 4, -14);
        Size = new Vector2(_width, h + 54);
    }

    /// <summary>Selects a sticker by id (after importing a new one).</summary>
    public void UseSticker(string id) => UseTool(Tool.Sticker, () => _s.Items.StickerId = id);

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

    /// <summary>
    /// A chip that opens an accordion menu. If "tool" is given and that tool is
    /// active, clicking the chip again goes back to writing instead. picks = the
    /// chip also takes the tool right away (the menu only has its sizes).
    /// </summary>
    private void Menu(Button chip, Action<AccordionMenu> fill, Tool? tool = null, bool picks = false)
    {
        var m = new AccordionMenu();
        _menuLayer.AddChild(m);
        fill(m);
        _menus.Add(m);
        _menuChips.Add(chip);
        m.VisibilityChanged += () => { if (m.Visible) MenuOpened?.Invoke(_menus.IndexOf(m)); };
        chip.Pressed += () =>
        {
            bool wasOpen = m.Visible;
            CloseMenus();
            if (wasOpen) { Refresh(); return; }
            if (tool != null && _s.Items.Current == tool)
            {
                _s.Items.Current = Tool.Text;
                _s.Items.Select(null);
                Refresh();
                return;
            }
            m.Position = _row.Position + chip.Position * _row.Scale + new Vector2(-4, 64 * _row.Scale.Y);
            float w = Mathf.Max(300, m.GetCombinedMinimumSize().X);
            if (m.Position.X + w > _width) m.Position = new Vector2(_width - w, m.Position.Y);   // keep on the book
            if (picks) UseTool(tool.Value, () => _s.Items.Select(null));
            m.Open();
            Refresh();
        };
    }

    private void BuildGitMenu(AccordionMenu m)
    {
        var panel = new GitPanel();
        panel.Setup(_settings);
        panel.UploadRequested += () => UploadRequested?.Invoke();
        panel.SaveFilesRequested += () => SaveFilesRequested?.Invoke();
        m.AddStrip(panel);
        m.VisibilityChanged += () => { if (m.Visible) panel.OnOpened(); };
    }

    private void PickColor(Control chip, string current, Action<string> apply, string none, string[] presets)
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
        foreach (string hex in presets) picker.AddPreset(new Color(hex));
        picker.ColorChanged += c => { apply("#" + c.ToHtml(false)); Refresh(); };
        picker.PresetsVisible = true;
        box.AddChild(picker);
        if (none != null)
        {
            var clear = new Button { Text = none };
            PaperStyle.Chip(clear);
            clear.Pressed += () => { apply(null); Refresh(); popup.Hide(); };
            box.AddChild(clear);
        }
        ColorWords.Help(popup, box, picker);
        popup.AddChild(box);
        AddChild(popup);
        popup.PopupHide += popup.QueueFree;
        Rect2 r = chip.GetGlobalRect();
        popup.Popup(new Rect2I((Vector2I)(r.Position + new Vector2(0, r.Size.Y + 6)), new Vector2I(300, 10)));
    }
}
