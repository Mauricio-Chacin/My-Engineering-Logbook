using System;
using Godot;
using MyEngineeringLogbook.Logbook.Text;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>A small strip under a word with a red line (click the word): what it could
/// be, and "+" for a word that is right. One row, so it hides very little of the page.</summary>
public partial class TypoStrip : HBoxContainer
{
    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 3);
        Visible = false;
    }

    /// <summary>Opens for the typo at the caret, if there is one. toScreen turns a point
    /// of the caret's page into a point of the window.</summary>
    public void ShowAtCaret(LogbookSession s, Func<Vector2, Vector2> toScreen)
    {
        Visible = false;
        TextEditor t = s.Text;
        if (t.HasSelection || Typos.At(t.CaretParagraph, t.Caret.Offset) is not { } typo) return;
        foreach (Node old in GetChildren()) { RemoveChild(old); old.QueueFree(); }
        foreach (string better in typo.Better)
            Chip(better, $"Write \"{better}\"", () => t.Replace(typo.Start, typo.End, better));
        string word = t.CaretParagraph.PlainText[typo.Start..typo.End];
        Chip("+", $"\"{word}\" is right: add it to my dictionary", () => Typos.Add(word));

        LaidLine line = t.LineOf(t.Caret with { Offset = typo.Start });
        Vector2 window = GetViewportRect().Size, size = GetCombinedMinimumSize();
        Vector2 top = toScreen(new Vector2(line.CaretX(typo.Start), line.Top)), under = toScreen(new Vector2(line.CaretX(typo.Start), line.Top + line.Height + 2));
        Position = new Vector2(Mathf.Clamp(under.X, 8, window.X - size.X - 8), under.Y + size.Y < window.Y ? under.Y : top.Y - size.Y - 4);
        Size = size;
        Visible = true;
    }

    private void Chip(string text, string tip, Action pick)
    {
        float unit = Letters.Unit(GetViewportRect().Size);
        var b = new Button { Text = text, TooltipText = tip };
        PaperStyle.Chip(b);
        b.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(18 * unit));
        foreach (string state in new[] { "normal", "hover", "pressed" })
        {
            var box = (StyleBoxFlat)b.GetThemeStylebox(state);
            box.ContentMarginTop = box.ContentMarginBottom = 0;
            box.ContentMarginLeft = box.ContentMarginRight = 7 * unit;
        }
        b.Pressed += () => { Visible = false; pick(); };
        AddChild(b);
    }
}
