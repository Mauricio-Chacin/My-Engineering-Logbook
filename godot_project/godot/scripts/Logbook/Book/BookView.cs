using Godot;

namespace MyEngineeringLogbook.Logbook.Book;

/// <summary>
/// Where the camera looks while you write. The camera always looks straight
/// down at the open book; this class decides WHAT part of the book fills the
/// window:
///   Spread : both pages (a normal, wide window).
///   Single : one page (a narrow window, e.g. split screen). Side = -1 left page, +1 right page.
///   Zoom   : 1 = whole view, up to 4 = magnified around Center (the lens).
/// Because the camera looks straight down, the maths is simple: a book point
/// (x, z) appears at  screenCenter + (point - viewCenter) * PixelsPerMeter.
/// </summary>
public class BookView
{
    public bool Single;
    /// <summary>One page wider than the window at reading size (very wide
    /// logbooks): the page is framed by its height and you pan sideways.</summary>
    public bool Wide;
    public int Side = -1;
    public float Zoom = 1f;
    /// <summary>Zoom center in book coordinates (meters, x right, z down the page).</summary>
    public Vector2 Center;

    public const float MaxZoom = 4f;
    /// <summary>Meters above a single page kept free for the toolbar.</summary>
    /// <summary>Room above one page for the toolbar (meters). It follows the toolbar's
    /// real height: one page at a time wraps the chips onto 2 or 3 rows.</summary>
    public static float ToolbarRoom = 0.028f;
    private const float Fov = 40f;
    private const float MarginH = 1.2f;   // room for the toolbar above and the hint below
    private const float MarginW = 1.08f;  // room for the DONE seal at the side

    /// <summary>The book area shown at zoom 1 (x, z, width, depth) in meters.</summary>
    public Rect2 BaseRect()
    {
        float pageW = BookRig.PageWidth, d = BookRig.PageDepth, spread = BookRig.SpreadWidth;
        if (!Single) return new Rect2(-spread / 2, -d / 2, spread, d);
        // One page: extra room above it, where the taller (wrapped) toolbar sits.
        float x0 = Side < 0 ? -spread / 2 : spread / 2 - pageW - 0.004f;
        return new Rect2(x0, -d / 2 - ToolbarRoom, pageW + 0.004f, d + ToolbarRoom);
    }

    /// <summary>Camera height above the pages that fits "rect" into the window.</summary>
    private float HeightFor(Rect2 rect, float aspect)
    {
        float t = Mathf.Tan(Mathf.DegToRad(Fov / 2));
        float forHeight = rect.Size.Y * MarginH / 2 / t;
        float forWidth = rect.Size.X * MarginW / 2 / (t * aspect);
        return Wide ? forHeight : Mathf.Max(forHeight, forWidth);
    }

    /// <summary>Would one page, framed by its height, be wider than the window?</summary>
    public static bool PageTooWide(float aspect)
    {
        float pageW = BookRig.PageWidth + 0.004f, d = BookRig.PageDepth + ToolbarRoom;
        return pageW * MarginW / aspect > d * MarginH;
    }

    /// <summary>Camera transform (world) for this view. "surface" = world point on the page plane at the book origin.</summary>
    public Transform3D CameraTransform(Vector3 surface, float aspect)
    {
        Rect2 b = BaseRect();
        float h = HeightFor(b, aspect) / Zoom;
        Vector2 c = ViewCenter(aspect);
        var basis = Basis.LookingAt(Vector3.Down, Vector3.Forward);  // straight down, top of page up
        return new Transform3D(basis, surface + new Vector3(c.X, h, c.Y));
    }

    public float CameraFov => Fov;

    /// <summary>Center of what is shown; when zoomed it stays inside the base view.</summary>
    public Vector2 ViewCenter(float aspect)
    {
        Rect2 b = BaseRect();
        if (Zoom <= 1.001f && !Wide) return b.GetCenter();
        // Half of what the window shows (meters), then keep the view on the book.
        float t = Mathf.Tan(Mathf.DegToRad(Fov / 2));
        float h = HeightFor(b, aspect) / Zoom;
        var half = new Vector2(h * t * aspect, h * t);
        Vector2 c = b.GetCenter();
        float x = half.X * 2 >= b.Size.X ? c.X : Mathf.Clamp(Center.X, b.Position.X + half.X, b.End.X - half.X);
        float y = half.Y * 2 >= b.Size.Y ? c.Y : Mathf.Clamp(Center.Y, b.Position.Y + half.Y, b.End.Y - half.Y);
        return new Vector2(x, y);
    }

    /// <summary>Pixels per meter on screen at zoom 1 (for the toolbar and page textures).</summary>
    public float BasePixelsPerMeter(float aspect, float viewportHeight)
    {
        float t = Mathf.Tan(Mathf.DegToRad(Fov / 2));
        return viewportHeight / (2 * HeightFor(BaseRect(), aspect) * t);
    }

    /// <summary>Screen position (zoom 1) of a book point.</summary>
    public Vector2 BaseToScreen(Vector2 bookPoint, Vector2 viewport)
    {
        float aspect = viewport.X / viewport.Y;
        Vector2 center = Wide ? ViewCenterAtZoom1(aspect) : BaseRect().GetCenter();
        return viewport / 2 + (bookPoint - center) * BasePixelsPerMeter(aspect, viewport.Y);
    }

    private Vector2 ViewCenterAtZoom1(float aspect)
    {
        float z = Zoom;
        Zoom = 1;
        Vector2 c = ViewCenter(aspect);
        Zoom = z;
        return c;
    }

    /// <summary>Book point under a screen point at the CURRENT zoom.</summary>
    public Vector2 ScreenToBook(Vector2 screen, Vector2 viewport)
    {
        float aspect = viewport.X / viewport.Y;
        float ppm = BasePixelsPerMeter(aspect, viewport.Y) * Zoom;
        return ViewCenter(aspect) + (screen - viewport / 2) / ppm;
    }
}
