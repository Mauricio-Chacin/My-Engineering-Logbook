using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer screenshots of Phase 4, items 1 to 6 (run: godot -- --bench --polish=NAME,
/// NAME = desk, log, shelf or board). Pictures go to the folder in the
/// environment variable SHOTS (default /tmp).
/// </summary>
public class PolishShots
{
    private readonly Node _host;
    private readonly string _out = OS.GetEnvironment("SHOTS") is { Length: > 0 } d ? d : "/tmp";
    public PolishShots(Node host) => _host = host;

    private SceneTree Tree => _host.GetTree();
    private async Task Wait(double s) => await _host.ToSignal(Tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name, double wait)
    {
        await Wait(wait);
        await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _host.GetViewport().GetTexture().GetImage().SavePng($"{_out}/{name}.png");
        GD.Print($"[Shots] {name}");
    }

    private void Mouse(Vector2 p)
    {
        Vector2 w = p * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        DisplayServer.WarpMouse((Vector2I)w);               // window pixels, also right when the window is scaled
        Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w });
    }

    private void Click(Vector2 p)
    {
        Mouse(p);
        Vector2 w = p * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton { Position = w, GlobalPosition = w, ButtonIndex = MouseButton.Left, Pressed = down });
    }

    public async Task Run(Node main, string what)
    {
        // "log" seals an entry, the others add samples, and "shelf" ends by deleting every logbook
        if (what is "log" or "shelf" or "board" && Array.IndexOf(OS.GetCmdlineUserArgs(), "--spare-folder") < 0)
        {
            GD.Print($"[Shots] {what} changes the logbooks in {OS.GetUserDataDir()}. Use a spare user folder and add --spare-folder.");
            _host.GetTree().Quit();
            return;
        }
        switch (what)
        {
            case "desk": await Desk(main); break;
            case "log": await Log(main); break;
            case "shelf": await Shelf(main); break;
            case "board": await Board(main); break;
        }
        Tree.Quit();
    }

    private async Task Desk(Node main)
    {
        var window = main.GetNode<Room.WindowView>("WindowView");
        foreach (Room.DayPart part in Enum.GetValues<Room.DayPart>())
        {
            window.Show(part, 0.1f);
            await Shot($"desk_{part}".ToLower(), 0.8);
        }
        int right = 0;
        for (int h = 0; h < 24; h++) right += (int)Room.WindowView.PartOf(h) == (h is >= 6 and < 11 ? 0 : h is >= 11 and < 15 ? 1 : h is >= 15 and < 19 ? 2 : 3) ? 1 : 0;
        GD.Print($"[Shots] hours mapped {right}/24");
        foreach (Main.Spot spot in new[] { Main.Spot.Shelf, Main.Spot.Door, Main.Spot.Board })
        {
            ((Main)main).TurnTo(spot);
            await Shot($"facing_{spot}".ToLower(), 1.8);
        }
    }

    private async Task Log(Node main)
    {
        main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Wait(3.0);
        var log = main.GetNode<LogbookScreen>("LogbookScreen");
        log.Session.Text.Insert("Measured the motor current at stall.");
        await Shot("log_toolbar", 0.8);
        log.FollowCaret();
        _ = log.SealAndExport();
        await Shot("log_stamping", 1.0);
        await Shot("log_stamp", 2.6);
    }

    private async Task Shelf(Node main)
    {
        AchievementShots.Seed();
        main.GetNode<BoardScreen>("Board").Refresh();
        var shelf = main.GetNode<BookshelfScreen>("Bookshelf");
        ((Main)main).TurnTo(Main.Spot.Shelf);
        await Wait(1.2);
        main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Wait(2.0);
        var sp = shelf.Spines.Find(x => x.Book.Name.StartsWith("ENGR 290"));
        Mouse(shelf.SpineRect(sp).GetCenter());
        await Shot("shelf_hover", 0.8);
        ShelfBook pinned = Library.Instance.Books.Find(b => b.Name == "Robot arm"), desk = Library.Instance.Current;
        Vector2 trash = shelf.Overlay.TrashCenter;
        Mouse(trash);
        await Shot("shelf_trash_hover", 0.4);
        Click(trash);
        await Wait(0.3);
        GD.Print($"[Shots] click on the trash can opens the popup: {shelf.Overlay.Delete.Visible}");
        shelf.Overlay.Delete.Close();
        shelf.Overlay.Delete.Open(pinned);
        await Shot("shelf_delete", 0.5);
        shelf.Overlay.Delete.Close();
        shelf.Overlay.Delete.Open(desk);
        shelf.Overlay.Delete.Confirm();                    // the logbook on the desk
        shelf.Overlay.Delete.Open(pinned);
        shelf.Overlay.Delete.Confirm();                    // a pinned one
        await Shot("shelf_after", 0.6);
        bool gone = !Directory.Exists(Library.FolderOf(desk.Id)) && !Directory.Exists(Library.FolderOf(pinned.Id));
        int onBoard = main.GetNode<BoardScreen>("Board").Canvas.Items.Count;
        GD.Print($"[Shots] folders gone {gone}, on the desk now {Library.Instance.Current?.Name}, pins left {onBoard}, books left {Library.Instance.Books.Count}");
        while (Library.Instance.Books.Count > 0) shelf.Delete(Library.Instance.Books[0]);
        shelf.Close();
        await Shot("all_deleted_desk", 1.8);
    }

    private async Task Board(Node main)
    {
        AchievementShots.Seed();
        string story = OS.GetEnvironment("STORY");
        if (File.Exists(story))
            foreach (ShelfBook b in Library.Instance.Books)
                if (b.Pinned) File.Copy(story, Achievement.StoryPng(b.Id), true);
        var board = main.GetNode<BoardScreen>("Board");
        board.Refresh();
        ((Main)main).TurnTo(Main.Spot.Board);
        await Wait(1.2);
        main.GetNode("Menu/Achievements").EmitSignal("Pressed", "achievements");
        await Shot("board", 1.6);
        board.ZoomTo(0);
        await Shot("board_zoom", 1.2);
    }
}
