using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// The achievements menu: the cork board on the left wall.
///
/// The pins are drawn by <see cref="BoardCanvas"/> into a SubViewport and that
/// picture is put on a quad over the cork of the 3D board (Room/Corkboard), so
/// they are visible from the room too. Opening the menu puts the camera
/// straight in front of the board (the whole board is seen at once); the 2D
/// parts (year plaque with arrows, hints, the zoomed reading view) are drawn
/// by <see cref="BoardOverlay"/>.
///
/// Board space (the Room/Corkboard node): the board stands in its XY plane and
/// its face looks toward +Z; the cork is 1.22 x 0.77 m.
/// </summary>
public partial class BoardScreen : Node
{
    public const float CorkW = 1.22f, CorkH = 0.77f, FaceZ = 0.0245f;

    /// <summary>D / Esc: back to the desk.</summary>
    public event Action Closed;
    /// <summary>"Read the logbook" on the stats card: take that logbook to the desk.</summary>
    public event Action<string> ReadRequested;

    public bool IsOpen { get; private set; }
    public bool Zoomed { get; private set; }
    public int Year { get; private set; } = DateTime.Now.Year;
    public BoardCanvas Canvas => _canvas;
    public BoardOverlay Overlay => _overlay;
    public Camera3D Camera => _camera;

    private Camera3D _camera;
    private Node3D _board;
    private SubViewport _vp;
    private BoardCanvas _canvas;
    private CanvasLayer _layer;
    private BoardOverlay _overlay;
    private Tween _camMove;

    public void Setup(Camera3D camera, Node3D board)
    {
        _camera = camera;
        _board = board;
        _vp = new SubViewport
        {
            Size = (Vector2I)BoardCanvas.Px,
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.LinearWithMipmaps,
        };
        AddChild(_vp);
        _canvas = new BoardCanvas();
        _vp.AddChild(_canvas);

        var quad = new MeshInstance3D
        {
            Name = "Pins",
            Mesh = new QuadMesh { Size = new Vector2(CorkW, CorkH) },
            Position = new Vector3(0, 0, FaceZ),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = _vp.GetTexture(),
                AlbedoColor = new Color(0.94f, 0.94f, 0.94f),     // a touch darker: it sits in the room light
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            },
        };
        _board.AddChild(quad);

