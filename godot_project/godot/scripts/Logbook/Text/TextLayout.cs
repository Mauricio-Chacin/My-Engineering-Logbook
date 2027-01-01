using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>One placed character.</summary>
public struct Glyph
{
    public int Offset;      // index inside its paragraph
    public string Ch;
    public float X;         // left edge, page units
    public float Advance;
    public TextStyle Style;
}

/// <summary>One line of text placed on a page.</summary>
public class LaidLine
{
    public int Para;             // paragraph index
    public int Start, End;       // character range [Start, End) of the paragraph
    public int Page;             // absolute page number
    public float Top, Height, Baseline;
    public float Left;           // x of the first character
    public string Mark;          // drawn before the line in a list: Bullet or "3." (null = nothing)
    public TextStyle MarkStyle;
    public bool LastOfParagraph;
    public List<Glyph> Glyphs = new();

    /// <summary>x position of the caret placed before character "offset".</summary>
    public float CaretX(int offset)
    {
        foreach (Glyph g in Glyphs)
            if (g.Offset >= offset) return g.X;
        return Glyphs.Count == 0 ? Left : Glyphs[^1].X + Glyphs[^1].Advance;
    }

    /// <summary>Character offset closest to x (for mouse clicks and up/down keys).</summary>
    public int OffsetAt(float x)
    {
        foreach (Glyph g in Glyphs)
            if (x < g.X + g.Advance / 2) return g.Offset;
        return LastOfParagraph ? End : System.Math.Max(Start, End - 1);
    }
}

/// <summary>
/// Flows the paragraphs of an entry down the ruled lines, page after page.
/// Lines snap to the ruled grid (PageGeometry.Rule); a title takes two rules.
/// When a page is full the text simply continues on the next page, which is
/// what makes the caret "jump" to the next page while typing.
/// </summary>
public static class TextLayout
{
    public const string Bullet = "•";
    public const float MarkGap = 8f;           // between a number and its line
    private const float ListIndent = 26f, NumberIndent = 36f;
    private const float TabStop = 60f;         // Tab goes to the next multiple of this
    public static bool IsSpace(string ch) => ch is " " or "\t";
    private static readonly Dictionary<(Font, int, string), float> AdvanceCache = new();

    public static float Advance(TextStyle s, string ch)
    {
        Font f = Fonts.Get(s);
        var key = (f, s.Size, ch);
        if (!AdvanceCache.TryGetValue(key, out float a))
        {
            a = f.GetStringSize(ch, HorizontalAlignment.Left, -1, s.Size).X;
            AdvanceCache[key] = a;
        }
        return a;
    }

    public static float LineHeightFor(int fontSize)
    {
        float rules = Mathf.Max(1f, Mathf.Ceil(fontSize * 1.3f / PageGeometry.Rule));
        return rules * PageGeometry.Rule;
    }

    public static List<LaidLine> Layout(Entry entry)
    {
        var lines = new List<LaidLine>();
        int page = entry.FirstPage;
        float y = PageGeometry.TextTop(page);
        int number = 0;                        // of the numbered list we are in

        for (int p = 0; p < entry.Paragraphs.Count; p++)
        {
            Paragraph para = entry.Paragraphs[p];
            List<Glyph> glyphs = Measure(para, out int maxSize);
            float h = LineHeightFor(maxSize);
            float indent = para.Kind switch { BlockKind.List => ListIndent, BlockKind.Numbered => NumberIndent, _ => 0f };
            number = para.Kind == BlockKind.Numbered ? number + 1 : 0;

            int start = 0;
            bool first = true;
            do
            {
                // Find room for this line: next page when full, and around pictures.
                float lineLeft, lineWidth;
                while (true)
                {
                    if (y + h > PageGeometry.LastRuleY + 0.5f)   // page full: next page
                    {
                        page++;
                        y = PageGeometry.FirstRuleY;
                    }
                    (lineLeft, lineWidth) = FreeSpan(entry, page, y, h, PageGeometry.TextLeft + indent, PageGeometry.TextRight);
                    if (lineWidth >= MinLineWidth) break;
                    y += PageGeometry.Rule;                       // a picture fills this line: skip it
                }
                int end = Wrap(glyphs, start, lineWidth);
                var line = new LaidLine
                {
                    Para = p, Page = page, Top = y, Height = h, Baseline = y + h - 7f,
                    Start = start < glyphs.Count ? glyphs[start].Offset : para.Length,
                    End = end < glyphs.Count ? glyphs[end].Offset : para.Length,
                    Mark = !first ? null : para.Kind switch { BlockKind.List => Bullet, BlockKind.Numbered => number + ".", _ => null },
                    MarkStyle = para.Runs[0].Style with { Highlight = null, Underline = false },
                    LastOfParagraph = end >= glyphs.Count,
                };
                Place(line, glyphs, start, end, lineLeft, lineWidth, para.Align);
                lines.Add(line);
                y += h;
                start = end;
                first = false;
            } while (start < glyphs.Count);
        }

        int lastPage = lines.Count > 0 ? lines[^1].Page : entry.FirstPage;
        foreach (Item it in entry.Items)
            lastPage = System.Math.Max(lastPage, it.Page);
        entry.PageCount = lastPage - entry.FirstPage + 1;
        return lines;
    }

