using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// Keeps text sharp on controls that are scaled (the toolbar is laid out in
/// page units and stretched to the size of the book). Godot draws each letter
/// at its font size and then stretches that picture, which looks blurry. Here
/// the letters are drawn for the size they really have on screen.
/// The layout does not change: only the resolution of the letters does.
/// </summary>
public static class SharpText
{
    /// <summary>Letters are drawn at twice their size on screen: thin strokes that fall
    /// between two pixels stay dark instead of turning into a grey smear.</summary>
    private const float Detail = 2f;
    private const float Step = 0.25f;                 // resolutions are rounded up to this, so few copies are made
    private static readonly Dictionary<(Font, float), Font> Copies = new();
    private static readonly Dictionary<Font, Font> Originals = new();

    /// <summary>Gives every text control under "root" fonts that fit its size on screen.</summary>
    public static void Apply(Node root)
    {
        if (root is Control c && c.HasThemeFontOverride("font"))
        {
            Font now = c.GetThemeFont("font"), sharp = For(now, PixelsPerUnit(c));
            if (sharp != now) c.AddThemeFontOverride("font", sharp);
        }
        foreach (Node child in root.GetChildren()) Apply(child);
    }

    /// <summary>Window pixels per unit of a control (its scale, its parents' and the window's).</summary>
    public static float PixelsPerUnit(CanvasItem c)
        => c.GetGlobalTransformWithCanvas().X.Length() * c.GetViewport().GetScreenTransform().X.Length();

    /// <summary>The same font, with letters drawn for "scale" pixels per unit.</summary>
    public static Font For(Font font, float scale)
    {
        Font original = Originals.GetValueOrDefault(font, font);
        float s = Mathf.Clamp(Mathf.Ceil(scale * Detail / Step - 0.01f) * Step, 1f, 8f);
        if (Copies.TryGetValue((original, s), out Font copy)) return copy;
        if (original is FontVariation v)
        {
            var variation = (FontVariation)v.Duplicate();
            variation.BaseFont = For(v.BaseFont, scale);
            copy = variation;
        }
        else if (original is FontFile f)
        {
            var file = (FontFile)f.Duplicate();
            file.Oversampling = s;
            copy = file;
        }
        else return font;
        Copies[(original, s)] = copy;
        Originals[copy] = original;
        return copy;
    }
}
