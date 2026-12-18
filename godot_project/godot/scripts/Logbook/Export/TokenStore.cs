using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Godot;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// Keeps the GitHub sign-in token on this computer, encrypted:
///   Windows: DPAPI, so only YOUR Windows account can decrypt it
///            (same protection browsers use for saved passwords).
///   Linux/macOS: Godot's AES file encryption with a key tied to this machine.
/// The token is never written to settings.json or into a logbook entry.
/// </summary>
public static class TokenStore
{
    private static string FilePath => ProjectSettings.GlobalizePath("user://github_token.bin");
    private static readonly byte[] Salt = Encoding.UTF8.GetBytes("MyEngineeringLogbook.github");

    public static void Save(string token)
    {
        byte[] plain = Encoding.UTF8.GetBytes(token);
        if (OperatingSystem.IsWindows())
            File.WriteAllBytes(FilePath, ProtectedData.Protect(plain, Salt, DataProtectionScope.CurrentUser));
        else
        {
            using var f = Godot.FileAccess.OpenEncryptedWithPass("user://github_token.bin", Godot.FileAccess.ModeFlags.Write, MachineKey());
            f.StoreString(token);
        }
    }

    public static string Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return "";
            if (OperatingSystem.IsWindows())
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Salt, DataProtectionScope.CurrentUser));
            using var f = Godot.FileAccess.OpenEncryptedWithPass("user://github_token.bin", Godot.FileAccess.ModeFlags.Read, MachineKey());
            return f?.GetAsText() ?? "";
        }
        catch (Exception e)
        {
            GD.PushWarning($"Saved GitHub sign-in could not be read, please sign in again ({e.Message}).");
            return "";
        }
    }

    public static void Clear()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }

    private static string MachineKey() => OS.GetUniqueId() + "|" + Encoding.UTF8.GetString(Salt);
}
