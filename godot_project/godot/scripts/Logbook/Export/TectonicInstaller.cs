using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// Tectonic is a complete LaTeX engine in one small program (~20 MB). If it is
/// not installed, the app downloads the official release from GitHub into its
/// own folder (user://tools/tectonic) the first time you press DONE.
/// Tectonic itself then downloads the LaTeX packages it needs on its first run
/// and caches them, so the first PDF takes a minute and the next ones are fast.
/// </summary>
public static class TectonicInstaller
{
    public const string Version = "0.15.0";

    public static string Folder => ProjectSettings.GlobalizePath("user://tools/tectonic");
    public static string ExePath => Path.Combine(Folder, OperatingSystem.IsWindows() ? "tectonic.exe" : "tectonic");

    public static async Task<string> InstallAsync()
    {
        string asset = AssetName();
        string url = $"https://github.com/tectonic-typesetting/tectonic/releases/download/tectonic%40{Version}/tectonic-{Version}-{asset}";
        Directory.CreateDirectory(Folder);

        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MyEngineeringLogbook/0.1");
        byte[] data = await http.GetByteArrayAsync(url);

        // The archive holds just the "tectonic" program.
        await Task.Run(() =>
        {
            using var ms = new MemoryStream(data);
            if (asset.EndsWith(".zip"))
                ZipFile.ExtractToDirectory(ms, Folder, overwriteFiles: true);
            else
            {
                using var gz = new GZipStream(ms, CompressionMode.Decompress);
                TarFile.ExtractToDirectory(gz, Folder, overwriteFiles: true);
            }
        });
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(ExePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (!File.Exists(ExePath)) throw new Exception("Tectonic download did not contain the program.");
        return ExePath;
    }

    private static string AssetName()
    {
        bool arm = RuntimeInformation.OSArchitecture == Architecture.Arm64;
        if (OperatingSystem.IsWindows()) return "x86_64-pc-windows-msvc.zip";
        if (OperatingSystem.IsMacOS()) return arm ? "aarch64-apple-darwin.tar.gz" : "x86_64-apple-darwin.tar.gz";
        return arm ? "aarch64-unknown-linux-musl.tar.gz" : "x86_64-unknown-linux-musl.tar.gz";
    }
}
