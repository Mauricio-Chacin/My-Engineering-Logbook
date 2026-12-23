using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>SettingsScreen, part 3: the list of shortcuts, giving an action a new
/// key, and the questions the computer asks.</summary>
public partial class SettingsScreen
{
    /// <summary>The question on the screen: press a key / that key is taken / keep this picture?</summary>
    private enum Ask { Nothing, Key, Taken, Keep }
    private Ask _ask;
    private string _action = "", _key = "", _warning = "";      // the action that gets a key, the key, why not
    private int _slot;                                          // which of its keys (0 to 2)
    private string _find = "";
    private KeyboardPicture _keyboard;
    private Label _info;

    // ------------------------------------------------------------ the list

    private void BuildFind(VBoxContainer column)
    {
        var margin = Add(column, new MarginContainer());
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_left", 12);
        var find = Add(margin, new LineEdit { PlaceholderText = "Find an action or a key", Text = _find, CustomMinimumSize = new Vector2(0, 50), ContextMenuEnabled = false, ClearButtonEnabled = false });
        find.AddThemeStyleboxOverride("normal", Box(Paper, 3, 26, null, 22, 4));
        StyleBoxFlat focus = Box(Colors.Transparent, 5, 28);
        focus.DrawCenter = false;
        focus.BorderColor = Teal2;
        find.AddThemeStyleboxOverride("focus", focus);
        find.AddThemeFontOverride("font", Body);
        find.AddThemeFontSizeOverride("font_size", T(21));
        find.AddThemeColorOverride("font_color", Ink);
        find.AddThemeColorOverride("caret_color", Red);
        find.AddThemeColorOverride("font_placeholder_color", Mute);
        find.TextChanged += text => { _find = text; FillKeyList(); };
    }

    private void KeyList() => FillKeyList();

    private void FillKeyList()
    {
        foreach (Node n in _items.GetChildren()) { ((Control)n).Visible = false; n.QueueFree(); }
        _rows.Clear();
        string q = _find.Trim().ToLowerInvariant();
        bool Fits(Shortcut s) => q == "" || s.Name.ToLowerInvariant().Contains(q)
            || Shortcuts.KeysOf(s.Id).Any(k => k.ToLowerInvariant() == q || Shortcuts.Bare(k).ToLowerInvariant() == q || (q.Length > 1 && k.ToLowerInvariant().Contains(q)));
        foreach (ShortcutGroup g in Shortcuts.Groups)
        {
            Shortcut[] some = g.All.Where(Fits).ToArray();
            if (some.Length == 0) continue;
            GroupTitle(g.Name, q == "" ? g.Hint : "", g.Back);
            foreach (Shortcut s in some) KeyRow(s);
        }
        if (_rows.Count == 0) { Add(_items, Text($"Nothing is called “{_find.Trim()}”. Try a shorter word, or a key like Z.", T(22), Ink, null, true)); return; }
        if (q != "") return;
        GroupTitle("Always the same", "Like in any other app", Ink);
        foreach (var (name, keys) in Shortcuts.Fixed)
        {
            var line = KeyLine();
            foreach (string k in keys) line.AddChild(FixedKey(k, Sand));
            Row(name, "", line, false, " ");
        }
    }

