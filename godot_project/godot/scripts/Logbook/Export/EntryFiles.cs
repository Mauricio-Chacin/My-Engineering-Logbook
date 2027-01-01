using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// The PDFs of the sealed entries: where they are, what they are called outside
/// the app, and which ones still have to go to GitHub. Every sealed entry writes
/// down where it was uploaded (<see cref="Entry.Uploaded"/>), so an upload that
/// failed (no internet, GitHub down) can be done again later.
/// </summary>
public static class EntryFiles
{
    public static string DirOf(string bookId, Entry e) => Path.Combine(Library.FolderOf(bookId), "export", $"entry-{e.Id:000}");
    public static string PdfOf(string bookId, Entry e) => Path.Combine(DirOf(bookId, e), "entry.pdf");
    public static string NotebookOf(string bookId) => Path.Combine(Library.FolderOf(bookId), "notebook.json");

    /// <summary>"2027-01-01_Robot-arm_entry-003.pdf". With the name of the logbook:
    /// the first entries of two logbooks must not overwrite each other on GitHub.</summary>
    public static string NameOf(ShelfBook b, Entry e) => $"{e.Created:yyyy-MM-dd}_{FileName(b)}_entry-{e.Id:000}.pdf";
    private static string OldNameOf(Entry e) => $"{e.Created:yyyy-MM-dd}_entry-{e.Id:000}.pdf";        // version 1.0

    /// <summary>The name of a logbook as the name of a file.</summary>
    public static string FileName(ShelfBook b)
    {
        string name = string.Join("-", new string(b.Name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return name.Length == 0 ? $"logbook-{b.Tag:000}" : name.Length > 60 ? name[..60] : name;
    }

    /// <summary>The PDF of a sealed entry of the open logbook; made now if it is not there.</summary>
    public static async Task<string> PdfAsync(string bookId, Entry e, Action<string> status)
    {
        string pdf = PdfOf(bookId, e);
        return File.Exists(pdf) ? pdf : await PdfCompiler.CompileAsync(LatexExporter.Export(e, DirOf(bookId, e)), status);
    }

    // ------------------------------------------------------------ GitHub

    private static readonly Dictionary<string, (DateTime Written, List<Entry> Waiting)> Seen = new();

    /// <summary>Entries of every logbook that are not on GitHub, oldest first. A logbook
    /// is only read again when its file changed.</summary>
    public static List<(ShelfBook Book, Entry Entry)> Waiting()
    {
        var all = new List<(ShelfBook Book, Entry Entry)>();
        foreach (ShelfBook b in Library.Instance.Books)
        {
            string file = NotebookOf(b.Id);
            if (!File.Exists(file)) continue;
            DateTime written = File.GetLastWriteTimeUtc(file);
            if (!Seen.TryGetValue(file, out var seen) || seen.Written != written)
                Seen[file] = seen = (written, NotebookStore.LoadFrom(file).Entries.FindAll(e => e.Sealed && string.IsNullOrEmpty(e.Uploaded)));
            all.AddRange(seen.Waiting.Select(e => (b, e)));
        }
        return all.OrderBy(w => w.Entry.Created).ToList();
    }

    /// <summary>Puts a PDF on GitHub and returns its address. An entry of version 1.0 that
    /// is already there is not uploaded twice.</summary>
    public static async Task<string> UploadAsync(AppSettings s, ShelfBook b, Entry e, string pdf)
    {
        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(pdf);
            if (e.Uploaded == null && await GitHubClient.FindAsync(s, InRepo(s, OldNameOf(e))) is { } old && old.Size == bytes.Length) return old.Url;
            return await GitHubClient.CommitFileAsync(s, InRepo(s, NameOf(b, e)), bytes, $"{b.Name}: entry {e.Id} ({e.Created:yyyy-MM-dd})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new Exception("GitHub can't be reached. Is the computer online?", ex);
        }
    }

    private static string InRepo(AppSettings s, string name) => string.IsNullOrEmpty(s.Folder) ? name : $"{s.Folder}/{name}";
}
