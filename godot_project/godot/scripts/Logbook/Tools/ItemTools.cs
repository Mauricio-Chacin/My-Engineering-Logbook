using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;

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
    public bool Arrow, Dashed;
    public string Fill;                       // color inside new shapes (null = none)
    public string StickerId = "it_works";
    public string Color = "#29282A";
    public float PenWidth = 3f;
    /// <summary>Eraser: false = whole drawing at once, true = only the part you rub.</summary>
    public bool ErasePartial;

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
                Preview = new LineItem { Page = page, Color = Color, Width = PenWidth, A = p, B = p, Arrow = Arrow, Dashed = Dashed };
                break;
            case Tool.Shape:
                Preview = new ShapeItem { Page = page, Color = Color, Width = PenWidth, Shape = Shape, Fill = Fill, Rect = new Rect2(p, Vector2.Zero) };
                break;
            case Tool.Sticker:
                var st = new StickerItem { Page = page, Id = StickerId, Rect = PageGeometry.KeepOnPage(page, new Rect2(p - StickerLibrary.SizeOf(StickerId) / 2, StickerLibrary.SizeOf(StickerId))) };
                _entry.Items.Add(st);
                Selected = st;
                Current = Tool.Select;            // placed: now it can be moved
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
                // Compare with the last SAVED point (not the last mouse event),
                // so slow, small movements still draw. 0.8 units ~ under a pixel.
                if (p.DistanceTo(s.LastPoint) > 0.8f) s.Add(p);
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
                if (Selected is BoxItem box) box.Rect = PageGeometry.KeepOnPage(box.Page, box.Rect);
                break;
        }
        _last = p;
        Changed?.Invoke();
    }

    public void PointerUp()
    {
        _dragging = false;
        if (Preview != null && Preview.Bounds().Size.Length() > 4f)   // ignore accidental clicks
        {
            _entry.Items.Add(Preview);
            if (Preview is ShapeItem or LineItem)
            {
                // A finished shape/line is ready to move or resize; clicking the
                // page afterwards goes back to writing (see LogbookScreen).
                Selected = Preview;
                Current = Tool.Select;
            }
        }
        Preview = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// The mouse crossed the spine while dragging the selected item: move it to
    /// the other page of the spread (page units restart at 0 on each page).
    /// </summary>
    public void CarryTo(int page, Vector2 p)
    {
        if (!_dragging || _resizing || Current != Tool.Select || Selected == null || Selected.Page == page) return;
        float dx = page > Selected.Page ? -PageGeometry.Width : PageGeometry.Width;
        Selected.Offset(new Vector2(dx, 0));
        Selected.Page = page;
        _last += new Vector2(dx, 0);
        PointerMove(page, p);
    }

    /// <summary>True if the point is on a picture, sticker, shape or line (not handwriting).</summary>
    public bool HitsMovable(int page, Vector2 p) => HitTest(page, p) is BoxItem or LineItem;

    /// <summary>True if the point is on an item or on the resize handle.</summary>
    public bool HitsItem(int page, Vector2 p)
    {
        Rect2? h = HandleRect();
        if (h.HasValue && Selected.Page == page && h.Value.HasPoint(p)) return true;
        return HitTest(page, p) != null;
    }

    public void DeleteSelected()
    {
        if (Selected == null) return;
        _entry.Items.Remove(Selected);
        Selected = null;
        Changed?.Invoke();
    }

    public void AddImage(int page, string file, Vector2 pixelSize, float y)
    {
        // Fit the picture into ~half the page width, keeping its shape, at the
        // caret's height on the right side of the text.
        float w = Mathf.Min(300f, pixelSize.X);
        float h = w * pixelSize.Y / Mathf.Max(1f, pixelSize.X);
        var rect = PageGeometry.KeepOnPage(page, new Rect2(PageGeometry.TextRight - w, y, w, h));
        var img = new ImageItem { Page = page, File = file, Rect = rect };
        Add(img);
    }

    /// <summary>Puts a new item on its page and picks it, ready to move.</summary>
    public void Add(Item item)
    {
        _entry.Items.Add(item);
        Current = Tool.Select;
        Selected = item;
        Changed?.Invoke();
    }

    /// <summary>Color inside shapes: of the picked one, and of the next ones.</summary>
    public void SetFill(string hex)
    {
        Fill = hex;
        if (Selected is ShapeItem s) s.Fill = hex;
        Changed?.Invoke();
    }

    public Item HitTest(int page, Vector2 p)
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
        if (!ErasePartial)
        {
            _entry.Items.RemoveAll(it => it.Page == page && Touches(it, p));
            return;
        }
        // Partial: cut the ink under the eraser out of strokes, lines and shape
        // outlines; what is left becomes separate strokes. Pictures and stickers
        // are always erased whole.
        for (int i = _entry.Items.Count - 1; i >= 0; i--)
        {
            Item it = _entry.Items[i];
            if (it.Page != page || !Touches(it, p)) continue;
            if (it is ImageItem or StickerItem) { _entry.Items.RemoveAt(i); continue; }
            _entry.Items.RemoveAt(i);
            List<Item> left = CutOut(AsPolyline(it), p, it);
            if (it is LineItem whole) left = left.ConvertAll(piece => PartOf(whole, (StrokeItem)piece));
            _entry.Items.InsertRange(i, left);
        }
    }

    /// <summary>A piece of an erased line is a line too: it keeps its dashes, and the end keeps the arrow.</summary>
    private static Item PartOf(LineItem whole, StrokeItem piece)
    {
        var pts = new List<Vector2>(piece.Points());
        return new LineItem { Page = whole.Page, Color = whole.Color, Width = whole.Width, Dashed = whole.Dashed, A = pts[0], B = pts[^1], Arrow = whole.Arrow && pts[^1].DistanceTo(whole.B) < 1 };
    }

    /// <summary>The item's ink as a dense list of points (about 2 units apart).</summary>
    private static List<Vector2> AsPolyline(Item it)
    {
        var raw = it switch
        {
            StrokeItem s => new List<Vector2>(s.Points()),
            LineItem l => new List<Vector2> { l.A, l.B },
            ShapeItem sh => new List<Vector2>(MyEngineeringLogbook.Logbook.Pages.PageCanvas.ShapeOutline(sh)),
            _ => new List<Vector2>(),
        };
        var dense = new List<Vector2>();
        for (int i = 0; i < raw.Count; i++)
        {
            if (i > 0)
            {
                int n = (int)(raw[i - 1].DistanceTo(raw[i]) / 2f);
                for (int k = 1; k < n; k++) dense.Add(raw[i - 1].Lerp(raw[i], k / (float)n));
            }
            dense.Add(raw[i]);
        }
        return dense;
    }

    /// <summary>Splits the polyline where it is inside the eraser circle.</summary>
    private static List<Item> CutOut(List<Vector2> pts, Vector2 p, Item style)
    {
        var pieces = new List<Item>();
        StrokeItem cur = null;
        foreach (Vector2 q in pts)
        {
            if (q.DistanceTo(p) < EraserRadius) { cur = null; continue; }
            if (cur == null)
            {
                cur = new StrokeItem { Page = style.Page, Color = style.Color, Width = style.Width };
                pieces.Add(cur);
            }
            cur.Add(q);
        }
        pieces.RemoveAll(it => ((StrokeItem)it).Xy.Count < 4);    // single dots are dropped
        return pieces;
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
