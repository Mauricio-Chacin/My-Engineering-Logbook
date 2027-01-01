using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// The sticker pack of the Sticker menu: 4 tabs of stickers. Built-in pictures
/// live in assets/textures/stickers (tools/gen_stickers.py draws them); "MINE"
/// holds the stickers you uploaded (the same library the logbook uses).
/// </summary>
public static class Stickers
{
    public const string TagId = "tag";     // the string tag: click it to write on it
    public static readonly string[] Tabs = { "MINE", "BASICS", "TAGS", "EE" };

    public static List<string> InTab(int tab) => tab switch
    {
        0 => StickerLibrary.Mine(),
        1 => new List<string> { "it_works", "tested", "smiley", "heart", "star", "bolt", "gear" },
        2 => new List<string> { TagId, "label" },
        _ => new List<string> { "resistor", "chip", "led", "capacitor", "bolt", "gear" },
    };

    private static readonly Dictionary<string, Texture2D> Cache = new();

    /// <summary>Picture of a sticker (built-in or uploaded); null if missing.</summary>
    public static Texture2D Texture(string id)
    {
        if (Cache.TryGetValue(id, out Texture2D t)) return t;
        if (StickerLibrary.IsMine(id))
        {
            Image img = Image.LoadFromFile(StickerLibrary.PathOf(id));
            img?.GenerateMipmaps();                  // smooth on the small buttons
            t = img == null ? null : ImageTexture.CreateFromImage(img);
        }
        else
            t = GD.Load<Texture2D>(StickerLibrary.PathOf(id));
        Cache[id] = t;
        return t;
    }
}

/// <summary>
/// Cover materials. Each one is a grey "grain" picture that the cover shader
/// multiplies over the paint color, so the material never changes the color
/// itself (color only comes from the Paint menu).
/// </summary>
public static class Materials
{
    public static readonly (string Id, string Name)[] Covers =
        { ("leather", "Leather"), ("faux_leather", "Faux leather"), ("vinyl", "Vinyl"), ("fabric", "Fabric") };
    public static readonly (string Id, string Name)[] Papers =
        { ("graph", "Graph"), ("lined", "Lined"), ("dotted", "Dotted"), ("blank", "Blank") };

    private static readonly Dictionary<string, Texture2D> Cache = new();

    /// <summary>Grain picture, how strong it is, and how many times it repeats on a 15 x 21 cm cover.</summary>
    public static (Texture2D tex, float strength, Vector2 tiles) Grain(string id)
    {
        if (!Cache.TryGetValue(id, out Texture2D tex))
            Cache[id] = tex = Make(id);
        return id switch
        {
            "leather" => (tex, 0.14f, new Vector2(2.0f, 2.8f)),       // soft pebble grain (+ stitched edge)
            "faux_leather" => (tex, 0.08f, new Vector2(3.0f, 4.2f)),
            "fabric" => (tex, 0.28f, new Vector2(10f, 14f)),
            _ => (tex, 0.05f, new Vector2(1.5f, 2.1f)),            // vinyl: smooth, a faint sheen
        };
    }

    private static Texture2D Make(string id)
    {
        const int n = 256;
        var img = Image.CreateEmpty(n, n, true, Image.Format.L8);
        if (id == "fabric")
        {
            // Plain weave: threads go over / under in a checker of 16 px cells.
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool overH = ((x / 16) + (y / 16)) % 2 == 0;
                    float across = overH ? Mathf.Sin((y % 16) / 16f * Mathf.Pi) : Mathf.Sin((x % 16) / 16f * Mathf.Pi);
                    img.SetPixel(x, y, new Color(0.3f + 0.45f * across, 0, 0));
                }
        }
        else
        {
            var noise = new FastNoiseLite { Seed = 3 };
            if (id == "leather")
            {
                // Leather: soft rounded pebbles (distance to the nearest cell
                // center), with a gentle wobble so it doesn't look like a pattern.
                noise.NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular;
                noise.CellularReturnType = FastNoiseLite.CellularReturnTypeEnum.Distance;
                noise.CellularJitter = 0.9f;
                noise.Frequency = 0.045f;
                noise.DomainWarpEnabled = true;
                noise.DomainWarpAmplitude = 6f;
            }
            else
            {
                noise.NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex;
                noise.Frequency = id == "faux_leather" ? 0.08f : 0.01f;
            }
            Image src = noise.GetSeamlessImage(n, n);
            src.Convert(Image.Format.L8);
            img = src;
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
