using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// Compiles entry.tex to a PDF with Tectonic (downloaded automatically the
/// first time, see TectonicInstaller). Runs in the background so the app
/// never freezes. If Tectonic can't be downloaded (offline) an installed
/// xelatex/lualatex is used instead, if there is one.
/// </summary>
public static class PdfCompiler
{
    /// <summary>"status" receives short messages for the screen (download, first run).</summary>
    public static async Task<string> CompileAsync(string texPath, Action<string> status = null)
    {
        string dir = Path.GetDirectoryName(texPath);
        string file = Path.GetFileName(texPath);

        string log;
        string tectonic = File.Exists(TectonicInstaller.ExePath) ? TectonicInstaller.ExePath : Find("tectonic");
        string tex = Find("xelatex") ?? Find("lualatex");
        if (tectonic == null)
        {
            try
            {
                status?.Invoke("Downloading the PDF maker (Tectonic, about 20 MB, only once)...");
                tectonic = await TectonicInstaller.InstallAsync();
            }
            catch (Exception e) when (tex != null)
            {
                Godot.GD.PushWarning($"Tectonic download failed ({e.Message}); using {tex}.");
            }
        }

        if (tectonic != null)
        {
            status?.Invoke("Making the PDF (the first one also downloads LaTeX packages)...");
            log = await Run(tectonic, $"-X compile \"{file}\"", dir);       // reruns by itself
        }
        else
        {
            string args = $"-interaction=nonstopmode -halt-on-error \"{file}\"";
            await Run(tex, args, dir);                                        // pass 1: positions
            log = await Run(tex, args, dir);                                  // pass 2: final
        }

        string pdf = Path.ChangeExtension(texPath, ".pdf");
        if (!File.Exists(pdf))
            throw new Exception("LaTeX failed:\n" + Tail(log, 900));
        return pdf;
    }

    private static string Find(string exe)
    {
        string[] names = OperatingSystem.IsWindows() ? new[] { exe + ".exe" } : new[] { exe };
        foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            foreach (string n in names)
            {
                string full = Path.Combine(p.Trim('"'), n);
                if (File.Exists(full)) return full;
            }
        return null;
    }

    private static async Task<string> Run(string exe, string args, string dir)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = dir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using Process p = Process.Start(psi)!;
        Task<string> stdout = p.StandardOutput.ReadToEndAsync();
        Task<string> stderr = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return await stdout + await stderr;
    }

    private static string Tail(string s, int n) => s.Length <= n ? s : s[^n..];
}
