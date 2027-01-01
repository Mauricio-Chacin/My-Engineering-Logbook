using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Shelf;

/// <summary>One logbook on the bookshelf (its "tag").</summary>
public class ShelfBook
{
    public string Id { get; set; } = "";          // folder name under user://logbooks, e.g. "001"
    public int Tag { get; set; }                    // Tag No., unique and never reused
    public string SyncId { get; set; } = "";       // the same on all your computers ("" = never synced)
    public string Name { get; set; } = "";         // e.g. "ELEC 342 · Digital Systems"
    public string Collection { get; set; } = "";   // collection name, "" = none
    public bool Favorite { get; set; }
    /// <summary>Tagged "frequent": it can lie in the small stack on the desk.</summary>
    public bool Frequent { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    /// <summary>Finished with the padlock DONE button: read only, forever.</summary>
    public bool Locked { get; set; }
    /// <summary>When its paper + polaroid went on the achievements board (null = not yet).</summary>
    public DateTime? PinnedOn { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public bool Pinned => PinnedOn != null;
}

/// <summary>A collection tag that groups logbooks (e.g. "2025 logbooks").</summary>
public class Collection
{
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#3C89A4";
}

/// <summary>
/// The list of all the user's logbooks, saved as user://library.json.
/// Each logbook keeps its own files (look, cover paint, pages) in its own
/// folder: user://logbooks/001, user://logbooks/002, ...
/// <see cref="Folder"/> is the folder of the logbook in use; LogbookLook,
/// CoverPaint and NotebookStore all read and write there.
/// </summary>
public class Library
{
    public List<ShelfBook> Books { get; set; } = new();
    public List<Collection> Collections { get; set; } = new();
    public int NextTag { get; set; } = 1;
    public string CurrentId { get; set; } = "";     // the logbook on the desk ("" = none yet)

    /// <summary>The one library of the app (loaded on first use).</summary>
    public static Library Instance => _instance ??= Load();
    private static Library _instance;

    /// <summary>Colors given to new collections, in turn.</summary>
    public static readonly string[] CollectionColors = { "#3C89A4", "#9CA372", "#CE6B59", "#D97688", "#E2B65A", "#897D92", "#2F7690", "#A93A38" };

    private static string FilePath => ProjectSettings.GlobalizePath("user://library.json");
    private static string BooksRoot => ProjectSettings.GlobalizePath("user://logbooks");

    /// <summary>Folder of the logbook in use (absolute path).</summary>
    public static string Folder => Path.Combine(BooksRoot, string.IsNullOrEmpty(Instance.CurrentId) ? "_none" : Instance.CurrentId);

    public ShelfBook Current => Books.Find(b => b.Id == CurrentId);
    public bool IsEmpty => Books.Count == 0;

    private static Library Load()
    {
        Library lib = null;
        try
        {
            if (File.Exists(FilePath))
                lib = JsonSerializer.Deserialize<Library>(File.ReadAllText(FilePath));
        }
        catch (Exception e) { GD.PrintErr($"library.json unreadable, starting a new one: {e.Message}"); }
        lib ??= new Library();
        lib.MigrateOldLogbook();
        return lib;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Before the bookshelf there was one logbook in user://logbook.
    /// If it is there, it becomes the first book on the shelf.</summary>
    private void MigrateOldLogbook()
    {
        string old = ProjectSettings.GlobalizePath("user://logbook");
        if (Books.Count > 0 || !Directory.Exists(old) || Directory.GetFileSystemEntries(old).Length == 0) return;
        ShelfBook b = NewBook("My first logbook", "");
        Directory.CreateDirectory(BooksRoot);
        string dest = Path.Combine(BooksRoot, b.Id);
        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        Directory.Move(old, dest);
        CurrentId = b.Id;
        Save();
        GD.Print($"[Library] moved the old logbook to the shelf as {b.Id}");
    }

    /// <summary>Adds a new logbook (empty folder) at the end of the shelf.</summary>
    public ShelfBook NewBook(string name, string collection)
    {
        var b = new ShelfBook { Tag = NextTag, Id = NextTag.ToString("000"), Name = name.Trim(), Collection = collection, Created = DateTime.Now };
        NextTag++;
        Books.Add(b);
        Directory.CreateDirectory(Path.Combine(BooksRoot, b.Id));
        return b;
    }

    /// <summary>Takes a logbook off the shelf for good. Its folder goes to the
    /// computer's recycle bin (or is deleted where there is none). If it was the
    /// logbook on the desk, the newest one left takes its place.</summary>
    public void Delete(ShelfBook b)
    {
        string folder = FolderOf(b.Id);
        if (Directory.Exists(folder) && OS.MoveToTrash(folder) != Error.Ok) Directory.Delete(folder, true);
        Books.Remove(b);
        if (CurrentId == b.Id) CurrentId = Books.Count > 0 ? Books[^1].Id : "";
        Save();
    }

    /// <summary>Adds a collection (or returns the one with that name).</summary>
    public Collection AddCollection(string name)
    {
        name = name.Trim();
        Collection c = Collections.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (c != null) return c;
        c = new Collection { Name = name, Color = CollectionColors[Collections.Count % CollectionColors.Length] };
        Collections.Add(c);
        return c;
    }

    public Color ColorOf(string collection)
    {
        Collection c = Collections.Find(x => x.Name == collection);
        return c != null ? new Color(c.Color) : new Color(0, 0, 0, 0);
    }

    public int CountIn(string collection) => Books.FindAll(b => b.Collection == collection).Count;

    /// <summary>Absolute folder of any logbook.</summary>
    public static string FolderOf(string id) => Path.Combine(BooksRoot, id);
}
