using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>The blue note to write a small achievement: what it was, and the logbook it belongs to.
/// A new one flies from the pad next to the board (NotePad).
/// It also opens on a note of the board, to change it or to take it off.</summary>
public partial class SmallWinTag : PaperTag
{
    /// <summary>The notes changed.</summary>
    public event Action Changed;

    private OptionButton _book;
    private Button _remove;
    private List<ShelfBook> _books = new();
    private BlueThreads.Note _note;            // the one that is changed (null = a new one)
    private Rect2 _from;                       // the top note of the pad
    private float _fly = 1;                    // 0..1: from the pad to the middle

    /// <summary>A note of the pad is being written.</summary>
    public bool IsNew => Visible && _note == null;

    /// <summary>Takes the top note of the pad.</summary>
    public void Take(Rect2 from)
    {
        _from = from;
        _fly = 0;
        Open(null);
    }

    public override void Place(float s, Vector2 view)
    {
        base.Place(s, view);
        if (_fly < 1) _fly = Mathf.Min(1, _fly + (float)GetProcessDeltaTime() * 3);
        float k = 1 - Mathf.Pow(1 - _fly, 3);
        Scale = Vector2.One * Mathf.Lerp(_from.Size.X / W, s, k);
        Position = _from.Position.Lerp(Position, k);
        Rotation = (1 - k) * 0.25f;
    }

    protected override void DrawPaper()
    {
        DrawRect(new Rect2(10, 14, W - 50, H), new Color(0, 0, 0, 0.4f));
        NotePad.DrawSheet(this, new Rect2(0, 0, W, H), 30, 3);
    }

    protected override string Title => _note == null ? "Small achievement" : "Change the note";
    protected override string Corner => (_note?.Win.When ?? DateTime.Now).ToString("MMM d");
    protected override string FieldName => "WHAT DID YOU DO?";
    protected override string Hint => "e.g. Motor driver works";
    protected override string EmptyError => "Write it in a few words first.";
    protected override string Yes => _note == null ? "PIN THE NOTE" : "SAVE IT";
    protected override int MostLetters => SmallWin.MostLetters;

    public override void _Ready()
    {
        base._Ready();
        _book = new OptionButton { Position = new Vector2(40, 330), Size = new Vector2(W - 80, 62), FitToLongestItem = false, ClipText = true, FocusMode = FocusModeEnum.None };
        PaperStyle.Chip(_book);
        foreach (string look in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var box = (StyleBox)_book.GetThemeStylebox(look).Duplicate();
            box.ContentMarginLeft = box.ContentMarginRight = 16;                    // as far from the edge as the line above
            _book.AddThemeStyleboxOverride(look, box);
        }
        _book.AddThemeConstantOverride("modulate_arrow", 1);
        _book.AddThemeConstantOverride("arrow_margin", 16);
        _book.AddThemeFontSizeOverride("font_size", 24);
        _book.GetPopup().AddThemeFontSizeOverride("font_size", 24);
        AddChild(_book);
        _remove = CustomizeUi.Chip("Take it off", () => { Close(); SmallWins.Change(_note.Book.Id, _note.Win, null, _note.Book.Id); Changed?.Invoke(); });
        _remove.Position = new Vector2(190, H - 80);
        _remove.Size = new Vector2(150, 48);
        AddChild(_remove);
    }

    /// <summary>note = the one to change, or null for a new one.</summary>
    public void Open(BlueThreads.Note note)
    {
        _note = note;
        _books = SmallWins.OpenBooks;
        _book.Clear();
        foreach (ShelfBook b in _books) _book.AddItem(b.Name);
        string now = note?.Book.Id ?? Library.Instance.CurrentId;
        _book.Selected = Math.Max(0, _books.FindIndex(b => b.Id == now));
        _remove.Visible = note != null;
        Open(note?.Win.Text ?? "");
    }

    protected override void Accept(string text)
    {
        string id = _books[_book.Selected].Id;
        if (_note == null) SmallWins.Add(id, text); else SmallWins.Change(_note.Book.Id, _note.Win, text, id);
        Changed?.Invoke();
    }

    public override void _Draw()
    {
        base._Draw();
        this.Write(Caps, new Vector2(40, 316), "LOGBOOK", HorizontalAlignment.Left, -1, 16, PaperStyle.Ink);
    }
}