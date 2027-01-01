using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Text;

namespace MyEngineeringLogbook.Logbook.Pages;

/// <summary>
/// Draws ONE logbook page: the paper (ruled lines, margin, electronic-symbols
/// strip, page number, folded corner) and then its content (text, drawings,
/// shapes, pictures, stickers, caret and selection).
///
/// It lives inside a SubViewport whose image is shown on the 3D page, so the
/// page is real 3D paper (it bends with the page flip) but is drawn with
/// simple 2D calls. It only redraws when something changed (no per-frame work).
/// </summary>
public partial class PageCanvas : Control
{
    /// <summary>Highlights are see-through so the text under them stays crisp.</summary>
    public const float HighlightAlpha = 0.55f;

    public int PageNumber;
    public LogbookSession Session;
    public bool ShowCaret;
    /// <summary>Folded corners: back = bottom-left, forward = bottom-right.</summary>
    public bool ShowBack, ShowForward;
    /// <summary>A loose sheet (the story of a finished logbook): no page number,
    /// no symbols strip, no shade toward a spine.</summary>
    public bool Sheet;
    /// <summary>Where this page's pictures are (null = the logbook in use).</summary>
    public string ImagesDir;
    /// <summary>True while the Log shows one page at a time: corner arrows are drawn horizontal.</summary>
    public static bool FlatArrows;

    private static readonly Color Paper = new("FFFDF8");
    private static readonly Color RuleColor = new(0.50f, 0.69f, 0.74f, 0.45f);
    private static readonly Color MarginColor = new(0.85f, 0.46f, 0.53f, 0.55f);
    private static readonly Color Taupe = new("A68577");
    private static readonly Color Red = new("A93A38");
    private static readonly Color Flap = new("E8DBC3");
    private static readonly Color SelectionColor = new(0.18f, 0.46f, 0.56f, 0.22f);

    private static Texture2D _symbols;
    private static Font _numberFont;
    private static readonly Dictionary<string, Texture2D> Textures = new();

