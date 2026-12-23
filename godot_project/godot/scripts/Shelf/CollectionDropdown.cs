using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// A paper dropdown listing the collections, each with its color dot.
///   Filter mode (library card): "All logbooks" + every collection.
///   Pick mode (new-logbook tag): "No collection" + every collection +
///   "New collection..." with a field and an ADD button.
/// Value is the collection name ("" = all / none). The list opens below,
/// or above when OpensUp is set (the card sits at the bottom of the window).
/// </summary>
public partial class CollectionDropdown : Control
{
    public event Action<string> Changed;
    public string Value = "";
    public bool PickMode;
    public bool OpensUp;
    public string Placeholder = "Choose a collection";

    private const float Item = 46f;
    private Control _list;
    private LineEdit _newName;
    private Button _add;
    private int _hoverItem = -1;

    private Library Lib => Library.Instance;
    public bool IsOpen => _list.Visible;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _list = new DrawBox2 { Visible = false, MouseFilter = MouseFilterEnum.Stop, OnDraw = DrawList };
        _list.GuiInput += ListInput;
        _list.MouseExited += () => { _hoverItem = -1; _list.QueueRedraw(); };
        AddChild(_list);
        if (PickMode)
        {
            _newName = new LineEdit { PlaceholderText = "New collection name", MaxLength = 24 };
            StyleField(_newName, 18);
            _newName.TextSubmitted += _ => AddNew();
            _list.AddChild(_newName);
            _add = new Button { Text = "ADD", FocusMode = FocusModeEnum.None };
            var green = PaperStyle.Box(new Color("3A5849"), 2, 2);
            _add.AddThemeStyleboxOverride("normal", green);
            _add.AddThemeStyleboxOverride("hover", PaperStyle.Box(new Color("466A58"), 2, 2));
            _add.AddThemeStyleboxOverride("pressed", green);
            _add.AddThemeFontOverride("font", new FontVariation { BaseFont = PaperStyle.Jost, VariationEmbolden = 0.6f, SpacingGlyph = 3 });
            _add.AddThemeFontSizeOverride("font_size", 17);
            foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) _add.AddThemeColorOverride(c, PaperStyle.Paper);
            _add.Pressed += AddNew;
            _list.AddChild(_add);
        }
    }

    /// <summary>A text field in the paper style (used by the tag and the card too).</summary>
    public static void StyleField(LineEdit e, int fontSize)
    {
        var box = PaperStyle.Box(new Color("FFFDF8"), 2, 0);
        box.SetCornerRadiusAll(8);
        box.ContentMarginLeft = 14;
        e.AddThemeStyleboxOverride("normal", box);
        var focus = PaperStyle.Box(new Color("FFFDF8"), 3, 0);
        focus.SetCornerRadiusAll(8);
        focus.ContentMarginLeft = 14;
        focus.BorderColor = PaperStyle.Red;
        e.AddThemeStyleboxOverride("focus", focus);
        e.AddThemeFontOverride("font", PaperStyle.Jost);
        e.AddThemeFontSizeOverride("font_size", fontSize);
        e.AddThemeColorOverride("font_color", PaperStyle.Ink);
        e.AddThemeColorOverride("font_placeholder_color", new Color(PaperStyle.Ink, 0.45f));
        e.AddThemeColorOverride("caret_color", PaperStyle.Red);
    }

    /// <summary>Rows of the list: (name, label). name "" = all / none.</summary>
    private List<(string name, string label)> Items()
    {
        var items = new List<(string, string)> { ("", PickMode ? "No collection" : "All logbooks") };
        foreach (Collection c in Lib.Collections) items.Add((c.Name, c.Name));
        return items;
    }

    /// <summary>Demo / screenshots: open the list.</summary>
    public void DemoOpen() { if (!IsOpen) Toggle(); }

    public void Close()
    {
        _list.Visible = false;
        _newName?.ReleaseFocus();
        QueueRedraw();
    }

    private void Toggle()
    {
        _list.Visible = !_list.Visible;
        if (_list.Visible)
        {
            int n = Items().Count;
            float h = n * Item + 12 + (PickMode ? 104 : 0);
            float w = Mathf.Max(Size.X, 360);                        // room for long names and counts
            _list.Size = new Vector2(w, h);
            _list.Position = new Vector2(Size.X - w, OpensUp ? -h - 6 : Size.Y + 6);   // right edges line up
            if (PickMode)
            {
                _newName.Position = new Vector2(14, n * Item + 12 + 46);
                _newName.Size = new Vector2(w - 140, 44);
                _add.Position = new Vector2(w - 116, n * Item + 12 + 46);
                _add.Size = new Vector2(102, 44);
            }
        }
        QueueRedraw();
    }

    private void AddNew()
    {
        string name = _newName.Text.Trim();
        if (name == "") { _newName.GrabFocus(); return; }
        Collection c = Lib.AddCollection(name);
        Lib.Save();
        _newName.Text = "";
        Pick(c.Name);
    }

    private void Pick(string name)
    {
        Value = name;
        Close();
        Changed?.Invoke(name);
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            Toggle();
            AcceptEvent();
        }
    }

    private void ListInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion mm)
        {
            int i = (int)((mm.Position.Y - 6) / Item);
            _hoverItem = i >= 0 && i < Items().Count ? i : -1;
            _list.QueueRedraw();
        }
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            var items = Items();
            int i = (int)((mb.Position.Y - 6) / Item);
            if (i >= 0 && i < items.Count) Pick(items[i].name);
            _list.AcceptEvent();
        }
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        var box = PaperStyle.Box(IsOpen ? new Color("EADCC4") : new Color("FFFDF8"), 2, 0);
        box.SetCornerRadiusAll(8);
        DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        float x = 16;
        bool empty = Value == "";
        if (!empty)
        {
            DrawDot(new Vector2(x + 8, Size.Y / 2), Lib.ColorOf(Value));
            x += 26;
        }
        string text = empty ? (PickMode ? Placeholder : "All logbooks") : Value;
        Color col = empty && PickMode ? new Color(PaperStyle.Ink, 0.5f) : PaperStyle.Ink;
        this.Write(PaperStyle.Jost, new Vector2(x, Size.Y / 2 + 7), text, HorizontalAlignment.Left, Size.X - x - 40, 19, col);
        // chevron (points up when open)
        Vector2 c = new(Size.X - 24, Size.Y / 2);
        float d = (IsOpen != OpensUp) ? -1 : 1;
        DrawPolyline(new[] { c + new Vector2(-8, -d * 4), c + new Vector2(0, d * 4), c + new Vector2(8, -d * 4) }, PaperStyle.Ink, 3, true);
    }

    private void DrawDot(Vector2 c, Color col)
    {
        DrawCircle(c, 8, col);
        DrawArc(c, 8, 0, Mathf.Tau, 16, PaperStyle.Ink, 1.6f, true);
    }

    private void DrawList(Control l)
    {
        var box = PaperStyle.Box(new Color("FFFDF8"), 2, 4);
        box.SetCornerRadiusAll(8);
        l.DrawStyleBox(box, new Rect2(Vector2.Zero, l.Size));
        var items = Items();
        for (int i = 0; i < items.Count; i++)
        {
            float y = 6 + i * Item;
            if (i == _hoverItem) l.DrawRect(new Rect2(4, y, l.Size.X - 8, Item), new Color(PaperStyle.Coral, 0.15f));
            Vector2 dot = new(24, y + Item / 2);
            if (items[i].name == "")
                l.DrawArc(dot, 8, 0, Mathf.Tau, 16, new Color(PaperStyle.Ink, 0.5f), 1.5f, true);
            else
            {
                l.DrawCircle(dot, 8, Lib.ColorOf(items[i].name));
                l.DrawArc(dot, 8, 0, Mathf.Tau, 16, PaperStyle.Ink, 1.6f, true);
            }
            l.DrawString(PaperStyle.Jost, new Vector2(44, y + Item / 2 + 7), items[i].label, HorizontalAlignment.Left, l.Size.X - 170, 19, PaperStyle.Ink);
            int count = items[i].name == "" ? (PickMode ? -1 : Lib.Books.Count) : Lib.CountIn(items[i].name);
            if (count >= 0)
                l.DrawString(PaperStyle.Jost, new Vector2(l.Size.X - 130, y + Item / 2 + 6), $"{count} logbook{(count == 1 ? "" : "s")}", HorizontalAlignment.Right, 116, 15, new Color(PaperStyle.Ink, 0.6f));
        }
        if (PickMode)
        {
            float y = 12 + items.Count * Item;
            var nb = PaperStyle.Box(new Color("F0E0CC"), 2, 0);
            nb.BorderColor = PaperStyle.Coral;
            nb.SetCornerRadiusAll(8);
            l.DrawStyleBox(nb, new Rect2(6, y - 4, l.Size.X - 12, 104 - 6));
            l.DrawString(PaperStyle.Jost, new Vector2(18, y + 26), "+  New collection...", HorizontalAlignment.Left, -1, 19, PaperStyle.Red);
        }
    }
}

/// <summary>A Control that draws with a callback (and keeps its own input).</summary>
public partial class DrawBox2 : Control
{
    public Action<Control> OnDraw;
    public override void _Draw() => OnDraw?.Invoke(this);
}
