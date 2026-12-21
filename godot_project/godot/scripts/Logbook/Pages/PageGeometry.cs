using Godot;

namespace MyEngineeringLogbook.Logbook.Pages;

/// <summary>
/// Sizes of a logbook page, in PAGE UNITS. Everything on a page (text, drawings,
/// pictures) is stored in these units; the 3D page and the PDF only scale them.
/// The standard page (15 x 21 cm book) is 700 x 980 units. Customize >
/// Measurements changes the page size: one unit is always the same length on
/// paper, so a smaller book has a smaller page (fewer, shorter lines) and a
/// bigger book a bigger one. The top band, margins and line spacing never change.
/// </summary>
public static class PageGeometry
{
    /// <summary>Page units per centimeter (700 units = 14.4 cm, 980 units = 20.2 cm).</summary>
    public const float UnitsPerCmX = 700f / 14.4f, UnitsPerCmY = 980f / 20.2f;
    /// <summary>The page is this much smaller than the cover (cm): cover overhang.</summary>
    public const float CoverOverhangW = 0.6f, CoverOverhangH = 0.8f;

    public static float Width { get; private set; } = 700f;
    public static float Height { get; private set; } = 980f;
    public static Vector2 Size => new(Width, Height);
    /// <summary>Page size in centimeters.</summary>
    public static float WidthCm => Width / UnitsPerCmX;
    public static float HeightCm => Height / UnitsPerCmY;

    /// <summary>Sets the page size from the logbook (cover) size in cm.</summary>
    public static void SetFromCover(float coverWcm, float coverHcm)
    {
        Width = Mathf.Round((coverWcm - CoverOverhangW) * UnitsPerCmX);
        Height = Mathf.Round((coverHcm - CoverOverhangH) * UnitsPerCmY);
        // Default font sizes grow / shrink with the page width (A5 = 1).
        Model.TextStyle.SizeScale = Mathf.Clamp(Width / 700f, 0.8f, 1.25f);
    }

    /// <summary>The page size in use, to put back later with <see cref="Restore"/>
    /// (the story sheet of a finished logbook always uses the standard page).</summary>
    public static (float w, float h, float scale) Save() => (Width, Height, Model.TextStyle.SizeScale);

    public static void Restore((float w, float h, float scale) saved)
    {
        Width = saved.w;
        Height = saved.h;
        Model.TextStyle.SizeScale = saved.scale;
    }

    /// <summary>The standard 700 x 980 page (a 15 x 21 cm logbook).</summary>
    public static void UseStandard()
    {
        Width = 700f;
        Height = 980f;
        Model.TextStyle.SizeScale = 1f;
    }

    /// <summary>Distance between two ruled lines. Text lines snap to this grid.</summary>
    public const float Rule = 30f;
    /// <summary>The top band is left free for the washi-tape toolbar.</summary>
    public const float FirstRuleY = 120f;
    /// <summary>Last ruled line: 140 units above the bottom edge (room for the symbols strip).</summary>
    public static float LastRuleY => FirstRuleY + Mathf.Floor((Height - 140f - FirstRuleY) / Rule) * Rule;
    public const float MarginX = 66f;        // red margin line

    /// <summary>The first page of the logbook starts its text 2 lines lower:
    /// the logbook's shelf tag hangs there (PageCanvas.DrawBookTag).</summary>
    public const float TagRoom = 2 * Rule;
    public static float TextTop(int page)
        => page == Model.Notebook.FirstEntryPage && PageCanvas.BookTag.Name != "" ? FirstRuleY + TagRoom : FirstRuleY;
    public const float TextLeft = 80f;
    public static float TextRight => Width - 48f;
    public static float SymbolsY => Height - 110f;       // electronic-symbols strip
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
