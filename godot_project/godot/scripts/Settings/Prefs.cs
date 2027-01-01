using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace MyEngineeringLogbook.Settings;

public enum ScreenMode { Window, Borderless, Full }
public enum ColorHelp { Off, Red, Green, Blue }

/// <summary>Tab 1 of the Settings menu. The values here are the ones of a new installation.</summary>
public class GraphicsPrefs
{
    public ScreenMode Mode { get; set; } = ScreenMode.Window;
    /// <summary>"auto" (same as the screen) or "1280x720".</summary>
    public string Resolution { get; set; } = "auto";
    public int Fps { get; set; } = 60;
    public int SmoothEdges { get; set; } = 2;            // 0, 2 or 4 samples per pixel
    public bool VSync { get; set; } = true;
    public bool Rest { get; set; } = true;               // slower while another app is in front
    public string View { get; set; } = "clock";          // or "morning", "noon", "afternoon", "night"
    public bool ShowFps { get; set; }
}

/// <summary>Tab 3 of the Settings menu.</summary>
public class AccessPrefs
{
    public const int NormalText = 18;                    // the letters as they were designed

    public bool Loria { get; set; } = true;
    public bool Speaker { get; set; }
    public int Volume { get; set; } = 80;
    public float Speed { get; set; } = 1;
    public ColorHelp Colors { get; set; } = ColorHelp.Off;
    public int TextSize { get; set; } = NormalText;      // 18 to 30, for a 1920 x 1080 window
    public bool Still { get; set; }                      // less movement
    public bool Plain { get; set; }                      // simple letters
    public bool Contrast { get; set; }
    public bool BigPointer { get; set; }
    public bool Typos { get; set; } = true;              // a red line under English words that look wrong
}

/// <summary>The Discord tab (see scripts/Discord). Off in a new installation.</summary>
public class DiscordPrefs
{
    public bool On { get; set; }
    public bool ShowName { get; set; }                   // the name of the logbook, for friends to see
}

/// <summary>
/// Everything the Settings menu can change, saved in the user folder
/// (preferences.json). Read it from anywhere: Prefs.Now.Graphics.Fps.
/// After a change call Prefs.Save(): it writes the file and tells everybody
/// who listens to Prefs.Changed.
/// (settings.json is an older file, with the GitHub settings of the logbook.)
/// </summary>
public class Prefs
{
    public GraphicsPrefs Graphics { get; set; } = new();
    public AccessPrefs Access { get; set; } = new();
    public DiscordPrefs Discord { get; set; } = new();
    /// <summary>Only the shortcuts that were changed: action, keys (see Shortcuts).</summary>
    public Dictionary<string, List<string>> Keys { get; set; } = new();

    public static Prefs Now { get; private set; } = Load();
    public static event Action Changed;

    private static string FilePath => ProjectSettings.GlobalizePath("user://preferences.json");
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,      // "Ctrl+Z", not "Ctrl\u002BZ"
    };

    private static Prefs Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath)) is { } p)
            {
                p.Graphics ??= new();
                p.Access ??= new();
                p.Discord ??= new();
                p.Keys ??= new();
                p.Graphics.Fps = p.Graphics.Fps == 30 ? 30 : 60;            // edited by hand? keep it usable
                p.Access.TextSize = Mathf.Clamp(p.Access.TextSize, AccessPrefs.NormalText, 30);
                return p;
            }
        }
        catch (Exception e) { GD.PushError($"preferences.json unreadable, using the normal settings: {e.Message}"); }
        return new Prefs();
    }

    public static void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(Now, Readable)); }
        catch (Exception e) { GD.PushError($"preferences.json not saved: {e.Message}"); }
        Changed?.Invoke();
    }
}
