using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace MyEngineeringLogbook.Settings;

/// <summary>One thing a key can do. On = the places of the app where it works.</summary>
public record Shortcut(string Id, string Name, string[] Default, string[] On)
{
    public ShortcutGroup Group;
}

/// <summary>A part of the list in the Settings menu, with its color on the keyboard picture.</summary>
public record ShortcutGroup(string Name, Color Back, Color Text, Shortcut[] All, string Hint = "");

/// <summary>
/// All the shortcuts of the app, in one place. A key is written the way it is
/// shown: "A", "Ctrl+Z", "Page Up", "Wheel up", "Right click".
///
/// To use one:      if (Shortcuts.Hit(ev, "undo")) ...
/// To show one:     Shortcuts.Label("undo")
/// To add one:      write a line in Groups; it appears in the Settings menu by itself.
///
/// Two actions may have the same key only if they never work in the same place
/// (the wheel zooms in the logbook and changes the row in the bookshelf).
/// </summary>
public static class Shortcuts
{
    public const int MaxKeys = 3;

    private static readonly string[] Room = { "room" }, Shelf = { "shelf" }, Board = { "board" }, Book = { "book" },
        Tools = { "custom" }, BookAndTools = { "book", "custom" }, Loria = { "loria" },
        Everywhere = { "room", "board", "shelf", "book", "custom" };
    private static readonly Color Dark = new("29282A"), Light = Colors.White;

    private static Shortcut A(string id, string name, string[] on, params string[] keys) => new(id, name, keys, on);

    public static readonly ShortcutGroup[] Groups =
    {
        new("Around the room", new("E2B65A"), Dark, new[]
        {
            A("left", "Turn left", new[] { "room", "shelf" }, "A"),
            A("right", "Turn right", new[] { "room", "board" }, "D"),
            A("back", "Go back or close", Everywhere, "Esc"),
        }),
        new("Logbook", new("3C89A4"), Light, new[]
        {
            A("page.prev", "Previous page", Book, "Page Up"),
            A("page.next", "Next page", Book, "Page Down"),
            A("undo", "Undo", BookAndTools, "Ctrl+Z"),
            A("redo", "Redo", BookAndTools, "Ctrl+Y", "Ctrl+Shift+Z"),
            A("bold", "Bold", Book, "Ctrl+B"),
            A("italic", "Italic", Book, "Ctrl+I"),
            A("underline", "Underline", Book, "Ctrl+U"),
            A("read", "Read out loud (Speaker on)", new[] { "book", "board" }, "Ctrl+R"),
            A("all", "Select all the text", Book, "Ctrl+A"),
            A("copy", "Copy text or a picture", Book, "Ctrl+C"),
            A("cut", "Cut text or a picture", Book, "Ctrl+X"),
            A("paste", "Paste text or a picture", Book, "Ctrl+V"),
            A("delete", "Delete what is selected", Book, "Delete", "Backspace"),
            A("zoom.in", "Zoom in", Book, "Wheel up"),
            A("zoom.out", "Zoom out", Book, "Wheel down"),
            A("pan", "Move the page (hold)", Book, "Right click", "Middle click"),
            A("slide.left", "Slide a wide page left", Book, "Shift+Wheel up"),
            A("slide.right", "Slide a wide page right", Book, "Shift+Wheel down"),
        }),
        new("Logbook tools", new("7FB1BD"), Dark, new[]
        {
            A("tool.write", "Write", Book),
            A("tool.draw", "Draw", Book),
            A("tool.eraser", "Eraser", Book),
            A("tool.select", "Select", Book),
            A("tool.picture", "Insert a picture", Book),
            A("tool.stickers", "Stickers", Book),
            A("tool.line", "Line or arrow", Book),
            A("tool.shapes", "Shapes", Book),
            A("tool.lens", "Zoom lens", Book),
        }, "No keys yet: add the ones you like"),
        new("Bookshelf", new("9CA372"), Dark, new[]
        {
            A("row.up", "Shelf row up", Shelf, "Wheel up"),
            A("row.down", "Shelf row down", Shelf, "Wheel down"),
        }),
        new("Achievements board", new("CE6B59"), Dark, new[]
        {
            A("year.prev", "Previous year", Board, "←"),
            A("year.next", "Next year", Board, "→"),
        }),
        new("Custom tools", new("D6B395"), Dark, new[]
        {
            A("sticker.bigger", "Bigger sticker", Tools, "Wheel up"),
            A("sticker.smaller", "Smaller sticker", Tools, "Wheel down"),
        }),
        new("Loria", new("D97688"), Dark, new[]
        {
            // Loria's box takes the keys before everything else, so it never clashes with the rest
            A("loria.next", "Next line", Loria, "Space", "Enter", "→"),
            A("loria.skip", "Skip the tour", Loria, "Esc"),
            A("loria.call", "Call Loria", Everywhere),
        }),
    };

