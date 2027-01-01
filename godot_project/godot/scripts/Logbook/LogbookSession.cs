using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Text;
using MyEngineeringLogbook.Logbook.Tools;

namespace MyEngineeringLogbook.Logbook;

/// <summary>
/// Everything about the open logbook that is not 3D or UI: the notebook, the
/// entry being written, its text editor and item tools, and which page shows
/// what. Pages and the toolbar read from here; the screen calls into it.
/// </summary>
public class LogbookSession
{
    public Notebook Notebook { get; }
    public Entry Current { get; private set; }
    public TextEditor Text { get; } = new();
    public ItemTools Items { get; } = new();
    public UndoHistory History { get; } = new();

    /// <summary>Raised whenever something visible changed.</summary>
    public event Action Changed;

    // Layouts of sealed entries never change, so they are computed once.
    private readonly Dictionary<Entry, List<LaidLine>> _sealedLines = new();

    public LogbookSession(Notebook notebook)
    {
        Notebook = notebook;
        Text.Changed += () => Changed?.Invoke();
        Items.Changed += () => { Text.Relayout(); Changed?.Invoke(); };   // pictures move text around
        StartCurrentEntry();
    }

    private void StartCurrentEntry()
    {
        Current = Notebook.CurrentEntry();
        // A new entry starts with its title (the line after it is normal text).
        if (Current.Items.Count == 0 && Current.Paragraphs is [{ Kind: BlockKind.Body, Length: 0 } first])
        {
            first.Kind = BlockKind.Title;
            first.Runs = new() { new Run { Style = Fonts.Preset(BlockKind.Title) } };
        }
        Text.Attach(Current);
        Items.Attach(Current);
        History.Reset(Current, Text.Caret);
    }

    /// <summary>The logbook size (so the page size) changed: keep every entry's
    /// content, just re-flow it. Text re-wraps onto the new pages, free items
    /// (drawings, pictures, stickers) that no longer fit are shrunk / shifted
    /// back onto their page, and each entry starts right after the one before.</summary>
    public void Reflow()
    {
        Vector2 page = Pages.PageGeometry.Size;
        int next = Notebook.FirstEntryPage;
        _sealedLines.Clear();
        foreach (Entry e in Notebook.Entries)
        {
            int shift = next - e.FirstPage;          // the entry moves by this many pages
            e.FirstPage = next;
            foreach (Item it in e.Items)
            {
                it.Page += shift;
                it.FitInto(page);
            }
            TextLayout.Layout(e);                    // updates PageCount for the new page size
            next = e.LastPage + 1;
        }
        // A still-empty entry takes the new default sizes (written text keeps its size).
        bool empty = true;
        foreach (Paragraph para in Current.Paragraphs) if (para.Length > 0) empty = false;
        if (empty && !Current.Sealed)
            foreach (Paragraph para in Current.Paragraphs)
                foreach (Run r in para.Runs)
                    r.Style = Fonts.Preset(para.Kind) with { Color = r.Style.Color };
        if (empty) Text.Attach(Current);
        else Text.Relayout();
        Changed?.Invoke();
    }

    /// <summary>Remember the entry as it is now (see UndoHistory).</summary>
    public void Checkpoint()
    {
        if (!Current.Sealed) History.Checkpoint(Current, Text.Caret);
    }

    public void Undo() => Apply(History.Undo(Current, Text.Caret));
    public void Redo() => Apply(History.Redo(Current, Text.Caret));

    private void Apply(TextPos? caret)
    {
        if (caret == null || Current.Sealed) return;
        Items.Attach(Current);           // drops the selection: it pointed at old items
        Text.Restore(caret.Value);       // re-layout + redraw
    }

    /// <summary>A finished (locked) logbook: every page can be read, none written.</summary>
    public bool ReadOnly;

    public bool CanEdit(int page) => !ReadOnly && !Current.Sealed && page >= Current.FirstPage;

    public IEnumerable<LaidLine> LinesOn(int page)
    {
        Entry e = page >= Current.FirstPage ? Current : Notebook.EntryAt(page);
        if (e == null) yield break;
        List<LaidLine> lines = e == Current ? Text.Lines : SealedLines(e);
        foreach (LaidLine l in lines)
            if (l.Page == page) yield return l;
    }

    public IEnumerable<Item> ItemsOn(int page)
    {
        Entry e = page >= Current.FirstPage ? Current : Notebook.EntryAt(page);
        if (e == null) yield break;
        foreach (Item it in e.Items)
            if (it.Page == page) yield return it;
    }

    /// <summary>The text of a page, one string for each paragraph, for the speaker.</summary>
    public IEnumerable<string> WordsOn(int page)
    {
        Entry e = page >= Current.FirstPage ? Current : Notebook.EntryAt(page);
        if (e == null) yield break;
        foreach (var part in LinesOn(page).GroupBy(l => l.Para))
        {
            string all = e.Paragraphs[part.Key].PlainText;
            int from = Math.Min(part.Min(l => l.Start), all.Length), to = Math.Min(part.Max(l => l.End), all.Length);
            if (all[from..to].Trim() is { Length: > 0 } words) yield return words;
        }
        int pictures = ItemsOn(page).Count(i => i is ImageItem);
        if (pictures > 0) yield return pictures == 1 ? "There is a picture on this page." : $"There are {pictures} pictures on this page.";
    }

    /// <summary>True on the last page of a sealed entry (where the seal is drawn).</summary>
    public bool IsSealEndPage(int page)
    {
        Entry e = Notebook.EntryAt(page);
        return e != null && e.Sealed && e.LastPage == page;
    }

    private List<LaidLine> SealedLines(Entry e)
    {
        if (!_sealedLines.TryGetValue(e, out List<LaidLine> lines))
            _sealedLines[e] = lines = TextLayout.Layout(e);
        return lines;
    }

    /// <summary>Done: the entry becomes read-only. Returns the sealed entry.</summary>
    public Entry Seal()
    {
        Entry done = Current;
        done.Sealed = true;
        _sealedLines.Remove(done);
        StartCurrentEntry();               // the next entry starts on the next free page
        Changed?.Invoke();
        return done;
    }
}
