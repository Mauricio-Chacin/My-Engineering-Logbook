using System;
using Godot;
using MyEngineeringLogbook.Logbook.Book;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// The "Custom" screen: the camera looks straight down at the cutting mat,
/// the logbook slides into the middle of the mat, and the 4 tools on its
/// corners (ruler, sticker pack, paint palette, paper organizer) become the
/// menu. Hovering a tool draws rough "courtroom sketch" loops around it and
/// shows its label (<see cref="HubOverlay"/>); clicking it opens that menu.
///
/// The hub owns the 3D moves (camera, book), the saved look, and the copy of
/// the look that a menu edits (saved only when the menu's DONE is pressed).
/// </summary>
public partial class CustomizeHub : Node
{
    /// <summary>Back at the desk (the camera finished moving back).</summary>
    [Signal] public delegate void ClosedEventHandler();
    /// <summary>A tool was clicked: 0 ruler, 1 stickers, 2 paint, 3 paper.</summary>
    [Signal] public delegate void ToolChosenEventHandler(int index);

    public const float MoveSeconds = 1.1f;

    /// <summary>A menu's changes were saved (Main then resizes the log pages).</summary>
    public event Action Saved;

    /// <summary>One clickable tool on the mat.</summary>
    public class Tool
    {
        public Node3D Node;      // the 3D model on the mat
        public string Label;     // hover label
        public Vector2 Half;     // half size of its hover loop, in mat meters (x, z)
        public Vector2 Offset;   // loop center relative to the model origin (mat x, z)
    }

    public Tool[] Tools { get; private set; }
    public bool IsOpen { get; private set; }
    public HubOverlay Overlay => _overlay;

    /// <summary>The saved look and cover paint (what the desk book shows).</summary>
    public LogbookLook Look { get; private set; }
    public CoverPaint Paint { get; private set; }
    /// <summary>The copies a menu edits; saved into Look / Paint on DONE.</summary>
    public LogbookLook Editing { get; private set; }
    public CoverPaint EditingPaint { get; private set; }
    /// <summary>true while the back cover faces up (menus with "Flip cover").</summary>
    public bool Flipped { get; private set; }
    public BookRig Book => _book;

    /// <summary>Height of the closed book's top cover above the mat surface.</summary>
    public float BookTop => MatTop + BookRig.ClosedHeight;
    private const float MatTop = 0.0045f;
    /// <summary>Cutting mat size in meters (tools/gen_models.py MAT_W, MAT_D).</summary>
    public const float MatW = 0.72f, MatD = 0.42f;

    private Camera3D _camera;
    private Node3D _mat;
    private BookRig _book;
    private Transform3D _cameraBack, _bookBack;   // where camera and book were at the desk
    private float _fovBack;
    private CanvasLayer _layer, _menuLayer;
    private HubOverlay _overlay;
    private CustomMenu[] _menus;
    private CustomMenu _menu;                      // the open menu (null on the hub)
    private Tween _bookMove;

    public MeasureMenu Measure => (MeasureMenu)_menus[0];
    public StickerMenu StickerMenu => (StickerMenu)_menus[1];
    public PaintMenu PaintMenu => (PaintMenu)_menus[2];
    public MaterialsMenu MaterialsMenu => (MaterialsMenu)_menus[3];

    public void Setup(Camera3D camera, Node3D mat, BookRig book, LogbookLook look, CoverPaint paint)
    {
        _camera = camera;
        _mat = mat;
        _book = book;
        Look = look;
        Paint = paint;
        Tools = new[]
        {
            new Tool { Node = mat.GetNode<Node3D>("Ruler"), Label = "Customize measurements", Half = new Vector2(0.09f, 0.06f) },
            new Tool { Node = mat.GetNode<Node3D>("StickerPack"), Label = "Add stickers", Half = new Vector2(0.062f, 0.075f) },
            new Tool { Node = mat.GetNode<Node3D>("Palette"), Label = "Customize logbook colors", Half = new Vector2(0.082f, 0.062f) },
            new Tool { Node = mat.GetNode<Node3D>("PaperOrganizer"), Label = "Customize logbook materials", Half = new Vector2(0.082f, 0.07f) },
        };

        // The overlay lives on its own CanvasLayer so it draws above the 3D view.
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        AddChild(_layer);
        _overlay = new HubOverlay(this);
        _layer.AddChild(_overlay);
        _overlay.BackPressed += Close;
        _overlay.ToolClicked += OpenMenu;

        // Menus share one layer; only one menu is visible at a time.
        _menuLayer = new CanvasLayer { Layer = 5, Visible = false };
        AddChild(_menuLayer);
        _menus = new CustomMenu[] { new MeasureMenu(), new StickerMenu(), new PaintMenu(), new MaterialsMenu() };
        foreach (CustomMenu m in _menus)
        {
            m.Init(this);
            m.Visible = false;
            _menuLayer.AddChild(m);
            m.Done += CloseMenu;
        }
    }