    /// <summary>Keys that are the same in every app, so they can't be changed.</summary>
    public static readonly (string Name, string[] Keys)[] Fixed =
    {
        ("Click, pick and draw", new[] { "Left click" }),
        ("Move the writing line", new[] { "←", "↑", "→", "↓" }),
        ("Start or end of the line", new[] { "Home", "End" }),
        ("Select while moving", new[] { "Shift + arrows" }),
        ("New line and erase", new[] { "Enter", "Backspace" }),
        ("Line up in columns", new[] { "Tab" }),
    };

    public static readonly Dictionary<string, Shortcut> ById = Groups.SelectMany(g => g.All.Select(s => { s.Group = g; return s; })).ToDictionary(s => s.Id);

    // ------------------------------------------------------------ using them

    /// <summary>The keys of an action now.</summary>
    public static IReadOnlyList<string> KeysOf(string id) => Prefs.Now.Keys.TryGetValue(id, out var changed) ? changed : ById[id].Default;

    /// <summary>For the hints on screen: its first key, or "–" if it has none.</summary>
    public static string Label(string id) => KeysOf(id) is { Count: > 0 } k ? k[0] : "–";

    /// <summary>"Ctrl+Z: undo", or nothing if the action has no key.</summary>
    public static string Hint(string id, string text) => KeysOf(id).Count > 0 ? $"{Label(id)}: {text}" : "";

    /// <summary>Puts the keys of today in a sentence: "#key.back closes it".</summary>
    public static string Fill(string text) => text.Contains("#key.") ? Regex.Replace(text, @"#key\.([a-z.]*[a-z])", m => Label(m.Groups[1].Value)) : text;

    /// <summary>Was this action's key, mouse button or wheel just pressed?
    /// repeat: also while the key is held down.</summary>
    public static bool Hit(InputEvent ev, string id, bool repeat = false)
    {
        if (ev is InputEventKey { Pressed: true } k ? k.Echo && !repeat : ev is not InputEventMouseButton { Pressed: true }) return false;
        string name = NameOf(ev);
        if (name == null) return false;
        if (KeysOf(id).Contains(name)) return true;
        // Ctrl + wheel still zooms, unless Ctrl + wheel has its own action here
        string bare = Bare(name);
        return ev is InputEventMouseButton && bare != name && KeysOf(id).Contains(bare)
            && !ById.Values.Any(o => Meet(o, ById[id]) && KeysOf(o.Id).Contains(name));
    }

    /// <summary>How a key or mouse button is written here; null for Shift, Ctrl... alone.</summary>
    public static string NameOf(InputEvent ev)
    {
        if (ev is not InputEventWithModifiers m) return null;
        string name = ev switch
        {
            InputEventMouseButton b => b.ButtonIndex switch
            {
                MouseButton.Left => "Left click",
                MouseButton.Right => "Right click",
                MouseButton.Middle => "Middle click",
                MouseButton.WheelUp => "Wheel up",
                MouseButton.WheelDown => "Wheel down",
                MouseButton.WheelLeft => "Wheel left",
                MouseButton.WheelRight => "Wheel right",
                MouseButton.Xbutton1 => "Mouse 4",
                MouseButton.Xbutton2 => "Mouse 5",
                _ => null,
            },
            InputEventKey k => k.Keycode switch
            {
                Key.Shift or Key.Ctrl or Key.Alt or Key.Meta or Key.Capslock or Key.Numlock or Key.None or Key.Unknown => null,
                Key.Escape => "Esc",
                Key.Left => "←",
                Key.Right => "→",
                Key.Up => "↑",
                Key.Down => "↓",
                Key.Pageup => "Page Up",
                Key.Pagedown => "Page Down",
                Key.KpEnter => "Enter",
                Key.Backtab => "Tab",
                > Key.Space and <= Key.Asciitilde => ((char)k.Keycode).ToString(),        // letters, digits and signs
                _ => OS.GetKeycodeString(k.Keycode),
            },
            _ => null,
        };
        if (string.IsNullOrEmpty(name)) return null;
        return (m.CtrlPressed || m.MetaPressed ? "Ctrl+" : "") + (m.AltPressed ? "Alt+" : "") + (m.ShiftPressed ? "Shift+" : "") + name;
    }

