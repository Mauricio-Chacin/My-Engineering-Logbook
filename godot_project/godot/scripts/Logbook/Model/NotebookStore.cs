using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Logbook.Model;

/// <summary>
/// Loads and saves the notebook as JSON in Godot's user folder
/// (Windows: %APPDATA%\Godot\app_userdata\My Engineering Logbook\logbook).
/// Pictures are copied into logbook/images so entries never point at files
/// that might move.
/// </summary>
public static class NotebookStore
{
    public static string Root => Shelf.Library.Folder;   // the logbook in use (see Shelf/Library)
    public static string ImagesDir => Path.Combine(Root, "images");
    private static string FilePath => Path.Combine(Root, "notebook.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Notebook Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Notebook>(File.ReadAllText(FilePath), Options) ?? new Notebook();
        }
        catch (System.Exception e)
        {
            // A broken file must never stop the app: keep a copy and start fresh.
            GD.PushError($"Could not read notebook: {e.Message}");
            File.Copy(FilePath, FilePath + ".broken", true);
        }
        return new Notebook();
    }

    public static void Save(Notebook nb)
    {
        Directory.CreateDirectory(Root);
        string tmp = FilePath + ".tmp";               // write, then swap: no half-written files
        File.WriteAllText(tmp, JsonSerializer.Serialize(nb, Options));
        File.Move(tmp, FilePath, true);
    }

    /// <summary>Copies a picture into the notebook and returns its new file name.</summary>
    public static string ImportImage(string sourcePath)
    {
        Directory.CreateDirectory(ImagesDir);
        string name = System.Guid.NewGuid().ToString("N")[..12] + Path.GetExtension(sourcePath).ToLowerInvariant();
        File.Copy(sourcePath, Path.Combine(ImagesDir, name));
        return name;
    }
}