        _layer = new CanvasLayer { Layer = 4, Visible = false };
        AddChild(_layer);
        _overlay = new BoardOverlay(this);
        _layer.AddChild(_overlay);
        ShowYear(DateTime.Now.Year);
        GetViewport().SizeChanged += () => { if (IsOpen && !Moving && !Zoomed) _camera.GlobalTransform = OpenPose(); };
    }

    // ------------------------------------------------------------ years

    public int FirstYear => Math.Min(Achievement.FirstYear(), DateTime.Now.Year);
    public bool HasPrev => Year > FirstYear;
    public bool HasNext => Year < DateTime.Now.Year;

    /// <summary>Puts the pins of that year on the board (every year starts a fresh board).</summary>
    public void ShowYear(int year)
    {
        Year = Math.Clamp(year, FirstYear, DateTime.Now.Year);
        _canvas.SetItems(Year, Achievement.OfYear(Year));
        Redraw();
        _overlay?.QueueRedraw();
    }

    /// <summary>Reload the pins (after a new one) and redraw the board picture.</summary>
    public void Refresh() => ShowYear(Year);

    /// <summary>The board picture is re-rendered every frame while the menu is open
    /// (hover, landing pin) and only once after a change otherwise.</summary>
    private void Redraw()
    {
        _canvas.QueueRedraw();
        _vp.RenderTargetUpdateMode = IsOpen ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Once;
    }

    // ------------------------------------------------------------ camera

    /// <summary>Camera straight in front of the board: the cork fills most of the
    /// window, with room above it for the year plaque (like the mockup).</summary>
    public Transform3D OpenPose(float fov = 35f)
    {
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Mathf.Max(1f, view.Y), tanV = Mathf.Tan(Mathf.DegToRad(fov / 2));
        float d = Mathf.Max(CorkW / 0.86f / (2 * tanV * aspect), CorkH / 0.74f / (2 * tanV));
        float visibleH = 2 * d * tanV;
        Vector3 pos = _board.GlobalTransform * new Vector3(0, 0.045f * visibleH, FaceZ + d);
        Vector3 normal = _board.GlobalTransform.Basis.Z.Normalized();
        return new Transform3D(Basis.Identity, pos).LookingAt(pos - normal, Vector3.Up);
    }

    public bool Moving => _camMove != null && _camMove.IsRunning();

    private void MoveCamera(Transform3D to, float fovTo, float seconds, Action done = null)
    {
        Transform3D from = _camera.GlobalTransform;
        float fov0 = _camera.Fov;
        _camMove?.Kill();
        _camMove = CreateTween();
        _camMove.TweenMethod(Callable.From<float>(t =>
        {
            _camera.GlobalTransform = from.InterpolateWith(to, t);
            _camera.Fov = Mathf.Lerp(fov0, fovTo, t);
        }), 0f, 1f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        if (done != null) _camMove.TweenCallback(Callable.From(done));
    }

    /// <summary>Opens the board menu (camera glides to face it). landingId: a
    /// logbook just pinned: its pin drops in and the thread grows to it.</summary>
    public void Open(string landingId = null)
    {
        if (IsOpen) return;
        IsOpen = true;
        Zoomed = false;
        ShowYear(DateTime.Now.Year);
        MoveCamera(OpenPose(), 35f, 0.9f, () =>
        {
            _layer.Visible = true;
            _overlay.Appear();
            int i = landingId == null ? -1 : _canvas.Items.FindIndex(a => a.Book.Id == landingId);
            if (i >= 0) _canvas.PlayLanding(i);
        });
    }

    public void Close()
    {
        if (!IsOpen || Moving) return;
        IsOpen = false;
        _layer.Visible = false;
        _canvas.Hover = -1;
        _canvas.PointAt(null);
        Redraw();
        Closed?.Invoke();
    }

    // ------------------------------------------------------------ mouse on the board

    /// <summary>Screen point to board pixels (false if the ray misses the cork).</summary>
    public bool BoardPoint(Vector2 screen, out Vector2 px)
    {
        px = default;
        Transform3D inv = _board.GlobalTransform.AffineInverse();
        Vector3 o = inv * _camera.ProjectRayOrigin(screen);
        Vector3 d = inv.Basis * _camera.ProjectRayNormal(screen);
        if (Mathf.Abs(d.Z) < 1e-5f) return false;
        float t = (FaceZ - o.Z) / d.Z;
        if (t <= 0) return false;
        Vector3 hit = o + d * t;
        px = new Vector2((hit.X / CorkW + 0.5f) * BoardCanvas.Px.X, (0.5f - hit.Y / CorkH) * BoardCanvas.Px.Y);
        return px.X >= 0 && px.Y >= 0 && px.X <= BoardCanvas.Px.X && px.Y <= BoardCanvas.Px.Y;
    }

    /// <summary>Board pixels to a world point on the cork.</summary>
    public Vector3 BoardToWorld(Vector2 px)
        => _board.GlobalTransform * new Vector3((px.X / BoardCanvas.Px.X - 0.5f) * CorkW, (0.5f - px.Y / BoardCanvas.Px.Y) * CorkH, FaceZ);

    /// <summary>Called by the overlay with the mouse position (screen).</summary>
    public int UpdateHover(Vector2 screen)
    {
        bool on = !Zoomed && !Moving && !_overlay.Writing && BoardPoint(screen, out _);
        BoardPoint(screen, out Vector2 px);
        _canvas.PointAt(on ? px : null);
        int h = on && _canvas.HoverNote == null ? _canvas.HitTest(px) : -1;
        _canvas.Hover = h;
        return h;
    }

    // ------------------------------------------------------------ zoom on one achievement

    public void ZoomTo(int i)
    {
        if (Zoomed || Moving || i < 0 || i >= _canvas.Items.Count) return;
        Zoomed = true;
        _canvas.Hover = -1;
        Vector2 pin = _canvas.PinOf(i);
        Vector3 target = BoardToWorld(pin + new Vector2(0, 110));
        Vector3 normal = _board.GlobalTransform.Basis.Z.Normalized();
        Vector3 pos = target + normal * 0.5f;
        var to = new Transform3D(Basis.Identity, pos).LookingAt(target, Vector3.Up);
        MoveCamera(to, 35f, 0.55f);
        _overlay.ShowZoom(_canvas.Items[i]);
    }

    public void Unzoom()
    {
        if (!Zoomed) return;
        _overlay.HideZoom();
        MoveCamera(OpenPose(), 35f, 0.5f, () => Zoomed = false);
    }

    public void Read(Achievement a)
    {
        IsOpen = false;
        Zoomed = false;
        _layer.Visible = false;
        _overlay.HideZoom(instant: true);
        Redraw();
        ReadRequested?.Invoke(a.Book.Id);
    }

    public override void _Process(double delta)
    {
        if (IsOpen) _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        else if (_vp.RenderTargetUpdateMode == SubViewport.UpdateMode.Always) _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (UseKey(ev)) GetViewport().SetInputAsHandled();
    }

    /// <summary>The shortcuts of the board; true if this was one of them.</summary>
    public bool UseKey(InputEvent ev)
    {
        if (!IsOpen) return false;
        if (_overlay.Writing)
        {
            if (!Shortcuts.Hit(ev, "back")) return false;
            _overlay.Tag.Close();
            return true;
        }
        if (Zoomed)
        {
            if (Prefs.Now.Access.Speaker && Shortcuts.Hit(ev, "read")) _overlay.ReadOutLoud();
            else if (Shortcuts.Hit(ev, "back")) Unzoom();
            else return false;
        }
        else if (Shortcuts.Hit(ev, "year.prev")) ShowYear(Year - 1);
        else if (Shortcuts.Hit(ev, "year.next")) ShowYear(Year + 1);
        else if (Shortcuts.Hit(ev, "right") || Shortcuts.Hit(ev, "back")) Close();
        else return false;
        return true;
    }
}
