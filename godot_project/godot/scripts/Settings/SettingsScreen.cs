using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Loria;
using MyEngineeringLogbook.Room;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// The Settings menu: the screen of Loria's laptop, with one window and five
/// tabs. The class is written in five files:
///   SettingsScreen.cs       - the computer: log in, window, tabs, Loria, opening and closing;
///   SettingsScreen.Pages.cs - what each tab shows;
///   SettingsScreen.Sync.cs  - the Sync tab;
///   SettingsScreen.Discord.cs - the Discord tab;
///   SettingsScreen.Keys.cs  - changing a key, and the questions ("Keep this picture?").
/// After every change the screen is built again from Prefs.Now (Render), so what
/// you see is always what is saved. The changes are put to work by Picture,
/// Comfort, Speaker and Shortcuts, which listen to Prefs.Changed.
/// </summary>
public partial class SettingsScreen : Node
{
    public enum Page { Graphics, Controls, Sync, Discord, Access }
    private static readonly (Page Page, string Name, string Icon)[] Tabs =
        { (Page.Graphics, "Graphics", "graphics"), (Page.Controls, "Shortcuts and Controls", "controls"), (Page.Sync, "Sync", "sync"), (Page.Discord, "Discord", "discord"), (Page.Access, "Accessibility", "access") };

    public event Action Closed;
    public bool IsOpen { get; private set; }
    public Page Tab { get; private set; } = Page.Graphics;
    public Speaker Speaker;                          // set by Main

    private Camera3D _camera;
    private Func<Transform3D> _seat;
    private CanvasLayer _layer;
    private Control _stage;                          // everything, in the units of a 1920 x 1080 window
    private Control _content;                        // rebuilt by Render
    private Control _screen;                         // the glass of the laptop
    private LoriaSprite _loria;
    private ScrollContainer _list;
    private Label _dots, _toast, _clock;
    private bool _logged, _narrow, _sure;
    private float _login;
    private Tween _move;
    private (Mood Mood, string Text) _line;
    private int _tour = -1;                          // the step of "Show me around", -1 = not running
    private Control _ring;
    private readonly Dictionary<string, Control> _tourSpots = new();
    private double _toastLeft, _sureLeft;

    private static GraphicsPrefs G => Prefs.Now.Graphics;
    private static AccessPrefs A => Prefs.Now.Access;

    /// <summary>laptop = the 3D model on the desk; seat = where the camera sits at the desk.</summary>
    public void Setup(Camera3D camera, Node3D laptop, Func<Transform3D> seat)
    {
        _camera = camera;
        _laptop = laptop;
        _seat = seat;
        _layer = new CanvasLayer { Layer = 6, Visible = false };
        AddChild(_layer);
        _stage = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _layer.AddChild(_stage);
        ListenToSync();
        GetViewport().SizeChanged += () => { if (IsOpen && _layer.Visible) { Fit(); Render(); } };
    }
    private Node3D _laptop;

    // ------------------------------------------------------------ opening and closing

