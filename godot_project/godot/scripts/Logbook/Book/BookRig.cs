using System;
using Godot;
using MyEngineeringLogbook.Logbook.Pages;

namespace MyEngineeringLogbook.Logbook.Book;

/// <summary>
/// The 3D logbook on the desk, built from three low-poly parts:
///   Back  (back cover + right page block + ribbon)  - never rotates
///   Hinge (pivot on the spine) -> Front (front cover + left page block)
///   Band  (elastic band, only while closed)
/// Its origin is ON THE SPINE, so opening = rotating the hinge 180 degrees.
///
/// The two visible pages are SubViewports drawn by PageCanvas and shown on flat
/// 3D quads. A page turn is a 3D sheet that rotates around the spine with the
/// old and new page images on its two faces.
/// </summary>
public partial class BookRig : Node3D
{
    // Must match tools/gen_models.py (BOOK_W, BOOK_D, COVER_T, BLOCK_T).
    private const float CoverT = 0.003f, BlockT = 0.008f;
    private const float Gutter = 0.002f;
    // Page size in meters: follows the logbook size (see SetPageSize).
    private static float PageW = 0.144f, PageD = 0.202f;
    public static float PageWidth => PageW;
    public static float PageDepth => PageD;
    public static float SpreadWidth => 2 * (PageW + Gutter);   // meters
    private const float Top = CoverT + BlockT;               // page surface height
    private const float ClosedAngle = -Mathf.Pi;

    public PageCanvas LeftCanvas { get; private set; }
    public PageCanvas RightCanvas { get; private set; }

    private Node3D _back, _hinge, _front, _band, _sheet;
    private SubViewport _leftVp, _rightVp;
    private MeshInstance3D _leftCard, _rightCard, _sheetFront, _sheetBack, _leftPage, _rightPage;
    private StandardMaterial3D _leftMat, _rightMat;
    private float _open;     // 0 = closed, 1 = open

    public override void _Ready()
    {
        _back = Instance("logbook_back", this);
        _band = Instance("logbook_band", this);
        _hinge = new Node3D { Name = "Hinge", Position = new Vector3(0, Top, 0) };   // half the closed stack
        AddChild(_hinge);
        _front = Instance("logbook_front", _hinge);
        _front.Position = new Vector3(0, -Top, 0);
        ToonMaterials.Apply(this);
        _shape.AddPart(_back, +1);
        _shape.AddPart(_band, +1);
        _shape.AddPart(_front, -1);
        // Customizable cover skins (color, paint, material, stickers).
        FrontSkin = new CoverSkin(false, 2 * Top);
        BackSkin = new CoverSkin(true, 2 * Top);
        _front.AddChild(FrontSkin);
        _back.AddChild(BackSkin);

        (_leftVp, LeftCanvas) = MakePage("LeftPage");
        (_rightVp, RightCanvas) = MakePage("RightPage");

        // Page quads sit 0.4 mm above the page blocks.
        float leftX0 = -Gutter - PageW, rightX0 = Gutter;
        _leftMat = Unshaded(_leftVp.GetTexture());
        _rightMat = Unshaded(_rightVp.GetTexture());
        _leftPage = Quad(_front, leftX0, Top + 0.0004f, _leftMat, up: true);
        _rightPage = Quad(_back, rightX0, Top + 0.0004f, _rightMat, up: true);
        _leftCard = Quad(_front, leftX0, Top + 0.0007f, Unshaded(null), up: true);
        _rightCard = Quad(_back, rightX0, Top + 0.0007f, Unshaded(null), up: true);
        _leftCard.Visible = _rightCard.Visible = false;

        // The turning sheet pivots on the spine; its quads start on the right page.
        _sheet = new Node3D { Name = "FlipSheet", Position = new Vector3(0, Top + 0.001f, 0), Visible = false };
        _back.AddChild(_sheet);
        _sheetFront = Quad(_sheet, rightX0, 0, Unshaded(null), up: true);
        _sheetBack = Quad(_sheet, rightX0, 0, Unshaded(null), up: false);

        SetOpenAmount(0f);
    }

    // ---- Shape (Customize > Measurements) ------------------------------------

    private readonly BookShape _shape = new();
    private Vector3 _size = new(BookShape.W0, BookShape.D0, BookShape.R0);   // (width, depth, corner) in meters
    private Tween _morph;

    /// <summary>Current cover width / depth (meters).</summary>
    public float CoverWidth => _size.X;
    public CoverSkin FrontSkin { get; private set; }
    public CoverSkin BackSkin { get; private set; }
    public CoverSkin Skin(int side) => side == 0 ? FrontSkin : BackSkin;
    /// <summary>Height of the closed book's top cover above its base.</summary>
    public const float ClosedHeight = 2 * Top;
    public float CoverDepth => _size.Y;

    /// <summary>Reshapes the book right away (meters).</summary>
    public void SetShape(float width, float depth, float corner)
    {
        _size = new Vector3(width, depth, corner);
        _shape.Apply(width, depth, corner);
        FrontSkin?.Rebuild(width, depth, corner);
        BackSkin?.Rebuild(width, depth, corner);
    }

