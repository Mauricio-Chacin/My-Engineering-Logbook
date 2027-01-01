using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Tools;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>What the keys do while you write, in the logbook and on the story
/// sheet of a finished logbook. The shortcuts can be changed in the Settings
/// menu; the arrows, Home, End, Tab, Enter and Backspace are always the same.</summary>
public static class WritingKeys
{
    public enum Did { Nothing, Something, AddedText, Pasted }

    public static Did Use(LogbookSession session, Toolbar toolbar, InputEvent ev, IWritingDesk desk)
    {
        var ed = session.Text;
        if (Shortcuts.Hit(ev, "undo", true)) { session.Undo(); return Did.Something; }
        if (Shortcuts.Hit(ev, "redo", true)) { session.Redo(); return Did.Something; }
        if (Shortcuts.Hit(ev, "bold")) return Style(s => s with { Bold = !s.Bold });
        if (Shortcuts.Hit(ev, "italic")) return Style(s => s with { Italic = !s.Italic });
        if (Shortcuts.Hit(ev, "underline")) return Style(s => s with { Underline = !s.Underline });
        if (Shortcuts.Hit(ev, "copy")) { Clip.Copy(session); return Did.Something; }
        if (Shortcuts.Hit(ev, "cut")) { if (Clip.Copy(session)) Erase(); return Did.Something; }
        if (Shortcuts.Hit(ev, "paste", true)) { Clip.Paste(session, desk); toolbar.Refresh(); return Did.Pasted; }
        if (toolbar.UseKey(ev)) return Did.Something;

        bool delete = Shortcuts.Hit(ev, "delete", true);
        if (session.Items.Current == Tool.Select && delete) { session.Items.DeleteSelected(); return Did.Something; }
        if (session.Items.Current != Tool.Text) return Did.Nothing;
        if (Shortcuts.Hit(ev, "all")) { ed.SelectAll(); return Did.Something; }

        if (ev is InputEventKey { Pressed: true } k)
        {
            bool shift = k.ShiftPressed, ctrl = k.CtrlPressed || k.MetaPressed;
            switch (k.Keycode)
            {
                case Key.Left: ed.MoveLeft(shift); return Did.Something;
                case Key.Right: ed.MoveRight(shift); return Did.Something;
                case Key.Up: ed.MoveVertical(-1, shift); return Did.Something;
                case Key.Down: ed.MoveVertical(1, shift); return Did.Something;
                case Key.Home: ed.MoveLineEdge(false, shift); return Did.Something;
                case Key.End: ed.MoveLineEdge(true, shift); return Did.Something;
                case Key.Tab: ed.Insert("\t"); return Did.AddedText;
                case Key.Backspace: ed.Backspace(); return Did.Something;
                case Key.Delete: ed.DeleteForward(); return Did.Something;
                case Key.Enter or Key.KpEnter: ed.NewParagraph(); return Did.AddedText;
            }
            // (Ctrl and Alt together is AltGr: it types signs like @ on some keyboards)
            if ((!ctrl || k.AltPressed) && k.Unicode >= 32) { ed.Insert(char.ConvertFromUtf32((int)k.Unicode)); return Did.AddedText; }
        }
        if (delete) { ed.DeleteForward(); return Did.Something; }
        return Did.Nothing;

        void Erase()
        {
            if (session.Items.Selected != null) session.Items.DeleteSelected(); else ed.Backspace();
        }

        Did Style(System.Func<TextStyle, TextStyle> change)
        {
            session.Items.Current = Tool.Text;           // from any tool: they switch to writing
            ed.ApplyStyle(change);
            toolbar.Refresh();
            return Did.Something;
        }
    }
}
