using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Book;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer-only frame-time benchmark ("godot -- --demo --bench").
/// It measures how long frames take (in milliseconds) in the situations that
/// felt slow: idle in the Log, moving the mouse over the pages, redrawing the
/// pages (what the blinking caret / typing does), and dragging the size ruler
/// in Customize. VSync and the FPS cap are switched off so the numbers show
/// the real cost of each frame.
/// </summary>
public partial class Bench : Node
{
    private readonly List<double> _frames = new();
    private double _cpu, _setup, _calls, _prims;
    private int _samples;
    private ulong _last;
    private bool _recording;

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        if (_recording && _last != 0)
        {
            _frames.Add((now - _last) / 1000.0);
            _cpu += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
            _setup += RenderingServer.GetFrameSetupTimeCpu();
            _calls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
            _prims += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
            _samples++;
        }
        _last = now;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Runs an action every frame for n frames and prints avg / worst frame time.</summary>
    private async Task Measure(string name, int n, Action<int> eachFrame)
    {
        _frames.Clear();
        _cpu = _setup = _calls = _prims = 0; _samples = 0;
        _recording = true;
        for (int i = 0; i < n; i++)
        {
            eachFrame?.Invoke(i);
            await Frames(1);
        }
        _recording = false;
        double sum = 0, worst = 0;
        foreach (double f in _frames) { sum += f; worst = Math.Max(worst, f); }
        _frames.Sort();
        double p95 = _frames[(int)(_frames.Count * 0.95)];
        GD.Print($"[Bench] {name,-22} avg {sum / _frames.Count,6:0.0} ms   p95 {p95,6:0.0} ms   worst {worst,6:0.0} ms" +
                 $"   | scripts {_cpu / _samples:0.00} ms, render setup {_setup / _samples:0.00} ms, draw calls {_calls / _samples:0}, primitives {_prims / _samples:0}");
    }

