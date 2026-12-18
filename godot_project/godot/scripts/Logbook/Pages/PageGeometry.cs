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

    /// <summary>
    /// Where pictures, stickers and shapes may sit: below the toolbar, above the
    /// symbols strip, and away from the spine (so nothing slides into the fold).
    /// </summary>
    public static Rect2 ItemArea(int page)
    {
        const float edge = 16f, spine = 40f, top = 112f;
        float x0 = IsLeftPage(page) ? edge : spine;
        float x1 = IsLeftPage(page) ? Width - spine : Width - edge;
        return new Rect2(x0, top, x1 - x0, SymbolsY - 8f - top);
    }

    /// <summary>Moves (and if needed shrinks, keeping its shape) a box into the item area.</summary>
    public static Rect2 KeepOnPage(int page, Rect2 r)
    {
        Rect2 a = ItemArea(page);
        float k = Mathf.Min(1f, Mathf.Min(a.Size.X / r.Size.X, a.Size.Y / r.Size.Y));
        Vector2 size = r.Size * k;
        Vector2 pos = r.Position.Clamp(a.Position, a.End - size);
        return new Rect2(pos, size);
    }

    /// <summary>Folded corner hit test: bottom-left (back) or bottom-right (forward).</summary>
    public static bool HitsCorner(Vector2 p, bool bottomLeft)
    {
        float dy = Height - p.Y;
        float dx = bottomLeft ? p.X : Width - p.X;
        return dx >= 0 && dy >= 0 && dx + dy < CornerSize * 1.4f;
    }
}