    /// <summary>Glides from the desk view to the top-down mat view.</summary>
    /// <summary>Another logbook was taken from the shelf: customize that one.</summary>
    public void SetLogbook(LogbookLook look, CoverPaint paint)
    {
        Look = look;
        Paint = paint;
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (!_resizeHooked) { _camera.GetViewport().SizeChanged += OnViewportResized; _resizeHooked = true; }
        _cameraBack = _camera.GlobalTransform;
        _fovBack = _camera.Fov;
        _bookBack = _book.GlobalTransform;

        Transform3D camTo = TopDownPose(out float fovTo);
        Transform3D bookTo = BookOnMat();
        Tween move = CreateTween();
        move.TweenMethod(Callable.From<float>(t =>
        {
            _camera.GlobalTransform = _cameraBack.InterpolateWith(camTo, t);
            _camera.Fov = Mathf.Lerp(_fovBack, fovTo, t);
            _book.GlobalTransform = Hop(_bookBack, bookTo, t);
        }), 0f, 1f, MoveSeconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        move.TweenCallback(Callable.From(() => _overlay.Show(_layer)));
    }

    /// <summary>Back to desk: overlay out, camera and book glide back.</summary>
    public void Close()
    {
        if (!IsOpen) return;
        _overlay.HideNow(_layer);
        Transform3D camFrom = _camera.GlobalTransform, bookFrom = _book.GlobalTransform;
        float fovFrom = _camera.Fov;
        Tween move = CreateTween();
        move.TweenMethod(Callable.From<float>(t =>
        {
            _camera.GlobalTransform = camFrom.InterpolateWith(_cameraBack, t);
            _camera.Fov = Mathf.Lerp(fovFrom, _fovBack, t);
            _book.GlobalTransform = Hop(bookFrom, _bookBack, t);
        }), 0f, 1f, MoveSeconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        move.TweenCallback(Callable.From(() =>
        {
            IsOpen = false;
            EmitSignal(SignalName.Closed);
        }));
    }

    // ---------------------------------------------------------------- menus

    /// <summary>Opens menu i: 0 measurements, 1 stickers, 2 paint, 3 materials.</summary>
    public void OpenMenu(int i)
    {
        EmitSignal(SignalName.ToolChosen, i);
        _overlay.HideNow(_layer);
        foreach (Tool t in Tools) t.Node.Visible = false;      // a clean mat for the menu
        Editing = Look.Copy();
        EditingPaint = Paint.Clone();
        _undo.Clear();
        _redo.Clear();
        Flipped = false;
        _menu = _menus[i];
        _book.Visible = true;          // (the Paper menu hides it; every other menu shows it)
        RefreshBook();
        MoveBook(MenuBookPose(), 0.6f);
        _menuLayer.Visible = true;
        _menu.Visible = true;
        _menu.Begin();
        if (Narrow) MoveCamera(CameraPose(), 0.6f);       // narrow window: zoom in on the book
    }

    /// <summary>DONE: keep the edited look, save it, and go back to the hub.</summary>
    public void CloseMenu()
    {
        if (_menu == null) return;
        Look.CopyFrom(Editing);
        Paint.CopyFrom(EditingPaint);
        Look.Save();
        Paint.Save();
        Saved?.Invoke();
        _menu.End();
        _book.Visible = true;          // the Paper menu hid it: never leave the hub without the book
        _menu.Visible = false;
        _menu = null;
        _menuLayer.Visible = false;
        Flipped = false;
        _book.SetOpenAmount(0f);
        RefreshBook();
        foreach (Tool t in Tools) t.Node.Visible = true;
        MoveBook(BookOnMat(), 0.6f);
        if (Narrow) MoveCamera(TopDownPose(out _), 0.6f); // back to the whole mat
        GetTree().CreateTimer(0.6).Timeout += () => _overlay.Show(_layer);
    }

    // ------------------------------------------------- undo / redo / discard
    // Each entry is a full copy of the look and of both paint pictures, taken
    // just BEFORE a change. Undo puts the newest one back (and keeps the
    // current state for Redo).
    private record Snapshot(LogbookLook Look, Image Front, Image Back);
    private readonly System.Collections.Generic.List<Snapshot> _undo = new(), _redo = new();
    private const int MaxUndo = 20;

    private Snapshot Take() => new(Editing.Copy(), (Image)EditingPaint.Images[0].Duplicate(), (Image)EditingPaint.Images[1].Duplicate());

    private void Put(Snapshot s)
    {
        Editing.CopyFrom(s.Look);
        for (int i = 0; i < 2; i++)
        {
            EditingPaint.Images[i].CopyFrom(i == 0 ? s.Front : s.Back);
            EditingPaint.Textures[i].Update(EditingPaint.Images[i]);
        }
        RefreshBook();
        _menu?.Restored();
    }

    /// <summary>Menus call this right before they change something.</summary>
    public void Checkpoint()
    {
        if (_menu == null) return;
        _undo.Add(Take());
        if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        _redo.Clear();
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Undo()
    {
        if (_menu == null || _undo.Count == 0) return;
        _redo.Add(Take());
        Put(_undo[^1]);
        _undo.RemoveAt(_undo.Count - 1);
    }

    public void Redo()
    {
        if (_menu == null || _redo.Count == 0) return;
        _undo.Add(Take());
        Put(_redo[^1]);
        _redo.RemoveAt(_redo.Count - 1);
    }

    /// <summary>Discard changes: back to how the logbook was when the menu opened
    /// (this can itself be undone).</summary>
    public void Discard()
    {
        if (_menu == null) return;
        Checkpoint();
        var saved = new Snapshot(Look, Paint.Images[0], Paint.Images[1]);
        Put(saved);
    }

    // ---------------------------------------------------------- keyboard
    public override void _UnhandledInput(InputEvent ev)
    {
        if (UseKey(ev)) GetViewport().SetInputAsHandled();
    }

    /// <summary>The shortcuts of the mat and its menus; true if this was one of them.</summary>
    public bool UseKey(InputEvent ev)
    {
        if (!IsOpen) return false;
        if (_menu != null)
        {
            if (Shortcuts.Hit(ev, "back")) CloseMenu();                     // keeps the changes, like DONE
            else if (Shortcuts.Hit(ev, "undo", true)) Undo();
            else if (Shortcuts.Hit(ev, "redo", true)) Redo();
            else return _menu.UseKey(ev);
            return true;
        }
        if (!_layer.Visible || !Shortcuts.Hit(ev, "back")) return false;
        Close();                                                            // hub: back to the desk
        return true;
    }

    // ------------------------------------------------- narrow windows (split screen)

    /// <summary>A narrow window (split screen, portrait): the menus zoom in on the
    /// book and their side panels become pull-out drawers (see CustomMenu).</summary>
    public bool Narrow
    {
        get
        {
            Vector2 v = _camera.GetViewport().GetVisibleRect().Size;
            return v.X / Mathf.Max(1f, v.Y) < 1.3f;
        }
    }

    /// <summary>Where the menus lay out their 2D parts: the mat, or the whole
    /// window when a narrow window zooms in on the book.</summary>
    public Rect2 UiFrame() => Narrow && _menu != null ? _camera.GetViewport().GetVisibleRect() : MatScreenRect();

    /// <summary>The camera for the current state: whole mat, or (narrow window, in
    /// a menu) the menu's focus area fitted between the title and the buttons.</summary>
    private Transform3D CameraPose()
    {
        Transform3D whole = TopDownPose(out _);
        if (!Narrow || _menu == null) return whole;
        Rect2 focus = _menu.FocusRect(Editing);                          // mat meters (x, z)
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        // screen pixels: the free part of the window (an open drawer pushes the book aside)
        Rect2 free = _menu.FreeRect();
        var target = new Rect2(free.Position.X + free.Size.X * 0.05f, view.Y * 0.13f, free.Size.X * 0.9f, view.Y * 0.66f);
        float ppm = Mathf.Min(target.Size.X / focus.Size.X, target.Size.Y / focus.Size.Y);       // pixels per meter
        float h = view.Y / (2f * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2f)) * ppm);
        Vector2 c = focus.GetCenter() - (target.GetCenter() - view / 2f) / ppm;                   // mat point under the screen center
        Vector3 center = _mat.GlobalTransform * new Vector3(c.X, BookTop, c.Y);
        Vector3 north = -_mat.GlobalTransform.Basis.Z.Normalized();
        return new Transform3D(Basis.Identity, center + Vector3.Up * h).LookingAt(center, north);
    }

    private bool _resizeHooked;

    /// <summary>The window changed size while Customize is open: re-frame.</summary>
    private void OnViewportResized()
    {
        if (!IsOpen) return;
        _camera.GlobalTransform = CameraPose();
    }

    /// <summary>Screen rectangle of the cutting mat (menus place everything inside it).</summary>
    public Rect2 MatScreenRect()
    {
        Vector2 a = MatToScreen(new Vector2(-MatW / 2, -MatD / 2), MatTop);
        Vector2 b = MatToScreen(new Vector2(MatW / 2, MatD / 2), MatTop);
        return new Rect2(a, b - a).Abs();
    }

    /// <summary>Puts the look being edited (or the saved one on the hub) onto the 3D book.</summary>
    public void RefreshBook()
    {
        LogbookLook look = _menu != null ? Editing : Look;
        CoverPaint paint = _menu != null ? EditingPaint : Paint;
        CoverLook.Apply(_book, look, paint);
        ApplyShape(look);
    }

    /// <summary>Reshapes the 3D book to a look; in a menu it also keeps the
    /// book's top-left corner in place (so the rulers stay put).</summary>
    public void ApplyShape(LogbookLook look)
    {
        // A fast mouse sends several drag events per frame: remember the request
        // and reshape the book once, in the next _Process.
        _shapeLook = look;
    }

    private LogbookLook _shapeLook;

    public override void _Process(double delta)
    {
        // narrow window: the camera follows the drawers, so the book always sits
        // in the free part of the window (CameraPose). Cheap: one transform.
        if (_menu != null && Narrow && (_camMove == null || !_camMove.IsRunning()))
            _camera.GlobalTransform = CameraPose();
        if (_shapeLook == null) return;
        LogbookLook look = _shapeLook;
        _shapeLook = null;
        _book.SetShape(look.WidthCm / 100f, look.HeightCm / 100f, look.CornerMm / 1000f);
        // The pages inside follow the cover live (else the old, bigger pages poke
        // out). Only their 3D quads here: the page pictures are resized once,
        // when the size is saved (Main.ApplyPageSize).
        Logbook.Pages.PageGeometry.SetFromCover(look.WidthCm, look.HeightCm);
        _book.SetPageMeshes(Logbook.Pages.PageGeometry.WidthCm / 100f, Logbook.Pages.PageGeometry.HeightCm / 100f);
        if (_menu != null && (_bookMove == null || !_bookMove.IsRunning()))
            _book.GlobalTransform = MenuBookPose();
    }

    /// <summary>Turns the book over (front / back cover up), with a little hop.</summary>
    public void SetFlipped(bool back)
    {
        if (back == Flipped || _menu == null) return;
        Flipped = back;
        MoveBook(MenuBookPose(), 0.5f, 0.12f);
    }

    /// <summary>Top-left corner of the book on the mat in the open menu.</summary>
    public Vector2 MenuBookTopLeft => _menu?.BookTopLeft(Editing) ?? new Vector2(-0.2f, -0.135f);

    private Transform3D MenuBookPose()
    {
        Vector2 tl = MenuBookTopLeft;
        var pose = new Transform3D(Basis.Identity, new Vector3(tl.X, MatTop, tl.Y + Editing.HeightCm / 200f));
        if (Flipped)   // half turn around the book's long axis, back cover up
            pose *= CoverSkin.ViewToPart(true, _book.CoverWidth, BookRig.ClosedHeight);
        return _mat.GlobalTransform * pose;
    }

    private void MoveBook(Transform3D to, float seconds, float hop = 0.06f)
    {
        _bookMove?.Kill();
        Transform3D from = _book.GlobalTransform;
        _bookMove = CreateTween();
        _bookMove.TweenMethod(Callable.From<float>(t => _book.GlobalTransform = Hop(from, to, t, hop)), 0f, 1f, seconds)
                 .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    private Tween _camMove;

    private void MoveCamera(Transform3D to, float seconds)
    {
        Transform3D from = _camera.GlobalTransform;
        _camMove?.Kill();
        _camMove = CreateTween();
        _camMove.TweenMethod(Callable.From<float>(t => _camera.GlobalTransform = from.InterpolateWith(to, t)), 0f, 1f, seconds)
                     .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    /// <summary>Blend between two poses with a small lift in the middle,
    /// so the book "hops" over the desk instead of sliding through things.</summary>
    private static Transform3D Hop(Transform3D a, Transform3D b, float t, float hop = 0.06f)
    {
        Transform3D x = a.InterpolateWith(b, t);
        x.Origin += Vector3.Up * hop * Mathf.Sin(t * Mathf.Pi);
        return x;
    }

    /// <summary>Book pose that puts the closed book's center on the mat center,
    /// lined up with the mat. (The book's origin is on its spine, so we shift
    /// it left by half the book width.)</summary>
    private Transform3D BookOnMat()
    {
        var local = new Transform3D(Basis.Identity, new Vector3(-_book.CoverWidth / 2f, MatTop, 0));
        return _mat.GlobalTransform * local;
    }

    /// <summary>Camera straight above the mat, mat "north" (-Z) at the top of
    /// the screen, high enough that the whole mat fits the window.</summary>
    public Transform3D TopDownPose(out float fov, float margin = 1.03f)
    {
        fov = 40f;
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Mathf.Max(1f, view.Y);
        float spanPerHeight = 2f * Mathf.Tan(Mathf.DegToRad(fov / 2f));   // visible height per meter of height
        
        float h = Mathf.Max(MatD * margin / spanPerHeight, MatW * margin / (spanPerHeight * aspect));

        Vector3 center = _mat.GlobalTransform.Origin;
        Vector3 north = -_mat.GlobalTransform.Basis.Z.Normalized();
        var pose = new Transform3D(Basis.Identity, center + Vector3.Up * h);
        return pose.LookingAt(center, north);
    }

    // ------------------------------------------------- mat <-> screen helpers

    /// <summary>Screen rectangle of a tool's hover loop (for the overlay).</summary>
    public Rect2 ScreenRect(Tool tool)
    {
        Transform3D m = _mat.GlobalTransform;
        Vector3 c = m.AffineInverse() * tool.Node.GlobalTransform.Origin;   // tool center in mat coordinates
        c += new Vector3(tool.Offset.X, 0, tool.Offset.Y);
        Vector2 a = _camera.UnprojectPosition(m * (c + new Vector3(-tool.Half.X, 0, -tool.Half.Y)));
        Vector2 b = _camera.UnprojectPosition(m * (c + new Vector3(tool.Half.X, 0, tool.Half.Y)));
        return new Rect2(a, b - a).Abs();
    }

    /// <summary>Screen rectangle of the logbook on the hub (arrows avoid it).</summary>
    public Rect2 BookScreenRect()
    {
        Transform3D m = _mat.GlobalTransform;
        float w = _book.CoverWidth / 2f, d = _book.CoverDepth / 2f;
        Vector2 a = _camera.UnprojectPosition(m * new Vector3(-w, 0, -d));
        Vector2 b = _camera.UnprojectPosition(m * new Vector3(w, 0, d));
        return new Rect2(a, b - a).Abs();
    }

    /// <summary>Screen point of a mat point (x, z in meters) at a height above the mat origin.</summary>
    public Vector2 MatToScreen(Vector2 xz, float height)
        => _camera.UnprojectPosition(_mat.GlobalTransform * new Vector3(xz.X, height, xz.Y));

    /// <summary>Mat point (x, z) under a screen point, on the plane at that height.</summary>
    public Vector2 ScreenToMat(Vector2 screen, float height)
    {
        Transform3D m = _mat.GlobalTransform;
        var plane = new Plane(m.Basis.Y.Normalized(), m * new Vector3(0, height, 0));
        Vector3? hit = plane.IntersectsRay(_camera.ProjectRayOrigin(screen), _camera.ProjectRayNormal(screen));
        if (hit == null) return Vector2.Zero;
        Vector3 local = m.AffineInverse() * hit.Value;
        return new Vector2(local.X, local.Z);
    }

    /// <summary>Cover point (u, v from 0 to 1) under a screen point, for the cover facing up.</summary>
    public Vector2 ScreenToCover(Vector2 screen)
    {
        Vector2 p = ScreenToMat(screen, BookTop), tl = MenuBookTopLeft;
        return new Vector2((p.X - tl.X) / (Editing.WidthCm / 100f), (p.Y - tl.Y) / (Editing.HeightCm / 100f));
    }

    /// <summary>Screen point of a cover point (u, v) on the cover facing up.</summary>
    public Vector2 CoverToScreen(Vector2 uv)
    {
        Vector2 tl = MenuBookTopLeft;
        return MatToScreen(tl + uv * new Vector2(Editing.WidthCm / 100f, Editing.HeightCm / 100f), BookTop);
    }

    /// <summary>The side facing up: 0 front, 1 back.</summary>
    public int Side => Flipped ? 1 : 0;
}
