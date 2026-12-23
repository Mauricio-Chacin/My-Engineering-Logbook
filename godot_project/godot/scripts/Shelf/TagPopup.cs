using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The "New logbook" tag that pops out of the + slot:
///   NAME (required, 40 characters max: spaces alone don't count),
///   COLLECTION (optional dropdown, can make a new collection),
///   [Esc] cancel and CONFIRM TAG.
/// An empty name shakes the tag and shows a red line under the field.
/// Designed at 640 x 520 and scaled with the window.
/// </summary>
public partial class TagPopup : Control
{
    private const float W = 640, H = 520;
    private readonly BookshelfScreen _shelf;
    private LineEdit _name;
    private CollectionDropdown _collection;
    private Button _confirm, _cancel;
    private string _error = "";
    private float _shake;

    public TagPopup(BookshelfScreen shelf) => _shelf = shelf;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(W, H);
        _name = new LineEdit { PlaceholderText = "e.g. ELEC 342 · Digital Systems", MaxLength = 40, Position = new Vector2(40, 190), Size = new Vector2(W - 80, 62) };
        CollectionDropdown.StyleField(_name, 24);
        _name.TextChanged += _ => { _error = ""; QueueRedraw(); };
        _name.TextSubmitted += _ => Confirm();
        AddChild(_name);

        _confirm = CustomizeUi.Chip("CONFIRM TAG", Confirm);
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

        // last child: its list draws over the buttons and gets the clicks first
        _collection = new CollectionDropdown { PickMode = true, Position = new Vector2(40, 330), Size = new Vector2(W - 80, 62) };
        AddChild(_collection);
    }

    public void Place(float s, Vector2 view)
    {
        Scale = Vector2.One * s;
        float dx = _shake > 0 ? Mathf.Sin(_shake * 60f) * 12f * _shake * s : 0;
        Position = new Vector2((view.X - W * s) / 2 + dx, Mathf.Max(20 * s, view.Y * 0.14f));
    }

    public void Open()
    {
        _name.Text = "";
        _collection.Value = "";
        _collection.Close();
        _error = "";
        Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.18f);
        _name.CallDeferred(Control.MethodName.GrabFocus);
        QueueRedraw();
    }

    public void Close()
    {
        _collection.Close();
        _name.ReleaseFocus();
        Visible = false;
    }

    /// <summary>Checks the name, then creates the logbook (also used by the demo).</summary>
    public void Confirm()
    {
        string name = _name.Text.Trim();
        if (name == "")
        {
            _error = "Give your logbook a name first. Spaces alone don't count.";
            _shake = 0.45f;
            _name.GrabFocus();
            QueueRedraw();
            return;
        }
        Close();
        _shelf.CreateBook(name, _collection.Value);
    }

    /// <summary>Demo helper: type a name and pick a collection.</summary>
    public void Fill(string name, string collection) { _name.Text = name; _collection.Value = collection; _error = ""; }
    public CollectionDropdown Collections => _collection;

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true } && _collection.IsOpen) _collection.Close();   // click outside the list
        AcceptEvent();
    }

    public override void _Process(double delta)
    {
        if (_shake > 0) _shake = Mathf.Max(0, _shake - (float)delta);
        QueueRedraw();
    }

    public override void _Draw()
    {
        // the string the tag hangs from, then the tag (rounded paper)
        DrawLine(new Vector2(W / 2, -400), new Vector2(W / 2, 34), PaperStyle.Red, 3, true);
        DrawRect(new Rect2(10, 12, W, H), new Color(0, 0, 0, 0.45f));
        var box = PaperStyle.Box(new Color("F5EAD4"), 3, 0);
        box.SetCornerRadiusAll(24);
        DrawStyleBox(box, new Rect2(0, 0, W, H));
        DrawCircle(new Vector2(W / 2, 34), 20, new Color("E8B79C"));
        DrawCircle(new Vector2(W / 2, 34), 14, new Color("5C3526"));
        DrawArc(new Vector2(W / 2, 34), 14, 0, Mathf.Tau, 24, PaperStyle.Ink, 2, true);

        this.Write(PaperStyle.Abril, new Vector2(40, 104), "New logbook", HorizontalAlignment.Left, -1, 44, PaperStyle.Red);
        int tag = Library.Instance.NextTag;
        this.Write(PaperStyle.Jost, new Vector2(W - 260, 98), $"TAG No. {tag:000}", HorizontalAlignment.Right, 220, 18, PaperStyle.Ink);
        DrawLine(new Vector2(40, 124), new Vector2(W - 40, 124), PaperStyle.Red, 2);

        Font caps = new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 4, VariationEmbolden = 0.5f };
        this.Write(caps, new Vector2(40, 176), "NAME", HorizontalAlignment.Left, -1, 16, PaperStyle.Ink);
        this.Write(PaperStyle.Jost, new Vector2(W - 140, 176), $"{_name?.Text.Length ?? 0} / 40", HorizontalAlignment.Right, 100, 15, new Color(PaperStyle.Ink, 0.6f));
        if (_error != "")
        {
            DrawRect(new Rect2(40, 254, W - 80, 3), PaperStyle.Red);
            DrawCircle(new Vector2(50, 280), 9, PaperStyle.Red);
            this.Write(PaperStyle.Jost, new Vector2(46, 286), "!", HorizontalAlignment.Left, -1, 15, CustomizeUi.Chalk);
            this.Write(PaperStyle.Jost, new Vector2(68, 287), _error, HorizontalAlignment.Left, W - 110, 16, PaperStyle.Red);
        }
        this.Write(caps, new Vector2(40, 316), "COLLECTION", HorizontalAlignment.Left, 144, 16, PaperStyle.Ink);
        this.Write(PaperStyle.Jost, new Vector2(190, 316), "optional", HorizontalAlignment.Left, -1, 15, new Color(PaperStyle.Ink, 0.55f));
    }
}
