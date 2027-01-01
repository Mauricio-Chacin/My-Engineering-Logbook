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
    public static string Root => RootOverride ?? Shelf.Library.Folder;   // the logbook in use (see Shelf/Library)
    /// <summary>Set while the story of a finished logbook is written (Achievements/PinFlow):
    /// its pictures and stickers go to THAT logbook's folder. null = the logbook in use.</summary>
    public static string RootOverride;
    public static string ImagesDir => Path.Combine(Root, "images");
    private static string FilePath => Path.Combine(Root, "notebook.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, NewLine = "\n" };      // the same file on Windows and Linux (see Sync)

    public static Notebook Load() => LoadFrom(FilePath) ?? new Notebook();

    public static void Save(Notebook nb) => SaveTo(nb, FilePath);

    /// <summary>Reads any notebook file (also the story sheet of a finished logbook).
    /// null if there is no file yet.</summary>
    public static Notebook LoadFrom(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Notebook>(File.ReadAllText(path), Options) ?? new Notebook();
        }
        catch (System.Exception e)
        {
            // A broken file must never stop the app: keep a copy and start fresh.
            GD.PushError($"Could not read notebook: {e.Message}");
            File.Copy(path, path + ".broken", true);
            return new Notebook();
        }
        return null;
    }

    public static void SaveTo(Notebook nb, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";                   // write, then swap: no half-written files
        File.WriteAllText(tmp, JsonSerializer.Serialize(nb, Options));
        File.Move(tmp, path, true);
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