    /// <summary>The key without Ctrl, Alt and Shift.</summary>
    public static string Bare(string key) => Regex.Replace(key, @"^((Ctrl|Alt|Shift)\+)+", "");

    // ------------------------------------------------------------ changing them (Settings menu)

    private static bool Meet(Shortcut a, Shortcut b) => a != b && a.On.Any(b.On.Contains);

    /// <summary>The other actions that already use this key in the same place.</summary>
    public static List<Shortcut> Clashes(string id, string key) => ById.Values.Where(o => Meet(o, ById[id]) && KeysOf(o.Id).Contains(key)).ToList();

    /// <summary>"Go back" must always have a key: without it a menu could not be closed.</summary>
    public static bool Needed(string id) => id == "back" && KeysOf(id).Count < 2;

    public static bool IsDefault(string id) => !Prefs.Now.Keys.ContainsKey(id);

    /// <summary>Why this key can't be used, in plain words; null = it can.</summary>
    public static string Refuse(string id, string key)
    {
        string last = Bare(key);
        bool plain = !key.Contains("Ctrl+") && !key.Contains("Alt+");
        if (key == "Alt+F4") return "Alt+F4 belongs to your computer: it closes the app.";
        if (last == "Left click") return "Left click always clicks. Try another button.";
        if (id == "pan" && last.StartsWith("Wheel")) return "The wheel can’t be held down. Try a button or a key.";
        if (!plain || !ById[id].On.Contains("book") || ById[id].Default.Contains(key)) return null;
        if (last.Length == 1 && !"←→↑↓".Contains(last)) return $"{last} types “{last.ToLowerInvariant()}” in the logbook. Hold Ctrl or Alt with it.";
        if (last is "Space" or "Enter" or "Tab" or "Backspace" or "Home" or "End" or "←" or "→" or "↑" or "↓") return $"{last} is needed for writing. Hold Ctrl or Alt with it.";
        return null;
    }

    /// <summary>Changes the keys of an action (does not save: see Prefs.Save).</summary>
    public static void Set(string id, IEnumerable<string> keys)
    {
        List<string> list = keys.Distinct().ToList();
        if (list.SequenceEqual(ById[id].Default)) Prefs.Now.Keys.Remove(id);
        else Prefs.Now.Keys[id] = list;
    }

    /// <summary>Puts a key in a place of the list (0 to 2) of an action.</summary>
    public static void Put(string id, int slot, string key)
    {
        List<string> list = KeysOf(id).ToList();
        if (slot < list.Count) list[slot] = key; else list.Add(key);
        Set(id, list);
    }

    public static void Drop(string id, string key) => Set(id, KeysOf(id).Where(k => k != key));

    /// <summary>Back to the first keys. Other actions that took them lose them;
    /// returns the names of the ones left without a key.</summary>
    public static List<string> Reset(string id)
    {
        var lost = new List<string>();
        Prefs.Now.Keys.Remove(id);
        foreach (string key in ById[id].Default)
            foreach (Shortcut o in Clashes(id, key))
            {
                Drop(o.Id, key);
                if (KeysOf(o.Id).Count > 0) continue;
                if (o.Id == "back") Prefs.Now.Keys.Remove("back");
                else lost.Add(o.Name);
            }
        return lost;
    }
}
