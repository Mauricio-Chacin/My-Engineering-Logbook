using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace MyEngineeringLogbook.Logbook.Model;

// ---------------------------------------------------------------------------
// The logbook's data, with no drawing code in it. Everything here is saved to
// JSON (NotebookStore.cs), so colors are hex strings ("#29282A") and positions
// are plain numbers in PAGE UNITS (a page is 700 x 980, see PageGeometry.cs).
//
// C note: a "class" here is like a struct that lives on the heap; lists are
// growable arrays. { get; set; } makes a field visible to the JSON saver.
// ---------------------------------------------------------------------------

public enum BlockKind { Body, Title, Subtitle, List, Numbered }      // saved as numbers: only add at the end
public enum FontFace { Jost, Hand, Abril }
public enum TextAlign { Left, Center, Right }

public static class BlockKinds
{
    public static bool IsList(this BlockKind k) => k is BlockKind.List or BlockKind.Numbered;
    public static bool IsHeading(this BlockKind k) => k is BlockKind.Title or BlockKind.Subtitle;
}

/// <summary>How a piece of text looks. Value type: copying it copies everything.</summary>
public record struct TextStyle
{
    public FontFace Face { get; set; }
    public int Size { get; set; }
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public bool Underline { get; set; }
    public string Color { get; set; }
    public string Highlight { get; set; }   // null = no highlight

    public static TextStyle Default => new()
    {
        Face = FontFace.Jost, Size = Scaled(19, 23), Color = "#29282A",
    };

    /// <summary>Base font sizes follow the logbook size: 1 for a standard
    /// (A5-ish) page, smaller for small books, bigger for big ones
    /// (set by PageGeometry.SetFromCover).</summary>
    public static float SizeScale { get; set; } = 1f;

    /// <summary>A default size scaled to the logbook, but never above "max"
    /// (the biggest size that still fits the same number of ruled lines).</summary>
    public static int Scaled(int baseSize, int max) => System.Math.Min(max, Godot.Mathf.RoundToInt(baseSize * SizeScale));
}

/// <summary>A stretch of text with one style.</summary>
public class Run
{
    public string Text { get; set; } = "";
    public TextStyle Style { get; set; } = TextStyle.Default;
}

/// <summary>A paragraph: one "Make" kind and alignment, made of styled runs.</summary>
public class Paragraph
{
    public BlockKind Kind { get; set; } = BlockKind.Body;
    public TextAlign Align { get; set; } = TextAlign.Left;
    public List<Run> Runs { get; set; } = new() { new Run() };

    [JsonIgnore]
    public int Length
    {
        get { int n = 0; foreach (Run r in Runs) n += r.Text.Length; return n; }
    }

    [JsonIgnore]
    public string PlainText
    {
        get { var sb = new System.Text.StringBuilder(); foreach (Run r in Runs) sb.Append(r.Text); return sb.ToString(); }
    }
}

// ---- Free items: everything that is not flowing text ------------------------

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StrokeItem), "stroke")]
[JsonDerivedType(typeof(LineItem), "line")]
[JsonDerivedType(typeof(ShapeItem), "shape")]
[JsonDerivedType(typeof(ImageItem), "image")]
[JsonDerivedType(typeof(StickerItem), "sticker")]
public abstract class Item
{
    /// <summary>Absolute page number in the book.</summary>
    public int Page { get; set; }
    public string Color { get; set; } = "#29282A";
    public float Width { get; set; } = 3f;

    /// <summary>Bounding box in page units (used by select and eraser).</summary>
    public abstract Rect2 Bounds();
    /// <summary>Move by an offset (select tool drag).</summary>
    public abstract void Offset(Vector2 d);
    /// <summary>Shrink (k &lt; 1) or grow around a point.</summary>
    public abstract void Scale(Vector2 origin, float k);

    /// <summary>Keeps the item on a page of this size (after the logbook size changed):
    /// an item that already fits is left alone; one that is too big is shrunk,
    /// then it is shifted back inside the page.</summary>
    public void FitInto(Vector2 page, float margin = 12f)
    {
        Rect2 b = Bounds();
        Vector2 room = page - new Vector2(2 * margin, 2 * margin);
        float k = Mathf.Min(1f, Mathf.Min(room.X / Mathf.Max(1f, b.Size.X), room.Y / Mathf.Max(1f, b.Size.Y)));
        if (k < 1f) { Scale(b.Position, k); b = Bounds(); }
        Vector2 d = Vector2.Zero;
        if (b.End.X > page.X - margin) d.X = page.X - margin - b.End.X;
        if (b.Position.X + d.X < margin) d.X = margin - b.Position.X;
        if (b.End.Y > page.Y - margin) d.Y = page.Y - margin - b.End.Y;
        if (b.Position.Y + d.Y < margin) d.Y = margin - b.Position.Y;
        if (d != Vector2.Zero) Offset(d);
    }
}

/// <summary>Hand drawing: a polyline. Points are stored as flat x,y pairs.</summary>
public class StrokeItem : Item
{
    public List<float> Xy { get; set; } = new();