    private const float MinLineWidth = 110f;   // narrower gaps next to a picture stay empty
    private const float PictureGap = 12f;      // space between a picture and the text

    /// <summary>
    /// The widest free stretch of a line (left x, width) between "left" and
    /// "right" that no picture on this page covers. Text then flows beside
    /// pictures instead of under them.
    /// </summary>
    private static (float left, float width) FreeSpan(Entry entry, int page, float top, float h, float left, float right)
    {
        var blocks = new List<(float a, float b)>();
        foreach (Item it in entry.Items)
        {
            if (it is not ImageItem img || img.Page != page) continue;
            Rect2 r = img.Rect;
            if (r.Position.Y < top + h - 4 && r.End.Y > top + 4)       // overlaps this line
                blocks.Add((r.Position.X - PictureGap, r.End.X + PictureGap));
        }
        if (blocks.Count == 0) return (left, right - left);
        blocks.Sort((x, y) => x.a.CompareTo(y.a));

        float bestL = left, bestW = 0, cursor = left;
        foreach (var (a, b) in blocks)
        {
            if (a - cursor > bestW) { bestL = cursor; bestW = a - cursor; }
            cursor = Mathf.Max(cursor, b);
        }
        if (right - cursor > bestW) { bestL = cursor; bestW = right - cursor; }
        return (bestL, Mathf.Max(0, Mathf.Min(bestW, right - bestL)));
    }

    private static List<Glyph> Measure(Paragraph para, out int maxSize)
    {
        var list = new List<Glyph>();
        maxSize = 0;
        int offset = 0;
        foreach (Run run in para.Runs)
        {
            maxSize = System.Math.Max(maxSize, run.Style.Size);
            foreach (char c in run.Text)
            {
                string ch = c.ToString();
                list.Add(new Glyph { Offset = offset++, Ch = ch, Style = run.Style, Advance = c == '\t' ? 0 : Advance(run.Style, ch) });
            }
        }
        if (maxSize == 0)
            maxSize = para.Runs.Count > 0 ? para.Runs[0].Style.Size : TextStyle.Default.Size;
        return list;
    }

    /// <summary>Width of a character that starts at x (from the left of its line):
    /// a tab reaches the next tab stop, so columns line up.</summary>
    private static float WidthAt(Glyph g, float x) => g.Ch == "\t" ? (Mathf.Floor((x + 6f) / TabStop) + 1) * TabStop - x : g.Advance;

    /// <summary>Returns the index where the line starting at "start" must end.</summary>
    private static int Wrap(List<Glyph> g, int start, float width)
    {
        float x = 0;
        int lastSpace = -1;
        for (int i = start; i < g.Count; i++)
        {
            if (IsSpace(g[i].Ch)) lastSpace = i;
            x += WidthAt(g[i], x);
            if (x > width && i > start)
                return lastSpace >= start ? lastSpace + 1 : i;   // break after a space, else mid-word
        }
        return g.Count;
    }

    private static void Place(LaidLine line, List<Glyph> g, int start, int end, float left, float width, TextAlign align)
    {
        float used = 0;
        for (int i = start; i < end; i++) used += WidthAt(g[i], used);
        if (end > start && g[end - 1].Ch == " ") used -= g[end - 1].Advance;   // ignore trailing space

        float x = align switch
        {
            TextAlign.Center => left + (width - used) / 2,
            TextAlign.Right => left + width - used,
            _ => left,
        };
        line.Left = x;
        for (int i = start; i < end; i++)
        {
            Glyph gl = g[i];
            gl.X = x;
            gl.Advance = WidthAt(gl, x - line.Left);
            x += gl.Advance;
            line.Glyphs.Add(gl);
        }
    }
}
