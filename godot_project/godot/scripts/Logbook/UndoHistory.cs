using System.Collections.Generic;
using System.Text.Json;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Text;

namespace MyEngineeringLogbook.Logbook;

/// <summary>
/// Undo / redo for the entry being written.
///
/// How: a "checkpoint" saves a JSON copy of the entry's text and items (a few
/// KB) whenever it changed. Undo puts the previous copy back. Copies are taken
/// when the user pauses (autosave timer) and after each mouse stroke, so a burst
/// of typing undoes as one step, like in a word processor.
/// </summary>
public class UndoHistory
{
    private const int MaxSteps = 200;

    private record Snapshot(string Json, TextPos Caret);
    private class Content
    {
        public List<Paragraph> Paragraphs { get; set; }
        public List<Item> Items { get; set; }
    }

    private readonly List<Snapshot> _undo = new(), _redo = new();
    private Snapshot _now;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Start fresh (new entry opened or sealed).</summary>
    public void Reset(Entry e, TextPos caret)
    {
        _undo.Clear();
        _redo.Clear();
        _now = Take(e, caret);
    }

    /// <summary>Remember the current state if it differs from the last one.</summary>
    public void Checkpoint(Entry e, TextPos caret)
    {
        Snapshot s = Take(e, caret);
        if (_now != null && s.Json == _now.Json) { _now = s; return; }   // only the caret moved
        if (_now != null) _undo.Add(_now);
        if (_undo.Count > MaxSteps) _undo.RemoveAt(0);
        _redo.Clear();
        _now = s;
    }

    /// <summary>Returns the caret to restore, or null if there is nothing to undo.</summary>
    public TextPos? Undo(Entry e, TextPos caret) => Step(e, caret, _undo, _redo);
    public TextPos? Redo(Entry e, TextPos caret) => Step(e, caret, _redo, _undo);

    private TextPos? Step(Entry e, TextPos caret, List<Snapshot> from, List<Snapshot> to)
    {
        if (from == _undo) Checkpoint(e, caret);      // don't lose the last unsaved typing
        if (from.Count == 0) return null;
        to.Add(_now);
        _now = from[^1];
        from.RemoveAt(from.Count - 1);
        Content c = JsonSerializer.Deserialize<Content>(_now.Json);
        e.Paragraphs = c.Paragraphs;
        e.Items = c.Items;
        return _now.Caret;
    }

    private static Snapshot Take(Entry e, TextPos caret) =>
        new(JsonSerializer.Serialize(new Content { Paragraphs = e.Paragraphs, Items = e.Items }), caret);
}
