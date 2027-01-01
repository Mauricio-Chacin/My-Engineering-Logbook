using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The "New logbook" tag that pops out of the + slot:
///   NAME (required, 40 characters max: spaces alone don't count),
///   COLLECTION (optional dropdown, can make a new collection),
///   [Esc] cancel and CONFIRM TAG.
/// </summary>
public partial class TagPopup : PaperTag
{
    private readonly BookshelfScreen _shelf;
    private CollectionDropdown _collection;

    public TagPopup(BookshelfScreen shelf) => _shelf = shelf;

    protected override string Title => "New logbook";
    protected override string Corner => $"TAG No. {Library.Instance.NextTag:000}";
    protected override string FieldName => "NAME";
    protected override string Hint => "e.g. ELEC 342 · Digital Systems";
    protected override string EmptyError => "Give your logbook a name first. Spaces alone don't count.";
    protected override string Yes => "CONFIRM TAG";
    protected override int MostLetters => 40;
    protected override void Accept(string name) => _shelf.CreateBook(name, _collection.Value);

    public override void _Ready()
    {
        base._Ready();
        // last child: its list draws over the buttons and gets the clicks first
        _collection = new CollectionDropdown { PickMode = true, Position = new Vector2(40, 330), Size = new Vector2(W - 80, 62) };
        AddChild(_collection);
    }

    public void Open()
    {
        _collection.Value = "";
        _collection.Close();
        Open("");
    }

    public override void Close()
    {
        _collection.Close();
        base.Close();
    }

    /// <summary>Demo helper: type a name and pick a collection.</summary>
    public void Fill(string name, string collection) { Write(name); _collection.Value = collection; }
    public CollectionDropdown Collections => _collection;

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true } && _collection.IsOpen) _collection.Close();   // click outside the list
        base._GuiInput(ev);
    }

    public override void _Draw()
    {
        base._Draw();
        this.Write(Caps, new Vector2(40, 316), "COLLECTION", HorizontalAlignment.Left, 144, 16, PaperStyle.Ink);
        this.Write(PaperStyle.Jost, new Vector2(190, 316), "optional", HorizontalAlignment.Left, -1, 15, new Color(PaperStyle.Ink, 0.55f));
    }
}