using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// A drop-down made of folded paper strips: when it opens, the strips unfold
/// one after another like an accordion, each tilted slightly the other way.
/// </summary>
public partial class AccordionMenu : VBoxContainer
{
    private readonly List<(Button button, Func<bool> active)> _options = new();
    private readonly List<Control> _strips = new();

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", -2);
        Visible = false;
        ZIndex = 10;
    }

    /// <summary>Adds a choice. "active" (optional) highlights the current one.</summary>
    public Button AddOption(string label, Action onPick, Func<bool> active = null, Font font = null, int fontSize = 22)
    {
        var b = new Button { Text = label, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(290, 54) };
        PaperStyle.Chip(b);
        if (font != null) b.AddThemeFontOverride("font", font);
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.Pressed += () => { onPick(); Close(); };
        _options.Add((b, active));
        AddStrip(b);
        return b;
    }

    /// <summary>Adds any control (for example a text field) as a strip.</summary>
    public void AddStrip(Control c)
    {
        AddChild(c);
        _strips.Add(c);
    }

    public void Open()
    {
        Visible = true;
        int n = 0;
        for (int i = 0; i < _strips.Count; i++)
        {
            Control s = _strips[i];
            s.PivotOffset = new Vector2(0, 0);
            s.Scale = new Vector2(1, 0.05f);
            s.Rotation = (i % 2 == 0 ? -1 : 1) * 0.018f;
            Tween t = CreateTween();
            t.TweenProperty(s, "scale", Vector2.One, 0.16f).SetDelay(0.045f * n++)
             .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        foreach (var (button, active) in _options)
            button.AddThemeStyleboxOverride("normal", PaperStyle.Box(active?.Invoke() == true ? PaperStyle.Coral : StripColor(button)));
    }

    private Color StripColor(Control c) => _strips.IndexOf(c) % 2 == 0 ? PaperStyle.Paper : PaperStyle.PaperDark;

    public void Close() => Visible = false;

    /// <summary>Removes every strip (used to rebuild a menu whose choices changed).</summary>
    public void Clear()
    {
        foreach (Control c in _strips) { RemoveChild(c); c.QueueFree(); }
        _strips.Clear();
        _options.Clear();
    }
}
