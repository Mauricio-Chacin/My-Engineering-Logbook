using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook.Export;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Logbook;

/// <summary>
/// LogbookScreen, part 3: what happens with a finished entry. DONE seals it, makes
/// its PDF and commits it to GitHub. When that last step fails, the git menu can
/// upload it later. The PDFs can also be saved in any folder.
/// </summary>
public partial class LogbookScreen
{
    private string _openId;                            // the logbook of _session
    private bool _working;                             // PDFs are being made or uploaded

    public async Task SealAndExport()
    {
        Entry entry = _session.Seal();
        entry.Uploaded = "";                           // it still has to go to GitHub
        ShelfBook book = Library.Instance.Current;
        NotebookStore.Save(_session.Notebook);
        PlayStamp(entry);
        Happened?.Invoke(entry.PageCount == 1 ? "one page" : "sealed");
        ShowStatus("Sealed. Making the PDF...", stay: true);
        _working = true;
        bool made = false;
        try
        {
            string pdf = await EntryFiles.PdfAsync(book.Id, entry, msg => ShowStatus(msg, stay: true));
            made = true;
            if (!_settings.GitHubReady)
            {
                ShowStatus("PDF saved. The git menu puts a copy in any folder.\n" + (_settings.GitHubToken.Length == 0 ? "Sign in to GitHub there to upload entries." : "Pick a repository there to upload entries."));
                return;
            }
            ShowStatus("PDF ready. Uploading it to GitHub...", stay: true);
            ShowStatus($"On GitHub: {await Upload(book, entry, pdf)}");
        }
        catch (Exception ex)
        {
            GD.PushWarning(ex.ToString());
            ShowStatus(made ? $"Entry sealed and PDF saved, but not uploaded: {ex.Message}\nTry again later in the git menu." : $"Entry sealed, but there is no PDF yet: {ex.Message}");
        }
        finally { _working = false; }
    }

    private async Task<string> Upload(ShelfBook book, Entry entry, string pdf)
    {
        try
        {
            string url = await EntryFiles.UploadAsync(_settings, book, entry, pdf);
            MarkUploaded(book.Id, entry.Id, url);
            return url;
        }
        catch (Exception ex) when (ex.Message.Contains(" 401"))
        {
            _settings.SignOut();
            throw new Exception("GitHub ended the sign-in. Sign in again.");
        }
    }

    /// <summary>Writes down that an entry is on GitHub. The user may have opened another
    /// logbook while we were uploading: then it is written in the file of the first one.</summary>
    private void MarkUploaded(string bookId, int entryId, string url)
    {
        Notebook nb = bookId == _openId ? _session.Notebook : NotebookStore.LoadFrom(EntryFiles.NotebookOf(bookId));
        if (nb?.Entries.Find(e => e.Id == entryId) is not { } entry) return;
        entry.Uploaded = url;
        NotebookStore.SaveTo(nb, EntryFiles.NotebookOf(bookId));
    }

    /// <summary>Git menu: uploads every sealed entry that is not on GitHub, of all the logbooks.</summary>
    public async Task UploadWaiting()
    {
        if (StillWorking() || !_settings.GitHubReady) return;
        _working = true;
        int done = 0, skipped = 0;
        try
        {
            var waiting = EntryFiles.Waiting();
            foreach (var (book, entry) in waiting)
            {
                ShowStatus($"Uploading entry {entry.Id} of {book.Name} ({done + skipped + 1} of {waiting.Count})...", stay: true);
                // A PDF can only be made with the paper of its own logbook: of the others we need one that is there.
                string pdf = book.Id == _openId ? await EntryFiles.PdfAsync(book.Id, entry, msg => ShowStatus(msg, stay: true)) : EntryFiles.PdfOf(book.Id, entry);
                if (!File.Exists(pdf)) { skipped++; continue; }
                await Upload(book, entry, pdf);
                done++;
            }
            string rest = skipped == 0 ? "" : $"\n{skipped} of other logbooks have no PDF yet: open those logbooks and do this again.";
            ShowStatus((done == 1 ? "1 entry is now on GitHub." : $"{done} entries are now on GitHub.") + rest);
        }
        catch (Exception ex)
        {
            GD.PushWarning(ex.ToString());
            ShowStatus($"{(done > 0 ? $"{done} uploaded, then it stopped" : "Not uploaded")}: {ex.Message}");
        }
        finally { _working = false; }
    }

    private void AskForFolder()
    {
        _toolbar.CloseMenus();
        if (!StillWorking()) UI.FilePicker.Open(this, "Save the PDFs of this logbook in...", FileDialog.FileModeEnum.OpenDir, folder => _ = SavePdfs(folder));
    }

    /// <summary>Copies the PDF of every sealed entry to a folder with the name of the logbook.</summary>
    public async Task SavePdfs(string folder)
    {
        if (StillWorking()) return;
        ShelfBook book = Library.Instance.Current;
        Entry[] entries = _session.Notebook.Entries.Where(e => e.Sealed).ToArray();
        if (entries.Length == 0) { ShowStatus("There are no PDFs yet: an entry becomes one when you press DONE."); return; }
        _working = true;
        try
        {
            string to = Path.Combine(folder, EntryFiles.FileName(book));
            Directory.CreateDirectory(to);
            foreach (Entry e in entries)
                File.Copy(await EntryFiles.PdfAsync(book.Id, e, msg => ShowStatus($"Entry {e.Id}: {msg}", stay: true)), Path.Combine(to, EntryFiles.NameOf(book, e)), true);
            ShowStatus($"{(entries.Length == 1 ? "1 PDF" : $"{entries.Length} PDFs")} saved in {to}");
        }
        catch (Exception ex)
        {
            GD.PushWarning(ex.ToString());
            ShowStatus($"The PDFs could not be saved: {ex.Message}");
        }
        finally { _working = false; }
    }

    private bool StillWorking()
    {
        if (_working) ShowStatus("Still busy with the last PDF. Try again in a moment.");
        return _working;
    }
}
