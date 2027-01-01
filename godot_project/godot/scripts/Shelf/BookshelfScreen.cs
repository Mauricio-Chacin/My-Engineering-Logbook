using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Customize;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The bookshelf menu: the user's logbooks standing on the 3D bookshelf,
/// one row (shelf board) at a time, with the 2D parts on top (ShelfOverlay:
/// title, row buttons, hover tag, + slot, library card, new-logbook tag).
///
/// Shelf space (the Room/Bookshelf node): the open side faces -X (the chair),
/// the shelf runs along Z (+Z = screen right), 5 boards 0.37 m apart.
/// Row 0 is the TOP board; rows go down from there.
/// </summary>
public partial class BookshelfScreen : Node
{
    public const int PerRow = 12, MaxRows = 5;
    private const float FaceX = -0.175f;          // front edge of the boards (shelf space)
    private const float SpineX = -0.16f;          // where the spines stand
    private const float RowGap = 0.37f, Slot = 0.083f, Thick = 0.064f;
    private const float FirstZ = -0.52f + Slot / 2 + 0.01f;

    /// <summary>A / Esc: back to the desk.</summary>
    public event Action Closed;
    /// <summary>Double-click on a logbook: take it to the desk.</summary>
    public event Action<string> Chosen;
    /// <summary>A new tag was confirmed: this logbook was just created.</summary>
    public event Action<string> Created;
    /// <summary>A logbook was locked with its padlock DONE button: write its story and pin it.</summary>
    public event Action<ShelfBook> FinishRequested;
    /// <summary>A logbook was deleted (true = it was the one on the desk).</summary>
    public event Action<bool> Deleted;

    public bool IsOpen { get; private set; }
    public ShelfOverlay Overlay => _overlay;
    public Library Lib => Library.Instance;
    public Camera3D Camera => _camera;

    // filters from the library card
    public string Query = "";
    public enum SortMode { NewToOld, OldToNew, Favorites }
    public SortMode Sort = SortMode.OldToNew;
    public string CollectionFilter = "";           // "" = all logbooks

    private Camera3D _camera;
    private Node3D _shelf;
    private CanvasLayer _layer;
    private ShelfOverlay _overlay;
    private Tween _camMove;
    private int _row;

    /// <summary>A logbook standing on the shelf (3D) and where it is.</summary>
    public class Spine
    {
        public ShelfBook Book;
        public Node3D Node;
        public Vector3 Size;                        // depth (x), height (y), thickness (z)
        public int Row, Col;
        public float Out;                           // hover pull-out, 0..1
    }
    public readonly List<Spine> Spines = new();

    public void Setup(Camera3D camera, Node3D shelf)
    {
        _camera = camera;
        _shelf = shelf;
        _layer = new CanvasLayer { Layer = 4, Visible = false };
        AddChild(_layer);
        _overlay = new ShelfOverlay(this);
        _layer.AddChild(_overlay);
        Rebuild();
    }

    // ------------------------------------------------------------ the books

