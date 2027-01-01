using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Tools;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer test drive of the Settings menu (run: godot -- --bench --settings=NAME --spare-folder).
/// NAME: menu (log in, Graphics), keys (Shortcuts), access (Accessibility, the tour), use and write (the new keys, the
/// speaker and Loria off in every screen), looks (pictures of every screen with the
/// biggest letters, simple letters and high contrast).
/// It uses real clicks and keys, checks what happened and saves pictures (SHOTS folder).
/// It changes the settings and the logbooks: only with a spare XDG_DATA_HOME.
/// </summary>
public class SettingsShots
{
    private readonly Node _host;
    private readonly string _out = OS.GetEnvironment("SHOTS") is { Length: > 0 } d ? d : "/tmp";
    private Main _main;
    private int _problems;
    public SettingsShots(Node host) => _host = host;

    private SettingsScreen Menu => _main.Settings;
    private SceneTree Tree => _host.GetTree();
    private async Task Wait(double s) => await _host.ToSignal(Tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    private async Task Frame() => await _host.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    private async Task Until(string what, Func<bool> done, double max = 6)
    {
        for (double t = 0; t < max && !done(); t += 0.05) await Wait(0.05);
        if (!done()) Check("waited for: " + what, false);
    }
    private void Check(string what, bool ok)
    {
        if (!ok) _problems++;
        GD.Print($"[Settings] {(ok ? "ok" : "PROBLEM")}: {what}");
    }

    private async Task Shot(string name, double wait = 0.35)
    {
        await Wait(wait);
        await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _host.GetViewport().GetTexture().GetImage().SaveJpg($"{_out}/{name}.jpg", 0.9f);
    }

    // ------------------------------------------------------------ hands

    private Vector2 InWindow(Vector2 p) => p * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
    private async Task Point(Vector2 p)
    {
        Vector2 w = InWindow(p);
        if (OS.GetEnvironment("KEEP_MOUSE") == "") DisplayServer.WarpMouse((Vector2I)w);        // the real mouse too: the papers of the room look at it
        Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w });
        await Frame(); await Frame();
    }
    private async Task Mouse(Vector2 p, MouseButton button = MouseButton.Left, bool ctrl = false)
    {
        await Point(p);
        Vector2 w = InWindow(p);
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton { Position = w, GlobalPosition = w, ButtonIndex = button, Pressed = down, CtrlPressed = ctrl });
        await Frame(); await Frame(); await Frame();
    }
    private async Task Press(Key k, bool ctrl = false, bool shift = false, long letter = 0)
    {
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down, CtrlPressed = ctrl, ShiftPressed = shift, Unicode = down ? letter : 0 });
        await Frame(); await Frame(); await Frame();
    }
    private static Vector2 Middle(Control c) => c.GetGlobalTransformWithCanvas() * (c.Size / 2);

    private static string SayOf(Control c) => c.HasMeta(Speaker.SayMeta) ? c.GetMeta(Speaker.SayMeta).AsString() : (c as Button)?.Text ?? "";
    /// <summary>The visible button of the menu that says (or shows) this.</summary>
    private Button Find(string say) => Menu.FindChildren("*", "Button", true, false).Cast<Button>()
        .FirstOrDefault(b => b.IsVisibleInTree() && !b.IsQueuedForDeletion() && (SayOf(b).StartsWith(say) || b.Text == say));
    private async Task Click(string say)
    {
        await Wait(0.2);                             // the screen was just built again: let it settle
        Button b = Find(say);
        if (b == null) { Check($"there is a button “{say}”", false); return; }
        for (Node n = b; n != null; n = n.GetParent()) if (n is ScrollContainer s) { s.EnsureControlVisible(b); await Frame(); await Frame(); break; }
        await Mouse(Middle(b));
    }

    // ------------------------------------------------------------ the runs

    public async Task Run(Main main, string what)
    {
        _main = main;
        if (!OS.GetCmdlineUserArgs().Contains("--spare-folder")) { GD.PrintErr("[Settings] add --spare-folder, and only with a spare user folder (see README)"); Tree.Quit(1); return; }
        await Until("the desk", () => _main.LoriaPlace == "room");
        await Wait(0.5);
        switch (what)
        {
            case "menu": await GraphicsRun(); break;
            case "keys": await KeysRun(); break;
            case "access": await AccessRun(); break;
            case "use": await UseRun(); break;
            case "write": await WriteRun(); break;
            case "looks": await LooksRun(); break;
            case "speed": await SpeedRun(); break;
            case "read": await ReadRun(); break;
        }
        GD.Print(_problems == 0 ? $"[Settings] {what}: all good" : $"[Settings] {what}: {_problems} PROBLEMS");
        Tree.Quit(_problems == 0 ? 0 : 1);
    }

    private async Task Open()
    {
        _main.GetNode("Menu/Settings").EmitSignal("Pressed", "settings");
        await Until("log in", () => Find("Graphics tab") != null);
        await Wait(0.4);
    }
    private async Task Leave()
    {
        await Press(Key.Escape);
        await Until("the desk again", () => _main.LoriaPlace == "room");
        await Wait(0.4);
    }

    private async Task GraphicsRun()
    {
        _main.GetNode("Menu/Settings").EmitSignal("Pressed", "settings");
        await Until("the computer", () => Menu.IsOpen);
        await Shot("01_login", 1.6);
        await Until("log in", () => Find("Graphics tab") != null);
        await Shot("02_graphics", 1.2);

        await Click("Frame rate: 30");
        Check("30 fps", Engine.MaxFps == 30 && Prefs.Now.Graphics.Fps == 30);
        await Click("Smooth edges: Off");
        Check("smooth edges off", _host.GetViewport().Msaa3D == Viewport.Msaa.Disabled);
        await Click("Outside the window");
        await Shot("03_list");
        await Click("Always night");
        Check("always night", Prefs.Now.Graphics.View == "night");
        await Click("Show the frame rate");
        await Shot("04_night", 1.2);
        await Click("Window mode: Borderless");
        await Shot("05_keep");
        await Click("Go back");
        Check("picture went back", Prefs.Now.Graphics.Mode == ScreenMode.Window);
        await Click("Window mode: Full screen");
        await Wait(10.5);
        Check("went back by itself after 10 s", Prefs.Now.Graphics.Mode == ScreenMode.Window && Find("Keep it") == null);
        await Click("Put this page back");
        await Click("Sure?");
        Check("page back to normal", Prefs.Now.Graphics.Fps == 60 && Prefs.Now.Graphics.View == "clock" && (Engine.MaxFps == 60 || DisplayServer.ScreenGetRefreshRate() is > 0 and < 108));

        await Leave();
    }

    private async Task KeysRun()
    {
        await Open();
        await Click("Shortcuts and Controls tab");
        await Shot("06_keys");
        await Click("Undo: Ctrl+Z");
        await Shot("07_press");
        await Press(Key.B, ctrl: true);
        await Shot("08_taken");
        await Click("Swap them");
        Check("swapped", Shortcuts.Label("undo") == "Ctrl+B" && Shortcuts.Label("bold") == "Ctrl+Z");
        await Click("Turn right: D");
        await Press(Key.E, letter: 'e');
        Check("turn right is E", Shortcuts.Label("right") == "E");
        await Click("Turn left: A");
        await Mouse(new Vector2(60, 60), MouseButton.Xbutton1);
        Check("turn left is mouse 4", Shortcuts.Label("left") == "Mouse 4");
        await Click("Draw: no key");
        await Press(Key.P, letter: 'p');
        await Shot("09_refused");
        Check("a letter is refused in the logbook", Shortcuts.KeysOf("tool.draw").Count == 0 && Find("Cancel") != null);
        await Press(Key.P, ctrl: true);
        Check("draw is Ctrl+P", Shortcuts.Label("tool.draw") == "Ctrl+P");
        await Click("Zoom in: Wheel up");
        await Mouse(new Vector2(60, 60), MouseButton.WheelDown);
        await Click("Use it for");
        if (Shortcuts.Label("zoom.in") != "Wheel down") Check("zoom in is wheel down", false);
        Check("zoom out lost its key", Shortcuts.KeysOf("zoom.out").Count == 0);
        await Shot("10_lost");
        await Click("Zoom in: Wheel down");
        await Mouse(new Vector2(60, 60), MouseButton.WheelUp);
        await Click("Go back or close: Esc");
        Check("the last way back can't be removed", Find("Remove this key") == null);
        await Click("Cancel");
        await Until("the question to close", () => Find("Cancel") == null);
        LineEdit find = Menu.FindChildren("*", "LineEdit", true, false).Cast<LineEdit>().First(l => l.IsVisibleInTree());
        await Mouse(Middle(find));
        foreach (char c in "zoom") await Press(Key.None, letter: c);
        Check("search", find.Text == "zoom" && Find("Zoom in") != null && Find("Bold") == null);
        await Shot("11_search");
        foreach (char c in "xx") await Press(Key.None, letter: c);
        await Shot("12_nothing");
        await Leave();
        await Shot("12_desk");
        var saved = System.IO.File.ReadAllText(ProjectSettings.GlobalizePath("user://preferences.json"));
        Check("saved in the file", saved.Contains("Ctrl+P") && saved.Contains("Mouse 4"));
    }

    private async Task AccessRun()
    {
        await Open();
        await Click("Accessibility tab");
        await Shot("13_access");
        await Click("Speaker");
        await Point(Middle(Find("Graphics tab")));
        await Shot("14_speaker", 0.5);
        Check("speaker says the tab", _main.Speaker.Said == "Graphics tab");
        foreach (string color in new[] { "Red", "Green", "Blue" })
        {
            await Click("Color blind mode: " + color);
            await Shot("15_" + color.ToLowerInvariant());
        }
        await Click("Color blind mode: Off");
        await Click("Loria");
        await Shot("16_off");
        await Click("Graphics tab");
        await Shot("17_away");
        Check("Loria is still the user", Menu.FindChildren("*", "Label", true, false).Cast<Label>().Any(l => l.IsVisibleInTree() && l.Text == "LORIA"));
        await Click("Accessibility tab");
        await Click("Loria");
        await Click("Show me around");
        for (int i = 0; i < 7; i++) { await Shot($"18_tour{i + 1}"); await Click(i < 6 ? "Next ▸" : "Got it ▸"); }
        Check("tour is over", Find("Show me around") != null);
        await Leave();
        await Shot("19_desk");
    }

    private static void Keys(string id, params string[] keys) => Shortcuts.Set(id, keys);

    private async Task Says(Vector2 at, string words)
    {
        await Point(at);
        for (int i = 0; i < 20 && !_main.Speaker.Said.StartsWith(words); i++) await Wait(0.1);
        Check($"says “{words}” (said “{_main.Speaker.Said}”)", _main.Speaker.Said.StartsWith(words));
    }
    private Vector2 On(string node) => _host.GetViewport().GetCamera3D().UnprojectPosition(_main.GetNode<Node3D>(node).GlobalPosition);

    private static void ManyNewKeys()
    {
        Keys("right", "E"); Keys("left", "Mouse 4"); Keys("undo", "Ctrl+B"); Keys("bold", "Ctrl+Z"); Keys("tool.draw", "Ctrl+P");
        Keys("tool.stickers", "F6"); Keys("tool.lens", "F7"); Keys("tool.write", "F8"); Keys("row.down", "Page Down"); Keys("year.prev", "P"); Keys("back", "Esc", "F9"); Keys("pan", "F10");
        Prefs.Save();
    }

    private async Task UseRun()
    {
        for (int i = 0; i < 14; i++) Shelf.Library.Instance.NewBook($"Extra {i + 1}", "");       // two rows of logbooks
        var a = Prefs.Now.Access;
        a.Speaker = true;
        a.Loria = false;
        ManyNewKeys();
        await Wait(0.3);
        Check("no phone while Loria is off", !_main.Loria.Phone.Visible);

        await Says(On("Menu/Log"), "Logging menu");
        await Shot("30_says_log");
        await Says(On("Menu/Settings"), "Settings menu");
        await Says(On("Menu/Custom"), "Customize menu");

        // the room: E turns right, the old D does nothing
        await Point(new Vector2(20, 20));
        await Press(Key.D, letter: 'd'); await Wait(0.3);
        Check("D does nothing now", _main.LoriaPlace == "room" && _main.Facing == Main.Spot.Desk);
        await Press(Key.E, letter: 'e'); await Wait(1);
        Check("E turns right", _main.Facing == Main.Spot.Shelf);
        await Shot("31_shelf_hint");
        await Says(On("Menu/Bookshelf"), "Bookshelf");
        _main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Until("bookshelf", () => _main.LoriaPlace == "bookshelf");
        await Wait(0.8);
        var shelf = _main.GetNode<Shelf.BookshelfScreen>("Bookshelf");
        int row = shelf.Row;
        await Press(Key.Pagedown); await Wait(0.6);
        Check("Page Down: next row", shelf.Row == row + 1);
        await Press(Key.Pageup); await Mouse(new Vector2(900, 60), MouseButton.WheelUp); await Wait(0.6);
        Check("wheel up: the row before", shelf.Row == row);
        await Says(shelf.SpineRect(shelf.Spines[0]).GetCenter(), shelf.Spines[0].Book.Name);
        await Shot("32_shelf_says");
        await Mouse(new Vector2(900, 60), MouseButton.Xbutton1); await Wait(1.2);
        Check("mouse 4 leaves the bookshelf", _main.LoriaPlace == "room" && _main.Facing == Main.Spot.Desk);
        await Mouse(new Vector2(900, 60), MouseButton.Xbutton1); await Wait(1);
        Check("mouse 4 turns left", _main.Facing == Main.Spot.Board);
        _main.GetNode("Menu/Achievements").EmitSignal("Pressed", "achievements");
        await Until("board", () => _main.LoriaPlace == "achievements");
        await Wait(1);
        await Shot("33_board");
        await Press(Key.F9); await Wait(1.5);
        Check("F9 goes back from the board", _main.LoriaPlace == "room");

    }

    private async Task WriteRun()
    {
        Prefs.Now.Access.Speaker = true;
        ManyNewKeys();
        await Wait(0.3);
        // the logbook
        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Until("logbook", () => _main.LoriaPlace == "logbook");
        await Wait(0.6);
        var log = _main.GetNode<LogbookScreen>("LogbookScreen");
        foreach (char c in "hello") await Press(Key.None, letter: c);
        await Press(Key.Z, ctrl: true);
        Check("Ctrl+Z is bold now", log.Session.Text.TypingStyle.Bold);
        await Press(Key.Z, ctrl: true);
        await Press(Key.P, ctrl: true);
        Check("Ctrl+P draws", log.Session.Items.Current == Tool.Draw);
        await Press(Key.F8);
        Check("F8 writes", log.Session.Items.Current == Tool.Text);
        await Press(Key.F6);
        await Shot("34_stickers");
        await Press(Key.Escape);
        Check("Esc closes the sticker list first", _main.LoriaPlace == "logbook");
        string before = log.Session.Current.Paragraphs[0].PlainText;
        await Wait(1.3);
        foreach (char c in " world") await Press(Key.None, letter: c);
        await Wait(1.3);
        await Press(Key.B, ctrl: true);
        string after = log.Session.Current.Paragraphs.Last().PlainText;
        Check($"Ctrl+B undoes (“{after}”)", !string.Join("", log.Session.Current.Paragraphs.Select(p => p.PlainText)).Contains("world"));
        await Mouse(new Vector2(900, 700), MouseButton.WheelUp, ctrl: true);
        await Mouse(new Vector2(900, 700), MouseButton.WheelUp);
        await Wait(0.4);
        await Shot("35_zoomed");
        await Press(Key.F7); await Wait(0.4);
        var chip = log.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.TooltipText.StartsWith("Bold"));
        await Says(Middle(chip), "Bold (Ctrl+Z)");
        await Shot("36_log");
        await Press(Key.F9);
        await Until("desk", () => _main.LoriaPlace == "room");
        await Wait(0.5);

        // the custom tools
        _main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        await Until("customize", () => _main.LoriaPlace == "customize");
        await Wait(0.6);
        var hub = _main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        await Says(hub.ScreenRect(hub.Tools[1]).GetCenter(), "Add stickers");
        await Shot("37_hub");
        await Mouse(hub.ScreenRect(hub.Tools[1]).GetCenter());
        await Until("stickers", () => _main.LoriaPlace == "stickers");
        await Shot("38_stickers", 0.8);
        await Press(Key.F9); await Until("hub", () => _main.LoriaPlace == "customize"); await Wait(0.3);
        await Press(Key.F9); await Until("desk", () => _main.LoriaPlace == "room");
        Prefs.Now.Access.Loria = false;
        Prefs.Save();
        await Wait(0.3);
        Check("no phone", !_main.Loria.Phone.Visible);
        Prefs.Now.Access.Loria = true;
        Prefs.Save();
        await Wait(0.3);
        Check("the phone is back", _main.Loria.Phone.Visible);
    }

    private async Task LooksRun()
    {
        var a = Prefs.Now.Access;
        a.TextSize = 30;
        a.Plain = a.Contrast = a.Still = a.BigPointer = true;
        Prefs.Save();
        await Shot("50_desk", 0.6);
        await Open();
        foreach (string tab in new[] { "Graphics", "Shortcuts and Controls", "Accessibility" }) { await Click(tab + " tab"); await Shot("51_" + tab[..6], 0.9); }
        await Click("Shortcuts and Controls tab");
        await Click("Undo: Ctrl+Z"); await Press(Key.B, ctrl: true);
        await Shot("52_taken");
        await Press(Key.Escape);
        await Leave();
        var start = Time.GetTicksMsec();
        await Press(Key.D, letter: 'd'); await Wait(0.15);
        Check("less movement: the chair is already there", _main.LoriaPlace == "room" && _main.Facing == Main.Spot.Shelf);
        _main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Until("bookshelf", () => _main.LoriaPlace == "bookshelf");
        var shelf = _main.GetNode<Shelf.BookshelfScreen>("Bookshelf");
        await Point(shelf.SpineRect(shelf.Spines[0]).GetCenter());
        await Shot("53_shelf");
        shelf.Overlay.OpenPopup();
        await Shot("54_newbook");
        shelf.Overlay.ClosePopup();
        await Press(Key.Escape); await Wait(0.5);
        await Press(Key.A, letter: 'a'); await Wait(0.5);
        _main.GetNode("Menu/Achievements").EmitSignal("Pressed", "achievements");
        await Until("board", () => _main.LoriaPlace == "achievements");
        await Shot("55_board", 0.6);
        await Press(Key.Escape); await Wait(0.5);
        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Until("logbook", () => _main.LoriaPlace == "logbook");
        await Shot("56_log", 0.8);
        await Press(Key.Escape);
        await Until("desk", () => _main.LoriaPlace == "room"); await Wait(0.4);
        _main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        await Until("customize", () => _main.LoriaPlace == "customize");
        await Shot("57_hub", 0.6);
        var hub = _main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        string[] menus = { "measurements", "stickers", "paint", "materials" };
        for (int i = 0; i < 4; i++)
        {
            await Mouse(hub.ScreenRect(hub.Tools[i]).GetCenter());
            await Until(menus[i], () => _main.LoriaPlace == menus[i]);
            await Shot($"58_{menus[i]}", 0.6);
            await Press(Key.Escape);
            await Until("hub", () => _main.LoriaPlace == "customize"); await Wait(0.3);
        }
        await Press(Key.Escape);
        await Until("desk", () => _main.LoriaPlace == "room"); await Wait(0.3);
        _main.Loria.Call();
        await Shot("59_loria", 0.8);
        _main.Loria.Box.Cancel();
        a.TextSize = AccessPrefs.NormalText;
        a.Plain = a.Contrast = a.Still = a.BigPointer = false;
        Prefs.Save();
        await Shot("60_normal_again", 0.6);
    }

    // ------------------------------------------------------------ how much work each menu gives the processor

    /// <summary>Time and memory of one frame, without the drawing (that depends on the graphics card).
    /// Memory matters because collecting it stops the app for a moment.</summary>
    private async Task Measure(string name)
    {
        await Wait(0.4);
        await Pictures(name);
        RenderingServer.RenderLoopEnabled = false;
        for (int i = 0; i < 5; i++) await Frame();
        const int frames = 200;
        long memory = GC.GetAllocatedBytesForCurrentThread();
        double worst = 0;
        var all = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < frames; i++)
        {
            double before = all.Elapsed.TotalMilliseconds;
            await Frame();
            worst = Math.Max(worst, all.Elapsed.TotalMilliseconds - before);
        }
        double sum = all.Elapsed.TotalMilliseconds;
        memory = GC.GetAllocatedBytesForCurrentThread() - memory;
        RenderingServer.RenderLoopEnabled = true;
        GD.Print($"[Speed] {name,-22} {sum / frames,6:0.00} ms a frame   worst {worst,6:0.00} ms   {memory / frames / 1024.0,7:0.0} KB a frame");
    }

    /// <summary>Which pictures (viewports) are drawn again every frame, and how long each takes here.</summary>
    private async Task Pictures(string name)
    {
        var all = _host.GetTree().Root.FindChildren("*", "SubViewport", true, false).Cast<Viewport>().Prepend(_host.GetTree().Root).ToList();
        foreach (Viewport v in all) RenderingServer.ViewportSetMeasureRenderTime(v.GetViewportRid(), true);
        for (int i = 0; i < 8; i++) await Frame();
        foreach (Viewport v in all)
        {
            double ms = RenderingServer.ViewportGetMeasuredRenderTimeCpu(v.GetViewportRid()) + RenderingServer.ViewportGetMeasuredRenderTimeGpu(v.GetViewportRid());
            string mode = v is SubViewport s ? $"{s.RenderTargetUpdateMode} {s.Size}" : "window";
            if (v is SubViewport { RenderTargetUpdateMode: SubViewport.UpdateMode.Disabled or SubViewport.UpdateMode.Once }) continue;
            GD.Print($"[Speed]     {name}: {v.GetPath().ToString().Replace("/root/Main/", "")} {mode} msaa {v.Msaa3D}/{v.Msaa2D} {ms:0.0} ms, {RenderingServer.ViewportGetRenderInfo(v.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)}+{RenderingServer.ViewportGetRenderInfo(v.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Canvas, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} draws");
        }
    }

    private async Task SpeedRun()
    {
        Engine.MaxFps = 0;
        await Measure("desk");
        await Open();
        await Measure("settings");
        await Click("Shortcuts and Controls tab");
        await Measure("settings, shortcuts");
        await Leave();
        Engine.MaxFps = 0;
        foreach (var (paper, id, place) in new[] { ("Log", "log", "logbook"), ("Custom", "custom", "customize"), ("Bookshelf", "bookshelf", "bookshelf"), ("Achievements", "achievements", "achievements") })
        {
            if (id == "bookshelf") { await Press(Key.D, letter: 'd'); await Wait(1.2); }
            if (id == "achievements") { await Press(Key.A, letter: 'a'); await Wait(1.2); await Press(Key.A, letter: 'a'); await Wait(1.2); }
            _main.GetNode("Menu/" + paper).EmitSignal("Pressed", id);
            await Until(place, () => _main.LoriaPlace == place);
            await Wait(0.8);
            await Measure(place);
            if (place == "customize")
            {
                var hub = _main.GetNode<Customize.CustomizeHub>("CustomizeHub");
                await Mouse(hub.ScreenRect(hub.Tools[1]).GetCenter());
                await Until("stickers", () => _main.LoriaPlace == "stickers");
                await Measure("stickers");
                await Press(Key.Escape); await Until("hub", () => _main.LoriaPlace == "customize"); await Wait(0.3);
            }
            await Press(Key.Escape);
            await Until("the desk", () => _main.LoriaPlace == "room");
            await Wait(0.6);
        }
        Prefs.Now.Access.Speaker = true;
        await Until("a voice", () => Speaker.HasVoice);
        await Wait(1.5);
        foreach (string words in new[] { "Settings menu", "Logging menu", "Customize menu", "Bookshelf menu" })
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            _main.Speaker.Say(words);
            GD.Print($"[Speed] say {words,-18} {w.Elapsed.TotalMilliseconds,6:0.00} ms");
            await Wait(0.3);
        }
        await Measure("desk with speaker");
    }

    // ------------------------------------------------------------ reading out loud, and the color wheels

    private async Task ReadRun()
    {
        AchievementShots.Seed();
        _main.GetNode<Achievements.BoardScreen>("Board").Refresh();
        var a = Prefs.Now.Access;
        a.Speaker = true;
        a.Loria = false;
        a.Colors = ColorHelp.Red;
        Prefs.Save();
        Speaker speaker = _main.Speaker;

        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Until("logbook", () => _main.LoriaPlace == "logbook");
        await Wait(0.8);
        var log = _main.GetNode<LogbookScreen>("LogbookScreen");
        var bar = log.FindChildren("*", "", true, false).OfType<Logbook.UI.Toolbar>().First();
        // every chip of the toolbar says something, and never "Page of your logbook"
        foreach (Control c in bar.FindChildren("*", "HFlowContainer", true, false)[0].GetChildren().OfType<Control>().Where(c => c.IsVisibleInTree() && c is Button or Label))
        {
            await Point(Middle(c));
            await Wait(0.35);
            Check($"chip says “{speaker.Said}”", speaker.Said != "" && !speaker.Said.StartsWith("Page of"));
        }
        foreach (char c in "The motor works. It draws 0.8 A! Next: the H-bridge") await Press(Key.None, letter: c);
        await Wait(0.3);
        await Press(Key.R, ctrl: true);
        Check($"reads the page (“{speaker.Said}”)", speaker.Reading && speaker.Said.StartsWith("Page "));
        await Shot("70_reading", 0.2);
        await Until("the last sentence", () => speaker.Said == "Next: the H-bridge");
        await Until("the end", () => !speaker.Reading);
        await Press(Key.R, ctrl: true);
        Check("reads again", speaker.Reading);
        await Press(Key.R, ctrl: true);
        Check("same key stops it", !speaker.Reading);

        Button color = bar.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.TooltipText.StartsWith("Text color"));
        await Mouse(Middle(color));
        await Wait(0.5);
        Window popup = _host.GetViewport().GetEmbeddedSubwindows().First(w => w.Visible);
        await Point(popup.Position + (Vector2)popup.Size * new Vector2(0.5f, 0.25f));
        await Shot("71_wheel_red", 0.4);
        Check($"the wheel says a color (“{speaker.Said}”)", speaker.Said == "dark gray" || speaker.Said == "black");
        popup.Hide();
        await Press(Key.Escape);
        await Until("the desk", () => _main.LoriaPlace == "room");
        await Wait(0.5);

        await Press(Key.A, letter: 'a');
        await Wait(1.2);
        _main.GetNode("Menu/Achievements").EmitSignal("Pressed", "achievements");
        await Until("board", () => _main.LoriaPlace == "achievements");
        await Wait(0.6);
        var board = _main.GetNode<Achievements.BoardScreen>("Board");
        var first = board.Canvas.Items[0];
        var story = new Logbook.Model.Notebook();
        story.CurrentEntry().Paragraphs = new[] { "What is it?", "A robot arm. It waves.", "What did you learn?", "Problems you overcame", "The gears slipped." }
            .Select(s => new Logbook.Model.Paragraph { Runs = { [0] = new Logbook.Model.Run { Text = s } } }).ToList();
        Logbook.Model.NotebookStore.SaveTo(story, Achievements.Achievement.StoryJson(first.Book.Id));
        Check("the story as text", string.Join("|", first.Words()) == first.Title + ".|What is it?|A robot arm. It waves.|Problems you overcame|The gears slipped.");
        board.ZoomTo(0);
        await Wait(1.2);
        await Press(Key.R, ctrl: true);
        Check($"reads the story (“{speaker.Said}”)", speaker.Reading && speaker.Said != "");
        await Shot("72_board", 0.3);
        await Press(Key.Escape);
        await Wait(0.3);
        Check("leaving the story stops it", !speaker.Reading);

        await Wait(0.8);
        board.Read(first);
        await Until("the finished logbook", () => log.HelpReady);
        await Wait(0.6);
        await Mouse(Middle(log.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.Text == "Read out loud")));
        Check($"reads a finished logbook (“{speaker.Said}”)", speaker.Reading);
        await Shot("73_finished", 0.2);
    }
}
