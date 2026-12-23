using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// A small keyboard and mouse. Keys that do something have the color of their
/// group; the keys of the action under the mouse light up in gold.
/// </summary>
public partial class KeyboardPicture : Control, ISays
{
    private const float Row = 43, KeyH = 38, Pad = 12, Gap = 5;

    /// <summary>The label of each key, its width, and its name in Shortcuts ("" = an empty place).</summary>
    private static readonly (string Label, float Wide, string Key)[][] Rows =
    {
        new[] { ("Esc", 1.4f, "Esc"), ("", 4.3f, ""), ("PgUp", 1.5f, "Page Up"), ("PgDn", 1.5f, "Page Down"), ("Home", 1.5f, "Home"), ("End", 1.3f, "End"), ("Del", 1.3f, "Delete") },
        Letters("`1234567890-=").Append(("Back", 1.8f, "Backspace")).ToArray(),
        Letters("QWERTYUIOP[]").Prepend(("Tab", 1.5f, "Tab")).Append(("\\", 1.3f, "\\")).ToArray(),
        Letters("ASDFGHJKL;'").Prepend(("Caps", 1.8f, "Caps")).Append(("Enter", 2f, "Enter")).ToArray(),
        Letters("ZXCVBNM,./").Prepend(("Shift", 2.3f, "Shift")).Append(("↑", 1f, "↑")).Append(("Shift", 1.5f, "Shift")).ToArray(),
        new[] { ("Ctrl", 1.6f, "Ctrl"), ("Alt", 1.4f, "Alt"), ("Space", 5.6f, "Space"), ("Alt", 1.4f, "Alt"), ("←", 1f, "←"), ("↓", 1f, "↓"), ("→", 1f, "→") },
    };
    private static IEnumerable<(string, float, string)> Letters(string all) => all.Select(c => (c.ToString(), 1f, c.ToString()));

    /// <summary>The key under the mouse changed (null = none).</summary>
    public event Action<string> Pointed;
    private string _under;
    private HashSet<string> _lit = new();

    public override void _Ready() => CustomMinimumSize = new Vector2(0, Rows.Length * Row + 2 * Pad - Gap + 164);

    /// <summary>Lights up these keys ("Ctrl+Z" lights Ctrl and Z).</summary>
    public void Light(IEnumerable<string> keys)
    {
        var lit = keys.SelectMany(Parts).ToHashSet();
        if (lit.SetEquals(_lit)) return;
        _lit = lit;
        QueueRedraw();
    }

    private static IEnumerable<string> Parts(string key)
    {
        string last = Shortcuts.Bare(key);
        return key[..^last.Length].Split('+', StringSplitOptions.RemoveEmptyEntries).Append(last);
    }

    /// <summary>The actions that use a key, alone or with Ctrl, Alt or Shift.</summary>
    public static List<Shortcut> UsersOf(string key) => Shortcuts.ById.Values.Where(s => Shortcuts.KeysOf(s.Id).Any(k => Parts(k).Contains(key))).ToList();

    private IEnumerable<(Rect2 Place, string Label, string Key)> Keys()
    {
        for (int r = 0; r < Rows.Length; r++)
        {
            float total = Rows[r].Sum(k => k.Wide), unit = (Size.X - 2 * Pad - Gap * (Rows[r].Length - 1)) / total, x = Pad;
            foreach (var (label, wide, key) in Rows[r])
            {
                if (key != "") yield return (new Rect2(x, Pad + r * Row, wide * unit, KeyH), label, key);
                x += wide * unit + Gap;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        Vector2 m = GetLocalMousePosition();
        string under = GetViewport().GuiGetHoveredControl() == this ? Keys().FirstOrDefault(k => k.Place.HasPoint(m)).Key : null;
        if (under == _under) return;
        _under = under;
        Pointed?.Invoke(under);
        QueueRedraw();
    }

    public string SayAt(Vector2 mouse) => _under == null ? "Your keys" : $"{_under}: {string.Join(", ", UsersOf(_under).Take(3).Select(s => s.Name).DefaultIfEmpty("free"))}";

    public override void _Draw()
    {
        DrawStyleBox(Box(Ink, 0, 12), new Rect2(0, 0, Size.X, Rows.Length * Row + 2 * Pad - Gap));
        foreach (var (place, label, key) in Keys())
        {
            Shortcut user = key is "Ctrl" or "Shift" or "Alt" ? null : UsersOf(key).FirstOrDefault();
            bool lit = _lit.Contains(key) || key == _under;
            DrawStyleBox(Box(lit ? Gold : user?.Group.Back ?? new Color("5A5660"), 0, 5), place);
            DrawString(Body, place.Position + new Vector2(0, 25), label, HorizontalAlignment.Center, place.Size.X, 15, lit ? Ink : user?.Group.Text ?? Cream);
        }
        // the mouse
        DrawSetTransform(new Vector2(0, Rows.Length * Row + 2 * Pad + 6));
        Color On(params string[] names) => names.Any(_lit.Contains) ? Gold : Cream;
        Shape(Curve(new(8, 64), new(104, 64), new(104, 90), new(100, 122), new(82, 140), new(56, 146), new(30, 140), new(12, 122), new(8, 90)), Cream);
        Shape(Curve(new(52, 6), new(34, 9), new(18, 22), new(10, 40), new(8, 60), new(52, 60)), On("Left click"));
        Shape(Curve(new(60, 6), new(78, 9), new(94, 22), new(102, 40), new(104, 60), new(60, 60)), On("Right click"));
        DrawStyleBox(Box(On("Wheel up", "Wheel down", "Middle click") == Gold ? Gold : new Color("7FB1BD"), 4, 10), new Rect2(44, 18, 24, 36));
    }

    private static Vector2[] Curve(params Vector2[] p) => p;

    private void Shape(Vector2[] p, Color fill)
    {
        DrawColoredPolygon(p, fill);
        DrawPolyline(p.Append(p[0]).Append(p[1]).ToArray(), Ink, 4, true);
    }
}