    /// <summary>The logbooks to show, filtered and sorted like the library card says.</summary>
    public List<ShelfBook> Shown()
    {
        var list = Lib.Books.FindAll(b =>
            (CollectionFilter == "" || b.Collection == CollectionFilter) &&
            (Query.Trim() == "" || b.Name.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase)));
        list.Sort((a, b) => a.Created.CompareTo(b.Created));                       // old to new
        if (Sort == SortMode.NewToOld) list.Reverse();
        if (Sort == SortMode.Favorites) list = list.FindAll(b => b.Favorite);
        return list;
    }

    /// <summary>Is the + slot shown? (only on the full, unfiltered shelf)</summary>
    public bool Filtering => Query.Trim() != "" || CollectionFilter != "" || Sort == SortMode.Favorites;
    public bool HasPlusSlot => !Filtering && Lib.Books.Count < PerRow * MaxRows;
    public int PlusIndex => Shown().Count;

    public int RowCount => Math.Clamp((Shown().Count + (HasPlusSlot ? 1 : 0) + PerRow - 1) / PerRow, 1, MaxRows);
    public int Row => _row;

    /// <summary>Puts a 3D book on the shelf for every logbook shown.</summary>
    public void Rebuild()
    {
        foreach (Spine s in Spines) s.Node.QueueFree();
        Spines.Clear();
        List<ShelfBook> list = Shown();
        for (int i = 0; i < list.Count && i < PerRow * MaxRows; i++)
        {
            LogbookLook look = LogbookLook.LoadFrom(Library.FolderOf(list[i].Id));
            var sp = new Spine { Book = list[i], Row = i / PerRow, Col = i % PerRow };
            sp.Size = new Vector3(look.WidthCm / 100f, look.HeightCm / 100f, Thick);
            sp.Node = BookNode(list[i], look, sp.Size);
            _shelf.AddChild(sp.Node);
            Place(sp);
            Spines.Add(sp);
        }
        _row = Math.Clamp(_row, 0, RowCount - 1);
        _overlay?.QueueRedraw();
    }

    private void Place(Spine sp)
    {
        Vector3 c = SlotCenter(sp.Row, sp.Col, sp.Size.Y);
        sp.Node.Position = c + new Vector3(sp.Size.X / 2 - sp.Out * 0.035f, 0, 0);
    }

    /// <summary>Middle of the spine of slot (row, col), shelf space.</summary>
    public static Vector3 SlotCenter(int row, int col, float height)
        => new(SpineX, BoardTop(row) + height / 2, FirstZ + col * Slot);

    /// <summary>Top surface of the board that row r stands on (shelf space).</summary>
    public static float BoardTop(int row) => 0.0425f + (MaxRows - 1 - row) * RowGap;

    /// <summary>One logbook: a box in its cover color, a paper label on the spine
    /// with its name written upward (like the books in the mockup).</summary>
    /// <param name="lying">In the stack of the desk: its pages are seen, and the label is longer.</param>
    public static Node3D BookNode(ShelfBook b, LogbookLook look, Vector3 size, bool lying = false)
    {
        var root = new Node3D { Name = $"Book{b.Id}" };
        var cover = new StandardMaterial3D { AlbedoColor = new Color(look.FrontColor), Roughness = 1f };
        void Block(Vector3 box, Vector3 at, Material material) => root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = box }, Position = at, MaterialOverride = material });
        if (lying)
        {
            const float board = 0.004f, inside = 0.007f;           // the covers are a bit bigger than the pages
            foreach (int side in new[] { -1, 1 }) Block(new Vector3(size.X, size.Y, board), new Vector3(0, 0, side * (size.Z - board) / 2), cover);
            Block(new Vector3(board, size.Y, size.Z), new Vector3((board - size.X) / 2, 0, 0), cover);
            Block(new Vector3(size.X - board - inside, size.Y - 2 * inside, size.Z - 2 * board), new Vector3((board - inside) / 2, 0, 0),
                  new StandardMaterial3D { AlbedoColor = new Color("F2E6CE"), Roughness = 1f });
        }
        else Block(size, Vector3.Zero, cover);
        // band near the top and bottom of the spine (a little darker)
        foreach (float y in new[] { size.Y * 0.42f, -size.Y * 0.42f })
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.004f, 0.008f, size.Z + 0.002f) },
                Position = new Vector3(-size.X / 2 - 0.001f, y, 0),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(look.FrontColor).Darkened(0.35f), Roughness = 1f },
            });
        // the paper label: faces -X (the room), long side along the spine
        bool longer = lying && !b.Locked;                                      // the clasp needs its place
        float labelLen = size.Y * (longer ? 0.76f : 0.62f), labelW = size.Z * (lying ? 0.8f : 0.72f), labelY = longer ? 0 : size.Y * 0.06f;
        Basis facing = new Basis(Vector3.Up, -Mathf.Pi / 2);                   // +Z normal -> -X
        Basis upward = facing * new Basis(Vector3.Back, Mathf.Pi / 2);        // text reads bottom to top
        var label = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(labelLen, labelW) },
            Transform = new Transform3D(upward, new Vector3(-size.X / 2 - 0.002f, labelY, 0)),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("F5EAD4"), Roughness = 1f },
        };
        root.AddChild(label);
        // the name: one line if it fits, else two (and smaller)
        const float px = 0.0004f;
        int n = Math.Max(1, b.Name.Length);
        string name = b.Name;

        int font = (int)Mathf.Min(54, labelLen * 0.92f / (0.56f * n * px));
        if (lying)                                                           // only one line
        {
            const float least = 27, most = 44;
            float WideAt1(string t) => (Logbook.UI.PaperStyle.Jost.GetStringSize(t, HorizontalAlignment.Left, -1, 100).X / 100 + t.Length * 2 / least) * px * 1.04f;
            while (WideAt1(name) * least > labelLen * 0.94f) name = name.TrimEnd('…')[..^1].TrimEnd() + "…";
            font = (int)Mathf.Min(most, labelLen * 0.94f / WideAt1(name));
        }
        bool wrap = font < 30 && !lying;
        if (wrap) font = (int)Mathf.Clamp(2 * labelLen * 0.85f / (0.56f * n * px), 16, 40);
        var text = new Label3D
        {
            Text = name, PixelSize = px, FontSize = font, OutlineSize = 0,
            Modulate = new Color("29282A"), Shaded = false, DoubleSided = false,
            Font = new FontVariation { BaseFont = Logbook.UI.PaperStyle.Jost, VariationEmbolden = 0.7f, SpacingGlyph = 2 },
            Width = labelLen * 0.92f / px,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            Transform = new Transform3D(upward, new Vector3(-size.X / 2 - 0.004f, labelY, 0)),
        };
        root.AddChild(text);
        if (b.Locked) AddClasp(root, size);
        ToonMaterials.Apply(root, true);
        // the paper label stays bright cream (not toon-shaded), like a real paper label
        label.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("F2E6CE"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        return root;
    }

    /// <summary>A finished (locked) logbook keeps a brass clasp across its spine
    /// with a small padlock: easy to spot on the shelf.</summary>
    private static void AddClasp(Node3D root, Vector3 size)
    {
        var brass = new StandardMaterial3D { AlbedoColor = new Color("E2B65A"), Roughness = 1f };
        float y = -size.Y * 0.335f;               // between the label and the lower band
        root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(size.X + 0.006f, 0.022f, size.Z + 0.006f) },
            Position = new Vector3(0, y, 0),
            MaterialOverride = brass,
        });
        // the padlock on the spine: body + shackle
        root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.03f, 0.034f) },
            Position = new Vector3(-size.X / 2 - 0.008f, y - 0.004f, 0),
            MaterialOverride = brass,
        });
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.007f, OuterRadius = 0.011f, Rings = 12, RingSegments = 6 },
            Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * new Basis(Vector3.Up, 0), new Vector3(-size.X / 2 - 0.008f, y + 0.014f, 0)),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("C9CDD2"), Roughness = 1f },
        });
    }

    // ------------------------------------------------------------ camera

    /// <summary>Camera for row r: looking straight at the shelf, the row fills
    /// the top of the window (the library card covers the board below).</summary>
    public Transform3D RowPose(int r, float fov = 35f)
    {
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Mathf.Max(1f, view.Y), tanV = Mathf.Tan(Mathf.DegToRad(fov / 2));
        float d = Mathf.Max(0.6f / (tanV * aspect), 0.645f / (2 * tanV));    // whole shelf width / row height fits
        float visibleH = 2 * d * tanV;
        float rowTop = BoardTop(r) + RowGap;
        float camY = rowTop - visibleH * (0.5f - 0.1f);
        Vector3 pos = _shelf.GlobalTransform * new Vector3(FaceX - d, camY, 0);
        Vector3 forward = _shelf.GlobalTransform.Basis.X.Normalized();
        return new Transform3D(Basis.Identity, pos).LookingAt(pos + forward, Vector3.Up);
    }

    /// <summary>Opens the shelf: back up a little, drop to the bottom board,
    /// then rise to the row of the logbook in use (about 1.2 s).</summary>
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        Rebuild();
        int target = 0;
        Spine cur = Spines.Find(s => s.Book.Id == Lib.CurrentId);
        if (cur != null) target = cur.Row;
        _row = target;

        Transform3D start = _camera.GlobalTransform;
        float fov0 = _camera.Fov;
        Transform3D back = start.Translated(start.Basis.Z.Normalized() * 0.35f);   // +Z of the camera = backwards
        Transform3D low = RowPose(MaxRows - 1);                                      // the bottom board
        Transform3D end = RowPose(target);
        _camMove?.Kill();
        _camMove = CreateTween();
        _camMove.TweenMethod(Callable.From<float>(t => _camera.GlobalTransform = start.InterpolateWith(back, t)), 0f, 1f, 0.3f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _camMove.TweenMethod(Callable.From<float>(t =>
        {
            _camera.GlobalTransform = back.InterpolateWith(low, t);
            _camera.Fov = Mathf.Lerp(fov0, 35f, t);
        }), 0f, 1f, 0.4f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _camMove.TweenMethod(Callable.From<float>(t => _camera.GlobalTransform = low.InterpolateWith(end, t)), 0f, 1f, 0.5f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _camMove.TweenCallback(Callable.From(() => { _layer.Visible = true; _overlay.Appear(); }));
    }

    /// <summary>Leaves the shelf (Main turns the chair back to the desk).</summary>
    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        _camMove?.Kill();               // Esc while the camera still glides in: stop it here
        _layer.Visible = false;
        _overlay.Reset();
        foreach (Spine s in Spines) { s.Out = 0; Place(s); }
        Closed?.Invoke();
    }

    public bool Moving => _camMove != null && _camMove.IsRunning();

    /// <summary>Shows row r (up / down buttons, mouse wheel).</summary>
    public void GoToRow(int r)
    {
        r = Math.Clamp(r, 0, RowCount - 1);
        if (r == _row && !Moving) return;
        _row = r;
        Transform3D from = _camera.GlobalTransform, to = RowPose(r);
        _camMove?.Kill();
        _camMove = CreateTween();
        _camMove.TweenMethod(Callable.From<float>(t => _camera.GlobalTransform = from.InterpolateWith(to, t)), 0f, 1f, 0.45f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _overlay.QueueRedraw();
    }

    /// <summary>The window changed size: re-frame the row.</summary>
    public void Reframe()
    {
        if (IsOpen && !Moving) _camera.GlobalTransform = RowPose(_row);
    }

    // ------------------------------------------------------------ screen helpers

    /// <summary>Screen rectangle of a box given in shelf space (center, size).</summary>
    public Rect2 ScreenRect(Vector3 center, Vector3 size)
    {
        Rect2 r = default;
        bool first = true;
        for (int i = 0; i < 8; i++)
        {
            var corner = center + new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f) * size;
            Vector2 p = _camera.UnprojectPosition(_shelf.GlobalTransform * corner);
            if (first) { r = new Rect2(p, Vector2.Zero); first = false; }
            else r = r.Expand(p);
        }
        return r;
    }

    /// <summary>Screen rectangle of a book's spine.</summary>
    public Rect2 SpineRect(Spine s) => ScreenRect(s.Node.Position - new Vector3(s.Size.X / 2, 0, 0), new Vector3(0.001f, s.Size.Y, s.Size.Z));

    /// <summary>Screen rectangle of the + slot (an empty space for the next logbook).</summary>
    public Rect2 PlusRect()
    {
        int i = PlusIndex;
        Vector3 c = SlotCenter(i / PerRow, i % PerRow, 0.24f);
        return ScreenRect(c, new Vector3(0.001f, 0.24f, Thick + 0.006f));
    }
    public int PlusRow => PlusIndex / PerRow;

    /// <summary>Hover pull-out animation (called by the overlay every frame).</summary>
    public void SetHover(Spine hovered, float delta)
    {
        foreach (Spine s in Spines)
        {
            float target = s == hovered ? 1f : 0f;
            if (Mathf.IsEqualApprox(s.Out, target)) continue;
            s.Out = Mathf.MoveToward(s.Out, target, delta * 8f);
            Place(s);
        }
    }

    // ------------------------------------------------------------ actions

    public void Choose(ShelfBook b)
    {
        IsOpen = false;
        _layer.Visible = false;
        _overlay.Reset();
        foreach (Spine s in Spines) { s.Out = 0; Place(s); }
        Chosen?.Invoke(b.Id);
    }

    /// <summary>Padlock DONE confirmed (or a locked logbook whose story is not
    /// pinned yet): lock it for good and leave the shelf for the pin flow.</summary>
    public void Finish(ShelfBook b)
    {
        if (!b.Locked)
        {
            b.Locked = true;
            Lib.Save();
            Rebuild();
        }
        IsOpen = false;
        _layer.Visible = false;
        _overlay.Reset();
        foreach (Spine s in Spines) { s.Out = 0; Place(s); }
        FinishRequested?.Invoke(b);
    }

    /// <summary>Trash can confirmed: the logbook leaves the shelf for good.</summary>
    public void Delete(ShelfBook b)
    {
        bool wasOnDesk = b.Id == Lib.CurrentId;
        try { Lib.Delete(b); }
        catch (Exception e) { GD.PushError($"Could not delete logbook {b.Id}: {e.Message}"); return; }
        Rebuild();
        _camera.GlobalTransform = RowPose(_row);        // the last row may be gone
        _overlay.Card.Refresh();
        Deleted?.Invoke(wasOnDesk);
    }

    public void ToggleFavorite(ShelfBook b)
    {
        b.Favorite = !b.Favorite;
        Lib.Save();
        if (Sort == SortMode.Favorites) Rebuild();
    }

    /// <summary>The "frequent" tag: that logbook can lie in the stack on the desk.</summary>
    public void ToggleFrequent(ShelfBook b)
    {
        b.Frequent = !b.Frequent;
        Lib.Save();
    }

    /// <summary>The new-logbook tag was confirmed.</summary>
    public void CreateBook(string name, string collection)
    {
        ShelfBook b = Lib.NewBook(name, collection);
        Lib.CurrentId = b.Id;
        Lib.Save();
        IsOpen = false;
        _layer.Visible = false;
        _overlay.Reset();
        Created?.Invoke(b.Id);
    }

    /// <summary>Opens the shelf straight on a row, without the opening move
    /// (after a new logbook was customized: it is placed on the shelf).</summary>
    public void OpenAt(string id)
    {
        IsOpen = true;
        Rebuild();
        Spine s = Spines.Find(x => x.Book.Id == id);
        _row = s?.Row ?? 0;
        Transform3D from = _camera.GlobalTransform, to = RowPose(_row);
        float fov0 = _camera.Fov;
        _camMove?.Kill();
        _camMove = CreateTween();
        _camMove.TweenMethod(Callable.From<float>(t => { _camera.GlobalTransform = from.InterpolateWith(to, t); _camera.Fov = Mathf.Lerp(fov0, 35f, t); }), 0f, 1f, 0.9f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _camMove.TweenCallback(Callable.From(() => { _layer.Visible = true; _overlay.Appear(); _overlay.Flash(id); }));
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (UseKey(ev)) GetViewport().SetInputAsHandled();
    }

    /// <summary>The shortcuts of the bookshelf; true if this was one of them.</summary>
    public bool UseKey(InputEvent ev)
    {
        if (!IsOpen) return false;
        bool back = Shortcuts.Hit(ev, "back");
        if (_overlay.PopupOpen)
        {
            if (back) _overlay.ClosePopup();
            return back;
        }
        if (back || Shortcuts.Hit(ev, "left")) Close();
        else if (Shortcuts.Hit(ev, "row.up", true)) GoToRow(Row - 1);
        else if (Shortcuts.Hit(ev, "row.down", true)) GoToRow(Row + 1);
        else return false;
        return true;
    }
}
