using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Room;

/// <summary>
/// How big the plant on the window is, in days: one more for every day the app is
/// opened. After some days away it gets smaller, but it never dies.
/// Saved as user://plant.json.
/// </summary>
public class PlantDays
{
    private const int DaysOff = 3;                 // a weekend away costs nothing
    private const float NeverBelow = 7;            // it always keeps its first leaves...
    private const float NeverLoses = 0.5f;         // ...and half of what it had

    public float Size { get; set; }
    public DateTime Last { get; set; }

    private static string FilePath => ProjectSettings.GlobalizePath("user://plant.json");

    /// <summary>Reads the plant and counts today (only once a day).</summary>
    public static PlantDays Today()
    {
        PlantDays p = null;
        try { if (File.Exists(FilePath)) p = JsonSerializer.Deserialize<PlantDays>(File.ReadAllText(FilePath)); }
        catch (Exception e) { GD.PrintErr($"plant.json unreadable, planting a new one: {e.Message}"); }
        p ??= new PlantDays();
        if (p.Visit(DateTime.Today))
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(p)); }
            catch (Exception e) { GD.PrintErr($"plant.json not saved: {e.Message}"); }
        return p;
    }

    /// <summary>The app was opened on a day. False = that day was counted before.</summary>
    public bool Visit(DateTime day)
    {
        if (Size > 0 && day.Date <= Last.Date) return false;
        int away = Size > 0 ? (day.Date - Last.Date).Days - 1 : 0;
        if (away > DaysOff) Size = Mathf.Max(Size - (away - DaysOff), Mathf.Max(Mathf.Min(Size, NeverBelow), Size * NeverLoses));
        Size++;
        Last = day.Date;
        return true;
    }
}
