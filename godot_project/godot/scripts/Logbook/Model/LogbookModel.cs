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

public enum BlockKind { Body, Title, Subtitle, List }
public enum FontFace { Jost, Hand, Abril }
public enum TextAlign { Left, Center, Right }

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
        Face = FontFace.Jost, Size = 19, Color = "#29282A",
    };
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
}

public class LineItem : Item
{
    public float Ax { get; set; }
    public float Ay { get; set; }
    public float Bx { get; set; }
    public float By { get; set; }
    public bool Arrow { get; set; }

    [JsonIgnore] public Vector2 A { get => new(Ax, Ay); set { Ax = value.X; Ay = value.Y; } }
    [JsonIgnore] public Vector2 B { get => new(Bx, By); set { Bx = value.X; By = value.Y; } }

    public override Rect2 Bounds() => new Rect2(A, Vector2.Zero).Expand(B).Grow(Width + 6);
    public override void Offset(Vector2 d) { A += d; B += d; }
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
}

public class ShapeItem : BoxItem { public ShapeKind Shape { get; set; } }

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
