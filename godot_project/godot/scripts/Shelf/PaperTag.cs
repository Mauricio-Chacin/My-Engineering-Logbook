using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// A big paper tag that hangs from a string, with one line to write and a button:
/// the "New logbook" tag (<see cref="TagPopup"/>) and the small achievements
/// (Achievements/SmallWinTag). An empty line shakes the tag and shows why.
/// Designed at 640 x 520 and scaled with the window.
/// </summary>
public abstract partial class PaperTag : Control
{
    protected const float W = 640, H = 520;
    protected static readonly Font Caps = new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 4, VariationEmbolden = 0.5f };

    protected LineEdit Field;
    private Button _confirm, _cancel;
    private string _error = "";
    private float _shake;

    // what each tag says
    protected abstract string Title { get; }
    protected abstract string Corner { get; }
    protected abstract string FieldName { get; }
    protected abstract string Hint { get; }
    protected abstract string EmptyError { get; }
    protected abstract string Yes { get; }
    protected abstract int MostLetters { get; }
    /// <summary>CONFIRM with something written.</summary>
    protected abstract void Accept(string text);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(W, H);
        Field = new LineEdit { PlaceholderText = Hint, MaxLength = MostLetters, Position = new Vector2(40, 190), Size = new Vector2(W - 80, 62) };
        CollectionDropdown.StyleField(Field, 24);
        Field.TextChanged += _ => { _error = ""; QueueRedraw(); };
        Field.TextSubmitted += _ => Confirm();
        Field.GuiInput += ev => { if (Settings.Shortcuts.Hit(ev, "back") && ev is InputEventKey { Unicode: 0 }) { Field.AcceptEvent(); Close(); } };      // the line would keep the first Esc for itself
        AddChild(Field);

        _confirm = CustomizeUi.Chip(Yes, Confirm);
        var coral = PaperStyle.Box(PaperStyle.Coral, 2, 3);
        coral.SetCornerRadiusAll(10);
        _confirm.AddThemeStyleboxOverride("normal", coral);
        _confirm.AddThemeStyleboxOverride("hover", PaperStyle.Box(PaperStyle.Red, 2, 3));
        foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) _confirm.AddThemeColorOverride(c, CustomizeUi.Chalk);
        _confirm.Position = new Vector2(W - 270, H - 84);
        _confirm.Size = new Vector2(230, 56);
        AddChild(_confirm);
        _cancel = CustomizeUi.KeyChip("cancel", Close, "back");
        foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) _cancel.AddThemeColorOverride(c, PaperStyle.Ink);
        _cancel.Position = new Vector2(36, H - 74);
        AddChild(_cancel);
    }

    public virtual void Place(float s, Vector2 view)
    {
        Scale = Vector2.One * s;
        float dx = _shake > 0 ? Mathf.Sin(_shake * 60f) * 12f * _shake * s : 0;
        Position = new Vector2((view.X - W * s) / 2 + dx, Mathf.Max(20 * s, view.Y * 0.14f));
    }

    protected void Open(string text)
    {
        Field.Text = text;
        _confirm.Text = Yes;
        _error = "";
        Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.18f);
        Field.CallDeferred(Control.MethodName.GrabFocus);
        QueueRedraw();
    }

    public virtual void Close()
    {
        Field.ReleaseFocus();
        Visible = false;
    }

    /// <summary>The button (also used by the demo).</summary>
    public void Confirm()
    {
        string text = Field.Text.Trim();
        if (text == "")
        {
            _error = EmptyError;
            _shake = 0.45f;
            Field.GrabFocus();
            QueueRedraw();
            return;
        }
        Close();
        Accept(text);
    }

    /// <summary>Demo helper: writes the line.</summary>
    protected void Write(string text) { Field.Text = text; _error = ""; }

    public override void _GuiInput(InputEvent ev) => AcceptEvent();

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_shake > 0) _shake = Mathf.Max(0, _shake - (float)delta);
        QueueRedraw();
    }

    /// <summary>The string the tag hangs from, then the tag (rounded paper).</summary>
    protected virtual void DrawPaper()
    {
        DrawLine(new Vector2(W / 2, -400), new Vector2(W / 2, 34), PaperStyle.Red, 3, true);
        DrawRect(new Rect2(10, 12, W, H), new Color(0, 0, 0, 0.45f));
        var box = PaperStyle.Box(new Color("F5EAD4"), 3, 0);
        box.SetCornerRadiusAll(24);
        DrawStyleBox(box, new Rect2(0, 0, W, H));
        DrawCircle(new Vector2(W / 2, 34), 20, new Color("E8B79C"));
        DrawCircle(new Vector2(W / 2, 34), 14, new Color("5C3526"));
        DrawArc(new Vector2(W / 2, 34), 14, 0, Mathf.Tau, 24, PaperStyle.Ink, 2, true);
    }

    public override void _Draw()
    {
        DrawPaper();
        this.Write(PaperStyle.Abril, new Vector2(40, 104), Title, HorizontalAlignment.Left, -1, 44, PaperStyle.Red);
        this.Write(PaperStyle.Jost, new Vector2(W - 200, 98), Corner, HorizontalAlignment.Right, 160, 18, PaperStyle.Ink);
        DrawLine(new Vector2(40, 124), new Vector2(W - 40, 124), PaperStyle.Red, 2);

        this.Write(Caps, new Vector2(40, 176), FieldName, HorizontalAlignment.Left, -1, 16, PaperStyle.Ink);
        this.Write(PaperStyle.Jost, new Vector2(W - 140, 176), $"{Field?.Text.Length ?? 0} / {MostLetters}", HorizontalAlignment.Right, 100, 15, new Color(PaperStyle.Ink, 0.6f));
        if (_error != "")
        {
            DrawRect(new Rect2(40, 254, W - 80, 3), PaperStyle.Red);
            DrawCircle(new Vector2(50, 280), 9, PaperStyle.Red);
            this.Write(PaperStyle.Jost, new Vector2(46, 286), "!", HorizontalAlignment.Left, -1, 15, CustomizeUi.Chalk);
            this.Write(PaperStyle.Jost, new Vector2(68, 287), _error, HorizontalAlignment.Left, W - 110, 16, PaperStyle.Red);
        }
    }
}
