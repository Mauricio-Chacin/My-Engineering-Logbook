using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// GitHub settings, saved in the user folder (settings.json).
/// The sign-in token is NOT in that file: it is kept encrypted by TokenStore.
/// </summary>
public class AppSettings
{
    /// <summary>Loaded from / saved to TokenStore (encrypted), never to settings.json.</summary>
    [JsonIgnore] public string GitHubToken { get; set; } = "";
    public string GitHubLogin { get; set; } = "";       // shown as "Signed in as ..."

    public string Repo { get; set; } = "";              // "owner/name"
    public string Branch { get; set; } = "main";
    public string Folder { get; set; } = "logbook-entries";

    [JsonIgnore] public bool GitHubReady => GitHubToken.Length > 0 && Repo.Contains('/');

    private static string FilePath => ProjectSettings.GlobalizePath("user://settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
                s.GitHubToken = TokenStore.Load();
                return s;
            }
        }
        catch (System.Exception e) { GD.PushError($"settings.json unreadable: {e.Message}"); }
        return new AppSettings { GitHubToken = TokenStore.Load() };
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
