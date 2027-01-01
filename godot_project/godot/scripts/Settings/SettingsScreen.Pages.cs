using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Loria;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>SettingsScreen, part 2: what the three tabs show.</summary>
public partial class SettingsScreen
{
    private VBoxContainer _items;                    // the list of the page
    private readonly List<(PanelContainer Row, string Action)> _rows = new();
    private PanelContainer _pointed;
    private Control _drop;                           // the open drop-down list

    // ------------------------------------------------------------ rows

    /// <summary>One line of the list: a name, a hint and a control.</summary>
    private PanelContainer Row(string name, string hint, Control control, bool sub = false, string action = "")
    {
        var row = Add(_items, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(0, action != "" ? 62 : sub ? 60 : 78) });
        row.AddThemeStyleboxOverride("panel", RowBox(false, sub));
        row.SetMeta(Speaker.SayMeta, hint == "" ? name : $"{name}. {hint}");
        row.SetMeta("sub", sub);
        var line = Add(row, new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass });
        line.AddThemeConstantOverride("separation", 20);
        var words = Add(line, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        words.AddThemeConstantOverride("separation", 0);
        Label title = Add(words, Text(name, T(sub || action != "" ? 22 : 24), Ink, sub || action != "" ? Body : Bold, true));
        title.CustomMinimumSize = new Vector2(150, 0);
        if (hint != "") Add(words, Text(hint, T(19), Mute, null, true)).CustomMinimumSize = new Vector2(150, 0);
        if (control != null) line.AddChild(control);
        _rows.Add((row, action));
        return row;
    }

    private static StyleBoxFlat RowBox(bool pointed, bool sub)
    {
        StyleBoxFlat b = Box(pointed ? Paper : Colors.Transparent, 0, 6, null, 12, 7);
        if (sub) b.ContentMarginLeft = 46;
        b.BorderColor = Sand;
        b.BorderWidthBottom = 2;
        return b;
    }

    private static Label Heading(string text) => Text(text, 27, Red, A.Plain ? Bold : Title);

    /// <summary>The row under the mouse gets white, and its keys light up on the keyboard picture.</summary>
    private void PointAtRows()
    {
        PanelContainer now = null;
        string action = "";
        Vector2 m = _stage.GetGlobalMousePosition();
        if (_ask == Ask.Nothing && _drop == null && _tour < 0 && _list.GetGlobalRect().HasPoint(m))
            foreach (var (row, id) in _rows)
                if (row.GetGlobalRect().HasPoint(m)) { now = row; action = id; break; }
        if (now == _pointed) return;
        if (_pointed != null && IsInstanceValid(_pointed)) _pointed.AddThemeStyleboxOverride("panel", RowBox(false, _pointed.GetMeta("sub").AsBool()));
        now?.AddThemeStyleboxOverride("panel", RowBox(true, now.GetMeta("sub").AsBool()));
        _pointed = now;
        if (_keyboard != null) ShowKeysOf(action);
    }

    // ------------------------------------------------------------ changing a setting

    /// <summary>Changes something, saves it and draws the page again. say = what Loria comments.</summary>
    private void Change(Action change, string say = "")
    {
        change();
        if (say != "") Say(say);
        Prefs.Save();
        Preview();
        Render();
    }

    private void PutBack()
    {
        if (!_sure) { _sure = true; _sureLeft = 3; Render(); return; }
        _sure = false;
        Change(() =>
        {
            if (Tab == Page.Graphics) Prefs.Now.Graphics = new();
            else if (Tab == Page.Controls) Prefs.Now.Keys.Clear();
            else Prefs.Now.Access = new();
            Note($"{Tabs.First(t => t.Page == Tab).Name}: back to how it was");
        }, "reset");
    }

    /// <summary>A drop-down: the closed button here, the list over everything when pressed.</summary>
    private Button Choose(string now, (string Value, string Name)[] all, Action<string> changed, string say)
    {
        Button b = null;
        b = Drop(all.First(o => o.Value == now).Name, () => OpenDrop(b, now, all, changed), say);
        return b;
    }

    private void OpenDrop(Button from, string now, (string Value, string Name)[] all, Action<string> changed)
    {
        CloseDrop();
        _drop = Add(_content, new Control { MouseFilter = Control.MouseFilterEnum.Stop });     // a click outside closes the list
        Fill(_drop);
        _drop.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true }) CloseDrop(); };
        var frame = Add(_drop, new PanelContainer());
        frame.AddThemeStyleboxOverride("panel", Box(Paper, 3, 10, new Vector2(6, 7), 6, 6));
        var list = Add(frame, new VBoxContainer());
        list.AddThemeConstantOverride("separation", 0);
        Button picked = null;
        foreach (var (value, name) in all)
        {
            Button item = Add(list, DropItem(name, value == now, () => { CloseDrop(); if (value != now) changed(value); }));
            if (value == now) picked = item;
        }
        Vector2 size = frame.GetCombinedMinimumSize().Max(new Vector2(from.Size.X, 0)), at = (from.GlobalPosition - _stage.GlobalPosition) / _stage.Scale;
        float below = at.Y + from.Size.Y + 6;
        frame.Position = new Vector2(at.X + from.Size.X - size.X, below + size.Y < _stage.Size.Y - 60 ? below : at.Y - 6 - size.Y);
        frame.Size = size;
        picked?.GrabFocus(!from.HasFocus());
    }

    private void CloseDrop()
    {
        _drop?.QueueFree();
        _drop = null;
    }

    // ------------------------------------------------------------ tab 1: Graphics

    private void GraphicsList()
    {
        string mode = G.Mode switch { ScreenMode.Window => "Keep other apps beside your logbook.", ScreenMode.Borderless => "Fills the screen. Switching apps is instant.", _ => "Fills the screen. The fastest one." };
        Row("Window mode", mode, Choices(G.Mode, new[] { (ScreenMode.Window, "Window"), (ScreenMode.Borderless, "Borderless"), (ScreenMode.Full, "Full screen") },
            v => ChangePicture(() => G.Mode = v, "mode"), "Window mode"));
        Row("Resolution", G.Mode == ScreenMode.Window ? "The size of the window." : "Lower is faster. The letters stay sharp.",
            Choose(G.Resolution, Picture.Resolutions().Select(r => (r, r == "auto" ? "Same as my screen" : r.Replace("x", " × "))).ToArray(), v => ChangePicture(() => G.Resolution = v, "res"), "Resolution"));
        Row("Frame rate", "30 uses less battery. 60 moves smoother.", Choices(G.Fps, new[] { (30, "30"), (60, "60") }, v => Change(() => G.Fps = v, $"fps{v}"), "Frame rate"));
        Row("Smooth edges", "Softens the stairs on tilted lines.", Choices(G.SmoothEdges, new[] { (0, "Off"), (2, "2×"), (4, "4×") }, v => Change(() => G.SmoothEdges = v), "Smooth edges"));
        Row("V-Sync", "Stops the picture from tearing.", Switch(G.VSync, v => Change(() => G.VSync = v), "V-Sync"));
        Row("Rest in the background", "Slows down while you use another app.", Switch(G.Rest, v => Change(() => G.Rest = v), "Rest in the background"));
        Row("Outside the window", "The view from your desk.", Choose(G.View, new[] { ("clock", "Follows the clock"), ("morning", "Always morning"), ("noon", "Always noon"), ("afternoon", "Always afternoon"), ("night", "Always night") },
            v => Change(() => G.View = v, "view"), "Outside the window"));
        Row("Show the frame rate", "A small number in the corner.", Switch(G.ShowFps, v => Change(() => G.ShowFps = v), "Show the frame rate"));
    }

    private void GraphicsSide(VBoxContainer side)
    {
        Vector2I screen = Picture.Screen, size = Picture.SizeOf(G.Resolution);
        Add(side, Heading("How it looks"));
        var monitor = Add(side, new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter });
        monitor.AddThemeStyleboxOverride("panel", Box(Fern, 9, 10, null, 9, 9));
        monitor.SetMeta(Speaker.SayMeta, "Preview of the app on your screen");
        var glass = Add(monitor, new Control { CustomMinimumSize = new Vector2(396, 223), ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore });
        float part = G.Mode == ScreenMode.Window && G.Resolution != "auto" ? Mathf.Min(1, (float)size.X / screen.X) : 1;
        var picture = Add(glass, new TextureRect { Texture = _roomView.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore });
        picture.Size = glass.CustomMinimumSize * part;
        picture.Position = glass.CustomMinimumSize * (1 - part) / 2;
        if (G.Mode == ScreenMode.Window)
        {
            var bar = Add(glass, new ColorRect { Color = Cream, MouseFilter = Control.MouseFilterEnum.Ignore });      // the title bar of the window
            bar.Position = picture.Position;
            bar.Size = new Vector2(picture.Size.X, 12);
        }
        string text = G.Mode != ScreenMode.Window ? $"The room is drawn with {size.X} × {size.Y} pixels, on the whole screen."
            : G.Resolution == "auto" ? "The window takes all the free space of your screen."
            : $"A window of {size.X} × {size.Y} on your {screen.X} × {screen.Y} screen.";
        Add(side, Text(text, T(20), Ink, null, true));
        Add(side, Heading("Up close"));
        var row = Add(side, new HBoxContainer());
        row.AddThemeConstantOverride("separation", 18);
        var loupe = Add(row, new Panel { CustomMinimumSize = new Vector2(176, 176), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, ClipChildren = CanvasItem.ClipChildrenMode.AndDraw, MouseFilter = Control.MouseFilterEnum.Ignore });
        loupe.AddThemeStyleboxOverride("panel", Box(Sand, 0, 88));
        var pixels = Add(loupe, new TextureRect { Texture = _closeView.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(176, 176) });
        var ring = Add(loupe, new Panel { Size = new Vector2(176, 176), MouseFilter = Control.MouseFilterEnum.Ignore });
        StyleBoxFlat edge = Box(Colors.Transparent, 8, 88);
        edge.DrawCenter = false;
        ring.AddThemeStyleboxOverride("panel", edge);
        Add(row, Text(G.SmoothEdges > 0 ? $"The laptop on your desk, with {G.SmoothEdges}× smoothing." : "The laptop on your desk. You can see the stairs.", T(20), Ink, null, true)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }

    // The two little pictures are the real room, drawn again only when something changes.
    private SubViewport _roomView, _closeView;
    private double _drawing;

    private void Preview()
    {
        if (Tab != Page.Graphics || !_logged) { StopPreview(); return; }
        if (_roomView == null)
        {
            _roomView = View(new Vector2I(640, 360));
            _closeView = View(new Vector2I(48, 48));
        }
        Camera3D wide = _roomView.GetChild<Camera3D>(0), close = _closeView.GetChild<Camera3D>(0);
        wide.GlobalTransform = _seat();
        wide.Fov = close.Fov = _camera.Fov;
        // the loupe: a corner of the laptop, with as many pixels as it really has at this resolution
        int height = G.Mode == ScreenMode.Window && G.Resolution == "auto" ? (int)GetViewport().GetVisibleRect().Size.Y : Picture.SizeOf(G.Resolution).Y;
        int pixels = Mathf.Clamp(Mathf.RoundToInt(46 * height / 1080f), 16, 128);
        _closeView.Size = new Vector2I(pixels, pixels);
        close.GlobalTransform = _seat().LookingAt(_laptop.GlobalTransform * new Vector3(0.145f, 0.205f, -0.15f), Vector3.Up);
        close.Fov = 2 * Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) * 46 / 1080f));
        _roomView.Msaa3D = Viewport.Msaa.Msaa2X;
        _closeView.Msaa3D = Picture.Smooth(G.SmoothEdges);
        _roomView.RenderTargetUpdateMode = _closeView.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _drawing = 0.8;                              // long enough for the landscape to change
    }

    private SubViewport View(Vector2I size)
    {
        var v = Add(this, new SubViewport { Size = size, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled });
        v.AddChild(new Camera3D { Current = true, Near = 0.02f });
        return v;
    }

    private void UpdatePreview(double delta)
    {
        if (_drawing > 0 && (_drawing -= delta) <= 0) StopPreview();
    }

    private void StopPreview()
    {
        _drawing = 0;
        if (_roomView != null) _roomView.RenderTargetUpdateMode = _closeView.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    // ------------------------------------------------------------ tab 3: Accessibility

    private static readonly Dictionary<ColorHelp, string> ColorText = new()
    {
        [ColorHelp.Off] = "The colors of the app as they were painted.",
        [ColorHelp.Red] = "For protanopia: red looks dark or brown.",
        [ColorHelp.Green] = "For deuteranopia: red and green look alike.",
        [ColorHelp.Blue] = "For tritanopia: blue and green look alike.",
    };

    private void AccessList()
    {
        Row("Loria", "The phone, the tours and the small talk.", Switch(A.Loria, v => Change(() => A.Loria = v, v ? "on" : "off"), "Loria"));
        Row("Speaker", A.Speaker && !Speaker.HasVoice ? "This computer has no voice installed, so the words are only written." : "A voice says what is under the mouse.",
            Switch(A.Speaker, v => { Change(() => A.Speaker = v, v ? "voice" : "calm"); Speaker.Say("Speaker on"); }, "Speaker"));
        if (A.Speaker)
        {
            Row("Volume", "", Slider(A.Volume, 10, 100, 10, v => $"{v:0}%", v => { Change(() => A.Volume = (int)v); Speaker.Say("This loud"); }, "Volume"), true);
            Row("Speed", "", Slider(A.Speed, 0.6f, 1.8f, 0.2f, v => $"{v:0.0}×", v => { Change(() => A.Speed = v); Speaker.Say("This fast"); }, "Speed"), true);
        }
        Row("Color blind mode", "Pick the color you mix up.", Choices(A.Colors, new[] { (ColorHelp.Off, "Off"), (ColorHelp.Red, "Red"), (ColorHelp.Green, "Green"), (ColorHelp.Blue, "Blue") },
            v => Change(() => A.Colors = v, "colors"), "Color blind mode"));
        Row("Smallest text", "The small letters of the menus grow to this size.", Slider(A.TextSize, AccessPrefs.NormalText, 30, 3, v => $"{v:0}", v => Change(() => A.TextSize = (int)v, "text"), "Smallest text"));
        Row("Typo helper", Logbook.Text.Typos.Supported ? "A red line under English words that look wrong. Click the word to fix it." : "Only on Windows for now.",
            Switch(A.Typos, v => Change(() => A.Typos = v), "Typo helper"));
        Row("Less movement", "The camera jumps, nothing wiggles.", Switch(A.Still, v => Change(() => A.Still = v, v ? "still" : "calm"), "Less movement"));
        Row("Simple letters", "One plain font in all the menus.", Switch(A.Plain, v => Change(() => A.Plain = v, "calm"), "Simple letters"));
        Row("High contrast", "White paper, darker letters, stronger colors.", Switch(A.Contrast, v => Change(() => A.Contrast = v, "calm"), "High contrast"));
        Row("Big mouse pointer", "Yellow, and easy to find.", Switch(A.BigPointer, v => Change(() => A.BigPointer = v, "calm"), "Big mouse pointer"));
    }

    private void AccessSide(VBoxContainer side)
    {
        Add(side, Heading("Try it here"));
        var note = Add(side, new PanelContainer());
        note.AddThemeStyleboxOverride("panel", Box(Paper, 3, 8, null, 18, 12));
        var words = Add(note, new VBoxContainer());
        words.AddThemeConstantOverride("separation", 2);
        Add(words, Text("Motor driver", 34, Red, Title));
        Add(words, Text("H-bridge on the bench", T(25), Teal, Letters.Of(Achievements.AchArt.FrauncesItalic)));
        Add(words, Text("These are the smallest letters of the app. Current draw: 0.8 A at stall.", T(18), Ink, null, true));
        Add(side, Heading("The colors"));
        var grid = Add(side, new GridContainer { Columns = 4 });
        grid.AddThemeConstantOverride("h_separation", 10);
        foreach (var (name, color) in new[] { ("Red", "A93A38"), ("Green", "3A5849"), ("Blue", "2F7690"), ("Gold", "E2B65A"), ("Coral", "CE6B59"), ("Olive", "9CA372"), ("Violet", "897D92"), ("Pink", "D97688") })
        {
            var one = Add(grid, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            one.AddThemeConstantOverride("separation", 0);
            var card = Add(one, new Panel { CustomMinimumSize = new Vector2(60, 58), MouseFilter = Control.MouseFilterEnum.Ignore });
            card.AddThemeStyleboxOverride("panel", Box(new Color(color), 3, 8));
            Label l = Add(one, Text(name, T(18), Ink));
            l.HorizontalAlignment = HorizontalAlignment.Center;
        }
        Add(side, Text(ColorText[A.Colors], T(20), Ink, null, true));
    }
}