    public override async void _Ready()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        // "--win=960x1000": window size for this run (screenshots of narrow windows)
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--win="))
            {
                string[] wh = arg[6..].Split('x');
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetSize(new Vector2I(int.Parse(wh[0]), int.Parse(wh[1])));
            }
        Engine.MaxFps = 0;
        await Task.Delay(1);
        await ToSignal(GetTree().CreateTimer(7.0), SceneTreeTimer.SignalName.Timeout);
        Node main = GetParent();
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--resize") >= 0) { await ResizeBench(main); return; }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--custom-shots") >= 0) { await CustomShots(main); return; }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--space") >= 0) { await SpaceTest(main); return; }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--shelf") >= 0) { await ShelfShots(main); return; }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--achievements") >= 0) { await new AchievementShots(this).Run(main); return; }
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--polish=")) { await new PolishShots(this).Run(main, arg[9..]); return; }
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--v11=")) { await new Drive11(this).Run((Main)main, arg[6..]); return; }
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--settings=")) { await new SettingsShots(this).Run((Main)main, arg[11..]); return; }
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--loria=")) { await new LoriaShots(this).Run((Main)main, arg[8..]); return; }
        main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await ToSignal(GetTree().CreateTimer(3.0), SceneTreeTimer.SignalName.Timeout);
        var screen = main.GetNode<LogbookScreen>("LogbookScreen");
        var rig = main.GetNode<BookRig>("Room/Logbook");
        // some content: a few lines and a long scribble, like a real page
        var t = screen.Session.Text;
        for (int i = 0; i < 12; i++) t.Insert("Measured the motor current at stall, 0.8 A. ");
        GD.Print($"[Bench] page size {Logbook.Pages.PageGeometry.Size} units, window {GetWindow().Size}");

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--still") >= 0)
        {
            // screenshot mode: just hold the open log for a moment
            await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng("/tmp/bench_still.png");
            GD.Print("[Bench] still");
            GetTree().Quit();
            return;
        }
        Vector2 size = GetViewport().GetVisibleRect().Size;
        await Measure("log idle", 90, null);
        await Measure("log hover", 90, i =>
        {
            var mm = new InputEventMouseMotion { Position = new Vector2(size.X * (0.2f + 0.6f * (i % 30) / 30f), size.Y * 0.5f) };
            mm.GlobalPosition = mm.Position;
            Input.ParseInputEvent(mm);
        });
        await Measure("log page redraw", 90, _ => rig.InvalidatePages());
        GD.Print("[Bench] done");
        GetTree().Quit();
    }

    private async Task Shot(string name, double wait)
    {
        await ToSignal(GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"/tmp/cs_{name}.png");
    }

    private static void PressKey(Key k)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false });
    }

    private static void MoveMouse(Vector2 p)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p });
    }

    private async Task Wait(double s) { await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout); }

    /// <summary>Bookshelf walk-through (run with --empty for a first launch):
    /// desk, turn, open shelf, new tag (empty name, then a real one),
    /// Customize, back on the shelf, many books, hover, search.</summary>
    private async Task ShelfShots(Node main)
    {
        var shelf = main.GetNode<Shelf.BookshelfScreen>("Bookshelf");
        var hub = main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        await Shot("sh0_desk", 3.6);
        PressKey(Godot.Key.D);
        await Shot("sh1_turn_mid", 0.3);
        await Shot("sh2_facing_shelf", 1.0);
        main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Shot("sh3_opening", 0.6);
        await Shot("sh4_empty_shelf", 1.4);
        shelf.Overlay.OpenPopup();
        await Wait(0.4);
        shelf.Overlay.Popup.Confirm();                   // empty name: error + shake
        await Shot("sh5_tag_empty_name", 0.5);
        Shelf.Library.Instance.AddCollection("Personal projects");
        Shelf.Library.Instance.AddCollection("Winter 2026");
        shelf.Overlay.Popup.Fill("ELEC 342 · Digital Systems", "Winter 2026");
        shelf.Overlay.Popup.Collections.DemoOpen();
        await Shot("sh6_tag_filled", 0.3);
        shelf.Overlay.Popup.Collections.Close();
        shelf.Overlay.Popup.Confirm();
        await Shot("sh7_customize_new", 3.0);
        hub.Close();
        await Shot("sh8_new_on_shelf", 3.2);
        // fill the shelf with more logbooks (different sizes and colors)
        string[] names = { "PHYS 203", "MATH 271", "ELEC 273", "Robot arm", "COMP 248", "CHEM 205", "ELEC 275", "3D printer", "ENGR 213", "ELEC 311", "MECH 211", "COMP 228", "Desk lamp" };
        string[] cols = { "#3A5849", "#3C89A4", "#A93A38", "#E2B65A", "#897D92", "#9CA372", "#733230", "#D97688", "#2F7690", "#CE6B59", "#9CA372", "#35543F", "#D6B395" };
        for (int i = 0; i < names.Length; i++)
        {
            var b = Shelf.Library.Instance.NewBook(names[i], i % 3 == 0 ? "Personal projects" : "");
            b.Created = System.DateTime.Now.AddMinutes(i + 1);
            var look = new Customize.LogbookLook { FrontColor = cols[i], WidthCm = 15, HeightCm = i % 4 == 0 ? 29.7f : i % 4 == 1 ? 21f : 25f };
            System.IO.File.WriteAllText(System.IO.Path.Combine(Shelf.Library.FolderOf(b.Id), "look.json"), System.Text.Json.JsonSerializer.Serialize(look));
        }
        Shelf.Library.Instance.Save();
        shelf.Rebuild();
        await Wait(0.5);
        var sp = shelf.Spines.Find(x => x.Book.Name.StartsWith("ELEC 273"));
        MoveMouse(shelf.SpineRect(sp).GetCenter() * GetWindow().Size / GetViewport().GetVisibleRect().Size);   // window pixels
        await Shot("sh9_hover", 0.8);
        shelf.ToggleFavorite(sp.Book);
        await Shot("sh10_favorite", 0.3);
        MoveMouse(new Vector2(10, 10));
        shelf.GoToRow(1);
        await Shot("sh11_row2", 1.0);
        shelf.GoToRow(0);
        shelf.Query = "elec";
        shelf.Rebuild();
        shelf.Overlay.Card.Refresh();
        await Shot("sh12_search", 1.0);
        shelf.Overlay.Card.Collections.DemoOpen();
        await Shot("sh12b_collections", 0.4);
        shelf.Overlay.Card.Collections.Close();
        shelf.Query = "";
        shelf.Rebuild();
        shelf.Overlay.Card.Refresh();
        // double-click: take it to the desk
        sp = shelf.Spines.Find(x => x.Book.Name == "Robot arm");
        shelf.Choose(sp.Book);
        await Shot("sh13_back_at_desk", 1.6);
        main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Shot("sh14_log_first_page", 3.0);
        GD.Print($"[Bench] current {Shelf.Library.Instance.Current?.Name}");
        GD.Print("[Bench] shelf shots done");
        GetTree().Quit();
    }

    /// <summary>Paper menu: click an option, then press Space (the vanishing book bug).</summary>
    private async Task SpaceTest(Node main)
    {
        main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        var hub = main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        await Shot("sp_hub", 2.5);
        hub.OpenMenu(3);
        await Shot("sp_paper", 1.4);
        Vector2 size = GetViewport().GetVisibleRect().Size;
        foreach (var at in new[] { new Vector2(0.1f, 0.4f), new Vector2(0.5f, 0.5f) })
        {
            var p = size * at;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = p, GlobalPosition = p });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = p, GlobalPosition = p });
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        }
        GD.Print($"[Bench] focus before space: {GetViewport().GuiGetFocusOwner()?.GetPath()}");
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Unicode = ' ', Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Unicode = ' ', Pressed = false });
        await Shot("sp_after", 1.0);
        GD.Print($"[Bench] book visible {hub.Book.Visible}");
        GetTree().Quit();
    }

    /// <summary>Screenshots of the hub and each menu, with drawers in and out.</summary>
    private async Task CustomShots(Node main)
    {
        main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        var hub = main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        await Shot("hub", 2.5);
        string[] names = { "measure", "stickers", "paint", "materials" };
        Customize.CustomMenu[] menus = { hub.Measure, hub.StickerMenu, hub.PaintMenu, hub.MaterialsMenu };
        for (int i = 0; i < 4; i++)
        {
            hub.OpenMenu(i);
            if (i == 3) hub.MaterialsMenu.SetMode(true);
            await Shot(names[i], 1.4);
            menus[i].DemoDrawer(0);
            await Shot(names[i] + "_left", 0.6);
            menus[i].DemoDrawer(1);
            await Shot(names[i] + "_right", 0.6);
            menus[i].DemoDrawer(-1);
            hub.CloseMenu();
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        }
        hub.OpenMenu(0);                               // biggest book in Measurements
        hub.Editing.WidthCm = 21; hub.Editing.HeightCm = 29.7f; hub.ApplyShape(hub.Editing);
        hub.Measure.DemoDrawer(0);
        await Shot("measure_a4", 1.4);
        hub.CloseMenu();
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        hub.OpenMenu(3);                               // Paper mode (2D preview)
        await Shot("paper", 1.4);
        hub.MaterialsMenu.DemoDrawer(0);
        await Shot("paper_left", 0.8);
        hub.CloseMenu();
        await Shot("hub_after_paper", 1.2);            // the book must be back on the mat
        GD.Print("[Bench] shots done");
        GetTree().Quit();
    }

    /// <summary>Customize > Measurements: drag the width ruler back and forth every frame.</summary>
    private async Task ResizeBench(Node main)
    {
        main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
        var hub = main.GetNode<Customize.CustomizeHub>("CustomizeHub");
        hub.OpenMenu(0);
        await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        var m = hub.Measure;
        Vector2 tl = hub.MenuBookTopLeft;
        await Measure("customize idle", 60, null);
        m.StartDrag("w");
        await Measure("resize drag (1/frame)", 90, i =>
            m.DragTo(hub.MatToScreen(new Vector2(tl.X + 0.1f + 0.1f * Mathf.Abs(Mathf.Sin(i * 0.1f)), tl.Y - 0.02f), hub.BookTop)));
        // a fast mouse sends several motion events per frame
        await Measure("resize drag (4/frame)", 90, i =>
        {
            for (int k = 0; k < 4; k++)
                m.DragTo(hub.MatToScreen(new Vector2(tl.X + 0.1f + 0.1f * Mathf.Abs(Mathf.Sin(i * 0.1f + k * 0.02f)), tl.Y - 0.02f), hub.BookTop));
        });
        m.EndDrag();
        // what one resize step costs, piece by piece (CPU only)
        var book = main.GetNode<BookRig>("Room/Logbook");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) book.SetShape(0.15f + i * 0.001f, 0.21f, 0.004f);
        double shape = sw.Elapsed.TotalMilliseconds / 20; sw.Restart();
        for (int i = 0; i < 20; i++) book.SetPageSize(0.144f + i * 0.001f, 0.202f);
        double pages = sw.Elapsed.TotalMilliseconds / 20; sw.Restart();
        for (int i = 0; i < 20; i++) Customize.CoverLook.Apply(book, hub.Editing, hub.EditingPaint);
        double look = sw.Elapsed.TotalMilliseconds / 20;
        GD.Print($"[Bench] one step: SetShape {shape:0.00} ms, SetPageSize {pages:0.00} ms, CoverLook.Apply {look:0.00} ms");
        GD.Print("[Bench] done");
        GetTree().Quit();
    }
}
