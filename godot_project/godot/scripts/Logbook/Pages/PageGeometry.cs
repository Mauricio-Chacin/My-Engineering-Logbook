using Godot;

namespace MyEngineeringLogbook.Logbook.Pages;

/// <summary>
/// Sizes of a logbook page, in PAGE UNITS. Everything on a page (text, drawings,
/// pictures) is stored in these units; the 3D page and the PDF only scale them.
/// 700 x 980 has the same shape as the 3D page (A5-like, 1 : 1.4).
/// </summary>
public static class PageGeometry
{
    public const float Width = 700f;
    public const float Height = 980f;
    public static readonly Vector2 Size = new(Width, Height);

    /// <summary>Distance between two ruled lines. Text lines snap to this grid.</summary>
    public const float Rule = 30f;
    /// <summary>The top band is left free for the washi-tape toolbar.</summary>
    public const float FirstRuleY = 120f;
    public const float LastRuleY = 840f;
    public const float MarginX = 66f;        // red margin line
    public const float TextLeft = 80f;
    public const float TextRight = 652f;
    public const float SymbolsY = 870f;       // electronic-symbols strip
    public const float CornerSize = 70f;      // folded corner (page-turn button)

    public static float TextWidth => TextRight - TextLeft;
    /// <summary>Number of text lines that fit on a page.</summary>
    public static int LinesPerPage => (int)((LastRuleY - FirstRuleY) / Rule);

    public static bool IsLeftPage(int page) => page % 2 == 0;

    /// <summary>Folded corner: bottom-left on left pages, bottom-right on right pages.</summary>
    public static bool HitsTurnCorner(int page, Vector2 p)
    {
        float dy = Height - p.Y;
        float dx = IsLeftPage(page) ? p.X : Width - p.X;
        return dx >= 0 && dy >= 0 && dx + dy < CornerSize * 1.4f;
    }
}
