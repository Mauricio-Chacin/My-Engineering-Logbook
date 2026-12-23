using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Loria;

/// <summary>
/// What Loria remembers between two runs, saved as user://loria.json: your
/// name, if you already had the first visit, which menus you have opened (the
/// phone rings the first time) and the last greeting (so it does not repeat).
/// Delete the file to meet Loria again for the first time.
/// </summary>
public class LoriaMemory
{
    public string Name { get; set; } = "";
    public bool Visited { get; set; }
    public List<string> Seen { get; set; } = new();
    public int LastGreeting { get; set; } = -1;

    private static string FilePath => ProjectSettings.GlobalizePath("user://loria.json");

    public static LoriaMemory Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<LoriaMemory>(File.ReadAllText(FilePath)) ?? new LoriaMemory();
        }
        catch (Exception e) { GD.PrintErr($"loria.json could not be read, starting fresh: {e.Message}"); }
        return new LoriaMemory();
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception e) { GD.PrintErr($"loria.json could not be saved: {e.Message}"); }
    }
}
