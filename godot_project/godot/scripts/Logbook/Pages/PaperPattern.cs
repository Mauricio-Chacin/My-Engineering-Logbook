using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.Pages;

/// <summary>
/// The printed pattern of the log pages: "lined", "graph", "dotted" or "blank"
/// (chosen in Customize > Materials > Paper). The same lines and dots are used
/// on screen (PageCanvas) and in the PDF (LatexExporter). The pattern always
/// lines up with the text rules, so writing stays on the lines / grid.
/// </summary>
public static class PaperPattern
{
    /// <summary>The current paper type (set from the saved look at start-up).</summary>
    public static string Kind = "lined";

    /// <summary>Straight rule lines (start, end) in page units.</summary>
    public static List<(Vector2 A, Vector2 B)> Lines(string kind)
    {
        var lines = new List<(Vector2, Vector2)>();
        float w = PageGeometry.Width, y0 = PageGeometry.FirstRuleY, y1 = PageGeometry.LastRuleY, step = PageGeometry.Rule;
        if (kind is "lined" or "graph")
            for (float y = y0; y <= y1 + 0.5f; y += step)
                lines.Add((new Vector2(24, y), new Vector2(w - 24, y)));
        if (kind == "graph")
            for (float x = 24; x <= w - 24 + 0.5f; x += step)
                lines.Add((new Vector2(x, y0), new Vector2(x, y1)));
        return lines;
    }

    /// <summary>Dots (dotted paper only), at every grid crossing.</summary>
    public static List<Vector2> Dots(string kind)
    {
        var dots = new List<Vector2>();
        if (kind != "dotted") return dots;
        for (float y = PageGeometry.FirstRuleY; y <= PageGeometry.LastRuleY + 0.5f; y += PageGeometry.Rule)
            for (float x = 24; x <= PageGeometry.Width - 24 + 0.5f; x += PageGeometry.Rule)
                dots.Add(new Vector2(x, y));
        return dots;
    }

    /// <summary>Blank paper has no red margin line.</summary>
    public static bool HasMargin(string kind) => kind != "blank";
}
