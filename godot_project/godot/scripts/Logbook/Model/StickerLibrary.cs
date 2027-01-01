using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace MyEngineeringLogbook.Logbook.Model;

/// <summary>
/// Stickers: the ones that come with the app, plus your own. "Add sticker"
/// copies a picture into user://stickers so it can be used again later, in
/// every logbook and on the covers.
/// A sticker id is "it_works" (built in) or "my/&lt;file&gt;" (yours).
/// </summary>
public static class StickerLibrary
{
    public static string Dir => ProjectSettings.GlobalizePath("user://stickers");
    private const float MaxSide = 140f;
    private static readonly Dictionary<string, Vector2> Sizes = new();

    public static bool IsMine(string id) => id.StartsWith("my/");

    /// <summary>res:// path for built-in stickers, a normal file path for yours.</summary>
    public static string PathOf(string id) =>
        IsMine(id) ? Path.Combine(Dir, id[3..]) : $"res://assets/textures/stickers/{id}.png";

    /// <summary>Until version 1.0 every logbook had stickers of its own: the first time,
    /// they are all copied to the one library (the old files stay where they are).</summary>
    private static void CollectOld()
    {
        if (Directory.Exists(Dir)) return;
        Directory.CreateDirectory(Dir);
        foreach (Shelf.ShelfBook b in Shelf.Library.Instance.Books)
        {
            string old = Path.Combine(Shelf.Library.FolderOf(b.Id), "stickers");
            if (!Directory.Exists(old)) continue;
            foreach (string file in Directory.GetFiles(old))
                if (!File.Exists(Path.Combine(Dir, Path.GetFileName(file)))) File.Copy(file, Path.Combine(Dir, Path.GetFileName(file)));
        }
    }

    /// <summary>Your saved stickers, oldest first.</summary>
    public static List<string> Mine()
    {
        var list = new List<string>();
        CollectOld();
        var files = new List<FileInfo>(new DirectoryInfo(Dir).GetFiles());
        files.Sort((a, b) => a.CreationTimeUtc.CompareTo(b.CreationTimeUtc));
        foreach (FileInfo f in files)
            if (f.Extension is ".png" or ".jpg" or ".jpeg" or ".webp") list.Add("my/" + f.Name);
        return list;
    }

    /// <summary>Copies a picture into the sticker folder; returns its new id.</summary>
    public static string Import(string sourcePath)
    {
        CollectOld();
        string name = Path.GetFileNameWithoutExtension(sourcePath);
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Replace(' ', '_');
        string file = $"{name}_{Guid.NewGuid().ToString("N")[..6]}{Path.GetExtension(sourcePath).ToLowerInvariant()}";
        File.Copy(sourcePath, Path.Combine(Dir, file));
        return "my/" + file;
    }

    /// <summary>Size on the page: longest side 140 units, keeping the picture's shape.</summary>
    public static Vector2 SizeOf(string id)
    {
        if (Sizes.TryGetValue(id, out Vector2 s)) return s;
        Vector2 px = Vector2.One;
        if (IsMine(id)) { if (Image.LoadFromFile(PathOf(id)) is { } img) px = img.GetSize(); }
        else if (GD.Load<Texture2D>(PathOf(id)) is { } tex) px = tex.GetSize();
        s = px * (MaxSide / Mathf.Max(px.X, px.Y));
        Sizes[id] = s;
        return s;
    }
}
