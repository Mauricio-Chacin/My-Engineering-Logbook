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
        await Wait(7.0);                                    // intro + camera move to the desk
        GetParent().GetNode("Menu/Log").EmitSignal("Pressed", "log");
        await Wait(3.0);                                    // opening animation

        var t = S.Text;
        t.SetKind(BlockKind.Title); Type("Motor driver bring-up"); t.NewParagraph();
        t.SetKind(BlockKind.Subtitle); Type("Dec 17 - H-bridge on the bench"); t.NewParagraph();
        t.SetKind(BlockKind.Body);
        Type("Goal: spin the 12 V DC motor both ways from the MCU. ");
        t.ApplyStyle(s => s with { Bold = true }); Type("Result: it works"); t.ApplyStyle(s => s with { Bold = false });
        Type(" after fixing the ");
        t.ApplyStyle(s => s with { Highlight = "#F3D46B" }); Type("missing ground"); t.ApplyStyle(s => s with { Highlight = null });
        Type(" between the two boards."); t.NewParagraph();
        t.SetKind(BlockKind.List); Type("PWM at 20 kHz, 60 % duty"); t.NewParagraph();
        Type("Current draw 0.8 A at stall"); t.NewParagraph();
        Type("Driver chip gets warm, add a heatsink"); t.NewParagraph();
        t.SetKind(BlockKind.Body);
        t.ApplyStyle(s => s with { Italic = true, Color = "#2F7690" }); Type("Next: closed loop speed control."); t.ApplyStyle(s => s with { Italic = false, Color = "#29282A" });
        await Wait(1.0);
        TestUndo();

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
        S.Items.Current = Tool.Text;
        await Wait(1.5);

        Toolbar().OpenMenu(0);                              // MAKE menu, unfolding
        await Wait(1.5);
        Toolbar().CloseMenus();
        Toolbar().OpenMenu(5);                              // shapes menu
        await Wait(1.5);
        Toolbar().CloseMenus();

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
        Toolbar().OpenMenu(6);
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