    public IEnumerable<Vector2> Points()
    {
        for (int i = 0; i + 1 < Xy.Count; i += 2) yield return new Vector2(Xy[i], Xy[i + 1]);
    }
    public void Add(Vector2 p) { Xy.Add(p.X); Xy.Add(p.Y); }
    [JsonIgnore] public Vector2 LastPoint => new(Xy[^2], Xy[^1]);

    public override Rect2 Bounds()
    {
        var r = new Rect2(Xy[0], Xy[1], 0, 0);
        foreach (Vector2 p in Points()) r = r.Expand(p);
        return r.Grow(Width);
    }
    public override void Offset(Vector2 d)
    {
        for (int i = 0; i + 1 < Xy.Count; i += 2) { Xy[i] += d.X; Xy[i + 1] += d.Y; }
    }
    public override void Scale(Vector2 o, float k)
    {
        for (int i = 0; i + 1 < Xy.Count; i += 2) { Xy[i] = o.X + (Xy[i] - o.X) * k; Xy[i + 1] = o.Y + (Xy[i + 1] - o.Y) * k; }
    }
}

public class LineItem : Item
{
    public float Ax { get; set; }
    public float Ay { get; set; }
    public float Bx { get; set; }
    public float By { get; set; }
    public bool Arrow { get; set; }
    public bool Dashed { get; set; }
    /// <summary>Length of each dash (and of the gaps), on screen and in the PDF.</summary>
    [JsonIgnore] public float Dash => 6 + 2 * Width;

    [JsonIgnore] public Vector2 A { get => new(Ax, Ay); set { Ax = value.X; Ay = value.Y; } }
    [JsonIgnore] public Vector2 B { get => new(Bx, By); set { Bx = value.X; By = value.Y; } }

    public override Rect2 Bounds() => new Rect2(A, Vector2.Zero).Expand(B).Grow(Width + 6);
    public override void Offset(Vector2 d) { A += d; B += d; }
    public override void Scale(Vector2 o, float k) { A = o + (A - o) * k; B = o + (B - o) * k; }
}

public enum ShapeKind { Rectangle, Ellipse, Circle, Triangle }

/// <summary>Base for items that live in a box (shapes, pictures, stickers).</summary>
public abstract class BoxItem : Item
{
    public float X { get; set; }
    public float Y { get; set; }
    public float W { get; set; }
    public float H { get; set; }

    [JsonIgnore]
    public Rect2 Rect { get => new(X, Y, W, H); set { X = value.Position.X; Y = value.Position.Y; W = value.Size.X; H = value.Size.Y; } }

    public override Rect2 Bounds() => Rect;
    public override void Offset(Vector2 d) { X += d.X; Y += d.Y; }
    public override void Scale(Vector2 o, float k) { Rect = new Rect2(o + (Rect.Position - o) * k, Rect.Size * k); }
}

public class ShapeItem : BoxItem
{
    public ShapeKind Shape { get; set; }
    /// <summary>Color inside the shape (null = empty). It lies under the text, like a highlighter.</summary>
    public string Fill { get; set; }
}

/// <summary>A picture. File is the name inside the notebook's images folder.</summary>
public class ImageItem : BoxItem { public string File { get; set; } = ""; }

/// <summary>A sticker; Id is the PNG name in assets/textures/stickers.</summary>
public class StickerItem : BoxItem { public string Id { get; set; } = ""; }

// ---- Entries and the notebook -----------------------------------------------

/// <summary>One day's log entry: flowing text + free items, starting at FirstPage.</summary>
public class Entry
{
    public int Id { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public int FirstPage { get; set; }
    /// <summary>Pages used (updated by the text layout and the items).</summary>
    public int PageCount { get; set; } = 1;
    /// <summary>Done was pressed: read-only from now on.</summary>
    public bool Sealed { get; set; }
    /// <summary>Where its PDF is on GitHub. "" = it still has to go there;
    /// null = sealed before version 1.1, so nobody wrote it down.</summary>
    public string Uploaded { get; set; }
    public List<Paragraph> Paragraphs { get; set; } = new() { new Paragraph() };
    public List<Item> Items { get; set; } = new();

    public int LastPage => FirstPage + PageCount - 1;
    public bool OwnsPage(int page) => page >= FirstPage && page <= LastPage;
}

/// <summary>The whole logbook. Page 1 is the lone right page inside the cover,
/// so the first entry starts on page 2 and the toolbar always spans a full spread.</summary>
public class Notebook
{
    public const int FirstEntryPage = 2;
    public List<Entry> Entries { get; set; } = new();

    /// <summary>The entry being written, or a new one after the last sealed entry.</summary>
    public Entry CurrentEntry()
    {
        if (Entries.Count > 0 && !Entries[^1].Sealed)
            return Entries[^1];
        var e = new Entry
        {
            Id = Entries.Count + 1,
            FirstPage = Entries.Count == 0 ? FirstEntryPage : Entries[^1].LastPage + 1,
        };
        Entries.Add(e);
        return e;
    }

    public Entry EntryAt(int page)
    {
        foreach (Entry e in Entries)
            if (e.OwnsPage(page)) return e;
        return null;
    }
}
