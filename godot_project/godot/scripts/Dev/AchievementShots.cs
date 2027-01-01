using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer walk-through of Phase 3.2 (run: godot -- --bench --achievements --empty,
/// with sample photos in /tmp/photos). It fills a shelf with logbooks (four of
/// them already pinned this year, one last year), then plays the whole flow
/// like a user: turn around the room, lock a logbook with the padlock DONE,
/// write its story, add a photo and a title, Pin It!, hover, zoom, change year,
/// and Exit through the back door. Screenshots go to /tmp/ach_*.png.
/// </summary>
public class AchievementShots
{
    private static readonly string Photos = OS.GetEnvironment("PHOTOS") is { Length: > 0 } d ? d : "/tmp/photos";
    private readonly Node _host;
    public AchievementShots(Node host) => _host = host;

    private SceneTree Tree => _host.GetTree();
    private async Task Wait(double s) => await _host.ToSignal(Tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name, double wait)
    {
        await Wait(wait);
        await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _host.GetViewport().GetTexture().GetImage().SavePng($"/tmp/ach_{name}.png");
        GD.Print($"[Shots] {name}");
    }

    private static void Key(Key k)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false });
    }

    /// <summary>Moves the mouse to a viewport point (converted to window pixels).</summary>
    private void Mouse(Vector2 viewportPoint)
    {
        Vector2 p = viewportPoint * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        Input.WarpMouse(viewportPoint);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p });
    }

    private void Click(Vector2 viewportPoint)
    {
        Mouse(viewportPoint);
        Vector2 p = viewportPoint * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = true });
        Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = false });
    }

    public async Task Run(Node main)
    {
        Seed();
        var m = (Main)main;
        var shelf = main.GetNode<BookshelfScreen>("Bookshelf");
        var board = main.GetNode<BoardScreen>("Board");
        var flow = main.GetNode<PinFlow>("PinFlow");
        board.Refresh();

        await Shot("00_desk", 3.0);
        Key(Godot.Key.D);
        await Shot("01_facing_shelf", 1.2);
        Key(Godot.Key.D);
        await Shot("02_facing_door", 1.2);
        Key(Godot.Key.D);
        await Shot("03_facing_board", 1.2);
        Key(Godot.Key.D);
        await Shot("04_back_at_desk", 1.2);
        Key(Godot.Key.A);
        await Wait(1.0);
        GD.Print($"[Shots] A from desk faces: {m.Facing} ({(m.Facing == Main.Spot.Board ? "PASS" : "FAIL")})");

        // the shelf: hover ENGR 290, its padlock DONE button and tip
        Key(Godot.Key.D);
        await Wait(1.0);
        Key(Godot.Key.D);
        await Wait(1.0);
        main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Wait(2.0);
        var sp = shelf.Spines.Find(x => x.Book.Name.StartsWith("ENGR 290"));
        Mouse(shelf.SpineRect(sp).GetCenter());
        await Shot("05_shelf_hover", 0.8);
        // the lock button sits right of the star: find it by sweeping the mouse to the right of the tag
        Rect2 spine = shelf.SpineRect(sp);
        await Shot("06_shelf_locked_spines", 0.1);
        shelf.Overlay.Finish.Open(sp.Book);
        await Shot("07_confirm", 0.5);
        shelf.Overlay.Finish.Confirm();
        await Shot("08_turning_to_desk", 0.6);
        await Shot("09_write_empty", 2.6);

        flow.WriteUnder(0, "A dual H-bridge driver for two 12 V DC motors, run from the MCU with PWM. Version 2 of my robot base.");
        flow.WriteUnder(1, "PWM frequency vs motor whine, reading datasheets for current limits, KiCad footprints, heatsinking.");
        flow.WriteUnder(2, "No shared ground between the boards: motors twitched at random. Fixed with a star ground. The driver chip hit 90 °C at stall, so I added a heatsink and a 2 A current limit in firmware.");
        await Shot("10_write_filled", 0.6);
        flow.ContinueButton.Press();
        await Shot("11_photo_empty", 1.0);
        flow.LoadPhoto(Photos + "/motor.png");
        flow.TitleField.Text = "Motor Driver v2";
        flow.TitleField.EmitSignal(LineEdit.SignalName.TextChanged, flow.TitleField.Text);
        flow.Photo.Zoom = 1.3f;
        flow.Photo.Offset = new Vector2(-0.05f, 0.02f);
        flow.Photo.Clamp();
        flow.Photo.QueueRedraw();
        await Shot("12_photo_filled", 0.6);
        _ = flow.PinIt();
        await Shot("13_pinning", 0.5);
        await Shot("13b_pinning", 0.5);
        await Shot("14_turn_to_board", 1.4);
        await Shot("15_landing", 1.6);
        await Shot("16_board", 1.6);

        // copy the story page to the seeded logbooks so their papers look real too
        string story = Achievement.StoryPng(sp.Book.Id);
        foreach (ShelfBook b in Library.Instance.Books)
            if (b.Pinned && b.Id != sp.Book.Id && File.Exists(story)) File.Copy(story, Achievement.StoryPng(b.Id), true);
        board.Refresh();
        await Wait(0.3);
        // hover the second pin
        Vector2 pin = board.Canvas.PinOf(1);
        Vector2 at = board.Camera.UnprojectPosition(board.BoardToWorld(pin + new Vector2(20, 120)));
        Mouse(at);
        await Wait(0.3);
        GD.Print($"[Shots] window {_host.GetWindow().Size}, visible {_host.GetViewport().GetVisibleRect().Size}, wanted {at}, mouse {board.Overlay.GetLocalMousePosition()}, hover {board.Canvas.Hover}");
        await Shot("17_hover", 0.3);
        board.ZoomTo(board.Canvas.Items.Count - 1);
        await Shot("18_zoom", 1.4);
        Key(Godot.Key.Escape);
        await Wait(0.9);
        Mouse(new Vector2(5, 5));
        board.ShowYear(board.Year - 1);
        await Shot("19_last_year", 0.6);
        board.ShowYear(board.Year - 1);
        await Shot("20_empty_year", 0.4);
        board.ShowYear(DateTime.Now.Year);
        await Wait(0.3);

        // read the finished logbook from the board: desk, read only
        board.ZoomTo(board.Canvas.Items.Count - 1);
        await Wait(1.2);
        board.Read(board.Canvas.Items[^1]);
        await Shot("21_read_only_log", 4.0);
        Key(Godot.Key.Escape);
        await Wait(2.5);
        GD.Print($"[Shots] locked logbook read only: {(main.GetNode<Logbook.LogbookScreen>("LogbookScreen").Session.ReadOnly ? "PASS" : "FAIL")}");

        // shelf: the locked spine with its brass clasp
        Key(Godot.Key.D);
        await Wait(1.0);
        main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Wait(2.0);
        sp = shelf.Spines.Find(x => x.Book.Name.StartsWith("ENGR 290"));
        Mouse(shelf.SpineRect(sp).GetCenter());
        await Shot("22_shelf_after", 0.8);
        Mouse(new Vector2(5, 5));
        Key(Godot.Key.Escape);
        await Wait(1.2);

        // empty state of the board, then exit through the back door
        Key(Godot.Key.A);
        await Shot("23_board_from_room", 1.2);
        Key(Godot.Key.A);
        await Wait(1.2);
        GD.Print($"[Shots] facing {m.Facing} before exit");
        m.Exit();
        await Shot("24_exit_door", 0.5);
        await Shot("24b_exit_door", 0.4);
        await Shot("25_exit_fade", 0.5);
    }

    // ------------------------------------------------------------ sample data

    private static readonly string[] Words =
    {
        "Measured the motor current at stall.", "Swapped the gate resistors.", "Scope shows ringing on the low side.",
        "Updated the PWM timer settings.", "Wrote the current limit routine.", "Soldered the second board.",
    };

    /// <summary>A notebook with n entries: pages, dates (with one streak) and
    /// some "problem"s, so the stats card has real numbers.</summary>
    private static void WriteNotebook(string id, int entries, int pages, int streak, int problems, DateTime last)
    {
        var nb = new Notebook();
        int page = Notebook.FirstEntryPage;
        var rng = new RandomNumberGenerator { Seed = (ulong)(entries * 31 + pages) };
        DateTime d = last.AddDays(-entries * 2);
        for (int i = 0; i < entries; i++)
        {
            int pc = Math.Max(1, (pages - (page - Notebook.FirstEntryPage)) / Math.Max(1, entries - i));
            d = i >= entries - streak ? d.AddDays(1) : d.AddDays(2 + rng.RandiRange(0, 1));
            var e = new Entry { Id = i + 1, Created = d, FirstPage = page, PageCount = pc, Sealed = true };
            string text = Words[i % Words.Length] + (i < problems ? " Problem: it still drifts." : "");
            e.Paragraphs = new List<Paragraph> { new() { Runs = new List<Run> { new() { Text = text } } } };
            nb.Entries.Add(e);
            page += pc;
        }
        NotebookStore.SaveTo(nb, Path.Combine(Library.FolderOf(id), "notebook.json"));
    }

    public static void Seed()
    {
        var lib = Library.Instance;
        int year = DateTime.Now.Year;
        (string name, string color, string coll)[] books =
        {
            ("Desk lamp", "#E2B65A", ""), ("ELEC 321", "#A93A38", "Winter 2026"), ("COMP 228", "#3A5849", "Winter 2026"),
            ("Robot arm", "#3C89A4", "Personal projects"), ("Desk lamp · PCB", "#D97688", "Personal projects"),
            ("ELEC 342 · Digital Systems", "#2F7690", "Winter 2026"), ("3D printer · mods", "#897D92", "Personal projects"),
            ("Tiny robot", "#9CA372", "Personal projects"), ("ENGR 290 · Design Project", "#3C89A4", "Winter 2026"), ("MATH 205", "#897D92", ""),
        };
        lib.AddCollection("Winter 2026");
        lib.AddCollection("Personal projects");
        var made = new Dictionary<string, ShelfBook>();
        for (int i = 0; i < books.Length; i++)
        {
            ShelfBook b = lib.NewBook(books[i].name, books[i].coll);
            b.Created = DateTime.Now.AddDays(-300 + i * 10);
            var look = new Customize.LogbookLook { FrontColor = books[i].color, WidthCm = 15, HeightCm = i % 3 == 0 ? 25f : 21f };
            File.WriteAllText(Path.Combine(Library.FolderOf(b.Id), "look.json"), System.Text.Json.JsonSerializer.Serialize(look));
            made[books[i].name] = b;
        }
        WriteNotebook(made["ENGR 290 · Design Project"].Id, 38, 164, 11, 27, new DateTime(year, 12, 19));
        (string book, string title, string photo, int entries, int pages, int streak, int problems, DateTime pinned)[] pins =
        {
            ("Robot arm", "Robot arm", "arm", 31, 120, 8, 19, new DateTime(year, 2, 14)),
            ("Desk lamp · PCB", "Desk lamp PCB", "lamp", 12, 38, 4, 6, new DateTime(year, 4, 2)),
            ("ELEC 342 · Digital Systems", "FPGA Pong", "pong", 24, 86, 6, 14, new DateTime(year, 6, 9)),
            ("3D printer · mods", "Printer mods", "printer", 7, 22, 3, 3, new DateTime(year, 8, 23)),
            ("Tiny robot", "Tiny robot", "tiny", 15, 60, 5, 9, new DateTime(year - 1, 11, 5)),
        };
        foreach (var p in pins)
        {
            ShelfBook b = made[p.book];
            WriteNotebook(b.Id, p.entries, p.pages, p.streak, p.problems, p.pinned.AddDays(-1));
            b.Locked = true;
            b.PinnedOn = p.pinned;
            Achievement a = Achievement.FromLogbook(b, p.title);
            a.PinnedOn = p.pinned;
            a.Save(b.Id);
            // a square crop of the sample photo (the flow normally bakes this)
            Image img = Image.LoadFromFile($"{Photos}/{p.photo}.png");
            int side = Math.Min(img.GetWidth(), img.GetHeight());
            img = img.GetRegion(new Rect2I((img.GetWidth() - side) / 2, (img.GetHeight() - side) / 2, side, side));
            img.Resize(800, 800);
            img.SavePng(Achievement.PolaroidPng(b.Id));
        }
        lib.CurrentId = made["ENGR 290 · Design Project"].Id;
        lib.Save();
        GD.Print($"[Shots] seeded {lib.Books.Count} logbooks");
    }
}
