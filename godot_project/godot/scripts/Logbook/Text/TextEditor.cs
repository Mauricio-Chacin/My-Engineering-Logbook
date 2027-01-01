using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>A position in the text: paragraph index + character offset.</summary>
public readonly record struct TextPos(int Para, int Offset) : IComparable<TextPos>
{
    public int CompareTo(TextPos o) => Para != o.Para ? Para.CompareTo(o.Para) : Offset.CompareTo(o.Offset);
    public static bool operator <(TextPos a, TextPos b) => a.CompareTo(b) < 0;
    public static bool operator >(TextPos a, TextPos b) => a.CompareTo(b) > 0;
}

/// <summary>
/// The text editing logic: caret, selection, typing, deleting and formatting.
/// It only changes the Entry's paragraphs; it never draws anything. After each
/// change the owner calls Relayout() so caret positions match the new layout.
/// </summary>
public class TextEditor
{
    public Entry Entry { get; private set; }
    public List<LaidLine> Lines { get; private set; } = new();
    public TextPos Caret { get; private set; }
    public TextPos Anchor { get; private set; }          // other end of the selection
    public TextStyle TypingStyle { get; private set; } = TextStyle.Default;

    /// <summary>
    /// The "pen": text color and highlight the user picked with nothing selected.
    /// They stay for everything typed afterwards (also after clicking elsewhere)
    /// until changed. Titles and subtitles keep their own preset color.
    /// </summary>
    public string PenColor { get; private set; }
    public string PenHighlight { get; private set; }

    public bool HasSelection => Caret != Anchor;
    public TextPos SelStart => Caret < Anchor ? Caret : Anchor;
    public TextPos SelEnd => Caret < Anchor ? Anchor : Caret;

    /// <summary>Raised after any change to the text (for redraw and autosave).</summary>
    public event Action Changed;

    public void Attach(Entry entry)
    {
        Entry = entry;
        Relayout();
        var end = new TextPos(entry.Paragraphs.Count - 1, entry.Paragraphs[^1].Length);
        Caret = Anchor = end;
        TypingStyle = StyleBefore(end);
    }

    /// <summary>The caret stands after a word that is being written (so it is not marked as a typo yet).</summary>
    public bool Typing { get; private set; }

    public void Relayout() => Lines = TextLayout.Layout(Entry);

    /// <summary>After undo/redo replaced the text: re-layout and put the caret back.</summary>
    public void Restore(TextPos caret)
    {
        Relayout();
        int para = Math.Clamp(caret.Para, 0, Entry.Paragraphs.Count - 1);
        Caret = Anchor = new TextPos(para, Math.Clamp(caret.Offset, 0, Entry.Paragraphs[para].Length));
        TypingStyle = StyleBefore(Caret);
        Changed?.Invoke();
    }

    // ---- Caret placement -------------------------------------------------

    public LaidLine LineOf(TextPos pos)
    {
        LaidLine best = null;
        foreach (LaidLine l in Lines)
        {
            if (l.Para != pos.Para) continue;
            best = l;
            if (pos.Offset < l.End || l.LastOfParagraph) break;
        }
        return best;
    }

    /// <summary>Caret page and point (x, line top) for drawing it.</summary>
    public (int page, Vector2 top, float height) CaretRect()
    {
        LaidLine l = LineOf(Caret);
        return (l.Page, new Vector2(l.CaretX(Caret.Offset), l.Top + 4), l.Height - 6);
    }

    /// <summary>Puts the caret where the user clicked (page units).</summary>
    public void PlaceAt(int page, Vector2 p, bool extend)
    {
        LaidLine hit = null;
        foreach (LaidLine l in Lines)
        {
            if (l.Page != page) continue;
            hit = l;                                     // last line above the click so far
            if (p.Y < l.Top + l.Height) break;
        }
        TextPos pos = hit == null
            ? (page < Entry.FirstPage ? new TextPos(0, 0) : EndPos())
            : new TextPos(hit.Para, hit.OffsetAt(p.X));
        MoveTo(pos, extend);
    }

    private TextPos EndPos() => new(Entry.Paragraphs.Count - 1, Entry.Paragraphs[^1].Length);

