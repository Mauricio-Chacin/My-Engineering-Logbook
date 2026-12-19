using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>
/// Turns a TextStyle into a Godot Font. Bold and italic are made from the one
/// regular file of each font (FontVariation: "embolden" and a slant), so the
/// app ships only 3 font files and the PDF can do exactly the same.
/// </summary>
public static class Fonts
{
    public static readonly Dictionary<FontFace, string> Files = new()
    {
        [FontFace.Jost] = "res://assets/fonts/Jost-Variable.ttf",
        [FontFace.Hand] = "res://assets/fonts/Pacifico-Regular.ttf",
        [FontFace.Abril] = "res://assets/fonts/AbrilFatface-Regular.ttf",
    };

    public const float Embolden = 0.6f;   // also used by the PDF export
    public const float Slant = 0.2f;

    private static readonly Dictionary<(FontFace, bool, bool), Font> Cache = new();

    public static Font Get(TextStyle s)
    {
        var key = (s.Face, s.Bold, s.Italic);
        if (Cache.TryGetValue(key, out Font f))
            return f;

        var v = new FontVariation { BaseFont = GD.Load<FontFile>(Files[s.Face]) };
        if (s.Bold) v.VariationEmbolden = Embolden;
        if (s.Italic) v.VariationTransform = new Transform2D(new Vector2(1, 0), new Vector2(Slant, 1), Vector2.Zero);
        Cache[key] = v;
        return v;
    }

    /// <summary>The look each "Make" option gives to its paragraph.</summary>
    public static TextStyle Preset(BlockKind kind) => kind switch
    {
        // sizes follow the logbook size (TextStyle.Scaled); the max keeps a title on 2 ruled lines
        BlockKind.Title => new TextStyle { Face = FontFace.Abril, Size = TextStyle.Scaled(40, 46), Color = "#A93A38" },
        BlockKind.Subtitle => new TextStyle { Face = FontFace.Hand, Size = TextStyle.Scaled(24, 46), Color = "#2F7690" },
        _ => TextStyle.Default,
    };
}