    /// <summary>Smoothly reshapes the book over some seconds.</summary>
    public void MorphShape(float width, float depth, float corner, float seconds)
    {
        _morph?.Kill();
        Vector3 from = _size, to = new(width, depth, corner);
        _morph = CreateTween();
        _morph.TweenMethod(Callable.From<float>(t =>
        {
            Vector3 v = from.Lerp(to, t);
            SetShape(v.X, v.Y, v.Z);
        }), 0f, 1f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    /// <summary>
    /// New page size (meters). Rebuilds the 6 page quads and the page textures'
    /// drawing area (page units come from PageGeometry, set by the caller).
    /// </summary>
    public void SetPageSize(float width, float depth)
    {
        SetPageMeshes(width, depth);
        var units = (Vector2I)PageGeometry.Size;
        _leftVp.Size2DOverride = _rightVp.Size2DOverride = units;
        LeftCanvas.Size = RightCanvas.Size = PageGeometry.Size;
        InvalidatePages();
    }

    /// <summary>Only resizes the 6 page quads (cheap). Used live while the size
    /// rulers are dragged in Customize, where the closed book hides the page
    /// pictures; <see cref="SetPageSize"/> later also resizes the pictures.</summary>
    public void SetPageMeshes(float width, float depth)
    {
        if (Mathf.IsEqualApprox(width, PageW) && Mathf.IsEqualApprox(depth, PageD) && _leftPage.Mesh != null) return;
        PageW = width;
        PageD = depth;
        float leftX0 = -Gutter - PageW, rightX0 = Gutter;
        _leftPage.Mesh = QuadMesh(leftX0, Top + 0.0004f, true);
        _rightPage.Mesh = QuadMesh(rightX0, Top + 0.0004f, true);
        _leftCard.Mesh = QuadMesh(leftX0, Top + 0.0007f, true);
        _rightCard.Mesh = QuadMesh(rightX0, Top + 0.0007f, true);
        _sheetFront.Mesh = QuadMesh(rightX0, 0, true);
        _sheetBack.Mesh = QuadMesh(rightX0, 0, false);
    }

    // ---- Opening -----------------------------------------------------------

    /// <summary>0 = closed, 1 = lying fully open.</summary>
    public void SetOpenAmount(float t)
    {
        _open = t;
        _hinge.Rotation = new Vector3(0, 0, Mathf.Lerp(ClosedAngle, 0f, t));
        _band.Visible = t <= 0.001f;
    }

    public Tween AnimateOpen(bool open, float seconds)
    {
        Tween tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(SetOpenAmount), _open, open ? 1f : 0f, seconds)
          .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        return tw;
    }

    // ---- Pages ---------------------------------------------------------------

    /// <summary>Redraws both pages once (they are not redrawn every frame).</summary>
    public void InvalidatePages()
    {
        LeftCanvas.QueueRedraw();
        RightCanvas.QueueRedraw();
        _leftVp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _rightVp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>
    /// Sharp text: render each page texture at EXACTLY the size the page has on
    /// screen (in real window pixels), so one texture pixel = one screen pixel.
    /// The camera looks straight down while editing, so the page is not skewed.
    /// </summary>
    public void SetPagePixelSize(Vector2 pixels)
    {
        // Rounded down: a texture that is a pixel bigger than the page loses a row, maybe the one with a rule.
        var size = new Vector2I(Mathf.FloorToInt(pixels.X + 0.01f), Mathf.FloorToInt(pixels.Y + 0.01f));
        size = size.Clamp(new Vector2I(120, 120), new Vector2I(3200, 3360));
        _leftVp.Size = _rightVp.Size = size;
        InvalidatePages();
    }

    /// <summary>
    /// true while reading (1:1 pixels: "nearest" keeps text crisp, no blur);
    /// false while the book moves (smooth "linear" filtering looks better then).
    /// </summary>
    public void SetCrisp(bool crisp)
    {
        var f = crisp ? BaseMaterial3D.TextureFilterEnum.Nearest : BaseMaterial3D.TextureFilterEnum.Linear;
        _leftMat.TextureFilter = _rightMat.TextureFilter = f;
    }

    /// <summary>World point of a page point (page units) on the left or right page.</summary>
    public Vector3 PageToWorld(bool leftPage, Vector2 p)
    {
        float x0 = leftPage ? -Gutter - PageW : Gutter;
        Vector2 uv = p / PageGeometry.Size;
        return _back.GlobalTransform * new Vector3(x0 + uv.X * PageW, Top, -PageD / 2 + uv.Y * PageD);
    }

    /// <summary>World point on the page surface at the spine center.</summary>
    public Vector3 SurfaceOrigin => _back.GlobalTransform * new Vector3(0, Top, 0);

    /// <summary>World-space corners of the open spread (for placing the toolbar).</summary>
    public Vector3 SpreadCorner(bool left, bool top)
    {
        float x = left ? -Gutter - PageW : Gutter + PageW;
        float z = top ? -PageD / 2 : PageD / 2;
        return _back.GlobalTransform * new Vector3(x, Top, z);
    }

    /// <summary>
    /// Converts a screen ray into a page hit: side (-1 left, +1 right) and the
    /// point in page units. Returns false if the ray misses both pages.
    /// </summary>
    public bool RayToPage(Vector3 from, Vector3 dir, out int side, out Vector2 pagePoint)
    {
        side = 0;
        pagePoint = Vector2.Zero;
        Transform3D t = _back.GlobalTransform;
        var plane = new Plane(t.Basis.Y.Normalized(), t * new Vector3(0, Top, 0));
        Vector3? hit = plane.IntersectsRay(from, dir);
        if (hit == null) return false;

        Vector3 local = t.AffineInverse() * hit.Value;
        float v = (local.Z + PageD / 2) / PageD;
        float uRight = (local.X - Gutter) / PageW;
        float uLeft = (local.X + Gutter + PageW) / PageW;
        if (v < 0 || v > 1) return false;
        if (uRight is >= 0 and <= 1) { side = 1; pagePoint = new Vector2(uRight, v) * PageGeometry.Size; return true; }
        if (uLeft is >= 0 and <= 1) { side = -1; pagePoint = new Vector2(uLeft, v) * PageGeometry.Size; return true; }
        return false;
    }

    // ---- Page turn -------------------------------------------------------------

    /// <summary>
    /// Turns one sheet. "swapContent" must switch the canvases to the new spread;
    /// it runs right after the old pages are photographed.
    /// </summary>
    public void Flip(bool forward, Action swapContent, Action done, float seconds = 0.6f)
    {
        var oldLeft = ImageTexture.CreateFromImage(_leftVp.GetTexture().GetImage());
        var oldRight = ImageTexture.CreateFromImage(_rightVp.GetTexture().GetImage());

        if (forward)
        {
            SetCard(_leftCard, oldLeft);                       // old left stays until covered
            SetTex(_sheetFront, oldRight);
            SetTex(_sheetBack, _leftVp.GetTexture());          // new left (live)
        }
        else
        {
            SetCard(_rightCard, oldRight);
            SetTex(_sheetBack, oldLeft);
            SetTex(_sheetFront, _rightVp.GetTexture());        // new right (live)
        }

        swapContent();
        InvalidatePages();

        float from = forward ? 0f : Mathf.Pi, to = forward ? Mathf.Pi : 0f;
        _sheet.Rotation = new Vector3(0, 0, from);
        _sheet.Visible = true;
        Tween tw = CreateTween();
        tw.TweenProperty(_sheet, "rotation:z", to, seconds)
          .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenCallback(Callable.From(() =>
        {
            _sheet.Visible = _leftCard.Visible = _rightCard.Visible = false;
            done?.Invoke();
        }));
    }

    // ---- Building helpers ------------------------------------------------------

    private static Node3D Instance(string model, Node parent)
    {
        var n = GD.Load<PackedScene>($"res://assets/models/{model}.glb").Instantiate<Node3D>();
        parent.AddChild(n);
        return n;
    }

    private (SubViewport, PageCanvas) MakePage(string name)
    {
        var vp = new SubViewport
        {
            Name = name,
            Size = new Vector2I(700, 980),
            Size2DOverride = new Vector2I(700, 980),   // draw in page units...
            Size2DOverrideStretch = true,                // ...at any pixel size
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        var canvas = new PageCanvas();
        vp.AddChild(canvas);
        AddChild(vp);
        return (vp, canvas);
    }

    private static StandardMaterial3D Unshaded(Texture2D tex) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoTexture = tex,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
    };

    private static void SetTex(MeshInstance3D m, Texture2D tex) =>
        ((StandardMaterial3D)m.MaterialOverride).AlbedoTexture = tex;

    private static void SetCard(MeshInstance3D card, Texture2D tex)
    {
        SetTex(card, tex);
        card.Visible = true;
    }

    /// <summary>
    /// A flat page-sized quad from x0 to x0 + PageW at height y. "up" faces +Y;
    /// the down-facing one has mirrored UVs so it reads correctly once the
    /// sheet has turned over onto the left page.
    /// </summary>
    private static MeshInstance3D Quad(Node3D parent, float x0, float y, Material mat, bool up)
    {
        var mi = new MeshInstance3D { Mesh = QuadMesh(x0, y, up), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(mi);
        return mi;
    }

    private static Mesh QuadMesh(float x0, float y, bool up)
    {
        float x1 = x0 + PageW, z0 = -PageD / 2, z1 = PageD / 2;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] p = { new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1) };
        Vector2[] uv = up
            ? new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }
            : new Vector2[] { new(1, 0), new(0, 0), new(0, 1), new(1, 1) };
        int[] order = up ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
        st.SetNormal(up ? Vector3.Up : Vector3.Down);
        foreach (int i in order)
        {
            st.SetUV(uv[i]);
            st.AddVertex(p[i]);
        }
        return st.Commit();
    }
}