    private void GroupTitle(string name, string hint, Color color)
    {
        var box = Add(_items, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        StyleBoxFlat b = Box(Colors.Transparent, 0, 0, null, 12, 4);
        b.BorderColor = color;
        b.BorderWidthBottom = 4;
        b.ContentMarginTop = 18;
        box.AddThemeStyleboxOverride("panel", b);
        var line = Add(box, new HBoxContainer());
        line.AddThemeConstantOverride("separation", 16);
        Add(line, Heading(name));
        if (hint == "") return;
        Label l = Add(line, Text(hint, T(19), Mute, null, true));
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Bottom;
    }

    private static HBoxContainer KeyLine()
    {
        var line = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        line.AddThemeConstantOverride("separation", 10);
        return line;
    }

    private void KeyRow(Shortcut s)
    {
        IReadOnlyList<string> keys = Shortcuts.KeysOf(s.Id);
        var line = KeyLine();
        for (int i = 0; i < keys.Count; i++)
        {
            int slot = i;
            line.AddChild(Key(keys[i], () => AskKey(s.Id, slot), $"{s.Name}: {keys[i]}. Click to change it"));
        }
        if (keys.Count == 0)
        {
            bool lost = s.Default.Length > 0;
            line.AddChild(Key(lost ? "No key" : "Add a key", () => AskKey(s.Id, 0), $"{s.Name}: no key. Click to add one", true, lost));
        }
        else if (keys.Count < Shortcuts.MaxKeys) line.AddChild(Key("+", () => AskKey(s.Id, keys.Count), $"{s.Name}: add another key", true));
        Button back = IconButton("undo", () => Change(() =>
        {
            List<string> lost = Shortcuts.Reset(s.Id);
            Note($"{s.Name} is back to {(s.Default.Length > 0 ? string.Join(" or ", s.Default) : "no key")}{Lost(lost)}");
        }), "Back to the first key", false);
        if (Shortcuts.IsDefault(s.Id)) { back.Modulate = Colors.Transparent; back.Disabled = true; back.FocusMode = Control.FocusModeEnum.None; back.MouseFilter = Control.MouseFilterEnum.Ignore; }
        line.AddChild(back);
        Row(s.Name, "", line, false, s.Id);
    }

    private static string Lost(List<string> names) => names.Count > 0 ? $". {string.Join(" and ", names)} has no key now." : "";

    // ------------------------------------------------------------ the keyboard picture

    private void KeySide(VBoxContainer side)
    {
        Add(side, Heading("Your keys"));
        _keyboard = Add(side, new KeyboardPicture());
        _keyboard.Pointed += key => ShowKey(key);
        _info = Add(_keyboard, Text("", T(20), Ink, null, true));
        _info.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _info.OffsetLeft = 132;
        _info.OffsetTop = 6 * 43 + 30;
        ShowKeysOf("");
    }

    private static readonly Dictionary<string, string> Places = new()
        { ["room"] = "the room", ["board"] = "the board", ["shelf"] = "the bookshelf", ["book"] = "the logbook", ["custom"] = "the custom tools", ["loria"] = "Loria’s box" };

    /// <summary>The mouse is on an action of the list: its keys light up.</summary>
    private void ShowKeysOf(string action)
    {
        if (!Shortcuts.ById.TryGetValue(action, out Shortcut s))
        {
            _keyboard.Light(Array.Empty<string>());
            _info.Text = "Colored keys do something. Point at a key to see what, or at an action to see its keys.";
            return;
        }
        IReadOnlyList<string> keys = Shortcuts.KeysOf(action);
        _keyboard.Light(keys);
        _info.Text = $"{s.Name}\n{(keys.Count > 0 ? string.Join(" or ", keys) : "No key yet.")}\nWorks in: {(s.On.Length > 4 ? "the whole app" : string.Join(", ", s.On.Select(p => Places[p])))}.";
    }

    /// <summary>The mouse is on a key of the picture: what it does.</summary>
    private void ShowKey(string key)
    {
        if (key == null) { ShowKeysOf(""); return; }
        List<Shortcut> users = KeyboardPicture.UsersOf(key);
        string All(Shortcut s) => string.Join(" or ", Shortcuts.KeysOf(s.Id).Where(k => k.Split('+').Contains(key)));
        _info.Text = key + "\n" + (users.Count == 0 ? "This key is free." : string.Join("\n", users.Take(4).Select(s => $"{s.Name}: {All(s)}")) + (users.Count > 4 ? $"\nand {users.Count - 4} more" : ""));
    }

    // ------------------------------------------------------------ a new key

    private void AskKey(string action, int slot)
    {
        _action = action;
        _slot = slot;
        _warning = "";
        _ask = Ask.Key;
        Render();
    }

    private string OldKey => _slot < Shortcuts.KeysOf(_action).Count ? Shortcuts.KeysOf(_action)[_slot] : null;

    /// <summary>Every key, button and wheel goes here while "Press the new key" is on screen.</summary>
    private void Listen(InputEvent ev)
    {
        if (ev is InputEventMouseMotion) return;
        // the left button still clicks Cancel and Remove
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } click && _askButtons.Any(b => b.GetGlobalRect().HasPoint(_stage.GetGlobalMousePosition()))) return;
        GetViewport().SetInputAsHandled();
        if (!ev.IsPressed() || ev.IsEcho() || Shortcuts.NameOf(ev) is not { } key) return;
        if (key == "Esc" && !Shortcuts.ById[_action].Default.Contains("Esc")) { Cancel(); return; }
        if (key == OldKey) { Cancel(); return; }
        TryKey(key);
    }

    private void Cancel()
    {
        _ask = Ask.Nothing;
        Render();
    }

    private void TryKey(string key)
    {
        _key = key;
        _warning = Shortcuts.Refuse(_action, key) ?? "";
        if (_warning != "") { Speaker.Say(_warning); Render(); return; }
        if (Shortcuts.Clashes(_action, key).Count > 0)
        {
            _ask = Ask.Taken;
            Say("clash");
            Render();
            return;
        }
        Give(Array.Empty<Shortcut>());
    }

    /// <summary>Gives the key to the action, and takes it from the others.</summary>
    private void Give(IEnumerable<Shortcut> from) => Change(() =>
    {
        _ask = Ask.Nothing;
        var lost = new List<string>();
        foreach (Shortcut o in from)
        {
            Shortcuts.Drop(o.Id, _key);
            if (Shortcuts.KeysOf(o.Id).Count == 0) lost.Add(o.Name);
        }
        Shortcuts.Put(_action, _slot, _key);
        Note($"{Shortcuts.ById[_action].Name} is now {_key}{Lost(lost)}");
    }, "key");

    /// <summary>The two actions exchange their keys.</summary>
    private void Swap(Shortcut other) => Change(() =>
    {
        _ask = Ask.Nothing;
        string old = OldKey;
        int place = Shortcuts.KeysOf(other.Id).ToList().IndexOf(_key);
        Shortcuts.Put(_action, _slot, _key);
        Shortcuts.Put(other.Id, place, old);
        Note($"Swapped: {Shortcuts.ById[_action].Name} is {_key}, {other.Name} is {old}");
    }, "key");

    /// <summary>Can they exchange keys? Not if the old key means something else for the other one.</summary>
    private bool CanSwap(List<Shortcut> with) => with.Count == 1 && OldKey is { } old && Shortcuts.Refuse(with[0].Id, old) == null
        && Shortcuts.Clashes(with[0].Id, old).All(o => o.Id == _action);

    // ------------------------------------------------------------ the picture: keep it?

    private (ScreenMode Mode, string Resolution) _oldPicture;
    private double _keepLeft;
    private Label _count;

    /// <summary>A new window mode or size goes back by itself after 10 seconds, in case
    /// this screen can't show it.</summary>
    private void ChangePicture(Action change, string say)
    {
        if (_ask != Ask.Keep) _oldPicture = (G.Mode, G.Resolution);
        _ask = Ask.Keep;
        _keepLeft = 10;
        Change(change, say);
        Fit();
        Render();
    }

    private void CountDown(double delta)
    {
        if (_ask != Ask.Keep) return;
        _keepLeft -= delta;
        if (_keepLeft <= 0) { GoBackToOldPicture(); return; }
        _count.Text = Mathf.CeilToInt(_keepLeft).ToString();
    }

    private void GoBackToOldPicture()
    {
        _ask = Ask.Nothing;
        Change(() => (G.Mode, G.Resolution) = _oldPicture);
    }

    // ------------------------------------------------------------ the question on the screen

    private readonly List<Button> _askButtons = new();

    private void BuildAsk()
    {
        _askButtons.Clear();
        _count = null;
        if (_ask == Ask.Nothing) return;
        var veil = Add(_screen, new ColorRect { Color = new Color(0.12f, 0.08f, 0.06f, 0.62f), MouseFilter = Control.MouseFilterEnum.Stop });
        Fill(veil);
        var middle = Add(veil, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        Fill(middle, 0, 0, 0, 68);
        float wide = Mathf.Min(720, _stage.Size.X - 120);
        var card = Add(middle, new PanelContainer { CustomMinimumSize = new Vector2(wide, 0) });
        card.AddThemeStyleboxOverride("panel", Box(Cream, 4, 14, new Vector2(12, 13), 4, 4));
        var all = Add(card, new VBoxContainer());
        all.AddThemeConstantOverride("separation", 0);
        Shortcut s = Shortcuts.ById.GetValueOrDefault(_action);

        Label title = Add(all, Text(_ask switch { Ask.Key => s.Name, Ask.Taken => "That key is taken", _ => "Keep this picture?" }, 26, Cream, Title));
        StyleBoxFlat head = Box(Red, 0, 0, null, 22, 9);
        head.CornerRadiusTopLeft = head.CornerRadiusTopRight = 10;
        title.AddThemeStyleboxOverride("normal", head);
        var pad = Add(all, new MarginContainer());
        foreach (string n in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) pad.AddThemeConstantOverride(n, 28);
        var body = Add(pad, new VBoxContainer());
        body.AddThemeConstantOverride("separation", 20);

        void Line(string text, Color color, bool bold = false)
        {
            Label l = Add(body, Text(text, T(23), color, bold ? Bold : Body, true));
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.CustomMinimumSize = new Vector2(wide - 80, 0);
        }
        Label Big(string text)
        {
            Label l = Add(body, Text(text, 46, Ink, Bold));
            l.AddThemeStyleboxOverride("normal", Box(Paper, 5, 16, new Vector2(0, 10), 30, 14));
            l.CustomMinimumSize = new Vector2(130, 100);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.VerticalAlignment = VerticalAlignment.Center;
            l.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            return l;
        }
        var buttons = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("h_separation", 14);
        buttons.AddThemeConstantOverride("v_separation", 14);
        void Answer(string text, Action pressed, bool red = false, bool off = false)
        {
            Button b = Add(buttons, Push(text, pressed, red));
            b.Disabled = off;
            if (off) b.Modulate = new Color(1, 1, 1, 0.45f);
            _askButtons.Add(b);
        }

        switch (_ask)
        {
            case Ask.Key:
                Line("Press the new key, or use a mouse button or the wheel.", Ink);
                Big(OldKey ?? "?");
                if (_warning != "") Line(_warning, Red, true);
                Answer("Cancel", Cancel);
                if (OldKey is { } old && !Shortcuts.Needed(_action))
                    Answer("Remove this key", () => Change(() => { _ask = Ask.Nothing; Shortcuts.Drop(_action, old); Note($"{old} removed from {s.Name}"); }));
                break;
            case Ask.Taken:
                List<Shortcut> with = Shortcuts.Clashes(_action, _key);
                string names = string.Join(" and ", with.Select(o => o.Name));
                bool swap = CanSwap(with), needed = with.Any(o => Shortcuts.Needed(o.Id));
                Big(_key);
                Line($"{_key} is already used for “{names}”.", Ink);
                if (swap) Answer("Swap them", () => Swap(with[0]), true);
                Answer($"Use it for “{s.Name}”", () => Give(with), !swap, needed);
                Answer("Try another key", () => AskKey(_action, _slot));
                if (swap) Line($"Swap: “{names}” gets {OldKey}.", Mute);
                else if (needed) Line($"“{names}” needs at least one key.", Mute);
                break;
            default:
                Line("If you can’t see this well, wait and it goes back by itself.", Ink);
                _count = Big("10");
                Answer("Keep it", () => { _ask = Ask.Nothing; Render(); }, true);
                Answer("Go back", GoBackToOldPicture);
                break;
        }
        body.AddChild(buttons);
        if (_ask != Ask.Key) _askButtons.FirstOrDefault(b => !b.Disabled)?.GrabFocus(true);
    }
}