    public override void _Ready()
    {
        _symbols ??= GD.Load<Texture2D>("res://assets/textures/logbook/margin_symbols.png");
        _numberFont ??= new FontVariation
        {
            BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"),
            VariationTransform = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero),
        };
        Size = PageGeometry.Size;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        DrawPaper();
        if (Session == null) return;
        foreach (Item it in Session.ItemsOn(PageNumber))
            DrawFill(it);                            // under the text, so you can write inside a shape
        DrawFill(Session.Items.Preview);
        DrawSelection();
        foreach (LaidLine line in Session.LinesOn(PageNumber))
            DrawTextLine(line);
        foreach (Item it in Session.ItemsOn(PageNumber))
            DrawItem(it);
        if (Session.Items.Preview is { } prev && prev.Page == PageNumber)
            DrawItem(prev);
        DrawTypos();
        DrawSelectedItem();
        if (Session.IsSealEndPage(PageNumber))
            DrawSeal();
        DrawCaret();
    }

    // ---- Paper ---------------------------------------------------------------

    private void DrawPaper()
    {
        float w = PageGeometry.Width, h = PageGeometry.Height;
        bool left = PageGeometry.IsLeftPage(PageNumber);
        DrawRect(new Rect2(0, 0, w, h), Paper);

        _pattern = PatternMesh(PixelsPerUnit());
        if (Sheet)
        {
            DrawMesh(_pattern, null);
            return;
        }

        // Soft shade toward the spine, so the two pages read as curved paper.
        for (int i = 0; i < 6; i++)
        {
            float x = left ? w - (i + 1) * 7 : i * 7;
            DrawRect(new Rect2(x, 0, 7, h), new Color(0.45f, 0.38f, 0.30f, 0.035f * (6 - i)));
        }

        // Paper pattern (lined / graph / dotted / blank), see PaperPattern.cs.
        // All of it is ONE prebuilt mesh, drawn with one call: drawing each dot
        // and line separately was thousands of draw calls on a big page.
        DrawMesh(_pattern, null);

        if (_symbols != null)
        {
            float sw = 520f, sh = sw * _symbols.GetHeight() / _symbols.GetWidth();
            DrawTextureRect(_symbols, new Rect2(PageGeometry.TextLeft, PageGeometry.SymbolsY, sw, sh), false);
        }

        // Page number in the right corner (left of the folded corner on right pages).
        string num = PageNumber.ToString();
        float nx = ShowForward ? w - 40 - PageGeometry.CornerSize : w - 40;
        Vector2 nsize = _numberFont.GetStringSize(num, HorizontalAlignment.Left, -1, 26);
        DrawString(_numberFont, new Vector2(nx - nsize.X, h - 30), num, HorizontalAlignment.Left, -1, 26, Taupe);

        if (PageNumber == Notebook.FirstEntryPage && BookTag.Name != "") DrawBookTag();   // the first page of the logbook

        if (ShowBack) DrawTurnCorner(true);
        if (ShowForward) DrawTurnCorner(false);
    }

    /// <summary>The logbook's tag (name + Tag No. from the bookshelf), shown on
    /// the first page: it says which logbook this is. Set by Main.</summary>
    public static (string Name, int Tag) BookTag = ("", 0);

    /// <summary>The logbook's tag, tied in the header of the first page (above the
    /// first rule, so it never covers writing): name + Tag No. from the shelf.</summary>
    private void DrawBookTag()
    {
        Font f = Logbook.UI.PaperStyle.Jost;
        float w = Mathf.Min(PageGeometry.Width - 2 * PageGeometry.MarginX, f.GetStringSize(BookTag.Name, HorizontalAlignment.Left, -1, 26).X + 210);
        var r = new Rect2(PageGeometry.Width - w - 44, PageGeometry.FirstRuleY + 4, w, PageGeometry.TagRoom - 10);
        var box = Logbook.UI.PaperStyle.Box(new Color("F5EAD4"), 2, 3);
        box.SetCornerRadiusAll(12);
        DrawStyleBox(box, r);
        Vector2 hole = r.Position + new Vector2(24, r.Size.Y / 2);
        DrawCircle(hole, 8, new Color("5C3526"));
        DrawArc(hole, 8, 0, Mathf.Tau, 16, new Color("29282A"), 1.5f, true);
        DrawLine(hole - new Vector2(6, 2), new Vector2(r.Position.X - 40, r.Position.Y - 30), new Color("A93A38"), 2.5f, true);   // the string
        DrawString(f, r.Position + new Vector2(44, r.Size.Y / 2 + 9), BookTag.Name, HorizontalAlignment.Left, w - 190, 26, new Color("29282A"));
        DrawString(f, new Vector2(r.End.X - 140, r.Position.Y + r.Size.Y / 2 + 7), $"TAG No. {BookTag.Tag:000}", HorizontalAlignment.Right, 124, 17, new Color("A93A38"));
    }

    // ---- Paper pattern mesh (cached) ------------------------------------------

    private ArrayMesh _pattern;                      // the one on this page (kept while it is shown)
    private static ArrayMesh _lastPattern;
    private static string _patternKey = "";

    /// <summary>Real pixels for one page unit, across and down.</summary>
    private Vector2 PixelsPerUnit()
    {
        if (GetViewport() is SubViewport v) return (Vector2)v.Size / PageGeometry.Size;
        Transform2D t = GetScreenTransform();
        return new Vector2(t.X.Length(), t.Y.Length());
    }

    /// <summary>The paper pattern of the current page size and paper kind as one
    /// triangle mesh (rules = thin rectangles, dots = small 8-sided disks).
    /// Every line covers whole pixels ("px" = pixels per unit): all of them are equally
    /// thick and dark, and none falls between two pixels, at any zoom or logbook size.
    /// Built once, rebuilt only when the page size, the zoom or the paper changes.</summary>
    private static ArrayMesh PatternMesh(Vector2 px)
    {
        string key = $"{PageGeometry.Width}x{PageGeometry.Height}:{PaperPattern.Kind}:{px}";
        if (_lastPattern != null && key == _patternKey) return _lastPattern;
        _patternKey = key;

        var verts = new List<Vector2>();
        var colors = new List<Color>();
        void Quad(Vector2 a, Vector2 b, float width, Color c)
        {
            // from the top left corner, on a whole pixel, to the bottom right one
            bool flat = a.Y == b.Y;
            Vector2 from = (a * px).Round(), to = (b * px).Round();
            if (flat) to.Y = from.Y + Mathf.Max(1, Mathf.Round(width * px.Y)); else to.X = from.X + Mathf.Max(1, Mathf.Round(width * px.X));
            (from, to) = (from / px, to / px);
            Vector2[] q = { from, new(to.X, from.Y), to, from, to, new(from.X, to.Y) };   // two triangles
            foreach (Vector2 v in q) { verts.Add(v); colors.Add(c); }
        }
        foreach (var (a, b) in PaperPattern.Lines(PaperPattern.Kind))
            Quad(a, b, a.Y == b.Y ? 1.2f : 0.8f, RuleColor);
        var dot = new Color(RuleColor, 0.9f);
        float radius = Mathf.Max(1.8f, 1.5f / px.X);
        foreach (Vector2 p in PaperPattern.Dots(PaperPattern.Kind))
        {
            Vector2 d = ((p * px).Round() + Vector2.One * 0.5f) / px;
            for (int k = 0; k < 8; k++)   // a disk = 8 thin triangles around its center
            {
                verts.Add(d); colors.Add(dot);
                verts.Add(d + Vector2.FromAngle(Mathf.Tau * k / 8f) * radius); colors.Add(dot);
                verts.Add(d + Vector2.FromAngle(Mathf.Tau * (k + 1) / 8f) * radius); colors.Add(dot);
            }
        }
        if (PaperPattern.HasMargin(PaperPattern.Kind))
            Quad(new Vector2(PageGeometry.MarginX, PageGeometry.FirstRuleY - PageGeometry.Rule),
                 new Vector2(PageGeometry.MarginX, PageGeometry.LastRuleY), 1.5f, MarginColor);

        _lastPattern = new ArrayMesh();
        if (verts.Count == 0) return _lastPattern;      // blank paper: nothing to draw
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        _lastPattern.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return _lastPattern;
    }

    /// <summary>Folded-in corner with an arrow: the page-turn button.</summary>
    private void DrawTurnCorner(bool left)
    {
        float h = PageGeometry.Height, c = PageGeometry.CornerSize, w = PageGeometry.Width;
        Vector2 Corner(float x, float y) => left ? new Vector2(x, h - y) : new Vector2(w - x, h - y);

        DrawColoredPolygon(new[] { Corner(0, c), Corner(0, 0), Corner(c, 0) }, new Color(0.25f, 0.2f, 0.18f, 0.18f));
        var flap = new[] { Corner(0, c), Corner(c, 0), Corner(c * 0.82f, c * 0.82f) };
        DrawColoredPolygon(flap, Flap);
        DrawPolyline(new[] { flap[0], flap[1], flap[2], flap[0] }, new Color(0.35f, 0.3f, 0.27f, 0.6f), 1.5f, true);

        // Arrow pointing out of the page (back on the left, forward on the right).
        // One page at a time (split screen): a flat, horizontal arrow, so it
        // clearly says "next / previous page" (sideways), not "turn the corner".
        Vector2 a = Corner(c * 0.62f, c * 0.62f), b = Corner(c * 0.22f, c * 0.22f);
        if (FlatArrows) { a = Corner(c * 0.64f, c * 0.24f); b = Corner(c * 0.1f, c * 0.24f); }
        DrawLine(a, b, Red, 3f, true);
        Vector2 dir = (b - a).Normalized(), side = new(-dir.Y, dir.X);
        DrawLine(b, b - dir * 12 + side * 8, Red, 3f, true);
        DrawLine(b, b - dir * 12 - side * 8, Red, 3f, true);
    }

    /// <summary>The DONE stamp on the last page of a sealed entry (same art as the animation).
    /// It sits in the bottom right of the writing area of ANY page size, and gets a
    /// little smaller on small logbooks so it always fits on the paper.</summary>
    public static float StampRadius
        => 95f * Mathf.Sqrt(Mathf.Min(1f, Mathf.Min(PageGeometry.Width / 700f, PageGeometry.Height / 980f)));
    public static Vector2 StampCenter
        => new(PageGeometry.TextRight - 17f - StampRadius, PageGeometry.SymbolsY - 40f - StampRadius);
    public const float StampRotation = -0.18f;

    private void DrawSeal()
    {
        Model.Entry e = Session.Notebook.EntryAt(PageNumber);
        if (e == null || HideStampOf == e.Id) return;
        UI.StampArt.Draw(this, StampCenter, StampRadius, StampRotation, e.Id, e.Created);
    }

    /// <summary>While the stamp animation plays, the page hides its own copy.</summary>
    public static int HideStampOf = -1;

    // ---- Text ------------------------------------------------------------------

    private void DrawTextLine(LaidLine line)
    {
        if (line.Mark == TextLayout.Bullet)
            DrawCircle(new Vector2(line.Left - 14, line.Baseline - line.MarkStyle.Size * 0.32f), 3.2f, new Color("29282A"));
        else if (line.Mark != null)
        {
            Font f = Fonts.Get(line.MarkStyle);
            float w = f.GetStringSize(line.Mark, HorizontalAlignment.Left, -1, line.MarkStyle.Size).X;
            DrawString(f, new Vector2(line.Left - TextLayout.MarkGap - w, line.Baseline), line.Mark, HorizontalAlignment.Left, -1, line.MarkStyle.Size, new Color(line.MarkStyle.Color));
        }
        foreach (Glyph g in line.Glyphs)
        {
            TextStyle s = g.Style;
            if (!string.IsNullOrEmpty(s.Highlight))
                DrawRect(new Rect2(g.X, line.Top + 3, g.Advance + 0.5f, line.Height - 4), new Color(s.Highlight) with { A = HighlightAlpha });
        }
        foreach (Glyph g in line.Glyphs)
        {
            TextStyle s = g.Style;
            var color = new Color(s.Color);
            if (!TextLayout.IsSpace(g.Ch)) DrawString(Fonts.Get(s), new Vector2(g.X, line.Baseline), g.Ch, HorizontalAlignment.Left, -1, s.Size, color);
            if (s.Underline)
                DrawLine(new Vector2(g.X, line.Baseline + 3), new Vector2(g.X + g.Advance, line.Baseline + 3), color, 1.5f);
        }
    }

    /// <summary>A red wave under the words that look wrong (only where you can still fix them).</summary>
    private void DrawTypos()
    {
        if (!Typos.On || !Session.CanEdit(PageNumber)) return;
        TextEditor ed = Session.Text;
        int para = -1;
        List<(int Start, int End, string[])> typos = null;
        foreach (LaidLine l in Session.LinesOn(PageNumber))
        {
            if (l.Para != para) typos = new(Typos.In(Session.Current.Paragraphs[para = l.Para].PlainText));
            foreach (var (start, end, _) in typos)
            {
                if (end <= l.Start || start >= l.End || (ed.Typing && ed.Caret == new TextPos(para, end))) continue;
                float x0 = l.CaretX(Mathf.Max(start, l.Start)), x1 = l.CaretX(Mathf.Min(end, l.End));
                var wave = new Vector2[Mathf.Max(2, Mathf.CeilToInt((x1 - x0) / 3) + 1)];
                for (int i = 0; i < wave.Length; i++)
                    wave[i] = new Vector2(Mathf.Min(x0 + 3 * i, x1), l.Baseline + (i % 2 == 0 ? 3.5f : 6));
                DrawPolyline(wave, Red, 1.4f, true);
            }
        }
    }

    private void DrawSelection()
    {
        TextEditor ed = Session.Text;
        if (!ed.HasSelection || !Session.CanEdit(PageNumber)) return;
        TextPos a = ed.SelStart, b = ed.SelEnd;
        foreach (LaidLine l in Session.LinesOn(PageNumber))
        {
            var ls = new TextPos(l.Para, l.Start);
            var le = new TextPos(l.Para, l.LastOfParagraph ? l.End + 1 : l.End);
            if (le < a || ls > b || (le.CompareTo(a) == 0)) continue;
            float x0 = a > ls ? l.CaretX(a.Offset) : l.Left;
            float x1 = b < le && b.Para == l.Para ? l.CaretX(b.Offset) : l.CaretX(l.End) + (l.LastOfParagraph ? 6 : 0);
            DrawRect(new Rect2(x0, l.Top + 2, x1 - x0, l.Height - 2), SelectionColor);
        }
    }

    private void DrawCaret()
    {
        if (!ShowCaret || Session.Items.Current != Tools.Tool.Text || !Session.CanEdit(PageNumber)) return;
        var (page, top, height) = Session.Text.CaretRect();
        if (page != PageNumber) return;
        DrawLine(top, top + new Vector2(0, height), Red, 2f);
    }

    // ---- Free items ---------------------------------------------------------

    private void DrawFill(Item it)
    {
        if (it is not ShapeItem { Fill: { } fill } sh || it.Page != PageNumber || sh.W < 1 || sh.H < 1) return;
        DrawColoredPolygon(ShapeOutline(sh)[..^1], new Color(fill));
    }

    private void DrawItem(Item it)
    {
        var color = new Color(it.Color);
        switch (it)
        {
            case StrokeItem s:
                var pts = new List<Vector2>(s.Points());
                if (pts.Count == 1) DrawCircle(pts[0], s.Width / 2, color);
                else DrawPolyline(pts.ToArray(), color, s.Width, true);
                break;
            case LineItem l:
                if (l.Dashed) DrawDashedLine(l.A, l.B, color, l.Width, l.Dash, true, true);
                else DrawLine(l.A, l.B, color, l.Width, true);
                if (l.Arrow && l.A.DistanceTo(l.B) > 1)
                {
                    Vector2 d = (l.B - l.A).Normalized(), n = new(-d.Y, d.X);
                    DrawColoredPolygon(new[] { l.B + d * 2, l.B - d * 16 + n * 8, l.B - d * 16 - n * 8 }, color);
                }
                break;
            case ShapeItem sh:
                DrawPolyline(ShapeOutline(sh), color, sh.Width, true);
                break;
            case ImageItem img:
                if (Load((ImagesDir ?? Model.NotebookStore.ImagesDir) + "/" + img.File) is { } tex)
                    DrawTextureRect(tex, img.Rect, false);
                break;
            case StickerItem st:
                if (Load(Model.StickerLibrary.PathOf(st.Id)) is { } stex)
                    DrawTextureRect(stex, st.Rect, false);
                break;
        }
    }

    /// <summary>Points around a shape (also used by the PDF export).</summary>
    public static Vector2[] ShapeOutline(ShapeItem sh)
    {
        Rect2 r = sh.Rect;
        switch (sh.Shape)
        {
            case ShapeKind.Rectangle:
                return new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y), r.Position };
            case ShapeKind.Triangle:
                var top = new Vector2(r.GetCenter().X, r.Position.Y);
                return new[] { top, r.End, new Vector2(r.Position.X, r.End.Y), top };
            default:                                   // ellipse and circle
                var pts = new Vector2[49];
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.Tau / 48;
                    pts[i] = r.GetCenter() + new Vector2(Mathf.Cos(a) * r.Size.X / 2, Mathf.Sin(a) * r.Size.Y / 2);
                }
                return pts;
        }
    }

    private void DrawSelectedItem()
    {
        Item sel = Session.Items.Selected;
        if (sel == null || sel.Page != PageNumber) return;
        Rect2 r = sel.Bounds().Grow(4);
        var c = new Color("2F7690");
        DrawDashedLine(r.Position, new Vector2(r.End.X, r.Position.Y), c, 2, 8);
        DrawDashedLine(new Vector2(r.End.X, r.Position.Y), r.End, c, 2, 8);
        DrawDashedLine(r.End, new Vector2(r.Position.X, r.End.Y), c, 2, 8);
        DrawDashedLine(new Vector2(r.Position.X, r.End.Y), r.Position, c, 2, 8);
        if (Session.Items.HandleRect() is { } h)
            DrawRect(h, c);
    }

    public static Texture2D Load(string path)
    {
        if (Textures.TryGetValue(path, out Texture2D t)) return t;
        if (path.StartsWith("res://"))
            t = GD.Load<Texture2D>(path);
        else
        {
            Image img = Image.LoadFromFile(path);
            t = img == null ? null : ImageTexture.CreateFromImage(img);
        }
        Textures[path] = t;
        return t;
    }
}