    private void MoveTo(TextPos pos, bool extend)
    {
        Typing = false;
        Caret = pos;
        if (!extend) Anchor = pos;
        TypingStyle = WithPen(StyleBefore(pos), Entry.Paragraphs[pos.Para].Kind);
        Changed?.Invoke();
    }

    public void MoveLeft(bool extend)
    {
        if (HasSelection && !extend) { MoveTo(SelStart, false); return; }
        if (Caret.Offset > 0) MoveTo(Caret with { Offset = Caret.Offset - 1 }, extend);
        else if (Caret.Para > 0) MoveTo(new TextPos(Caret.Para - 1, Entry.Paragraphs[Caret.Para - 1].Length), extend);
    }

    public void MoveRight(bool extend)
    {
        if (HasSelection && !extend) { MoveTo(SelEnd, false); return; }
        if (Caret.Offset < Entry.Paragraphs[Caret.Para].Length) MoveTo(Caret with { Offset = Caret.Offset + 1 }, extend);
        else if (Caret.Para < Entry.Paragraphs.Count - 1) MoveTo(new TextPos(Caret.Para + 1, 0), extend);
    }

    public void MoveVertical(int dir, bool extend)
    {
        LaidLine cur = LineOf(Caret);
        int i = Lines.IndexOf(cur) + dir;
        if (i < 0 || i >= Lines.Count) return;
        float x = cur.CaretX(Caret.Offset);
        MoveTo(new TextPos(Lines[i].Para, Lines[i].OffsetAt(x)), extend);
    }

    public void MoveLineEdge(bool end, bool extend)
    {
        LaidLine l = LineOf(Caret);
        int off = end ? (l.LastOfParagraph ? l.End : l.End - 1) : l.Start;
        MoveTo(Caret with { Offset = off }, extend);
    }

    public void SelectAll()
    {
        Anchor = new TextPos(0, 0);
        Caret = EndPos();
        Changed?.Invoke();
    }

    // ---- Typing and deleting ---------------------------------------------