    /// <summary>In front of the laptop, so close that its screen fills the window.</summary>
    private Transform3D ScreenPose()
    {
        // the glass of the model: 0.29 x 0.18 m, leaning back 15 degrees (in the space of the laptop)
        const float width = 0.29f, height = 0.18f, lean = 0.262f;
        Vector3 up = new(0, Mathf.Cos(lean), -Mathf.Sin(lean)), front = new(0, Mathf.Sin(lean), Mathf.Cos(lean));
        Vector3 middle = new Vector3(0, 0.012f, -0.11f) + up * 0.105f;
        Vector2 window = GetViewport().GetVisibleRect().Size;
        float tan = Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2));
        float distance = Mathf.Min(height / 2 / tan, width / 2 / (tan * window.X / Mathf.Max(1, window.Y)));
        Transform3D glass = _laptop.GlobalTransform.Orthonormalized() * new Transform3D(new Basis(Vector3.Right, up, front), middle);
        return glass.TranslatedLocal(new Vector3(0, 0, distance));
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        Fly(ScreenPose(), 0.75f, () =>
        {
            _layer.Visible = true;
            GetViewport().Disable3D = true;          // the computer covers the room: no need to draw it
            Fit();
            _login = 0;
            if (_logged) { SayPage(); Preview(); }
            Render();
            _content.Modulate = Colors.Transparent;
            CreateTween().TweenProperty(_content, "modulate:a", 1f, 0.2f);
        });
    }

    public void Close()
    {
        if (!IsOpen || !_layer.Visible) return;
        if (_ask == Ask.Keep) GoBackToOldPicture();
        _ask = Ask.Nothing;
        _tour = -1;
        _layer.Visible = false;
        StopPreview();
        GetViewport().Disable3D = false;
        _camera.GlobalTransform = ScreenPose();
        Fly(_seat(), 0.6f, () => { IsOpen = false; Closed?.Invoke(); });
    }

    private void Fly(Transform3D to, float seconds, Action then)
    {
        Transform3D from = _camera.GlobalTransform;
        _move?.Kill();
        _move = CreateTween();
        _move.TweenMethod(Callable.From<float>(k => _camera.GlobalTransform = from.InterpolateWith(to, k)), 0f, 1f, seconds)
             .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _move.TweenCallback(Callable.From(then));
    }

    /// <summary>Loria's password is long enough. Any click skips it.</summary>
    private void LogIn()
    {
        if (_logged) return;
        _logged = true;
        SayPage();
        Preview();
        Render();
    }

    public void GoTo(Page page)
    {
        Tab = page;
        _find = "";
        _sure = false;
        _toastLeft = 0;
        _scroll = 0;
        SayPage();
        Preview();
        Render();
    }

    // ------------------------------------------------------------ Loria at the computer

    private void Say(string what) { if (_tour < 0) _line = LoriaScript.Computer[what]; }
    private void SayPage() => Say(Tab.ToString());

    private void TourStep(int i)
    {
        _tour = i < LoriaScript.ComputerTour.Length ? i : -1;
        if (_tour < 0) { SayPage(); Render(); return; }
        var (spot, mood, text) = LoriaScript.ComputerTour[i];
        _line = (mood, text);
        if (Enum.TryParse(spot, out Page page) && page != Tab) { Tab = page; _scroll = 0; Preview(); }
        Render();
    }

    // ------------------------------------------------------------ building the screen

    private void Fit()
    {
        Vector2 window = GetViewport().GetVisibleRect().Size;
        float u = Letters.Unit(window);
        _narrow = window.X / Mathf.Max(1, window.Y) < 1.3f;
        _stage.Scale = Vector2.One * u;
        _stage.Size = window / u;
    }

    private static void Fill(Control c, float left = 0, float top = 0, float right = 0, float bottom = 0)
    {
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        c.OffsetLeft = left; c.OffsetTop = top; c.OffsetRight = -right; c.OffsetBottom = -bottom;
    }

    private static T Add<T>(Node parent, T child) where T : Node { parent.AddChild(child); return child; }

    /// <summary>Builds everything again from the settings of now.</summary>
    private void Render()
    {
        List<int> focus = FocusPath();
        if (_list != null && IsInstanceValid(_list) && !_list.IsQueuedForDeletion()) _scroll = _list.ScrollVertical;
        if (_loria?.GetParent() is { } old) old.RemoveChild(_loria);
        if (_content != null) { _content.Visible = false; _content.QueueFree(); }
        _tourSpots.Clear();
        _rows.Clear();
        _list = null;
        _dots = _toast = _clock = null;
        _keyboard = null;

        _content = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        Fill(_content);
        _stage.AddChild(_content);
        Vector4 frame = _narrow ? new(26, 30, 26, 48) : new(40, 36, 40, 52);           // left, top, right, bottom of the glass
        _screen = Add(_content, new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Stop });
        Fill(_screen, frame.X, frame.Y, frame.Z, frame.W);
        var wall = Add(_screen, new TextureRect { Texture = WindowView.TextureOf(WindowView.Wanted()), StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore });
        Fill(wall);
        if (!_logged) BuildLogin();
        else
        {
            BuildLoria();
            BuildWindow();
            BuildBar();
            BuildToast();
            BuildRing();
            BuildAsk();
        }
        BuildLaptop(frame);
        if (focus != null && _ask == Ask.Nothing) Refocus(focus);
        if (_list != null) RestoreScroll(_list, _scroll);
    }
    private int _scroll;

    /// <summary>The list knows its length only after the next layout.</summary>
    private async void RestoreScroll(ScrollContainer list, int to)
    {
        if (to == 0) return;
        list.Modulate = Colors.Transparent;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(list)) return;
        list.ScrollVertical = to;
        list.Modulate = Colors.White;
    }

    /// <summary>Where the keyboard is (child numbers from the top), to come back there after Render.</summary>
    private List<int> FocusPath()
    {
        Control f = GetViewport().GuiGetFocusOwner();
        if (f == null || _content == null || !f.HasFocus(true) || !_content.IsAncestorOf(f)) return null;
        var path = new List<int>();
        for (Node n = f; n != _content; n = n.GetParent()) path.Insert(0, n.GetIndex());
        return path;
    }

    private void Refocus(List<int> path)
    {
        Node n = _content;
        foreach (int i in path)
        {
            if (i >= n.GetChildCount()) return;
            n = n.GetChild(i);
        }
        if (n is Control { FocusMode: Control.FocusModeEnum.All } c) c.GrabFocus();
    }

    /// <summary>The frame of the laptop, over the edges of the glass.</summary>
    private void BuildLaptop(Vector4 frame)
    {
        const int beyond = 60, round = 16;           // the frame goes past the window; round = corners of the glass
        var bezel = new StyleBoxFlat
        {
            BgColor = Smoke, BorderColor = Smoke, DrawCenter = false,
            BorderWidthLeft = (int)frame.X + beyond, BorderWidthTop = (int)frame.Y + beyond, BorderWidthRight = (int)frame.Z + beyond, BorderWidthBottom = (int)frame.W + beyond,
        };
        bezel.SetExpandMarginAll(beyond);
        bezel.SetCornerRadiusAll((int)frame.Y + beyond + round);
        var panel = Add(_content, new Panel { MouseFilter = Control.MouseFilterEnum.Ignore });
        panel.AddThemeStyleboxOverride("panel", bezel);
        Fill(panel);
        var edge = Box(Colors.Transparent, 5, round + 4);
        edge.DrawCenter = false;
        var line = Add(_content, new Panel { MouseFilter = Control.MouseFilterEnum.Ignore });
        line.AddThemeStyleboxOverride("panel", edge);
        Fill(line, frame.X - 3, frame.Y - 3, frame.Z - 3, frame.W - 3);
        var eye = Add(_content, new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(12, 12), Position = new Vector2(_stage.Size.X / 2 - 6, frame.Y / 2 - 8) });
        eye.AddThemeStyleboxOverride("panel", Box(Ink, 0, 6));
        Label brand = Add(_content, Text("Notison", 24, Cream, Title));
        brand.HorizontalAlignment = HorizontalAlignment.Center;
        brand.Position = new Vector2(0, _stage.Size.Y - frame.W + 7);
        brand.Size = new Vector2(_stage.Size.X, 34);
    }

    private static readonly Dictionary<DayPart, Color> Sky = new()
        { [DayPart.Morning] = new("E9B49A"), [DayPart.Noon] = new("7FB1BD"), [DayPart.Afternoon] = new("E2B65A"), [DayPart.Night] = new("4A5A86") };

    private LoriaSprite Loria(Rect2 view, Mood mood)
    {
        _loria ??= new LoriaSprite();
        _loria.View = view;
        _loria.Mood = mood;
        return _loria;
    }

    private void BuildLogin()
    {
        var dark = Add(_screen, new ColorRect { Color = new Color(0.12f, 0.08f, 0.06f, 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore });
        Fill(dark);
        var box = Add(_screen, new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
        box.AddThemeConstantOverride("separation", 20);
        Fill(box);
        var round = Add(box, new Panel { CustomMinimumSize = new Vector2(260, 260), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, ClipChildren = CanvasItem.ClipChildrenMode.AndDraw, MouseFilter = Control.MouseFilterEnum.Ignore });
        round.AddThemeStyleboxOverride("panel", Box(new Color("7FB1BD"), 0, 130));
        LoriaSprite who = Loria(new Rect2(-24, 4, 196, 232), Mood.Wink);
        who.Position = new Vector2(26, 24);
        who.Size = new Vector2(208, 246);
        round.AddChild(who);
        StyleBoxFlat edge = Box(Colors.Transparent, 6, 130);
        edge.DrawCenter = false;
        var ring = Add(round, new Panel { Size = new Vector2(260, 260), MouseFilter = Control.MouseFilterEnum.Ignore });
        ring.AddThemeStyleboxOverride("panel", edge);
        Label name = Add(box, Text("Loria", 52, Cream, Title));
        name.HorizontalAlignment = HorizontalAlignment.Center;
        _dots = Add(box, Text("", 40, Ink, new FontVariation { BaseFont = Body, VariationEmbolden = 1.2f, SpacingGlyph = 5 }));
        _dots.AddThemeStyleboxOverride("normal", Box(Cream, 4, 30, null, 22));
        _dots.CustomMinimumSize = new Vector2(330, 58);
        _dots.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _dots.VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>The user of this computer: Loria, also when they are switched off.</summary>
    private void BuildLoria()
    {
        bool quiet = !A.Loria && _line.Text != LoriaScript.Computer["off"].Text;
        var (mood, text) = quiet ? LoriaScript.Computer["away"] : _line;
        var card = Add(_screen, new Control { MouseFilter = Control.MouseFilterEnum.Pass });
        card.SetMeta(Speaker.SayMeta, "Loria, the user of this computer. " + text);
        card.Position = _narrow ? new Vector2(20, 18) : new Vector2(34, 34);
        card.Size = _narrow ? new Vector2(_stage.Size.X - 92, 164) : new Vector2(324, 700);
        Vector2 photo = _narrow ? new Vector2(172, 140) : new Vector2(324, 262);

        var face = Add(card, new Panel { Size = photo, MouseFilter = Control.MouseFilterEnum.Ignore });
        face.AddThemeStyleboxOverride("panel", Box(Sky[WindowView.Wanted()], 4, 14, new Vector2(8, 9)));
        var inside = Add(face, new Control { ClipContents = true, Position = new Vector2(4, 4), Size = photo - new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore });
        bool arms = mood is Mood.Erm or Mood.TiredCoffee or Mood.HappyCoffee or Mood.Bye or Mood.Cinema;
        LoriaSprite who = Loria(arms ? LoriaSprite.Full : new Rect2(-76, -14, 300, 251), mood);
        who.Size = new Vector2(inside.Size.X, inside.Size.X * 251 / 300);
        who.Position = new Vector2(0, inside.Size.Y - who.Size.Y + 3);
        inside.AddChild(who);

        // the tape with the name
        int name = _narrow ? 20 : T(24);
        var font = new FontVariation { BaseFont = Body, VariationEmbolden = 0.6f, SpacingGlyph = 3 };
        var tape = Add(card, new WashiTape { Size = new Vector2(font.GetStringSize("LORIA", HorizontalAlignment.Left, -1, name).X + 44, name * 1.75f), Rotation = -0.035f, MouseFilter = Control.MouseFilterEnum.Ignore });
        tape.Position = new Vector2(_narrow ? 10 : 16, photo.Y - (_narrow ? 12 : 22));
        Label l = Add(tape, Text("LORIA", name, Cream, font));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Size = tape.Size;

        // what they say
        var say = Add(card, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass });
        say.AddThemeStyleboxOverride("panel", Box(Cream, 4, 14, new Vector2(8, 9), 20, _narrow ? 8 : 14));
        if (_narrow) { say.Position = new Vector2(198, 0); say.Size = new Vector2(card.Size.X - 198, 140); }
        else { say.Position = new Vector2(0, tape.Position.Y + tape.Size.Y + 18); say.Size = new Vector2(324, 0); }
        var words = Add(say, new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        words.AddThemeConstantOverride("separation", 4);
        Label line = Add(words, Text(text, _narrow ? Mathf.Clamp(A.TextSize, 20, 24) : T(23), Ink, null, true));
        line.CustomMinimumSize = new Vector2(100, 0);
        line.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        if (!quiet && A.Loria)
        {
            var foot = Add(words, new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
            if (_tour >= 0)
            {
                Label count = Add(foot, Text($"{_tour + 1} of {LoriaScript.ComputerTour.Length}", T(18), Mute));
                count.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                Add(foot, Link(_tour < LoriaScript.ComputerTour.Length - 1 ? "Next ▸" : "Got it ▸", () => TourStep(_tour + 1)));
            }
            else Add(foot, Link("Show me around", () => TourStep(0)));
        }
    }

    private void BuildWindow()
    {
        var window = Add(_screen, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop });
        window.AddThemeStyleboxOverride("panel", Box(Cream, 4, 14, new Vector2(12, 13), 4, 4));
        if (_narrow) Fill(window, 20, 196, 20, 84); else Fill(window, 392, 34, 34, 96);
        var all = Add(window, new VBoxContainer());
        all.AddThemeConstantOverride("separation", 0);

        // the title bar
        var head = Add(all, new PanelContainer());
        StyleBoxFlat red = Box(Red, 0, 0, null, 0, 6);
        red.CornerRadiusTopLeft = red.CornerRadiusTopRight = 10;
        red.ContentMarginLeft = 20;
        red.ContentMarginRight = 8;
        head.AddThemeStyleboxOverride("panel", red);
        var title = Add(head, new HBoxContainer());
        title.AddThemeConstantOverride("separation", 14);
        Add(title, new TextureRect { Texture = Icon("gear"), Modulate = Cream, CustomMinimumSize = new Vector2(34, 34), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore });
        Label name = Add(title, Text("Settings", 32, Cream, Title));
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Add(title, IconButton("x", Close, "Close, and back to the desk", true));

        // the tabs
        var strip = Add(all, new PanelContainer());
        StyleBoxFlat brick = Box(Brick, 0, 0);
        brick.BorderWidthBottom = 4;
        brick.ContentMarginLeft = _narrow ? 10 : 18;
        brick.ContentMarginTop = 10;
        brick.ContentMarginBottom = 4;
        strip.AddThemeStyleboxOverride("panel", brick);
        var tabs = Add(strip, new HBoxContainer());
        tabs.AddThemeConstantOverride("separation", _narrow ? 6 : 8);
        _tourSpots["tabs"] = tabs;
        foreach (var (page, text, icon) in Tabs)
            _tourSpots[page.ToString()] = Add(tabs, SettingsLook.Tab(_narrow && page == Page.Controls ? "Shortcuts" : text, icon, page == Tab, () => GoTo(page), _narrow ? Mathf.Clamp(A.TextSize, 21, 25) : T(24)));

        // the page: a list, and in a wide window a side with pictures
        var body = Add(all, new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        body.AddThemeConstantOverride("separation", 0);
        var margin = Add(body, new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 4);
        margin.AddThemeConstantOverride("margin_top", 4);
        var column = Add(margin, new VBoxContainer());
        if (Tab == Page.Controls) BuildFind(column);
        _list = Add(column, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true });
        Bar(_list, Sand, Teal);
        _items = Add(_list, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _items.AddThemeConstantOverride("separation", 0);
        VBoxContainer side = null;
        if (!_narrow)
        {
            var back = Add(body, new PanelContainer { CustomMinimumSize = new Vector2(500, 0) });
            StyleBoxFlat sand = Box(Sand, 0, 0, null, 24, 20);
            sand.BorderWidthLeft = 4;
            sand.ContentMarginRight = 14;
            back.AddThemeStyleboxOverride("panel", sand);
            var scroll = Add(back, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
            Bar(scroll, Cream, Teal);
            side = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            side.AddThemeConstantOverride("separation", 14);
        }
        switch (Tab)
        {
            case Page.Graphics: GraphicsList(); if (side != null) GraphicsSide(side); break;
            case Page.Controls: KeyList(); if (side != null) KeySide(side); break;
            case Page.Sync: SyncList(); if (side != null) SyncSide(side); break;
            case Page.Discord: DiscordList(); if (side != null) DiscordSide(side); break;
            default: AccessList(); if (side != null) AccessSide(side); break;
        }

        // the foot
        var foot = Add(all, new PanelContainer());
        StyleBoxFlat line = Box(Cream, 0, 0, null, 24, 9);
        line.BorderWidthTop = 4;
        line.CornerRadiusBottomLeft = line.CornerRadiusBottomRight = 10;
        foot.AddThemeStyleboxOverride("panel", line);
        var row = Add(foot, new HBoxContainer());
        Label saved = Add(row, Text("Changes are saved right away.", T(20), Ink));
        saved.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (Tab is not (Page.Sync or Page.Discord)) _tourSpots["reset"] = Add(row, Push(_sure ? "Sure? Click again" : "Put this page back", PutBack, _sure, _sure ? "" : "Put this page back to how it was"));
    }

    /// <summary>A scroll bar that is easy to see and grab.</summary>
    private static void Bar(ScrollContainer s, Color track, Color grab)
    {
        VScrollBar bar = s.GetVScrollBar();
        bar.CustomMinimumSize = new Vector2(16, 0);
        StyleBoxFlat Round(Color c) => Box(c, 0, 8, null, 8);
        bar.AddThemeStyleboxOverride("scroll", Round(track));
        bar.AddThemeStyleboxOverride("grabber", Round(grab));
        bar.AddThemeStyleboxOverride("grabber_highlight", Round(Coral));
        bar.AddThemeStyleboxOverride("grabber_pressed", Round(Coral));
    }

    /// <summary>The bar at the bottom of the computer: back to the desk, and the clock.</summary>
    private void BuildBar()
    {
        var bar = Add(_screen, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop });
        bar.AddThemeStyleboxOverride("panel", Box(Ink, 0, 0, null, 20, 8));
        bar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetLeft = bar.OffsetRight = bar.OffsetBottom = 0;
        bar.OffsetTop = -68;
        var row = Add(bar, new HBoxContainer());
        row.AddThemeConstantOverride("separation", 12);
        if (Shortcuts.KeysOf("back").Count > 0) { Control key = Add(row, FixedKey(Shortcuts.Label("back"), Cream)); key.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; }
        Button leave = Add(row, Link("back to desk", Close));
        leave.AddThemeFontOverride("font", Body);
        foreach (string n in new[] { "font_color", "font_focus_color" }) leave.AddThemeColorOverride(n, Cream);
        foreach (string n in new[] { "font_hover_color", "font_pressed_color" }) leave.AddThemeColorOverride(n, Gold);
        _clock = Add(row, Text("", 18, Cream));
        _clock.HorizontalAlignment = HorizontalAlignment.Right;
        _clock.VerticalAlignment = VerticalAlignment.Center;
        _clock.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }

    private void BuildToast()
    {
        _toast = Add(_screen, Text(_toastText, T(22), Colors.White));
        _toast.AddThemeStyleboxOverride("normal", Box(Fern, 4, 10, new Vector2(6, 7), 22, 10));
        _toast.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _toast.GrowHorizontal = _toast.GrowVertical = Control.GrowDirection.Begin;
        _toast.OffsetLeft = _toast.OffsetRight = _narrow ? -40 : -58;
        _toast.OffsetTop = _toast.OffsetBottom = -186;
        _toast.Visible = _toastLeft > 0;
    }
    private string _toastText = "";

    /// <summary>A short note in the corner: "Undo is now Ctrl+U".</summary>
    private void Note(string text)
    {
        _toastText = text;
        _toastLeft = 3.6;
    }

    /// <summary>The light of "Show me around": everything else gets dark.</summary>
    private void BuildRing()
    {
        _ring = null;
        if (_tour < 0) return;
        Fill(Add(_screen, new Control { MouseFilter = Control.MouseFilterEnum.Stop }));        // only Loria's card can be clicked
        _ring = Add(_screen, new Panel { MouseFilter = Control.MouseFilterEnum.Ignore });
        StyleBoxFlat box = Box(Colors.Transparent, 6, 16);
        box.DrawCenter = false;
        box.BorderColor = Gold;
        _ring.AddThemeStyleboxOverride("panel", box);
        _ring.Draw += () =>
        {
            Rect2 hole = new(Vector2.Zero, _ring.Size), all = new(-_ring.Position, _screen.Size);
            var dark = new Color(0.12f, 0.08f, 0.06f, 0.62f);
            _ring.DrawRect(new Rect2(all.Position, all.Size.X, hole.Position.Y - all.Position.Y), dark);
            _ring.DrawRect(new Rect2(all.Position.X, hole.End.Y, all.Size.X, all.End.Y - hole.End.Y), dark);
            _ring.DrawRect(new Rect2(all.Position.X, 0, -all.Position.X, hole.Size.Y), dark);
            _ring.DrawRect(new Rect2(hole.End.X, 0, all.End.X - hole.End.X, hole.Size.Y), dark);
        };
        // Loria stays in the light, and "Next" can be clicked
        Node card = _loria.GetParent().GetParent().GetParent();
        _screen.MoveChild(card, -1);
    }

    private void PlaceRing()
    {
        if (_ring == null || !_tourSpots.TryGetValue(LoriaScript.ComputerTour[_tour].Spot, out Control target)) return;
        Rect2 r = new Rect2((target.GlobalPosition - _screen.GlobalPosition) / _stage.Scale, target.Size).Grow(10);
        if (_ring.Position == r.Position && _ring.Size == r.Size) return;
        _ring.Position = r.Position;
        _ring.Size = r.Size;
        _ring.QueueRedraw();
    }

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    {
        if (!IsOpen || !_layer.Visible) return;
        if (!_logged)
        {
            _login += (float)delta;
            _dots.Text = new string('•', Mathf.Clamp((int)((_login - 0.3f) / 0.11f), 0, 8));
            if (_login > 1.45f) LogIn();
            return;
        }
        _clock.Text = $"{DateTime.Now:h:mm tt}\n{DateTime.Now:MMM d}";
        PlaceRing();
        if (_toastLeft > 0 && (_toastLeft -= delta) <= 0) _toast.Visible = false;
        if (_sure && (_sureLeft -= delta) <= 0) { _sure = false; Render(); return; }
        CountDown(delta);
        PointAtRows();
        UpdatePreview(delta);
    }

    // ------------------------------------------------------------ input

    public override void _Input(InputEvent ev)
    {
        if (!IsOpen) return;
        if (!_layer.Visible) { if (ev is InputEventKey) GetViewport().SetInputAsHandled(); return; }      // the camera is moving
        if (_ask == Ask.Key) { Listen(ev); return; }
        // Esc always closes, also if you gave "Go back" another key
        bool back = Shortcuts.Hit(ev, "back") || ev is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape };
        if (!_logged)
        {
            if (back) Close(); else if (ev is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }) LogIn(); else return;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!back) return;
        GetViewport().SetInputAsHandled();
        if (_drop != null) CloseDrop();
        else if (_ask == Ask.Keep) GoBackToOldPicture();
        else if (_ask == Ask.Taken) { _ask = Ask.Nothing; Render(); }
        else if (_tour >= 0) TourStep(int.MaxValue - 1);
        else Close();
    }
}
