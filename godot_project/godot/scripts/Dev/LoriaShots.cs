using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Loria;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer test drive of Loria (run: godot -- --bench --loria=NAME). NAME:
///   moods, visit, hello, log, custom, measure, stickers, paint, materials,
///   shelf, board, finish, emptyshelf, emptyboard, room, extras, timers.
/// It plays every step with real clicks and keys, saves a picture of each one
/// (folder in the environment variable SHOTS, default /tmp) and prints what is
/// lit up and how much of it the box covers. It changes the saved logbooks:
/// always point XDG_DATA_HOME at a temporary folder.
/// </summary>
public class LoriaShots
{
    private readonly Node _host;
    private readonly string _out = OS.GetEnvironment("SHOTS") is { Length: > 0 } d ? d : "/tmp";
    private Main _main;
    private int _problems;
    public LoriaShots(Node host) => _host = host;

    private LoriaGuide Guide => _main.Loria;
    private LoriaBox Box => Guide.Box;
    private SceneTree Tree => _host.GetTree();
    private async Task Wait(double s) => await _host.ToSignal(Tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    private async Task Until(Func<bool> done, double max = 8)
    {
        for (double t = 0; t < max && !done(); t += 0.1) await Wait(0.1);
        if (!done()) Problem("waited too long");
    }
    private void Problem(string text) { _problems++; GD.Print($"[Loria] PROBLEM: {text}"); }
    private void Check(string what, bool ok) { if (ok) GD.Print($"[Loria] ok: {what}"); else Problem(what); }

    private async Task Shot(string name, double wait = 0)
    {
        if (wait > 0) await Wait(wait);
        await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _host.GetViewport().GetTexture().GetImage().SaveJpg($"{_out}/{name}.jpg", 0.85f);
    }

    private void Click(Vector2 p)
    {
        Vector2 w = p * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w });
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton { Position = w, GlobalPosition = w, ButtonIndex = MouseButton.Left, Pressed = down });
    }
    private static void Press(Key k)
    {
        foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down });
    }
    private static void Type(string text)
    {
        foreach (char c in text) Input.ParseInputEvent(new InputEventKey { Unicode = c, Pressed = true });
    }
    private Vector2 Middle(Control c) => Help.Of(c).GetCenter();
    private Button ButtonOf(string text) => Box.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.Text == text);
    /// <summary>An empty place in the dark, where any click means "go on".</summary>
    private Vector2 Anywhere => new(8, 8);

    /// <summary>Goes through all the steps on screen with clicks (or Enter), one picture each.</summary>
    private async Task Steps(string name)
    {
        while (Box.Active)
        {
            int i = Box.Index, count = Box.Count;
            await Until(() => Box.Shown);
            Step s = Box.Current;
            if (!Box.Typed) Click(Anywhere);                   // all the text at once
            await Until(() => Box.Typed, 2);
            await Shot($"{name}_{i + 1:00}", 0.8);
            Rect2 window = _host.GetViewport().GetVisibleRect();
            string lit = string.Join(" ", Box.LitUp.Select(r => $"[{r.Position.X:0},{r.Position.Y:0} {r.Size.X:0}x{r.Size.Y:0}]"));
            GD.Print($"[Loria] {name} {i + 1}/{count} {s.Light,-15} covered {Box.CoveredNow * 100,3:0} %  {lit}");
            if (s.Light != "" && Box.LitUp.Count == 0) Problem($"{name} {i + 1}: nothing lit for {s.Light}");
            foreach (Rect2 r in Box.LitUp) if (!window.Grow(30).Encloses(r)) Problem($"{name} {i + 1}: {s.Light} is outside the window");
            if (s.YesNo || s.NameField) return;
            if (i % 2 == 0) Click(Anywhere); else Press(Key.Enter);
            await Until(() => !Box.Active || Box.Index != i || Box.Count != count, 2);
        }
    }

    private async Task Tutorial(string name, string place)
    {
        await Until(() => _main.LoriaPlace == place);
        await Shot($"{name}_00", 0.3);
        Click(Middle(Guide.Phone));
        await Until(() => Box.Active, 2);
        await Steps($"{name}_ask");
        Click(Middle(ButtonOf("Yes")));
        await Until(() => Box.Active && Box.Count > 1, 2);
        await Steps(name);
        await Wait(0.7);
        Check($"{name}: same menu after the tutorial", _main.LoriaPlace == place);
        await Shot($"{name}_99");
    }

    public async Task Run(Main main, string what)
    {
        _main = main;
        if (!OS.GetCmdlineUserArgs().Contains("--spare-folder"))     // it adds and deletes logbooks: never in your real ones
        {
            GD.PrintErr("[Loria] add --spare-folder, and only with a spare user folder (see README, Loria)");
            _host.GetTree().Quit();
            return;
        }
        AchievementShots.Seed();
        if (what is "visit" or "emptyshelf" or "emptyboard") while (Library.Instance.Books.Count > 0) Library.Instance.Delete(Library.Instance.Books[0]);
        main.GetNode<BoardScreen>("Board").Refresh();
        main.TurnTo(Main.Spot.Desk);
        await Wait(1.2);
        var custom = main.GetNode<CustomizeHub>("CustomizeHub");
        void Menu(string node, string id) => main.GetNode("Menu/" + node).EmitSignal("Pressed", id);
        switch (what)
        {
            case "moods": await Moods(); break;
            case "visit": await Visit(); break;
            case "room": await Tutorial("room", "room"); break;
            case "log": Menu("Log", "log"); await Tutorial("log", "logbook"); break;
            case "custom": Menu("Custom", "custom"); await Tutorial("custom", "customize"); break;
            case "measure": case "stickers": case "paint": case "materials":
                Menu("Custom", "custom");
                await Until(() => main.LoriaPlace == "customize");
                custom.OpenMenu(Array.IndexOf(new[] { "measure", "stickers", "paint", "materials" }, what));
                await Tutorial(what, what == "measure" ? "measurements" : what);
                break;
            case "shelf": case "emptyshelf":
                main.TurnTo(Main.Spot.Shelf);
                await Wait(1.5);
                Menu("Bookshelf", "bookshelf");
                await Tutorial(what, "bookshelf");
                break;
            case "board": case "emptyboard":
                main.TurnTo(Main.Spot.Board);
                await Wait(1.5);
                Menu("Achievements", "achievements");
                await Tutorial(what, "achievements");
                break;
            case "finish":
                main.TurnTo(Main.Spot.Shelf);
                await Wait(1.5);
                Menu("Bookshelf", "bookshelf");
                await Until(() => main.LoriaPlace == "bookshelf");
                var shelf = main.GetNode<BookshelfScreen>("Bookshelf");
                shelf.Finish(Library.Instance.Books.Find(b => !b.Locked));
                await Tutorial("finish", "finish");
                break;
            case "extras": await Extras(); break;
            case "timers": await Timers(); break;
        }
        GD.Print($"[Loria] {what} finished, problems: {_problems}");
        Tree.Quit();
    }

    /// <summary>The 18 moods side by side, at rest and talking.</summary>
    private async Task Moods()
    {
        var layer = new CanvasLayer { Layer = 50 };
        _host.AddChild(layer);
        var bg = new ColorRect { Color = new Color("AF5343") };
        bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(bg);
        var all = new List<LoriaSprite>();
        foreach (Mood m in Enum.GetValues<Mood>())
        {
            int i = (int)m;
            var l = new LoriaSprite { Mood = m, Position = new Vector2(10 + i % 6 * 318, 20 + i / 6 * 350), Size = new Vector2(310, 260) };
            layer.AddChild(l);
            all.Add(l);
        }
        for (int k = 0; k < 4; k++) await Shot($"moods_{k}", 0.7);
        foreach (var l in all) l.Talking = true;
        for (int k = 4; k < 6; k++) await Shot($"moods_{k}", 0.37);
    }

    private async Task Visit()
    {
        Guide.FirstVisit();
        await Until(() => Box.Shown);
        await Shot("visit_typing", 1.0);
        Press(Key.D);                                          // the chair must not turn
        await Wait(0.3);
        Check("D does not turn the chair while Loria talks", _main.Idle && _main.Facing == Main.Spot.Desk);
        await Steps("visit_a");
        Click(Middle(ButtonOf("No")));
        await Wait(0.3);
        await Steps("visit_b");
        Box.TypedName = "";
        Type("Dana");
        await Wait(0.3);
        await Shot("visit_name");
        Press(Key.Enter);
        await Wait(0.3);
        await Steps("visit_c");
        Check("name and visit saved", Guide.Memory is { Visited: true, Name: "Dana" });
        await Shot("visit_after", 1.0);
        Check("back at the desk", _main.Idle && _main.Facing == Main.Spot.Desk);
        Check("no notebook on the desk of a new user", !_main.GetNode<Node3D>("Room/Logbook").Visible);

        // "Yes, been here", then Skip in the middle of a tour
        Guide.FirstVisit();
        await Steps("visit_d");
        Click(Middle(ButtonOf("Yes")));
        await Wait(0.3);
        await Steps("visit_e");
        Click(Middle(ButtonOf("OK")));
        await Wait(0.3);
        await Steps("visit_f");
        Guide.Explain("room");
        for (int i = 0; i < 7; i++) { await Until(() => Box.Shown); Click(Anywhere); await Wait(0.2); Click(Anywhere); await Wait(0.2); }
        await Until(() => Box.Shown);
        Click(Middle(ButtonOf("Skip")));
        await Wait(1.5);
        Check("Skip ends the tour at the desk", !Box.Active && _main.Idle && _main.Facing == Main.Spot.Desk);
    }

    /// <summary>The lines that come after minutes of waiting, with the clock running faster.</summary>
    private async Task Timers()
    {
        Guide.SpeaksFirst = true;
        Guide.Memory.Visited = true;
        Guide.Greet();
        await Steps("timers_greeting");
        Engine.TimeScale = 60;
        float clock = 0;                                       // seconds, as the app counts them
        async Task Frame()
        {
            await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
            clock += (float)_host.GetProcessDeltaTime();
        }
        while (!Guide.Phone.Asleep && clock < 400) await Frame();
        Check($"the phone falls asleep after 3 minutes (was {clock / 60:0.0})", Guide.Phone.Asleep && clock > 170);
        while (!Box.Active && clock < 1200) await Frame();
        Engine.TimeScale = 1;
        Check($"the wake-up call after 15 minutes (was {clock / 60:0.0})", Box.Active && clock > 880);
        await Steps("timers_idle");
        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Until(() => _main.LoriaPlace == "logbook");
        Engine.TimeScale = 20;
        clock = 0;
        while (!Guide.Bubble.Open && clock < 600) { Type("a"); await Frame(); }
        Engine.TimeScale = 1;
        Check($"a message after 3 minutes of writing (was {clock / 60:0.0})", Guide.Bubble.Open && clock > 170);
        await Shot("timers_message", 0.6);
    }

    private async Task Extras()
    {
        // Esc while the bookshelf is still opening: nothing of it may stay on the desk
        _main.TurnTo(Main.Spot.Shelf);
        await Wait(1.5);
        _main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Wait(0.3);
        Press(Key.Escape);
        await Wait(2.5);
        Check("Esc while the bookshelf opens", _main.LoriaPlace == "room" && _main.Facing == Main.Spot.Desk && !_main.GetNode<BookshelfScreen>("Bookshelf").Overlay.IsVisibleInTree());
        // Settings: coming soon
        _main.GetNode("Menu/Settings").EmitSignal("Pressed", "settings");
        await Wait(0.3);
        await Steps("settings");
        // No, thanks
        Click(Middle(Guide.Phone));
        await Wait(0.3);
        await Steps("no_ask");
        Click(Middle(ButtonOf("No")));
        await Wait(0.3);
        await Steps("no");
        // the phone: ringing in a new menu, hover, asleep
        Guide.SpeaksFirst = true;
        Guide.Memory.Visited = true;
        Guide.Greet();
        await Steps("greeting");
        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Until(() => _main.LoriaPlace == "logbook");
        await Shot("phone_ringing", 1.3);
        Check("the phone rings in a new menu", Guide.Phone.Ringing && Guide.Memory.Seen.Contains("logbook"));
        Vector2 at = Middle(Guide.Phone);
        Vector2 w = at * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w });
        await Shot("phone_hover", 0.5);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = new Vector2(300, 300), GlobalPosition = new Vector2(300, 300) });
        // a message while writing: typing must still reach the page
        var log = _main.GetNode<Logbook.LogbookScreen>("LogbookScreen");
        int before = _main.LoriaTexts().Sum(t => t.Length);
        Guide.Message(1);
        await Wait(0.2);
        Type("hello");
        await Shot("message", 0.6);
        Check("typing works under a message", _main.LoriaTexts().Sum(t => t.Length) == before + 5);
        await Wait(9);
        Check("the message leaves by itself", !Guide.Bubble.Open);
        // typing must NOT reach the page while the box is open
        Click(at);
        await Wait(0.5);
        Type("xyz");
        Press(Key.Escape);
        await Wait(0.3);
        Press(Key.Escape);
        await Wait(0.3);
        while (Box.Active) { Press(Key.Enter); await Wait(0.2); }
        Check("nothing typed behind the box", _main.LoriaTexts().Sum(t => t.Length) == before + 5);
        Check("Esc closed Loria, not the logbook", _main.LoriaPlace == "logbook");
        log.Close();
        await Until(() => _main.LoriaPlace == "room");
        // a finished logbook
        ShelfBook done = Library.Instance.Books.Find(b => b.Pinned);
        if (done != null)
        {
            _main.GetNode<BoardScreen>("Board").Read(new Achievement { Book = done });
            await Tutorial("finished", "logbookfinished");
        }
    }
}