    /// <summary>Types text at the caret. It may have several lines (a paste).</summary>
    public void Insert(string text)
    {
        Typing = true;
        if (HasSelection) DeleteSelection();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0) BreakLine();
            if (lines[i].Length > 0) InsertRuns(new[] { new Run { Text = lines[i], Style = TypingStyle } });
        }
        Commit();
    }

    /// <summary>Puts another word in the caret's paragraph, with the looks of the old one.</summary>
    public void Replace(int start, int end, string word)
    {
        TextPos a = Caret with { Offset = start }, b = Caret with { Offset = end };
        TextStyle style = StyleBefore(b);
        DeleteRange(a, b);
        InsertRuns(new[] { new Run { Text = word, Style = style } });
        TypingStyle = style;
        Typing = false;
        Commit();
    }

    private void InsertRuns(IEnumerable<Run> runs)
    {
        Paragraph para = CaretParagraph;
        int at = SplitAt(para, Caret.Offset), length = 0;
        foreach (Run r in runs)
        {
            para.Runs.Insert(at++, new Run { Text = r.Text, Style = r.Style });
            length += r.Text.Length;
        }
        Normalize(para);
        Caret = Anchor = Caret with { Offset = Caret.Offset + length };
    }

    /// <summary>A copy of the selected text with its looks (see <see cref="Paste"/>).</summary>
    public List<Paragraph> CopySelection()
    {
        var copy = new List<Paragraph>();
        TextPos a = SelStart, b = SelEnd;
        for (int p = a.Para; p <= b.Para; p++)
        {
            Paragraph para = Entry.Paragraphs[p];
            int i0 = SplitAt(para, p == a.Para ? a.Offset : 0), i1 = SplitAt(para, p == b.Para ? b.Offset : para.Length);
            copy.Add(new Paragraph { Kind = para.Kind, Align = para.Align, Runs = para.Runs.GetRange(i0, i1 - i0).ConvertAll(r => new Run { Text = r.Text, Style = r.Style }) });
            Normalize(para);
        }
        return copy;
    }

    /// <summary>Puts copied paragraphs at the caret, looking the way they were.</summary>
    public void Paste(List<Paragraph> copied)
    {
        if (HasSelection) DeleteSelection();
        for (int i = 0; i < copied.Count; i++)
        {
            if (i > 0) BreakLine();
            if (CaretParagraph.Length == 0) { CaretParagraph.Kind = copied[i].Kind; CaretParagraph.Align = copied[i].Align; }
            InsertRuns(copied[i].Runs);
        }
        TypingStyle = StyleBefore(Caret);
        Commit();
    }

    public void NewParagraph()
    {
        if (HasSelection) DeleteSelection();
        if (CaretParagraph.Kind.IsList() && CaretParagraph.Length == 0) CaretParagraph.Kind = BlockKind.Body;     // Enter on an empty item: the list is over
        else BreakLine();
        Commit();
    }

    private void BreakLine()
    {
        Paragraph para = Entry.Paragraphs[Caret.Para];
        int runIndex = SplitAt(para, Caret.Offset);
        var next = new Paragraph
        {
            // A list continues as a list; a title or subtitle is followed by body text.
            Kind = para.Kind.IsList() ? para.Kind : BlockKind.Body,
            Align = para.Align,
            Runs = para.Runs.GetRange(runIndex, para.Runs.Count - runIndex),
        };
        para.Runs.RemoveRange(runIndex, para.Runs.Count - runIndex);
        if (para.Kind.IsHeading())
            TypingStyle = WithPen(Fonts.Preset(BlockKind.Body), BlockKind.Body);
        if (next.Runs.Count == 0) next.Runs.Add(new Run { Style = TypingStyle });
        Normalize(para);
        Entry.Paragraphs.Insert(Caret.Para + 1, next);
        Caret = Anchor = new TextPos(Caret.Para + 1, 0);
    }

    public void Backspace()
    {
        if (HasSelection) { DeleteSelection(); Commit(); return; }
        if (Caret.Offset > 0)
            DeleteRange(Caret with { Offset = Caret.Offset - 1 }, Caret);
        else if (CaretParagraph.Kind.IsList())
            CaretParagraph.Kind = BlockKind.Body;          // at the start of an item: takes its bullet or number away
        else if (Caret.Para > 0)
            DeleteRange(new TextPos(Caret.Para - 1, Entry.Paragraphs[Caret.Para - 1].Length), Caret);
        else if (CaretParagraph.Kind != BlockKind.Body) { SetKind(BlockKind.Body); return; }
        Commit();
    }

    public void DeleteForward()
    {
        if (HasSelection) { DeleteSelection(); Commit(); return; }
        Paragraph para = Entry.Paragraphs[Caret.Para];
        if (Caret.Offset < para.Length)
            DeleteRange(Caret, Caret with { Offset = Caret.Offset + 1 });
        else if (Caret.Para < Entry.Paragraphs.Count - 1)
            DeleteRange(Caret, new TextPos(Caret.Para + 1, 0));
        Commit();
    }

    private void DeleteSelection() => DeleteRange(SelStart, SelEnd);

    private void DeleteRange(TextPos a, TextPos b)
    {
        Paragraph pa = Entry.Paragraphs[a.Para];
        Paragraph pb = Entry.Paragraphs[b.Para];
        int ia = SplitAt(pa, a.Offset);
        int ib = SplitAt(pb, b.Offset);
        var tail = pb.Runs.GetRange(ib, pb.Runs.Count - ib);
        pa.Runs.RemoveRange(ia, pa.Runs.Count - ia);
        pa.Runs.AddRange(tail);
        if (b.Para > a.Para)
            Entry.Paragraphs.RemoveRange(a.Para + 1, b.Para - a.Para);
        Normalize(pa);
        Caret = Anchor = a;
    }

    // ---- Formatting --------------------------------------------------------

    /// <summary>Changes the style of the selection, or of what will be typed next.</summary>
    public void ApplyStyle(Func<TextStyle, TextStyle> change)
    {
        TypingStyle = change(TypingStyle);
        if (!HasSelection) { Changed?.Invoke(); return; }

        TextPos a = SelStart, b = SelEnd;
        for (int p = a.Para; p <= b.Para; p++)
        {
            Paragraph para = Entry.Paragraphs[p];
            int from = p == a.Para ? a.Offset : 0;
            int to = p == b.Para ? b.Offset : para.Length;
            int i0 = SplitAt(para, from);
            int i1 = SplitAt(para, to);
            for (int i = i0; i < i1; i++)
                para.Runs[i].Style = change(para.Runs[i].Style);
            Normalize(para);
        }
        Commit();
    }

    /// <summary>Text color: recolors the selection, or sets the pen for what comes next.</summary>
    public void SetColor(string hex)
    {
        if (HasSelection) { ApplyStyle(s => s with { Color = hex }); return; }
        PenColor = hex;
        ApplyStyle(s => s with { Color = hex });
    }

    /// <summary>Highlight (null = none): the selection, or the pen for what comes next.</summary>
    public void SetHighlight(string hex)
    {
        if (!HasSelection) PenHighlight = hex;
        ApplyStyle(s => s with { Highlight = hex });
    }

    private TextStyle WithPen(TextStyle s, BlockKind kind)
    {
        if (PenColor != null && !kind.IsHeading()) s = s with { Color = PenColor };
        return s with { Highlight = PenHighlight };
    }

    /// <summary>
    /// MAKE menu. With text selected it changes those paragraphs. Otherwise it is
    /// about what you write NEXT: an empty line becomes that kind, and on a line
    /// that already has text a new line of that kind is started (the finished
    /// title stays a title).
    /// </summary>
    public void MakeNext(BlockKind kind)
    {
        if (!HasSelection && CaretParagraph.Length > 0)
        {
            bool atStart = Caret.Offset == 0;
            NewParagraph();
            if (atStart) MoveLeft(false);      // the new empty line is the one above
        }
        SetKind(kind);
    }

    /// <summary>Sets the kind (and its preset font) of the caret's / selected paragraphs.</summary>
    public void SetKind(BlockKind kind)
    {
        TextStyle preset = WithPen(Fonts.Preset(kind), kind) with { Highlight = null };
        for (int p = SelStart.Para; p <= SelEnd.Para; p++)
        {
            Paragraph para = Entry.Paragraphs[p];
            para.Kind = kind;
            foreach (Run r in para.Runs)
                r.Style = r.Style with { Face = preset.Face, Size = preset.Size, Color = preset.Color };
        }
        TypingStyle = TypingStyle with { Face = preset.Face, Size = preset.Size, Color = preset.Color, Highlight = PenHighlight };
        Commit();
    }

    public void SetAlign(TextAlign align)
    {
        for (int p = SelStart.Para; p <= SelEnd.Para; p++)
            Entry.Paragraphs[p].Align = align;
        Commit();
    }

    public Paragraph CaretParagraph => Entry.Paragraphs[Caret.Para];

    // ---- Run helpers ---------------------------------------------------------

    /// <summary>Makes sure a run starts exactly at "offset"; returns that run's index.</summary>
    private static int SplitAt(Paragraph para, int offset)
    {
        int pos = 0;
        for (int i = 0; i < para.Runs.Count; i++)
        {
            Run r = para.Runs[i];
            if (offset == pos) return i;
            if (offset < pos + r.Text.Length)
            {
                int cut = offset - pos;
                para.Runs.Insert(i + 1, new Run { Text = r.Text[cut..], Style = r.Style });
                r.Text = r.Text[..cut];
                return i + 1;
            }
            pos += r.Text.Length;
        }
        return para.Runs.Count;
    }

    /// <summary>Drops empty runs and merges neighbours that look the same.</summary>
    private static void Normalize(Paragraph para)
    {
        TextStyle keep = para.Runs.Count > 0 ? para.Runs[0].Style : TextStyle.Default;
        for (int i = para.Runs.Count - 1; i >= 0; i--)
        {
            if (para.Runs[i].Text.Length == 0 && para.Runs.Count > 1) { para.Runs.RemoveAt(i); continue; }
            if (i > 0 && para.Runs[i - 1].Style == para.Runs[i].Style)
            {
                para.Runs[i - 1].Text += para.Runs[i].Text;
                para.Runs.RemoveAt(i);
            }
        }
        if (para.Runs.Count == 0) para.Runs.Add(new Run { Style = keep });
    }

    private TextStyle StyleBefore(TextPos pos)
    {
        Paragraph para = Entry.Paragraphs[pos.Para];
        int acc = 0;
        foreach (Run r in para.Runs)
        {
            acc += r.Text.Length;
            if (pos.Offset <= acc && (pos.Offset > 0 || r.Text.Length == 0 || acc > 0)) return r.Style;
        }
        return para.Runs[^1].Style;
    }

    private void Commit()
    {
        Relayout();
        Changed?.Invoke();
    }
}
