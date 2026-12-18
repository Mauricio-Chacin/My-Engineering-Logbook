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
    /// <summary>When you signed in. The sign-in is kept for SignInDays, then asked again.</summary>
    public System.DateTime? SignedInAt { get; set; }
    public const int SignInDays = 14;
    [JsonIgnore] public System.DateTime SignInExpires => (SignedInAt ?? System.DateTime.MinValue).AddDays(SignInDays);

    public string Repo { get; set; } = "";              // "owner/name"
    public string Branch { get; set; } = "main";
    public string Folder { get; set; } = "logbook-entries";

    [JsonIgnore] public bool GitHubReady => GitHubToken.Length > 0 && Repo.Contains('/') && System.DateTime.Now <= SignInExpires;

    private static string FilePath => ProjectSettings.GlobalizePath("user://settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
                s.GitHubToken = TokenStore.Load();
                if (s.GitHubToken.Length > 0 && s.SignedInAt == null) s.SignedInAt = System.DateTime.Now;   // older versions
                if (System.DateTime.Now > s.SignInExpires) s.SignOut();       // two weeks are over
                return s;
            }
        }
        catch (System.Exception e) { GD.PushError($"settings.json unreadable: {e.Message}"); }
        return new AppSettings { GitHubToken = TokenStore.Load() };
    }

    /// <summary>Remember a new sign-in (token encrypted in TokenStore).</summary>
    public void SignIn(string token, string login)
    {
        GitHubToken = token;
        GitHubLogin = login;
        SignedInAt = System.DateTime.Now;
        TokenStore.Save(token);
        Save();
    }

    /// <summary>Forget the sign-in. Repository, branch and folder are kept.</summary>
    public void SignOut()
    {
        TokenStore.Clear();
        GitHubToken = "";
        SignedInAt = null;
        Save();
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
