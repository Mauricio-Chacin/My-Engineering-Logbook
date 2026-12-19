using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Everything the Customize menus change about the logbook, saved as
/// user://logbook/look.json. The desk book and the book in the menus read the
/// same object, so they always look the same.
/// (Later milestones add paint, stickers, paper and cover fields here.)
/// </summary>
public class LogbookLook
{
    // Limits for the Measurements menu (centimeters / millimeters).
    public const float MinW = 9f, MaxW = 21f, MinH = 12f, MaxH = 29.7f, MaxCorner = 20f;
    // The book as it was modeled (tools/gen_models.py): 15 x 21 cm, 12 mm corners.
    public const float DefaultW = 15f, DefaultH = 21f, DefaultCorner = 12f;

    public float WidthCm { get; set; } = DefaultW;
    public float HeightCm { get; set; } = DefaultH;
    public float CornerMm { get; set; } = DefaultCorner;

    // Paint menu: base color of each cover (the strokes are PNG files, see CoverPaint).
    public string FrontColor { get; set; } = "#29282A";
    public string BackColor { get; set; } = "#29282A";

    // Materials menu.
    public string Paper { get; set; } = "lined";   // graph, lined, dotted, blank
    public string Cover { get; set; } = "vinyl";   // leather, faux_leather, vinyl, fabric

    // Sticker menu: every sticker on either cover.
    public System.Collections.Generic.List<CoverSticker> Stickers { get; set; } = new();

    private static string FilePath => Path.Combine(Shelf.Library.Folder, "look.json");

    public static LogbookLook Load() => LoadFrom(Shelf.Library.Folder);

    /// <summary>The look of any logbook, from its folder (the shelf shows them all).</summary>
    public static LogbookLook LoadFrom(string folder)
    {
        string file = Path.Combine(folder, "look.json");
        try
        {
            if (File.Exists(file))
                return JsonSerializer.Deserialize<LogbookLook>(File.ReadAllText(file)) ?? new LogbookLook();
        }
        catch (System.Exception e) { GD.PrintErr($"look.json unreadable, using defaults: {e.Message}"); }
        return new LogbookLook();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>A full copy (the sticker list is copied too), used while a menu edits.</summary>
    public LogbookLook Copy()
    {
        var c = (LogbookLook)MemberwiseClone();
        c.Stickers = Stickers.ConvertAll(x => x with { });
        return c;
    }

    /// <summary>Copies every value of another look into this one.</summary>
    public void CopyFrom(LogbookLook o)
    {
        WidthCm = o.WidthCm; HeightCm = o.HeightCm; CornerMm = o.CornerMm;
        FrontColor = o.FrontColor; BackColor = o.BackColor;
        Paper = o.Paper; Cover = o.Cover;
        Stickers = o.Stickers.ConvertAll(x => x with { });
    }

    /// <summary>Name of a standard size if the book matches one (else "").</summary>
    public string SizeName()
    {
        foreach (var (name, w, h) in Presets)
            if (Mathf.Abs(w - WidthCm) < 0.15f && Mathf.Abs(h - HeightCm) < 0.15f) return name;
        return "";
    }

    public static readonly (string Name, float W, float H)[] Presets =
    {
        ("A6", 10.5f, 14.8f), ("A5", 14.8f, 21f), ("B5", 17.6f, 25f), ("POCKET", 9f, 14f),
    };
}

/// <summary>One sticker on a cover. Side 0 = front, 1 = back. U, V = its center
/// on the cover (0..1). Text is only used by the string tag.</summary>
public record CoverSticker
{
    public int Side { get; set; }
    public string Id { get; set; } = "";
    public float U { get; set; }
    public float V { get; set; }
    public float SizeCm { get; set; } = 3.5f;
    public float Rotation { get; set; }
    public string Text { get; set; } = "";
}
