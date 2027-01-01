using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Shelf;
using MyEngineeringLogbook.Sync;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;
using MyEngineeringLogbook.Logbook.Text;
using MyEngineeringLogbook.Logbook.Tools;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer test drives of version 1.1 (run: godot -- --bench --spare-folder --v11=NAME, and
/// --win=960x1000 for split screen). They press real keys and mouse buttons, print
/// PASS or FAIL, and save pictures in the folder of the environment variable SHOTS.
/// They write in the logbook that is open: only for a spare user folder.
/// </summary>
public partial class Drive11
{
    private readonly Node _host;
    private readonly string _out = OS.GetEnvironment("SHOTS") is { Length: > 0 } d ? d : Path.GetTempPath();
    public Drive11(Node host) => _host = host;

    private Main _main;
    private LogbookScreen Log => _main.GetNode<LogbookScreen>("LogbookScreen");
    private LogbookSession S => Log.Session;
    private Toolbar Bar => Find<Toolbar>(Log);
    private SceneTree Tree => _host.GetTree();
    private bool Narrow => _host.GetViewport().GetVisibleRect().Size is var v && v.X / v.Y < 1.25f;

    public async Task Run(Main main, string what)
    {
        _main = main;
        if (!OS.GetCmdlineUserArgs().Contains("--spare-folder"))
            GD.Print($"[v11] This changes the logbooks in {OS.GetUserDataDir()}. Use a spare user folder and add --spare-folder.");
        else
            try
            {
                switch (what)
                {
                    case "write": await Write(); break;
                    case "help": await Help(); break;
                    case "grid": await Grid(); break;
                    case "github": await GitHub(); break;
                    case "desk": await Desk(); break;
                    case "board": await Board(); break;
                    case "loria": await LoriaMoments(); break;
                    case "sync": await SyncAll(); break;
                    case "pair": await Pair(); break;
                    case "discord": await DiscordFriends(); break;
                }
                GD.Print($"[v11] {what} finished");
            }
            catch (Exception e) { GD.Print($"[v11] FAIL {what} stopped: {e}"); }
        Tree.Quit();
    }

    // ------------------------------------------------------------ helpers

    private async Task Wait(double s) => await _host.ToSignal(Tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    private async Task Frames(int n) { for (int i = 0; i < n; i++) await _host.ToSignal(Tree, SceneTree.SignalName.ProcessFrame); }

    private async Task Shot(string name, double wait = 0.4)
    {
        await Wait(wait);
        await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _host.GetViewport().GetTexture().GetImage().SavePng($"{_out}/{name}{(Narrow ? "_split" : "")}.png");
    }

    private static void Check(string what, bool ok, object got = null) => GD.Print($"[v11] {(ok ? "PASS" : "FAIL")} {what}{(ok || got == null ? "" : " -> " + got)}");

    private static T Find<T>(Node n) where T : class
    {
        foreach (Node c in n.GetChildren())
            if (c is T t) return t;
            else if (Find<T>(c) is { } found) return found;
        return null;
    }

    private async Task Press(Key key, bool ctrl = false, bool shift = false, long unicode = 0)
    {
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, CtrlPressed = ctrl, ShiftPressed = shift, Unicode = down ? unicode : 0, Pressed = down });
        await Frames(2);
    }

    /// <summary>Types with key events ('\n' = Enter, '\t' = Tab).</summary>
    private async Task Type(string text)
    {
        foreach (char c in text)
        {
            Key key = c == '\n' ? Key.Enter : c == '\t' ? Key.Tab : Key.None;
            Input.ParseInputEvent(new InputEventKey { Keycode = key, Unicode = key == Key.None ? c : 0, Pressed = true });
            if (key != Key.None) await Frames(1);
        }
        await Frames(2);
    }

    private Vector2 ToWindow(Vector2 p) => p * _host.GetWindow().Size / _host.GetViewport().GetVisibleRect().Size;

    private void Move(Vector2 p)
    {
        Vector2 w = ToWindow(p);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w, ButtonMask = _held ? MouseButtonMask.Left : 0 });
    }
    private bool _held;

    private void Button(Vector2 p, bool down, bool twice = false)
    {
        Vector2 w = ToWindow(p);
        _held = down;
        Input.ParseInputEvent(new InputEventMouseButton { Position = w, GlobalPosition = w, ButtonIndex = MouseButton.Left, Pressed = down, DoubleClick = twice });
    }

    private async Task Click(Vector2 p, bool twice = false)
    {
        Move(p);
        await Frames(2);
        Button(p, true, twice);
        Button(p, false);
        await Frames(3);
    }

    private async Task Drag(Vector2 a, Vector2 b, int steps = 12)
    {
        Move(a);
        await Frames(1);
        Button(a, true);
        for (int i = 1; i <= steps; i++) { Move(a.Lerp(b, i / (float)steps)); await Frames(1); }
        Button(b, false);
        await Frames(3);
    }

    /// <summary>Screen point of a point of an open page.</summary>
    private Vector2 OnPage(int page, Vector2 p)
        => _host.GetViewport().GetCamera3D().UnprojectPosition(_main.GetNode<Logbook.Book.BookRig>("Room/Logbook").PageToWorld(PageGeometry.IsLeftPage(page), p));

    private async Task OpenLog()
    {
        _main.GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Wait(3.2);
    }

    private async Task Menu(int i, string shot)
    {
        Bar.OpenMenu(i);
        await Shot(shot, 0.9);
        Bar.CloseMenus();
    }

    // ------------------------------------------------------------ typos, pictures, stickers, sealing

    private async Task Help()
    {
        // stickers of two logbooks of version 1.0 (each had its own folder)
        string old = Path.Combine(NotebookStore.Root, "stickers");
        Directory.CreateDirectory(old);
        Image red = Image.CreateEmpty(90, 60, false, Image.Format.Rgba8);
        red.Fill(new Color("A93A38"));
        red.SavePng(Path.Combine(old, "my_logo_abc123.png"));
        if (Directory.Exists(StickerLibrary.Dir)) Directory.Delete(StickerLibrary.Dir, true);      // as it is before 1.1 starts for the first time
        await OpenLog();
        TextEditor t = S.Text;
        int page = S.Current.FirstPage;
        await Type("Motor test\nTeh moter was mesured with the ENB pin and main.py on teh breadboard.\nThis sentence is right, isn't it?\n");
        await Wait(1.5);
        string line = S.Current.Paragraphs[1].PlainText;
        string[] found = Typos.In(line).Select(x => line[x.Start..x.End]).ToArray();
        Check("typos found", found.SequenceEqual(new[] { "Teh", "moter", "mesured", "teh" }), string.Join(",", found));
        Check("right words are left alone", !Typos.In(S.Current.Paragraphs[2].PlainText).Any());
        await Shot("typos_marked");

        var strip = Find<TypoStrip>(Log);
        LaidLine l = t.Lines.First(x => x.Para == 1);
        Vector2 Word(string w) { int i = line.IndexOf(w, StringComparison.Ordinal) + 1; return OnPage(page, new Vector2(l.CaretX(i) + 2, l.Baseline - 5)); }
        await Click(Word("moter"));
        Check("a click on a typo opens the small strip", strip.Visible && strip.GetChildren().OfType<Button>().Any(b => b.Text == "motor"), string.Join(",", strip.GetChildren().OfType<Button>().Select(b => b.Text)));
        Vector2 window = _host.GetViewport().GetVisibleRect().Size;
        Check("the strip is small", strip.Size.Y < window.Y * 0.05f && strip.Size.X < window.X * 0.45f && new Rect2(Vector2.Zero, window).Encloses(strip.GetGlobalRect()), strip.GetGlobalRect());
        await Shot("typo_strip");
        Button motor = strip.GetChildren().OfType<Button>().First(b => b.Text == "motor");
        await Click(motor.GetGlobalRect().GetCenter());
        line = S.Current.Paragraphs[1].PlainText;
        Check("the word is corrected", line.StartsWith("Teh motor was") && !strip.Visible, line);
        S.Checkpoint();
        await Press(Key.Z, ctrl: true);
        Check("undo brings it back", S.Current.Paragraphs[1].PlainText.Contains("moter"), S.Current.Paragraphs[1].PlainText);
        await Press(Key.Y, ctrl: true);
        line = S.Current.Paragraphs[1].PlainText;
        l = t.Lines.First(x => x.Para == 1);
        await Click(Word("mesured"));
        Button plus = strip.GetChildren().OfType<Button>().Last();
        await Click(plus.GetGlobalRect().GetCenter());
        Check("+ adds the word to my dictionary", !Typos.In(line).Any(x => line[x.Start..x.End] == "mesured") && File.ReadAllText(Path.Combine(OS.GetUserDataDir(), "my_words.txt")).Contains("mesured"));
        t.PlaceAt(page, PageGeometry.Size, false);
        await Type("wrld");
        await Wait(0.5);
        await Shot("typo_not_while_typing");
        await Type(" and\n");

        // tooltips
        int tip = _host.GetWindow().Theme.GetFontSize("font_size", "TooltipLabel");
        float px = tip * _host.GetWindow().Size.X / window.X;
        Check("tooltips can be read", px >= 15, $"{px:0.0} px");

        // a big picture
        Image photo = Image.CreateEmpty(1600, 1000, false, Image.Format.Rgb8);
        for (int x = 0; x < 1600; x++) for (int y = 0; y < 1000; y++) photo.SetPixel(x, y, new Color(x / 1600f, y / 1000f, 0.6f));
        string file = Path.Combine(OS.GetUserDataDir(), "photo.png");
        photo.SavePng(file);
        Log.InsertPicture(file);
        var picture = S.Current.Items.OfType<ImageItem>().First();
        var view = Find<PictureView>(Log);
        S.Items.Select(null);
        await Click(OnPage(page, picture.Rect.GetCenter()), twice: true);
        Check("double click opens the picture", view.Visible);
        await Shot("picture_big");
        await Press(Key.Escape);
        Check("Esc closes the picture, not the logbook", !view.Visible && Log.HelpReady);
        await Click(OnPage(page, picture.Rect.GetCenter()), twice: true);
        await Click(new Vector2(6, window.Y / 2));
        Check("a click beside it closes it", !view.Visible);

        // stickers
        string[] shown = Customize.Stickers.InTab(0).ToArray();
        Check("the stickers of the old logbook are in the one library", shown.Contains("my/my_logo_abc123.png"), string.Join(",", shown));
        Log.AddSticker(file);
        Check("a sticker added here is also in Customize", Customize.Stickers.InTab(0).Count == 2);
        int stickers = 0;
        foreach (string id in new[] { "heart", "resistor", "label", Customize.Stickers.InTab(0)[1] })
        {
            Bar.UseSticker(id);
            await Click(OnPage(page, new Vector2(140 + 130 * stickers++, 860)));
        }
        Check("stickers of every tab on the page", S.Current.Items.OfType<StickerItem>().Count() == 4, S.Current.Items.OfType<StickerItem>().Count());
        S.Items.Current = Tool.Text;
        S.Items.Select(null);
        Bar.OpenMenu(5);
        await Shot("menu_stickers", 0.9);
        Bar.CloseMenus();

        // sealing
        var ask = Find<ConfirmCard>(Log);
        typeof(LogbookScreen).GetMethod("AskToSeal", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Log, null);
        Check("the seal question is a card", ask.Visible);
        await Shot("seal_card");
        await Press(Key.Escape);
        Check("Esc: not yet", !ask.Visible && !S.Current.Sealed && Log.HelpReady);
        Entry e = S.Current;
        typeof(LogbookScreen).GetMethod("AskToSeal", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Log, null);
        ask.Confirm();
        await Wait(5);
        Check("sealed", e.Sealed);
        await Click(OnPage(page, picture.Rect.GetCenter()), twice: true);
        Check("the picture of a sealed entry opens too", view.Visible);
        await Press(Key.Escape);
        for (int i = 0; i < 40 && !File.Exists(Path.Combine(NotebookStore.Root, "export", "entry-001", "entry.pdf")); i++) await Wait(0.5);
        await Shot("status_line", 1);
        string pdf = Path.Combine(NotebookStore.Root, "export", "entry-001", "entry.pdf");
        Check("PDF with stickers and picture", File.Exists(pdf));
        if (File.Exists(pdf)) File.Copy(pdf, $"{_out}/help.pdf", true);
    }

    /// <summary>Small achievements: blue threads, written with the tag, and the beads once the logbook is finished.</summary>
    private async Task Board()
    {
        Library lib = Library.Instance;
        void Pin(string name, int pages, int month)
        {
            ShelfBook b = lib.NewBook(name, "");
            b.Locked = true;
            b.PinnedOn = new DateTime(DateTime.Now.Year, 1, 1).AddHours(month);
            new Achievements.Achievement { Title = name, Pages = pages, Entries = pages / 3, PinnedOn = b.PinnedOn.Value }.Save(b.Id);
        }
        var board = _main.GetNode<Achievements.BoardScreen>("Board");
        var tag = board.Overlay.Tag;
        string first = lib.CurrentId;

        async Task Write(string text)
        {
            var pad = Find<Achievements.NotePad>(board.Overlay);
            Move(pad.GetGlobalTransformWithCanvas() * (pad.Size / 2));
            await Shot("board_pad", 0.3);
            await Click(pad.GetGlobalTransformWithCanvas() * (pad.Size / 2));
            await Shot("board_fly", 0.03);
            Check("the note comes off the pad", tag.IsNew && pad.Taken);
            await Shot("board_new", 0.5);
            foreach (char c in text) Input.ParseInputEvent(new InputEventKey { Unicode = c, Pressed = true });
            await Frames(3);
            tag.Confirm();
            await Frames(3);
            Check("the next note is ready", !pad.Taken);
        }
        _main.TurnTo(Main.Spot.Board);
        await Wait(1.6);
        _main.GetNode("Menu/Achievements").EmitSignal("Pressed", "achievements");
        await Wait(1.8);
        await Shot("board_empty");
        await Write("Motor driver works");
        Check("the first note is on an empty board", board.Canvas.Blue.Notes.Count == 1 && Achievements.SmallWins.Of(first).Count == 1);
        await Shot("board_first");

        foreach (var (n, p) in new[] { ("Line follower", 120), ("Desk lamp", 30), ("Weather station", 80), ("Robot arm", 160) }) Pin(n, p, p);
        ShelfBook second = lib.NewBook("ENGR 290 Design Project", "");
        foreach (string t in new[] { "First clean power-up", "Enclosure printed", "Passed the midterm review with the whole team" }) Achievements.SmallWins.Add(second.Id, t);
        Achievements.SmallWins.Add(first, "Got series at last");
        board.Refresh();
        await Shot("board_some");
        bool Fits() => board.Canvas.Blue.Notes.All(n => new Rect2(Vector2.Zero, Achievements.BoardCanvas.Px).Encloses(n.Rect) && board.Canvas.Blue.Notes.All(o => o == n || !o.Rect.Intersects(n.Rect))
            && Enumerable.Range(0, board.Canvas.Items.Count).All(i => !board.Canvas.PairRect(i).Intersects(n.Rect)));
        Check("the notes do not cover anything", Fits() && board.Canvas.Blue.Notes.Count == 5, board.Canvas.Blue.Notes.Count);

        // change a note with the mouse
        var note = board.Canvas.Blue.Notes.First(n => n.Win.Text == "Enclosure printed");
        Vector2 at = board.Camera.UnprojectPosition(board.BoardToWorld(note.Rect.GetCenter()));
        for (int i = 0; i < 10 && board.Canvas.HoverNote == null; i++) { Move(at); await Wait(0.1); }
        await Shot("board_hover", 0.2);
        await Click(at);
        Check("a click on a note opens it", board.Overlay.Writing);
        await Shot("board_tag");
        await Press(Key.Escape);
        Check("Esc closes the tag, not the board", !board.Overlay.Writing && board.IsOpen);
        Achievements.SmallWins.Change(second.Id, note.Win, null, second.Id);
        board.Refresh();
        Check("a note can be taken off", board.Canvas.Blue.Notes.Count == 4 && Achievements.SmallWins.Of(second.Id).Count == 2);

        // a lot of everything
        for (int i = 0; i < 5; i++) Pin($"Project {i + 5}", 40 + i * 25, 200 + i);
        for (int b = 0; b < 4; b++)
        {
            ShelfBook book = lib.NewBook($"Course number {b + 1}", "");
            for (int i = 0; i < 12; i++) Achievements.SmallWins.Add(book.Id, $"Small step number {i + 1}");
        }
        ulong t0 = Time.GetTicksMsec();
        board.Refresh();
        ulong took = Time.GetTicksMsec() - t0;
        Check("9 projects and 52 notes: everything fits", Fits() && board.Canvas.Blue.Threads.Count == 6, $"{board.Canvas.Blue.Threads.Count} threads, {board.Canvas.Blue.Notes.Count} notes");
        Check("and it is fast", took < 400, took + " ms");
        GD.Print($"[v11] the full board took {took} ms, {board.Canvas.Blue.Notes.Count} notes at {board.Canvas.Blue.Scale}");
        await Shot("board_full");

        // finished: its notes become beads
        second.Locked = true;
        second.PinnedOn = DateTime.Now;
        new Achievements.Achievement { Title = "Design project", Pages = 90, Entries = 20 }.Save(second.Id);
        foreach (ShelfBook b in lib.Books.Where(b => b.Name.StartsWith("Course") || b.Name.StartsWith("Project")).ToList()) lib.Books.Remove(b);
        board.Refresh();
        int last = board.Canvas.Items.FindIndex(a => a.Book == second);
        board.Canvas.PlayLanding(last);
        await Wait(2);
        Check("its blue thread is gone", board.Canvas.Blue.Notes.All(n => n.Book != second));
        at = board.Camera.UnprojectPosition(board.BoardToWorld(board.Canvas.PinOf(last) + new Vector2(0, 60)));
        for (int i = 0; i < 10 && board.Canvas.Hover < 0; i++) { Move(at); await Wait(0.1); }
        await Shot("board_merged", 0.2);
        board.ShowYear(DateTime.Now.Year);
    }

    /// <summary>Loria says the right line at the right moment.</summary>
    private async Task LoriaMoments()
    {
        await OpenLog();
        var guide = _main.Loria;
        guide.Memory.Visited = true;
        guide.Memory.Seen.Add("logbook");
        guide.SpeaksFirst = true;
        await Wait(0.3);
        async Task Says(string moment, Func<Task> act)
        {
            guide.Bubble.Close();
            guide.Calm();
            await act();
            await Wait(0.3);
            string want = string.Concat(LoriaLine(moment));
            Check($"Loria: {moment}", guide.Bubble.Open && guide.Bubble.Text == want, guide.Bubble.Open ? guide.Bubble.Text : "nothing");
        }
        await Says("problem", () => Type("The problem "));
        await Shot("loria");
        await Says("solution", () => Type("has a solution."));
        await Says("bug", () => Type(" One bug\n"));
        await Says("help", () => Type("I am stuck "));
        await Says("font", async () => { Bar.OpenMenu(1); await Frames(2); });
        await Says("git", async () => { Bar.CloseMenus(); Bar.OpenMenu(8); await Frames(2); });
        Bar.CloseMenus();
        guide.Bubble.Close();
        guide.Calm();
        await Type("bug ");
        Check("the same line is not repeated", !guide.Bubble.Open);
        guide.Bubble.Close();
        await Type("debugging helpful ");
        Check("parts of other words do not count", !guide.Bubble.Open);
        S.Notebook.Entries[0].Created = DateTime.Now.AddDays(-20);
        await Says("one page", () => { _ = Log.SealAndExport(); return Frames(2); });
        await Wait(4);
        await Type("new\n");
        guide.Bubble.Close();
    }

    private static string[] LoriaLine(string moment) => Loria.LoriaScript.Writing[Loria.LoriaScript.Moments[moment]].Select(p => p.Item2).ToArray();

    private async Task SyncOnce()
    {
        for (int i = 0; i < 100 && SyncFolder.Working; i++) await Wait(0.05);
        _main.Settings.AskSync();
        await Frames(2);
        for (int i = 0; i < 200 && SyncFolder.Working; i++) await Wait(0.05);
        await Frames(2);
    }

    /// <summary>Two computers and one folder: every case, with the other computer played by SyncFolder.OtherComputer.</summary>
    private async Task SyncAll()
    {
        Library lib = Library.Instance;
        string cloud = Path.Combine(OS.GetUserDataDir(), "cloud");
        Directory.CreateDirectory(cloud);
        string PageOf(ShelfBook b) => File.ReadAllText(Logbook.Export.EntryFiles.NotebookOf(b.Id));
        string What(string name) => SyncFolder.Rows.Find(r => r.Name == name).What ?? "nothing";

        ShelfBook one = lib.Current;
        string png = Path.Combine(Library.FolderOf(one.Id), "images", "a.png");
        Directory.CreateDirectory(Path.GetDirectoryName(png)!);
        File.WriteAllBytes(png, new byte[] { 1, 2, 3 });
        S.Text.Insert("alpha");
        _main.GetNode("Menu/Settings").EmitSignal("Pressed", "settings");
        for (int i = 0; i < 60 && !_main.Settings.LoggedIn; i++) await Wait(0.1);
        _main.Settings.GoTo(MyEngineeringLogbook.Settings.SettingsScreen.Page.Sync);
        await Shot("sync_off");
        SyncFolder.Use(cloud);
        await SyncOnce();
        Check("the first sync sends the logbook", What(one.Name) == "sent" && !SyncFolder.Problem, SyncFolder.Text);
        string[] all = Directory.GetFiles(cloud, "*", SearchOption.AllDirectories);
        Check("no keys, settings or PDFs in the folder", all.Length > 1 && !all.Any(f => f.Contains("github") || f.Contains("token") || f.EndsWith("settings.json") || f.EndsWith("preferences.json") || f.Contains("export")));
        await SyncOnce();
        Check("nothing to do the second time", What(one.Name) == "up to date", What(one.Name));

        SyncFolder.OtherComputer(one.SyncId, "notebook.json", s => s.Replace("alpha", "beta"), "Renamed there");
        await SyncOnce();
        Check("a change there comes here", PageOf(one).Contains("beta") && one.Name == "Renamed there", SyncFolder.Text + What(one.Name));
        _main.Settings.AskSync();                          // saves the open pages: they must be the new ones
        Check("the open pages are the new ones", PageOf(one).Contains("beta"));
        Check("the one from before is kept", File.ReadAllText(Path.Combine(OS.GetUserDataDir(), "sync_before", one.Id, "notebook.json")).Contains("alpha"));
        Check("pictures came too", File.Exists(png));
        await SyncOnce();
        Check("and then it is quiet", What(one.Name) == "up to date", What(one.Name));

        // both change
        SyncFolder.OtherComputer(one.SyncId, "notebook.json", s => s.Replace("beta", "gamma"));
        S.Text.Insert("mine ");
        int books = lib.Books.Count;
        await SyncOnce();
        ShelfBook mine = lib.Books[^1];
        Check("both changed: two logbooks", lib.Books.Count == books + 1 && mine.Name.Contains("(from "), lib.Books.Count);
        Check("the shared one has their text", PageOf(one).Contains("gamma") && !PageOf(one).Contains("mine "));
        Check("the other one has mine", PageOf(mine).Contains("mine ") && PageOf(mine).Contains("beta"));
        await Shot("sync_both");
        await SyncOnce();
        Check("my version is sent as a new logbook", What(mine.Name) == "sent" && Directory.Exists(Path.Combine(cloud, "My Engineering Logbook", mine.SyncId)), What(mine.Name));

        // half a download
        string files = Path.Combine(cloud, "My Engineering Logbook", one.SyncId, "files");
        var had = Directory.GetFiles(files).ToHashSet();
        SyncFolder.OtherComputer(one.SyncId, "notebook.json", s => s.Replace("gamma", "delta"));
        string newest = Directory.GetFiles(files).First(f => !had.Contains(f));
        byte[] whole = File.ReadAllBytes(newest);
        File.WriteAllBytes(newest, whole[..(whole.Length / 2)]);
        await SyncOnce();
        Check("half a file waits", PageOf(one).Contains("gamma") && What(one.Name).StartsWith("still arriving"), What(one.Name));
        string card = Path.Combine(cloud, "My Engineering Logbook", one.SyncId, "book.json"), tag = File.ReadAllText(card);
        File.WriteAllText(card, tag[..50]);
        await SyncOnce();
        Check("half a tag waits", PageOf(one).Contains("gamma") && What(one.Name) == "still arriving", What(one.Name));
        File.WriteAllText(card, tag);
        File.WriteAllBytes(newest, whole);
        await SyncOnce();
        Check("then it arrives", PageOf(one).Contains("delta"), What(one.Name));

        // a tag that points outside its folder
        string bad = tag.Replace("\"notebook.json\"", "\"../../evil.json\"");
        File.WriteAllText(card, System.Text.RegularExpressions.Regex.Replace(bad, "\"Hash\": \"[0-9a-f]+\"", "\"Hash\": \"" + new string('0', 64) + "\""));
        await SyncOnce();
        Check("a file cannot leave its folder", !File.Exists(Path.Combine(OS.GetUserDataDir(), "evil.json")) && PageOf(one).Contains("delta") && What(one.Name).StartsWith("still"), What(one.Name));
        File.WriteAllText(card, tag);
        await SyncOnce();

        // two computers sent at the same time and the folder kept the other one
        string before = File.ReadAllText(card);
        string[] blobs = Directory.GetFiles(files);
        var copies = blobs.Select(File.ReadAllBytes).ToArray();
        S.Text.Insert("first ");
        await SyncOnce();
        Check("sent", What(one.Name) == "sent", What(one.Name));
        File.WriteAllText(card, before);
        for (int i = 0; i < blobs.Length; i++) File.WriteAllBytes(blobs[i], copies[i]);
        SyncFolder.OtherComputer(one.SyncId, "notebook.json", s => s.Replace("delta", "epsilon"));
        books = lib.Books.Count;
        await SyncOnce();
        Check("sent at the same time: nothing is lost", lib.Books.Count == books + 1 && PageOf(lib.Books[^1]).Contains("first ") && PageOf(one).Contains("epsilon"), What(one.Name));

        // deleted here
        lib.Books.Remove(mine);
        lib.Save();
        await SyncOnce();
        Check("deleted here: it stays there, and does not come back alone", !lib.Books.Exists(b => b.SyncId == mine.SyncId) && SyncFolder.Gone == 1, SyncFolder.Gone);
        await Shot("sync_on");
        SyncFolder.BringBack();
        await SyncOnce();
        ShelfBook back = lib.Books.Find(b => b.SyncId == mine.SyncId);
        Check("it can be brought back", back != null && PageOf(back).Contains("mine "));

        Directory.Move(cloud, cloud + "_off");
        await SyncOnce();
        Check("without the folder: it says so, and does not make one", SyncFolder.Problem && !Directory.Exists(cloud), SyncFolder.Text);
        await Shot("sync_problem");
        Directory.Move(cloud + "_off", cloud);

        // closing the app sends the last words
        S.Text.Insert("bye ");
        Logbook.Model.NotebookStore.Save(S.Notebook);
        SyncFolder.SendBeforeClosing();
        Check("closing sends the last words", Directory.GetFiles(files).Any(f => File.ReadAllText(f).Contains("bye ")));
        await SyncOnce();
        Check("everything is the same at the end", SyncFolder.Rows.All(r => r.What == "up to date") && !SyncFolder.Problem, string.Join(", ", SyncFolder.Rows));
    }

    /// <summary>A pretend Discord: every line that it gets. Never the real one, friends would see the tests.</summary>
    private async Task DiscordFriends()
    {
        string pipe = $"logbook-test-{System.Environment.ProcessId}-";
        (Discord.DiscordStatus.PipeName, Discord.DiscordStatus.Between) = (pipe, 300);
        var got = new System.Collections.Concurrent.ConcurrentQueue<string>();
        bool open = false;
        string no = null;

        async Task Pretend(System.Threading.CancellationToken stop)
        {
            await using var server = new System.IO.Pipes.NamedPipeServerStream(pipe + "1", System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous, 65536, 65536);
            try
            {
                while (true)
                {
                    await server.WaitForConnectionAsync(stop);
                    open = true;
                    try
                    {
                        byte[] head = new byte[8];
                        while (true)
                        {
                            await server.ReadExactlyAsync(head, stop);
                            byte[] body = new byte[BitConverter.ToInt32(head, 4)];
                            await server.ReadExactlyAsync(body, stop);
                            int kind = BitConverter.ToInt32(head, 0);
                            got.Enqueue($"{kind} {System.Text.Encoding.UTF8.GetString(body)}");
                            if (kind == 4) continue;
                            if (kind == 1) await Put(3, "{\"ping\":1}");
                            await Put(no != null ? 2 : 1, no != null ? "{\"code\":4000,\"message\":\"" + no + "\"}" : kind == 0 ? "{\"cmd\":\"DISPATCH\",\"evt\":\"READY\",\"data\":{}}" : "{\"cmd\":\"SET_ACTIVITY\",\"evt\":null,\"data\":{}}");
                        }
                    }
                    catch (Exception e) when (e is EndOfStreamException or IOException) { open = false; server.Disconnect(); }
                }
            }
            catch (OperationCanceledException) { open = false; }

            async Task Put(int kind, string json)
            {
                byte[] text = System.Text.Encoding.UTF8.GetBytes(json);
                await server.WriteAsync(BitConverter.GetBytes(kind).Concat(BitConverter.GetBytes(text.Length)).Concat(text).ToArray(), stop);
            }
        }
        string Last() => System.Text.RegularExpressions.Regex.Unescape(got.LastOrDefault(g => g.StartsWith("1 ")) ?? "nothing");
        async Task Until(Func<bool> ok) { for (int i = 0; i < 80 && !ok(); i++) await Wait(0.1); }
        async Task Sees(string what, Func<string, bool> ok) { await Until(() => ok(Last())); Check("friends see: " + what, ok(Last()), Last()); }

        var discord = _main.GetNode<Discord.DiscordStatus>("Discord");
        var D = MyEngineeringLogbook.Settings.Prefs.Now.Discord;
        var stop = new System.Threading.CancellationTokenSource();
        Task pretend = Task.Run(() => Pretend(stop.Token));
        await Wait(1.5);
        Check("off in a new installation: nothing is sent", !D.On && !D.ShowName && got.IsEmpty && !open);

        _main.GetNode("Menu/Settings").EmitSignal("Pressed", "settings");
        for (int i = 0; i < 60 && !_main.Settings.LoggedIn; i++) await Wait(0.1);
        _main.Settings.GoTo(MyEngineeringLogbook.Settings.SettingsScreen.Page.Discord);
        await Shot("discord_off");
        D.On = true;
        MyEngineeringLogbook.Settings.Prefs.Save();
        await Sees("wasting time", s => s.Contains("\"details\":\"Just wasting time\"") && s.Contains("\"start\":"));
        Check("the hello has the id", got.First().StartsWith("0 ") && got.First().Contains("\"client_id\":\"1588614131676619035\"") && got.First().Contains("\"v\":1"), got.First());
        await Until(() => discord.Text.StartsWith("Connected") && got.Any(g => g.StartsWith("4 ")));
        Check("connected, and a ping gets its pong", discord.Text.StartsWith("Connected") && got.Any(g => g.StartsWith("4 ")), discord.Text);
        int count = got.Count(g => g.StartsWith("1 "));
        await Wait(2);
        Check("the same is not sent again", got.Count(g => g.StartsWith("1 ")) == count);
        D.ShowName = true;
        MyEngineeringLogbook.Settings.Prefs.Save();
        _main.Settings.GoTo(MyEngineeringLogbook.Settings.SettingsScreen.Page.Discord);
        await Shot("discord_on");
        D.ShowName = false;
        MyEngineeringLogbook.Settings.Prefs.Save();
        _main.Settings.Close();
        for (int i = 0; i < 40 && !_main.Idle; i++) await Wait(0.1);

        Library.Instance.Current.Name = "Top secret · é";
        await OpenLog();
        await Type("private words ");
        await Sees("logging, without the name", s => s.Contains("Logging an entry") && !s.Contains("secret"));
        D.ShowName = true;
        MyEngineeringLogbook.Settings.Prefs.Save();
        await Sees("the name and the tag", s => s.Contains("\"state\":\"Top secret · é · Tag No. 001\""));
        Check("never what you write", !got.Any(g => g.Contains("private")));
        Discord.DiscordStatus.IdleAfter = 2;
        await Sees("wasting time when nothing is touched", s => s.Contains("Just wasting time") && !s.Contains("secret"));
        await Type("x");
        Discord.DiscordStatus.IdleAfter = 300;
        await Sees("logging again", s => s.Contains("Logging an entry"));
        Log.Close();
        for (int i = 0; i < 40 && !_main.Idle; i++) await Wait(0.1);
        _main.GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        await Sees("customizing", s => s.Contains("Customizing a logbook"));

        // Discord is closed and opened again
        stop.Cancel();
        await pretend;
        D.ShowName = false;
        MyEngineeringLogbook.Settings.Prefs.Save();
        await Until(() => !discord.Text.StartsWith("Connected"));
        Check("Discord closed: it says so and the app goes on", discord.Text.Contains("closed") || discord.Text.Contains("not open"), discord.Text);
        got.Clear();
        stop = new System.Threading.CancellationTokenSource();
        pretend = Task.Run(() => Pretend(stop.Token));
        await Sees("everything again when it opens", s => s.Contains("Customizing a logbook") && !s.Contains("secret"));
        D.On = false;
        MyEngineeringLogbook.Settings.Prefs.Save();
        await Until(() => !open);
        Check("turned off: the status goes away", !open && discord.Text == "");
        no = "Invalid Client ID";
        D.On = true;
        MyEngineeringLogbook.Settings.Prefs.Save();
        await Until(() => discord.Text.Contains("Invalid"));
        Check("a no of Discord is shown", discord.Text == "Discord said no: Invalid Client ID", discord.Text);
        D.On = false;
        MyEngineeringLogbook.Settings.Prefs.Save();
        stop.Cancel();
        await pretend;
    }

    /// <summary>One of two real computers: run it in turns with two user folders and the same LOGBOOK_CLOUD.</summary>
    private async Task Pair()
    {
        string me = OS.GetEnvironment("LOGBOOK_ME");
        SyncFolder.Use(OS.GetEnvironment("LOGBOOK_CLOUD"));
        await SyncOnce();
        S.Text.Insert($"written by {me} ");
        await SyncOnce();
        foreach (ShelfBook b in Library.Instance.Books)
            GD.Print($"[pair] {me}: {b.Name} {b.SyncId[..6]} words: {string.Join(" / ", File.ReadAllText(Logbook.Export.EntryFiles.NotebookOf(b.Id)).Split('"').Where(s => s.Contains("written by")))}");
        GD.Print($"[pair] {me}: {SyncFolder.Text} {string.Join(", ", SyncFolder.Rows)}");
    }

    /// <summary>The plant, the stack of frequent logbooks and the name over the Log button.</summary>
    private async Task Desk()
    {
        // the days of the plant
        var p = new Room.PlantDays();
        var day = new DateTime(2027, 1, 4);
        bool first = p.Visit(day), again = p.Visit(day);
        Check("one day is counted once", first && !again && p.Size == 1, p.Size);
        for (int i = 1; i < 60; i++) p.Visit(day.AddDays(i));
        Check("60 days: size 60", p.Size == 60, p.Size);
        p.Visit(day.AddDays(63));
        Check("a weekend away costs nothing", p.Size == 61, p.Size);
        p.Visit(day.AddDays(74));
        Check("10 days away: 7 smaller", p.Size == 55, p.Size);
        p.Visit(day.AddDays(900));
        Check("years away: it is half as big, not dead", p.Size is > 27 and < 30, p.Size);
        for (int i = 1; i < 9; i++) p.Visit(day.AddDays(900 + i * 400));
        Check("it never dies", p.Size >= 7, p.Size);
        Check("today is counted in the file", File.Exists(Path.Combine(OS.GetUserDataDir(), "plant.json")));

        // logbooks for the stack
        Library lib = Library.Instance;
        string[] colors = { "#2F7690", "#A93A38", "#E2B65A", "#897D92" };
        string[] names = { "ELEC 342 Digital Systems", "Robot arm", "ENGR 290 Design Project, second semester", "Desk lamp PCB" };
        for (int i = 0; i < 4; i++)
        {
            ShelfBook b = lib.NewBook(names[i], "");
            File.WriteAllText(Path.Combine(Library.FolderOf(b.Id), "look.json"), $"{{\"FrontColor\":\"{colors[i]}\",\"BackColor\":\"{colors[i]}\",\"WidthCm\":{(i == 1 ? "10.5" : "15")},\"HeightCm\":{(i == 1 ? "14.8" : "21")}}}");
            b.Frequent = i != 3;
        }
        var stack = Find<DeskStack>(_main);
        _main.TurnTo(Main.Spot.Desk);
        await Wait(1.6);
        var cam = _host.GetViewport().GetCamera3D();
        var plant = Find<Room.WindowPlant>(_main);
        foreach (int days in new[] { 1, 7, 30, 90, 180 })
        {
            plant.Grow(days);
            await Shot($"desk_{days:000}", 0.3);
            GD.Print($"[v11] plant: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draw calls, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} triangles, {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.00} ms of scripts");
        }
        // nothing of the plant may be in front of a paper button
        float nearest = plant.FindChildren("*", "GeometryInstance3D", true, false).Cast<GeometryInstance3D>().Max(g => g.GetAabb().End.Z);
        Check("the plant stays behind the paper buttons", nearest < -1.4f, nearest);
        Check("3 logbooks in the stack", stack.Pile.GetChildCount() == 3, stack.Pile.GetChildCount());
        bool Sorted() => DeskStack.Books.Select(x => x.Look.WidthCm * x.Look.HeightCm).ToArray() is var sizes && sizes.SequenceEqual(sizes.OrderByDescending(a => a))
            && stack.Pile.GetChildren().Select(n => n.Name.ToString()).SequenceEqual(DeskStack.Books.Select(x => $"Book{x.Book.Id}"));
        ShelfBook top = DeskStack.Books.Last().Book;
        Check("the biggest at the bottom, the smallest on top", Sorted() && top.Name == "Robot arm", top.Name);
        string before = lib.CurrentId;
        // the real mouse is outside of this window, so Windows ends every hover at once: say it directly
        Find<Area3D>(stack.Pile.GetChild(0)).EmitSignal(CollisionObject3D.SignalName.MouseEntered);
        await Shot("desk_hover_low", 0.3);
        Find<Area3D>(stack.Pile.GetChild(1)).EmitSignal(CollisionObject3D.SignalName.MouseEntered);
        await Shot("desk_hover_long", 0.3);
        Find<Area3D>(stack.Pile.GetChild(0)).EmitSignal(CollisionObject3D.SignalName.MouseEntered);
        Check("the whole name is on the tag", stack.Hovered == DeskStack.Books.First().Book && Find<NameTag>(stack).Visible, stack.Hovered?.Name);
        Find<Area3D>(stack.Pile.GetChild(0)).EmitSignal(CollisionObject3D.SignalName.MouseExited);
        Check("and it goes away with the mouse", stack.Hovered == null && !Find<NameTag>(stack).Visible);
        Vector2 at = cam.UnprojectPosition(((Node3D)stack.Pile.GetChild(2)).GlobalPosition);
        Move(at);
        await Shot("desk_hover", 0.5);
        await Click(at);
        await Wait(0.5);
        Check("a click changes the logbook of the desk", lib.CurrentId == top.Id, lib.CurrentId);
        Check("the other one was not frequent: 2 left in the stack", stack.Pile.GetChildCount() == 2 && Sorted(), stack.Pile.GetChildCount());
        await Shot("desk_changed");
        await OpenLog();
        Check("the Log opens the new one", PageCanvas.BookTag.Item1 == top.Name && !stack.Visible, PageCanvas.BookTag.Item1);
        Log.Close();
        for (int i = 0; i < 20 && !_main.Idle; i++) await Wait(0.25);
        Check("the stack is back", stack.Visible);

        // the tag on the shelf
        _main.TurnTo(Main.Spot.Shelf);
        await Wait(1.6);
        var shelf = _main.GetNode<BookshelfScreen>("Bookshelf");
        _main.GetNode("Menu/Bookshelf").EmitSignal("Pressed", "bookshelf");
        await Wait(2);
        var spine = shelf.Spines.First(s => s.Book.Name == "Desk lamp PCB");
        shelf.Overlay.Pointer = shelf.SpineRect(spine).GetCenter();
        await Shot("shelf_tag");
        shelf.Overlay.Pointer = shelf.Overlay.FrequentCenter;
        await Click(shelf.Overlay.FrequentCenter);
        await Shot("shelf_tag_on", 0.3);
        Check("the tab tags it as frequent", spine.Book.Frequent);

        // a small logbook between two tall ones: its tag is over them, and keeps the mouse
        ShelfBook small = lib.Books.First(b => b.Name == "Robot arm");
        shelf.Overlay.Pointer = null;
        Move(new Vector2(5, 5));
        await Wait(0.2);
        shelf.Overlay.Pointer = shelf.SpineRect(shelf.Spines.First(s => s.Book == small)).GetCenter();
        await Wait(0.3);
        Vector2 from = shelf.Overlay.Pointer.Value, tab = shelf.Overlay.FrequentCenter;
        for (int i = 1; i <= 12; i++) { shelf.Overlay.Pointer = from.Lerp(tab, i / 12f); await Frames(2); }
        bool was = small.Frequent;
        int others = lib.Books.Count(b => b != small && b.Frequent);
        await Shot("shelf_small");
        await Click(tab);
        Check("a tall neighbor does not take the mouse", small.Frequent != was && lib.Books.Count(b => b != small && b.Frequent) == others);
        await Click(tab);
        Check("and a second click is on the same logbook", small.Frequent == was && lib.Books.Count(b => b != small && b.Frequent) == others);
    }

    /// <summary>Uploads that fail and are done again (only against tools/fake_github.py).</summary>
    private async Task GitHub()
    {
        if (OS.GetEnvironment("LOGBOOK_GITHUB_API") == "") { Check("run with the pretend GitHub", false); return; }
        string server = Path.Combine(Path.GetDirectoryName(_out)!, "github"), down = Path.Combine(server, "down");
        string[] There() => Directory.GetFiles(server, "*.pdf", SearchOption.AllDirectories).Select(Path.GetFileName).ToArray();
        Library lib = Library.Instance;
        string first = lib.CurrentId;
        await OpenLog();
        string clipboard = DisplayServer.ClipboardGet();
        Find<GitPanel>(Bar).SignIn();
        for (int i = 0; i < 50 && !Logbook.Export.AppSettings.Load().GitHubReady; i++) await Wait(0.5);
        DisplayServer.ClipboardSet(clipboard);
        var settings = Logbook.Export.AppSettings.Load();
        Check("signed in, repository picked", settings.GitHubReady, settings.Repo);

        File.WriteAllText(down, "");                     // GitHub stops working
        await Type("First entry\n");
        await Log.SealAndExport();
        Entry one = S.Notebook.Entries[0];
        Check("upload failed: the entry waits", one.Uploaded == "" && There().Length == 0 && Logbook.Export.EntryFiles.Waiting().Count == 1, one.Uploaded);
        await Shot("status_failed", 0.2);
        await Log.UploadWaiting();
        Check("still down: it keeps waiting", one.Uploaded == "");
        File.Delete(down);
        Bar.OpenMenu(8);
        await Shot("menu_git", 1.2);
        Button upload = _main.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.StartsWith("Upload 1"));
        await Click(upload.GetGlobalTransformWithCanvas() * (upload.Size / 2));
        for (int i = 0; i < 30 && one.Uploaded == ""; i++) await Wait(0.2);
        Check("the button uploads it", one.Uploaded.EndsWith("_entry-001.pdf") && There().Length == 1, one.Uploaded + " " + string.Join(",", There()));
        Check("it is written in the file", NotebookStore.Load().Entries[0].Uploaded == one.Uploaded && Logbook.Export.EntryFiles.Waiting().Count == 0);

        // an entry of version 1.0: nobody wrote down that it is there
        File.Copy(Logbook.Export.EntryFiles.PdfOf(first, one), Path.Combine(Path.GetDirectoryName(Directory.GetFiles(server, "*.pdf", SearchOption.AllDirectories)[0])!, $"{one.Created:yyyy-MM-dd}_entry-001.pdf"));
        one.Uploaded = null;
        NotebookStore.Save(S.Notebook);
        await Log.UploadWaiting();
        Check("an old entry that is there is not uploaded twice", one.Uploaded?.EndsWith($"{one.Created:yyyy-MM-dd}_entry-001.pdf") == true && There().Length == 2, one.Uploaded);

        string folder = Path.Combine(OS.GetUserDataDir(), "my pdfs");
        Directory.CreateDirectory(folder);
        await Type("Second entry\n");
        await Log.SealAndExport();
        Check("an upload that works is written down", S.Notebook.Entries[1].Uploaded?.StartsWith("http") == true, S.Notebook.Entries[1].Uploaded);
        File.Delete(Logbook.Export.EntryFiles.PdfOf(first, one));
        await Log.SavePdfs(folder);
        string[] saved = Directory.GetFiles(folder, "*.pdf", SearchOption.AllDirectories);
        Check("PDFs saved in a folder (a missing one is made again)", saved.Length == 2 && saved.All(f => new FileInfo(f).Length > 9000), string.Join(",", saved));
        await Shot("status_saved", 0.2);
    }

    /// <summary>The rules of the paper: same distance and thickness at every zoom and window size.</summary>
    private async Task Grid()
    {
        PaperPattern.Kind = "graph";
        await OpenLog();
        Vector2 window = _host.GetViewport().GetVisibleRect().Size;
        foreach (CanvasLayer layer in _main.FindChildren("*", "CanvasLayer", true, false)) layer.Visible = false;     // only the page
        int bad = 0, seen = 0;
        string worst = "";
        for (int i = 0; i < 9; i++)
        {
            if (i > 0)
            {
                Input.ParseInputEvent(new InputEventMouseButton { Position = ToWindow(window / 2), GlobalPosition = ToWindow(window / 2), ButtonIndex = MouseButton.WheelUp, Pressed = true });
                await Wait(0.35);
            }
            await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Image img = _host.GetViewport().GetTexture().GetImage();
            foreach (bool down in new[] { true, false })
            {
                // from one blank place between two rules, over the page, looking for darker pixels
                Vector2 a = ToWindow(OnPage(S.Current.FirstPage, down ? new Vector2(339, 250) : new Vector2(150, 339)));
                Vector2 b = ToWindow(OnPage(S.Current.FirstPage, down ? new Vector2(339, 800) : new Vector2(600, 339)));
                int from = (int)Mathf.Clamp(down ? a.Y : a.X, 0, (down ? img.GetHeight() : img.GetWidth()) - 1), to = (int)Mathf.Clamp(down ? b.Y : b.X, 0, (down ? img.GetHeight() : img.GetWidth()) - 1);
                int across = (int)(down ? a.X : a.Y);
                if (across < 0 || across >= (down ? img.GetWidth() : img.GetHeight())) continue;
                var starts = new System.Collections.Generic.List<int>();
                var thick = new System.Collections.Generic.List<int>();
                bool on = false;
                for (int k = from; k <= to; k++)
                {
                    Color c = down ? img.GetPixel((int)a.X, k) : img.GetPixel(k, (int)a.Y);
                    bool dark = c.R < 0.93f;
                    if (dark && !on) { starts.Add(k); thick.Add(0); }
                    if (dark) thick[^1]++;
                    on = dark;
                }
                if (starts.Count < 3) continue;
                int[] gaps = starts.Zip(starts.Skip(1), (p, q) => q - p).ToArray();
                float unit = (down ? b.Y - a.Y : b.X - a.X) / (down ? 550 : 450) * PageGeometry.Rule;
                seen++;
                if (gaps.Any(g => Math.Abs(g - unit) > 2.01f) || thick.Skip(1).SkipLast(1).Distinct().Count() > 2) { bad++; worst = $"zoom step {i} {(down ? "rules" : "columns")}: gaps {string.Join(",", gaps.Distinct())} for {unit:0.0}, thick {string.Join(",", thick.Distinct())}"; }
            }
            if (i is 0 or 3) await Shot($"grid_{i}", 0.1);
        }
        Check($"grid even in {seen} looks", bad == 0 && seen >= 8, worst + $" ({bad} bad)");
    }

    // ------------------------------------------------------------ writing and drawing

    private async Task Write()
    {
        await OpenLog();
        TextEditor t = S.Text;
        int first = S.Current.FirstPage;
        Check("a new entry starts with the title", t.CaretParagraph.Kind == BlockKind.Title && t.TypingStyle.Face == FontFace.Abril, t.CaretParagraph.Kind);
        await Type("Motor driver bring-up\n");
        Check("Enter after the title is normal text", t.CaretParagraph.Kind == BlockKind.Body && t.TypingStyle.Face == FontFace.Jost, t.CaretParagraph.Kind);

        t.MakeNext(BlockKind.Numbered);
        await Type("Check the supply\nConnect the driver\nRun at 20 % duty\n");
        string marks = string.Join(" ", t.Lines.Where(l => l.Mark != null).Select(l => l.Mark));
        Check("numbered list", marks == "1. 2. 3. 4.", marks);
        await Type("\n");
        Check("Enter on an empty item ends the list", t.CaretParagraph.Kind == BlockKind.Body, t.CaretParagraph.Kind);

        await Type("Pin\tColor\tUse\nA\tred\tmotor +\nENB\tblue\tspeed\n");
        float X(string word) => t.Lines.SelectMany(l => l.Glyphs.Select((g, i) => (l, g, i))).First(q => string.Concat(q.l.Glyphs.Skip(q.i).Take(word.Length).Select(g => g.Ch)) == word).g.X;
        Check("Tab lines up columns", Mathf.IsEqualApprox(X("Color"), X("red")) && Mathf.IsEqualApprox(X("red"), X("blue")) && Mathf.IsEqualApprox(X("Use"), X("motor +")), $"{X("Color")} {X("red")} {X("blue")}");

        // pen sizes, lines and shapes, with the real mouse
        int page = first;
        float y = t.CaretRect().top.Y + 60;
        foreach (float w in new[] { 1.5f, 3f, 6f, 12f })
        {
            S.Items.Current = Tool.Draw;
            S.Items.PenWidth = w;
            await Drag(OnPage(page, new Vector2(110, y)), OnPage(page, new Vector2(250, y + 10)));
            y += 24;
        }
        Check("pen sizes", S.Current.Items.OfType<StrokeItem>().Select(s => s.Width).SequenceEqual(new[] { 1.5f, 3f, 6f, 12f }), S.Current.Items.Count);
        S.Items.PenWidth = 3;
        y -= 90;
        foreach (bool arrow in new[] { false, true })
        {
            (S.Items.Current, S.Items.Dashed, S.Items.Arrow) = (Tool.Line, true, arrow);
            await Drag(OnPage(page, new Vector2(300, y)), OnPage(page, new Vector2(560, y + 10)));
            y += 30;
        }
        Check("dashed lines", S.Current.Items.OfType<LineItem>().Count(l => l.Dashed) == 2);
        S.Items.Select(null);
        int shapes = 0;
        foreach (ShapeKind k in Enum.GetValues<ShapeKind>())
        {
            (S.Items.Current, S.Items.Shape) = (Tool.Shape, k);
            S.Items.Fill = shapes % 2 == 0 ? "#AED6F1" : "#F7E08A";
            await Drag(OnPage(page, new Vector2(100 + shapes * 130, y + 20)), OnPage(page, new Vector2(200 + shapes * 130, y + 110)));
            shapes++;
        }
        Check("color inside shapes", S.Current.Items.OfType<ShapeItem>().Count(s => s.Fill != null) == 4);
        S.Items.SetFill("#F4B6C2");
        Check("color of the picked shape changes", (S.Items.Selected as ShapeItem)?.Fill == "#F4B6C2");

        // copy and paste: the clipboard of the computer is put back at the end
        bool picture = DisplayServer.ClipboardHasImage();
        string before = DisplayServer.ClipboardGet();
        if (picture && before.Length == 0) GD.Print("[v11] SKIPPED copy and paste: there is a picture in the clipboard");
        else await CopyPaste(t, page);
        DisplayServer.ClipboardSet(before);
        await Shot("write_page");

        await Menu(0, "menu_make");
        await Menu(3, "menu_draw");
        S.Items.Current = Tool.Text;
        await Menu(6, "menu_line");
        await Menu(7, "menu_shape");
        S.Items.Select(null);
        S.Items.Current = Tool.Text;

        await SelectOverPages(t, first);

        // everything again after saving and loading
        NotebookStore.Save(S.Notebook);
        Entry e = NotebookStore.Load().Entries[^1];
        Check("saved and loaded", e.Items.OfType<LineItem>().Count(l => l.Dashed) == 2 && e.Items.OfType<ShapeItem>().All(s => s.Fill != null) && e.Paragraphs.Count(p => p.Kind == BlockKind.Numbered) >= 3);
        await Log.SealAndExport();
        string dir = Path.Combine(NotebookStore.Root, "export", $"entry-{e.Id:000}");
        Check("PDF made", File.Exists(Path.Combine(dir, "entry.pdf")));
        if (File.Exists(Path.Combine(dir, "entry.pdf"))) File.Copy(Path.Combine(dir, "entry.pdf"), $"{_out}/write{(Narrow ? "_split" : "")}.pdf", true);
        await Wait(2);
        Check("the next entry starts with a title too", S.Text.CaretParagraph.Kind == BlockKind.Title);
    }

    private async Task CopyPaste(TextEditor t, int page)
    {
        // an item
        ShapeItem shape = S.Current.Items.OfType<ShapeItem>().First();
        int n = S.Current.Items.Count;
        S.Items.Current = Tool.Select;
        S.Items.Select(shape);
        await Press(Key.C, ctrl: true);
        await Press(Key.V, ctrl: true);
        Check("copy and paste a shape", S.Current.Items.Count == n + 1 && S.Items.Selected is ShapeItem s2 && s2 != shape && s2.Fill == shape.Fill, S.Current.Items.Count - n);
        await Press(Key.X, ctrl: true);
        Check("cut a shape", S.Current.Items.Count == n, S.Current.Items.Count - n);

        // a picture, as a file and as the picture of another program
        Image img = Image.CreateEmpty(300, 200, false, Image.Format.Rgb8);
        img.Fill(new Color("2F7690"));
        string file = Path.Combine(OS.GetUserDataDir(), "test_picture.png");
        img.SavePng(file);
        Log.InsertPicture(file);
        await Press(Key.X, ctrl: true);
        bool gone = !S.Current.Items.OfType<ImageItem>().Any();
        await Press(Key.V, ctrl: true);
        var back = S.Current.Items.OfType<ImageItem>().FirstOrDefault();
        Check("cut and paste a picture", gone && back != null && File.Exists(Path.Combine(NotebookStore.ImagesDir, back.File)));
        S.Items.DeleteSelected();

        // text, with its looks and from another program
        S.Items.Current = Tool.Text;
        t.PlaceAt(page, new Vector2(PageGeometry.TextLeft + 60, t.Lines[1].Top + 5), false);
        await Press(Key.Home);
        await Press(Key.End, shift: true);
        await Press(Key.C, ctrl: true);
        Check("text goes to the clipboard", DisplayServer.ClipboardGet().Trim() == "Check the supply", DisplayServer.ClipboardGet());
        t.PlaceAt(page, PageGeometry.Size, false);
        int lines = S.Current.Paragraphs.Count;
        await Press(Key.V, ctrl: true);
        Check("text keeps its looks", S.Current.Paragraphs[^1].Kind == BlockKind.Numbered && S.Current.Paragraphs[^1].PlainText == "Check the supply", S.Current.Paragraphs[^1].PlainText);
        DisplayServer.ClipboardSet("one\r\ntwo\tx\r\nthree");
        await Type("\n\n");
        await Press(Key.V, ctrl: true);
        Check("paste lines from another program", S.Current.Paragraphs[^2].PlainText == "two\tx" && S.Current.Paragraphs[^1].PlainText == "three", S.Current.Paragraphs[^2].PlainText);
        await Press(Key.Z, ctrl: true);
        Check("one undo takes the paste away", !S.Current.Paragraphs.Any(p => p.PlainText.Contains("two")) && S.Current.Paragraphs.Count > lines);
        await Press(Key.Y, ctrl: true);
    }

    /// <summary>Text on several pages, then a selection with the mouse from one to the other.</summary>
    private async Task SelectOverPages(TextEditor t, int first)
    {
        t.PlaceAt(first, PageGeometry.Size, false);
        while (t.CaretRect().page < first + 2) t.Insert("Measured the ripple again with the scope on the supply line, it is lower now. ");
        while (t.CaretRect().top.Y < 400) t.Insert("Third page of the same entry, still the same paragraph. ");
        t.PlaceAt(first, new Vector2(PageGeometry.TextLeft, t.Lines.First(l => l.Page == first).Top + 5), false);
        Log.FollowCaret();
        await Wait(1.2);
        LaidLine from = t.Lines.Last(l => l.Page == first), to = t.Lines.First(l => l.Page == first + 1 && l.Top > 250);
        Vector2 a = OnPage(first, new Vector2(from.Left + 60, from.Top + 12));
        if (!Narrow)
        {
            await Drag(a, OnPage(first + 1, new Vector2(300, to.Top + 12)), 20);
            Check("select over both pages", t.LineOf(t.SelStart).Page == first && t.LineOf(t.SelEnd).Page == first + 1, $"{t.LineOf(t.SelStart).Page}..{t.LineOf(t.SelEnd).Page}");
            await Shot("select_both_pages");
        }
        // hold the mouse past the edge: the page turns
        Vector2 view = _host.GetViewport().GetVisibleRect().Size;
        Move(a);
        Button(a, true);
        await Frames(2);
        Move(OnPage(first, new Vector2(PageGeometry.Width - 90, 700)));
        await Frames(2);
        Move(new Vector2(view.X - 3, view.Y * 0.6f));
        await Wait(Narrow ? 2.4 : 1.3);
        int last = Narrow ? first + 1 : first + 2;
        Vector2 end = OnPage(last, new Vector2(400, 260));
        Move(end);
        await Wait(0.9);
        Button(end, false);
        await Frames(3);
        int reached = t.LineOf(t.SelEnd).Page;
        Check("hold at the edge turns the page and keeps selecting", reached >= last && t.LineOf(t.SelStart).Page == first, $"{t.LineOf(t.SelStart).Page}..{reached}");
        await Press(Key.B, ctrl: true);
        Check("bold over pages", S.Current.Paragraphs[t.SelEnd.Para].Runs.Any(r => r.Style.Bold));
        t.SetHighlight("#F7E08A");
        await Shot("select_over_edge");
    }
}
