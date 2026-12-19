using System;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Tools;

namespace MyEngineeringLogbook.Dev;

/// <summary>
/// Developer-only test drive, started with "godot -- --demo".
/// It plays the app like a user would (open the log, type, draw, turn the
/// page, press Done) so the whole flow can be recorded without a mouse.
/// Main.cs adds it only when --demo is on the command line.
/// </summary>
public partial class DemoScript : Node
{
    private LogbookScreen _screen;
    private LogbookSession S => _screen.Session;

    public override async void _Ready()
    {
        _screen = GetParent().GetNode<LogbookScreen>("LogbookScreen");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--custom") >= 0) { await CustomDemo(); return; }
        await Wait(7.0);                                    // intro + camera move to the desk
        GetParent().GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Wait(3.0);                                    // opening animation

        var t = S.Text;
        // Like a user: pick MAKE before writing each block (no Enter needed).
        t.MakeNext(BlockKind.Title); Type("Motor driver bring-up");
        t.MakeNext(BlockKind.Subtitle); Type("Dec 17 - H-bridge on the bench");
        t.MakeNext(BlockKind.Body);
        Type("Goal: spin the 12 V DC motor both ways from the MCU. ");
        t.ApplyStyle(s => s with { Bold = true }); Type("Result: it works"); t.ApplyStyle(s => s with { Bold = false });
        Type(" after fixing the ");
        t.SetHighlight(Toolbar().HighlightPaletteFirst()); Type("missing ground"); t.SetHighlight(null);
        Type(" between the two boards.");
        t.MakeNext(BlockKind.List); Type("PWM at 20 kHz, 60 % duty"); t.NewParagraph();
        Type("Current draw 0.8 A at stall"); t.NewParagraph();
        Type("Driver chip gets warm, add a heatsink");
        t.MakeNext(BlockKind.Body);
        t.SetColor("#2F7690");                               // pen color, then click elsewhere: it must stay
        t.PlaceAt(S.Current.FirstPage, new Vector2(100, 130), false);
        t.PlaceAt(S.Current.FirstPage, new Vector2(600, 900), false);
        t.ApplyStyle(s => s with { Italic = true }); Type("Next: closed loop speed control."); t.ApplyStyle(s => s with { Italic = false });
        var ps = S.Current.Paragraphs;
        GD.Print($"[Demo] make: {(ps[0].Kind == BlockKind.Title && ps[1].Kind == BlockKind.Subtitle && ps[2].Kind == BlockKind.Body ? "PASS" : "FAIL")}, " +
                 $"pen color: {(ps[^1].Runs[0].Style.Color == "#2F7690" ? "PASS" : "FAIL " + ps[^1].Runs[0].Style.Color)}");
        t.SetColor("#29282A");
        await Wait(1.0);
        TestUndo();
        await TestPicture();

        // Drawings under the text: a pen squiggle, a box, an arrow, a sticker.
        int right = S.Current.FirstPage;
        Drag(Tool.Draw, right, i => new Vector2(110 + i * 9, 480 + 30 * Mathf.Sin(i * 0.4f)), 40);
        S.Items.Shape = ShapeKind.Rectangle;
        Drag(Tool.Shape, right, i => new Vector2(120, 580).Lerp(new Vector2(330, 720), i / 10f), 11);
        S.Items.Shape = ShapeKind.Ellipse;
        Drag(Tool.Shape, right, i => new Vector2(420, 580).Lerp(new Vector2(600, 720), i / 10f), 11);
        S.Items.Arrow = true;
        Drag(Tool.Line, right, i => new Vector2(335, 650).Lerp(new Vector2(415, 650), i / 10f), 11);
        S.Items.StickerId = "it_works";
        Drag(Tool.Sticker, right, _ => new Vector2(560, 480), 1);
        // Pencil with tiny 0.5-unit steps must still draw (bug 7).
        Drag(Tool.Draw, right, i => new Vector2(120 + i * 0.5f, 800), 120);
        var last = S.Current.Items[^1] as StrokeItem;
        GD.Print($"[Demo] pencil small moves: {(last != null && last.Xy.Count > 40 ? "PASS" : "FAIL")}");
        // Erase the middle of the wave only (bug 9).
        int before = S.Current.Items.Count;
        S.Items.ErasePartial = true;
        Drag(Tool.Eraser, right, i => new Vector2(200, 450 + i * 6), 11);
        S.Items.ErasePartial = false;
        GD.Print($"[Demo] erase parts: {(S.Current.Items.Count == before + 1 ? "PASS" : "FAIL " + (S.Current.Items.Count - before))}");
        S.Items.Current = Tool.Text;
        await Wait(1.5);

        Toolbar().OpenMenu(0);                              // MAKE menu, unfolding
        await Wait(1.5);
        Toolbar().CloseMenus();
        Toolbar().OpenMenu(6);                              // shapes menu
        await Wait(1.5);
        Toolbar().CloseMenus();

        _screen.ToggleLens();                                // zoom lens on the caret
        await Wait(1.5);
        _screen.ToggleLens();
        _screen.StepPage(true);                              // one page view: sweep to the right page
        await Wait(1.0);
        _screen.StepPage(false);
        await Wait(1.0);

        // Skip the drawings with empty lines (as a user would), then fill the
        // pages until the caret flows to the next spread (page flip).
        while (t.CaretRect().page == S.Current.FirstPage) t.NewParagraph();
        int start = t.CaretRect().page;
        for (int n = 0; n < 60 && t.CaretRect().page <= start; n++)
        {
            Type("Measured the motor again with the scope to check the ripple on the supply line. ");
            _screen.FollowCaret();
        }
        _screen.FollowCaret();
        await Wait(2.5);

        await TestSignIn();
        await _screen.SealAndExport();
        await Wait(3.0);
        _screen.Close();                                     // back to the desk
        await Wait(3.0);
        GD.Print("[Demo] finished");
        GetTree().Quit();
    }

    /// <summary>Insert a picture next to the text, then drag it into the spine (bugs 6 and 10).</summary>
    /// <summary>"--demo --custom": open the Custom hub, hover each tool, click one, go back.</summary>
    private async Task CustomDemo()
    {
        await Wait(8.5);                                    // intro + camera move to the desk
        GetParent().GetNode("Menu/Custom").EmitSignal("Pressed", "custom");
        var hub = GetParent().GetNode<Customize.CustomizeHub>("CustomizeHub");
        await Wait(2.0);                                    // camera glides down, overlay fades in
        for (int i = 0; i < 4; i++) { hub.Overlay.ForceHover(i); await Wait(1.0); }
        hub.Overlay.ForceHover(-1);
        hub.OpenMenu(0);                                    // ruler -> Measurements
        await Wait(1.5);
        var menu = hub.Measure;
        Vector2 tl = hub.MenuBookTopLeft;
        // Drag the width handle to 18 cm and the height handle to 25 cm, in small steps.
        menu.StartDrag("w");
        for (int i = 0; i <= 20; i++) { menu.DragTo(hub.MatToScreen(new Vector2(tl.X + Mathf.Lerp(0.15f, 0.18f, i / 20f), tl.Y - 0.02f), hub.BookTop)); await Wait(0.03); }
        menu.EndDrag();
        menu.StartDrag("h");
        for (int i = 0; i <= 20; i++) { menu.DragTo(hub.MatToScreen(new Vector2(tl.X - 0.02f, tl.Y + Mathf.Lerp(0.21f, 0.25f, i / 20f)), hub.BookTop)); await Wait(0.03); }
        menu.EndDrag();
        await Wait(1.0);
        menu.StartDrag("corner"); menu.DragTo(menu.DialPoint(0f)); menu.EndDrag();      // sharp corners
        await Wait(1.2);
        menu.StartDrag("corner"); menu.DragTo(menu.DialPoint(18f)); menu.EndDrag();     // very round
        await Wait(1.2);
        GD.Print($"[Demo] not saved before DONE: {(Mathf.Abs(hub.Look.WidthCm - 15f) < 0.01f ? "PASS" : "FAIL")}");
        foreach (var c in menu.GetChildren()) if (c is Button b && b.Text == "A5") { b.EmitSignal("pressed"); break; }
        await Wait(1.2);
        menu.StartDrag("corner"); menu.DragTo(menu.DialPoint(4f)); menu.EndDrag();
        menu.StartDrag("w");
        menu.DragTo(hub.MatToScreen(new Vector2(tl.X + 0.176f, tl.Y - 0.02f), hub.BookTop)); menu.EndDrag();
        menu.StartDrag("h");
        menu.DragTo(hub.MatToScreen(new Vector2(tl.X - 0.02f, tl.Y + 0.25f), hub.BookTop)); menu.EndDrag();
        await Wait(1.5);
        Shot("measure");
        hub.CloseMenu();                                    // DONE
        await Wait(1.5);
        var saved = Customize.LogbookLook.Load();
        GD.Print($"[Demo] measure saved: {(Mathf.Abs(saved.WidthCm - 17.6f) < 0.11f && Mathf.Abs(saved.HeightCm - 25f) < 0.11f && Mathf.Abs(saved.CornerMm - 4f) < 0.01f ? "PASS" : $"FAIL {saved.WidthCm} {saved.HeightCm} {saved.CornerMm}")}");
        await Wait(1.0);

        // ---- Paint: red cover, a coral arc, blue blobs, a yellow stripe; teal back.
        Shot("hub before paint");
        hub.OpenMenu(2);
        await Wait(1.2);
        var paint = hub.PaintMenu;
        paint.DemoPick(1); paint.DemoTool(1, whole: true); paint.DemoBucket(new Vector2(0.5f, 0.5f));
        await Wait(0.5);
        paint.DemoPick(2); paint.DemoTool(0, 2);
        for (int i = 0; i < 12; i++) { float a = Mathf.Pi * (1f - i / 11f); paint.DemoStroke(new Vector2(0.35f + 0.12f * Mathf.Cos(Mathf.Pi * (1f - (i - 1) / 11f)), 0.25f - 0.07f * Mathf.Sin(Mathf.Pi * (1f - (i - 1) / 11f))), new Vector2(0.35f + 0.12f * Mathf.Cos(a), 0.25f - 0.07f * Mathf.Sin(a))); await Wait(0.03); }
        paint.DemoPick(4); paint.DemoStroke(new Vector2(0.68f, 0.22f), new Vector2(0.72f, 0.26f));
        paint.DemoStroke(new Vector2(0.75f, 0.3f), new Vector2(0.75f, 0.3f));
        paint.DemoPick(3);
        for (int i = 0; i < 20; i++) { paint.DemoStroke(new Vector2(i / 20f, 0.72f - 0.1f * i / 20f), new Vector2((i + 1) / 20f, 0.72f - 0.1f * (i + 1) / 20f)); await Wait(0.02); }
        paint.DemoPick(0); paint.DemoTool(1); paint.DemoBucket(new Vector2(0.5f, 0.67f));   // area fill: the yellow stripe turns green
        await Wait(1.0);
        Shot("paint front");
        // Ctrl+Z / Ctrl+Y: undo the last fill, then redo it.
        Color Px() => hub.EditingPaint.Images[0].GetPixel((int)(0.5f * Customize.CoverPaint.W), (int)(0.67f * Customize.CoverPaint.H));
        Color filled = Px();
        hub.Undo();
        bool undone = Px() != filled;
        hub.Redo();
        GD.Print($"[Demo] paint undo: {(undone ? "PASS" : "FAIL")}, redo: {(Px() == filled ? "PASS" : "FAIL")}");
        // Eraser: rub out part of the green stripe -> that brush paint is gone and the
        // red cover color shows again (the cover itself never disappears).
        paint.DemoTool(2);
        paint.DemoStroke(new Vector2(0.05f, 0.7f), new Vector2(0.3f, 0.66f));
        Color er = hub.EditingPaint.Images[0].GetPixel((int)(0.15f * Customize.CoverPaint.W), (int)(0.685f * Customize.CoverPaint.H));
        GD.Print($"[Demo] eraser erases: {(er.A < 0.01f ? "PASS" : "FAIL " + er)}, cover color stays: {(hub.Editing.FrontColor.ToUpper() == "#A93A38" ? "PASS" : "FAIL " + hub.Editing.FrontColor)}");
        await Wait(0.6);
        Shot("paint eraser");
        hub.SetFlipped(true);
        await Wait(0.8);
        paint.DemoPick(9); paint.DemoTool(1, whole: true); paint.DemoBucket(new Vector2(0.5f, 0.5f));
        await Wait(0.8);
        Shot("paint back");
        hub.SetFlipped(false);
        await Wait(0.8);
        paint.FireDone();
        await Wait(1.5);
        GD.Print($"[Demo] paint saved: {(hub.Look.FrontColor.ToUpper() == "#A93A38" && hub.Look.BackColor.ToUpper() == "#2F7690" ? "PASS" : "FAIL " + hub.Look.FrontColor + " " + hub.Look.BackColor)}");

        // ---- Stickers: three stickers and a written string tag on the front, a resistor on the back.
        hub.OpenMenu(1);
        await Wait(1.2);
        var st = hub.StickerMenu;
        st.Drop("it_works", new Vector2(0.3f, 0.2f)); await Wait(0.4);
        st.Drop("heart", new Vector2(0.7f, 0.8f)); await Wait(0.4);
        st.Drop("smiley", new Vector2(0.25f, 0.55f)); await Wait(0.4);
        st.Drop(Customize.Stickers.TagId, new Vector2(0.55f, 0.45f));
        await Wait(0.5);
        st.DemoType("Capstone '27");
        Shot("tag typing");
        await Wait(0.8);
        st.FinishTag();
        st.Drop("smiley", new Vector2(0.75f, 0.12f));
        st.Resize(+1.5f);                                   // bigger smiley (3.5 -> 5 cm)
        GD.Print($"[Demo] sticker resize: {(Mathf.IsEqualApprox(hub.Editing.Stickers[^1].SizeCm, 5f) ? "PASS" : "FAIL")}");
        st.DemoTab(3);
        await Wait(1.0);
        Shot("stickers front");
        hub.SetFlipped(true);
        await Wait(0.8);
        st.Drop("resistor", new Vector2(0.5f, 0.3f));
        st.Drop(Customize.Stickers.TagId, new Vector2(0.5f, 0.7f));      // a long text must shrink to fit
        st.DemoType("Senior design capstone logbook 2027");
        st.FinishTag();
        await Wait(0.8);
        Shot("stickers back");
        hub.SetFlipped(false);
        await Wait(0.6);
        st.FireDone();
        await Wait(1.5);
        GD.Print($"[Demo] stickers saved: {(hub.Look.Stickers.Count == 7 && hub.Look.Stickers.Exists(x => x.Text == "Capstone '27") ? "PASS" : "FAIL " + hub.Look.Stickers.Count)}");

        // ---- Materials: graph paper, leather cover.
        hub.OpenMenu(3);
        await Wait(1.2);
        var mat = hub.MaterialsMenu;
        // Discard changes: try vinyl, then discard -> back to the saved cover.
        mat.SetMode(true);
        mat.Choose(2);                                      // Vinyl (glossy)
        await Wait(1.0);
        Shot("materials vinyl");
        hub.Discard();
        GD.Print($"[Demo] discard changes: {(hub.Editing.Cover == hub.Look.Cover ? "PASS" : "FAIL")}");
        mat.SetMode(false);
        mat.Choose(1);                                      // Lined
        mat.Choose(0);                                      // Graph
        hub.Undo();
        bool undoPaper = hub.Editing.Paper == "lined";
        hub.Redo();
        GD.Print($"[Demo] materials undo: {(undoPaper ? "PASS" : "FAIL")}, redo: {(hub.Editing.Paper == "graph" ? "PASS" : "FAIL")}");
        await Wait(1.0);
        Shot("materials paper");
        mat.SetMode(true);
        mat.Choose(0);                                      // Leather
        await Wait(1.2);
        Shot("materials cover");
        mat.FireDone();
        await Wait(1.5);
        Shot("hub after");
        var final = Customize.LogbookLook.Load();
        GD.Print($"[Demo] materials saved: {(final.Paper == "graph" && final.Cover == "leather" && Logbook.Pages.PaperPattern.Kind == "graph" ? "PASS" : "FAIL " + final.Paper + " " + final.Cover)}");
        hub.Close();
        await Wait(2.0);
        GD.Print($"[Demo] custom hub back at desk: {(!hub.IsOpen ? "PASS" : "FAIL")}");
    }

    private static void Shot(string what) => GD.Print($"[Shot] frame {Engine.GetFramesDrawn()}: {what}");

    private async Task TestPicture()
    {
        var img = Image.CreateEmpty(600, 400, false, Image.Format.Rgb8);
        for (int y = 0; y < 400; y++)
            for (int x = 0; x < 600; x++)
                img.SetPixel(x, y, new Color(0.2f + x / 1500f, 0.45f, 0.55f + y / 1600f));
        string path = ProjectSettings.GlobalizePath("user://demo_picture.png");
        img.SavePng(path);

        int page = S.Current.FirstPage;
        S.Text.PlaceAt(page, new Vector2(300, 215), false);     // caret on the "Goal" paragraph
        _screen.InsertPicture(path);
        var pic = S.Current.Items[^1] as BoxItem;
        bool wrapped = S.Text.Lines.TrueForAll(l => l.Page != page || l.Glyphs.Count == 0
            || l.Top + l.Height <= pic.Y + 4 || l.Top >= pic.Y + pic.H - 4 || l.Glyphs[^1].X + l.Glyphs[^1].Advance <= pic.X);
        GD.Print($"[Demo] text wraps beside picture: {(wrapped ? "PASS" : "FAIL")}");
        await Wait(1.5);

        // Drag far into the spine: it must stop at the page edge.
        S.Items.Current = Tool.Select;
        S.Items.PointerDown(page, pic.Rect.GetCenter());
        S.Items.PointerMove(page, pic.Rect.GetCenter() + new Vector2(600, 0));
        S.Items.PointerUp();
        bool kept = PageGeometry_ItemArea(page).Encloses(pic.Rect);
        GD.Print($"[Demo] picture stays off the spine: {(kept ? "PASS" : "FAIL " + pic.Rect)}");
        S.Items.Current = Tool.Text;
        S.Text.PlaceAt(page, new Vector2(600, 900), false);   // caret back to the end of the text
        await Wait(1.0);
    }

    private static Rect2 PageGeometry_ItemArea(int page) => MyEngineeringLogbook.Logbook.Pages.PageGeometry.ItemArea(page).Grow(0.5f);

    /// <summary>Type, undo, redo: prints PASS or FAIL.</summary>
    private void TestUndo()
    {
        S.Checkpoint();
        string before = Plain();
        Type(" oops");
        string after = Plain();
        S.Undo();
        bool ok1 = Plain() == before;
        S.Redo();
        bool ok2 = Plain() == after;
        S.Undo();
        GD.Print($"[Demo] undo {(ok1 ? "PASS" : "FAIL")}, redo {(ok2 ? "PASS" : "FAIL")}, back {(Plain() == before ? "PASS" : "FAIL")}");
    }

    private string Plain() => string.Concat(S.Current.Paragraphs.ConvertAll(p => p.PlainText + "\n"));

    /// <summary>Signs in against the fake GitHub (tools/fake_github.py) and picks a repository.</summary>
    private async Task TestSignIn()
    {
        if (System.Environment.GetEnvironmentVariable("LOGBOOK_GITHUB_WEB") == null) return;
        Toolbar().OpenMenu(7);
        var panel = FindChild<MyEngineeringLogbook.Logbook.UI.GitPanel>(_screen);
        panel.SignIn();
        await Wait(1.5);                                     // the code is on screen now
        for (int i = 0; i < 200 && !panel.Signed; i++) await Wait(0.1);   // fake server approves on the 2nd poll
        await Wait(1.5);                                     // repository list loads
        panel.Save();
        await Wait(1.0);
        Toolbar().CloseMenus();
    }

    private static T FindChild<T>(Node n) where T : class
    {
        foreach (Node c in n.GetChildren())
            if (c is T t) return t;
            else if (FindChild<T>(c) is { } found) return found;
        return null;
    }

    private MyEngineeringLogbook.Logbook.UI.Toolbar Toolbar() => FindToolbar(_screen);

    private static MyEngineeringLogbook.Logbook.UI.Toolbar FindToolbar(Node n)
    {
        foreach (Node c in n.GetChildren())
            if (c is MyEngineeringLogbook.Logbook.UI.Toolbar tb) return tb;
            else if (FindToolbar(c) is { } found) return found;
        return null;
    }

    private void Type(string text) => S.Text.Insert(text);

    private void Drag(Tool tool, int page, Func<int, Vector2> path, int steps)
    {
        S.Items.Current = tool;
        S.Items.PointerDown(page, path(0));
        for (int i = 1; i < steps; i++) S.Items.PointerMove(page, path(i));
        S.Items.PointerUp();
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
}
