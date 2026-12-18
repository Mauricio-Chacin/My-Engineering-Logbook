using System;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Logbook.Tools;

public enum Tool { Text, Draw, Eraser, Select, Line, Shape, Sticker }

/// <summary>
/// The mouse tools for free items: draw, eraser, select (move / resize /
/// delete), line, shape and sticker. Text typing lives in TextEditor.
/// Works in page units; the caller tells it which page the mouse is on.
/// </summary>
public class ItemTools
{
    public Tool Current = Tool.Text;
    public ShapeKind Shape = ShapeKind.Rectangle;
    public bool Arrow;
    public string StickerId = "it_works";
    public string Color = "#29282A";
    public float PenWidth = 3f;

    /// <summary>Item being created right now (drawn as a preview).</summary>
    public Item Preview { get; private set; }
    public Item Selected { get; private set; }

    public event Action Changed;

    private Entry _entry;
    private Vector2 _start, _last;
    private bool _dragging, _resizing;
    private const float EraserRadius = 12f;
    private const float HandleSize = 16f;

    public void Attach(Entry entry) { _entry = entry; Selected = null; Preview = null; }

    public void Select(Item item) { Selected = item; Changed?.Invoke(); }

    /// <summary>Bottom-right resize handle of the selected box item.</summary>
    public Rect2? HandleRect()
    {
        if (Selected is not BoxItem b) return null;
        Rect2 r = b.Rect;
        return new Rect2(r.End - Vector2.One * HandleSize / 2, Vector2.One * HandleSize);
    }

    public void PointerDown(int page, Vector2 p)
    {
        _start = _last = p;
        _dragging = true;
        switch (Current)
        {
            case Tool.Draw:
                var s = new StrokeItem { Page = page, Color = Color, Width = PenWidth };
                s.Add(p);
                Preview = s;
                break;
            case Tool.Line:
                Preview = new LineItem { Page = page, Color = Color, Width = PenWidth, A = p, B = p, Arrow = Arrow };
                break;
            case Tool.Shape:
                Preview = new ShapeItem { Page = page, Color = Color, Width = PenWidth, Shape = Shape, Rect = new Rect2(p, Vector2.Zero) };
                break;
            case Tool.Sticker:
                var st = new StickerItem { Page = page, Id = StickerId, Rect = new Rect2(p - new Vector2(70, 70), new Vector2(140, 140)) };
                _entry.Items.Add(st);
                Selected = st;
                _dragging = false;
                break;
            case Tool.Eraser:
                EraseAt(page, p);
                break;
            case Tool.Select:
                Rect2? h = HandleRect();
                _resizing = h.HasValue && Selected.Page == page && h.Value.HasPoint(p);
                if (!_resizing) Selected = HitTest(page, p);
                break;
        }
        Changed?.Invoke();
    }

    public void PointerMove(int page, Vector2 p)
    {
        if (!_dragging) return;
        switch (Current)
        {
            case Tool.Draw when Preview is StrokeItem s:
                if (p.DistanceTo(_last) > 2f) s.Add(p);    // skip tiny moves: fewer points
                break;
            case Tool.Line when Preview is LineItem l:
                l.B = p;
                break;
            case Tool.Shape when Preview is ShapeItem sh:
                Vector2 size = p - _start;
                if (sh.Shape == ShapeKind.Circle)                 // circle: keep it round
                    size = Vector2.One * Mathf.Max(Mathf.Abs(size.X), Mathf.Abs(size.Y)) * new Vector2(Mathf.Sign(size.X), Mathf.Sign(size.Y));
                sh.Rect = new Rect2(_start, size).Abs();
                break;
            case Tool.Eraser:
                EraseAt(page, p);
                break;
            case Tool.Select when Selected != null && Selected.Page == page:
                if (_resizing && Selected is BoxItem b)
                    b.Rect = new Rect2(b.Rect.Position, (b.Rect.Size + (p - _last)).Max(new Vector2(20, 20)));
                else
                    Selected.Offset(p - _last);
                break;
        }
        _last = p;
        Changed?.Invoke();
    }

    public void PointerUp()
    {
        _dragging = false;
        if (Preview != null && Preview.Bounds().Size.Length() > 4f)   // ignore accidental clicks
            _entry.Items.Add(Preview);
        Preview = null;
        Changed?.Invoke();
    }

    public void DeleteSelected()
    {
        if (Selected == null) return;
        _entry.Items.Remove(Selected);
        Selected = null;
        Changed?.Invoke();
    }

    public void AddImage(int page, string file, Vector2 pixelSize)
    {
        // Fit the picture into ~half the page width, keeping its shape.
        float w = Mathf.Min(320f, pixelSize.X);
        float h = w * pixelSize.Y / Mathf.Max(1f, pixelSize.X);
        var img = new ImageItem { Page = page, File = file, Rect = new Rect2(190, 160, w, h) };
        _entry.Items.Add(img);
        Current = Tool.Select;
        Selected = img;
        Changed?.Invoke();
    }

    private Item HitTest(int page, Vector2 p)
    {
        for (int i = _entry.Items.Count - 1; i >= 0; i--)     // topmost first
        {
            Item it = _entry.Items[i];
            if (it.Page == page && it.Bounds().Grow(4).HasPoint(p)) return it;
        }
        return null;
    }

    private void EraseAt(int page, Vector2 p)
    {
        _entry.Items.RemoveAll(it => it.Page == page && Touches(it, p));
    }

    /// <summary>True if the eraser circle touches the item's ink.</summary>
    private static bool Touches(Item it, Vector2 p)
    {
        if (!it.Bounds().Grow(EraserRadius).HasPoint(p)) return false;
        switch (it)
        {
            case StrokeItem s:
                Vector2? prev = null;
                foreach (Vector2 q in s.Points())
                {
                    if (prev.HasValue && DistToSegment(p, prev.Value, q) < EraserRadius) return true;
                    prev = q;
                }
                return prev.HasValue && prev.Value.DistanceTo(p) < EraserRadius;
            case LineItem l:
                return DistToSegment(p, l.A, l.B) < EraserRadius;
            default:
                return true;          // shapes, pictures, stickers: anywhere inside
        }
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b) =>
        p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a, b));
}
