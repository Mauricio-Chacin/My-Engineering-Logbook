using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Sync;

/// <summary>What sync remembers on this computer (user://sync.json).</summary>
public class SyncState
{
    /// <summary>The folder that OneDrive, Google Drive, Dropbox... copies between the computers. "" = no sync.</summary>
    public string Folder { get; set; } = "";
    public bool Auto { get; set; } = true;
    public DateTime? Last { get; set; }
    /// <summary>Each logbook as it was the last time both sides were the same (SyncId, Hash).</summary>
    public Dictionary<string, string> Base { get; set; } = new();
    /// <summary>What was being sent, in case the app closes in the middle.</summary>
    public Dictionary<string, string> Sending { get; set; } = new();
}

/// <summary>One logbook at one moment: its tag and its files. In the shared folder it is
/// book.json; the files are beside it, in files/, named by their content.</summary>
public class SyncBook
{
    public string SyncId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Collection { get; set; } = "";
    public string CollectionColor { get; set; } = "";
    public bool Favorite { get; set; }
    public bool Frequent { get; set; }
    public bool Locked { get; set; }
    public DateTime Created { get; set; }
    public DateTime? PinnedOn { get; set; }
    public string Computer { get; set; } = "";          // who sent it
    public DateTime Sent { get; set; }
    public Dictionary<string, string> Files { get; set; } = new();       // name, content hash
    public string Hash { get; set; } = "";               // of everything that matters
    /// <summary>The versions this one comes from. If ours is not one of them, both sides changed.</summary>
    public List<string> History { get; set; } = new();
}

/// <summary>
/// The logbooks on all your computers, without a server: every computer reads and
/// writes one shared folder, and the cloud app you already have (OneDrive, Google
/// Drive, Dropbox...) carries it. Rules:
///   - only one side changed: the other side gets it;
///   - both changed: both are kept, yours as a logbook "Name (from THIS-PC)";
///   - a logbook deleted here stays in the folder and on the other computers;
///   - the GitHub key, the settings and the PDFs are never copied (a PDF can be made again).
/// A file in the folder never changes, because its name is its content: half a
/// download is noticed, and it waits for the rest.
/// Looking and copying happen in the background; putting a logbook in its place
/// takes a moment and only happens when no menu is using it.
/// </summary>
public static class SyncFolder
{
    private const string FolderName = "My Engineering Logbook";
    private static string UserPath(string name) => ProjectSettings.GlobalizePath("user://" + name);
    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true };

    public static SyncState State { get; private set; } = Read<SyncState>(UserPath("sync.json")) ?? new();
    public static bool On => State.Folder != "";
    public static bool Working { get; private set; }
    /// <summary>One line for the menu: what happened last.</summary>
    public static string Text { get; private set; } = "";
    public static bool Problem { get; private set; }
    /// <summary>The name of a logbook and how it is.</summary>
    public static List<(string Name, string What)> Rows { get; private set; } = new();
    /// <summary>Logbooks of the folder that were deleted from this shelf.</summary>
    public static int Gone { get; private set; }
    public static event Action Changed;

    private static string Root => Path.Combine(State.Folder, FolderName);
    private static string Dir(string syncId) => Path.Combine(Root, syncId);
    private static string Computer => System.Environment.MachineName;

    // ------------------------------------------------------------ the menu

    /// <summary>The folders of the cloud apps found on this computer.</summary>
    public static List<(string Name, string Folder)> Found()
    {
        string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        var all = new List<(string, string)>
        {
            ("OneDrive", System.Environment.GetEnvironmentVariable("OneDrive") ?? Path.Combine(home, "OneDrive")),
            ("Dropbox", Path.Combine(home, "Dropbox")),
            ("Google Drive", Path.Combine(home, "Google Drive")),
            ("Google Drive", Path.Combine(home, "My Drive")),
            ("Google Drive", @"G:\My Drive"),
        };
        return all.FindAll(x => Directory.Exists(x.Item2));
    }

    public static void Use(string folder)
    {
        // picked our own folder inside the cloud one? Its parent is meant
        folder = folder.TrimEnd('/', '\\');
        if (folder != "") folder = Path.GetFullPath(folder);              // one kind of slash
        if (Path.GetFileName(folder) == FolderName) folder = Path.GetDirectoryName(folder);
        if (folder != "" && folder != State.Folder && _before != folder) { State.Base.Clear(); State.Sending.Clear(); State.Last = null; }
        if (folder == "") _before = State.Folder;
        State.Folder = folder;
        SaveState();
        Rows.Clear();
        Gone = 0;
        Tell("", false);
    }
    private static string _before = "";

    public static void SetAuto(bool on) { State.Auto = on; SaveState(); }

    /// <summary>The logbooks that were deleted here come back with the next sync.</summary>
    public static void BringBack()
    {
        var mine = Library.Instance.Books.Select(b => b.SyncId).ToHashSet();
        foreach (string id in State.Base.Keys.Where(k => !mine.Contains(k)).ToList()) State.Base.Remove(id);
        SaveState();
    }

    private static void Tell(string text, bool problem)
    {
        Text = text;
        Problem = problem;
        Changed?.Invoke();
    }

    // ------------------------------------------------------------ one sync

    private enum Kind { New, Newer, Both }
    private record Arrival(Kind Kind, SyncBook Cloud, string LocalHash, string Files);
    private record Card(string Folder, SyncBook Book);

    /// <summary>Sends and gets everything once. free = may a logbook be put in its place now?
    /// Returns true if a logbook of the shelf changed.</summary>
    public static async Task<bool> RunAsync(Func<bool> free)
    {
        if (Working || !On) return false;
        Working = true;
        Tell("Working…", false);
        bool changed = false;
        try
        {
            List<Card> mine = Cards();
            List<Arrival> arrivals = await Task.Run(() => Look(mine, true));
            bool later = false;
            foreach (Arrival a in arrivals)
                if (!free()) { later = true; Note(a.Cloud.Name, "waits until you are at the desk"); }
                else changed |= Place(a);
            if (changed) Library.Instance.Save();
            State.Last = DateTime.Now;
            SaveState();
            Tell(later ? "Something new waits until you are at the desk." : Rows.Exists(r => r.What.StartsWith(Arriving)) ? "Some files are still on their way. It tries again later." : "Everything is up to date.", false);
        }
        catch (Exception e)
        {
            Tell(!Directory.Exists(State.Folder) ? $"The folder is not there now: {State.Folder}" : $"It did not work, and nothing was lost: {e.Message}", true);
        }
        finally
        {
            Working = false;
            Changed?.Invoke();
        }
        return changed;
    }

    /// <summary>The app closes: sends what is new, for a few seconds at most.</summary>
    public static void SendBeforeClosing()
    {
        if (!On || !State.Auto || Working) return;
        List<Card> mine = Cards();
        try { Task.Run(() => Look(mine, false)).Wait(4000); }
        catch (AggregateException e) { GD.Print($"[Sync] not sent: {e.InnerException?.Message}"); }
    }

    /// <summary>The tags of the shelf, as they are now (the rest happens in the background).</summary>
    private static List<Card> Cards()
    {
        StickerLibrary.Mine();                                   // makes the sticker folder the first time
        Library lib = Library.Instance;
        bool named = false;
        foreach (ShelfBook b in lib.Books) if (b.SyncId == "") { b.SyncId = Guid.NewGuid().ToString("N"); named = true; }
        if (named) lib.Save();
        return lib.Books.ConvertAll(b => new Card(Library.FolderOf(b.Id), TagOf(b)));
    }

    private static SyncBook TagOf(ShelfBook b) => new()
    {
        SyncId = b.SyncId, Name = b.Name, Collection = b.Collection, Favorite = b.Favorite, Frequent = b.Frequent, Locked = b.Locked, Created = b.Created, PinnedOn = b.PinnedOn,
        CollectionColor = Library.Instance.Collections.Find(c => c.Name == b.Collection)?.Color ?? "",
    };

    private const string Arriving = "still arriving";
    private static void Note(string name, string what, bool again = false)
    {
        if (again) Rows.RemoveAll(r => r.Name == name);
        Rows.Add((name, what));
    }

    /// <summary>In the background: compares everything, sends what changed here and
    /// gets what changed there into user://sync_in.</summary>
    private static List<Arrival> Look(List<Card> mine, bool get)
    {
        if (!Directory.Exists(State.Folder)) throw new DirectoryNotFoundException();       // never made here: the drive may just be off
        Directory.CreateDirectory(Root);
        Rows = new();
        var arrivals = new List<Arrival>();
        Stickers(get);
        foreach (Card c in mine)
        {
            SyncBook local = Snap(c), cloud = Read<SyncBook>(Path.Combine(Dir(local.SyncId), "book.json"), out bool half);
            string id = local.SyncId, known = State.Base.GetValueOrDefault(id);
            if (half) { Note(local.Name, Arriving); continue; }
            if (cloud != null && State.Sending.GetValueOrDefault(id) == cloud.Hash) known = cloud.Hash;         // sent, and then the app was closed
            if (cloud == null || (known == cloud.Hash && local.Hash != cloud.Hash && !(local.Files.Count == 0 && cloud.Files.Count > 0)))
            {
                Send(c.Folder, local, cloud, known);
                Note(local.Name, "sent");
            }
            else if (cloud.Hash == local.Hash)
            {
                SendFiles(c.Folder, local);                       // only the missing ones
                State.Base[id] = local.Hash;
                Note(local.Name, "up to date");
            }
            else if (get)
            {
                bool behind = local.Files.Count == 0 || (cloud.History.Contains(local.Hash) && (known == null || known == local.Hash));
                Get(behind ? Kind.Newer : Kind.Both, cloud, local.Hash);
            }
        }
        Gone = 0;
        foreach (string dir in get ? Directory.GetDirectories(Root) : Array.Empty<string>())
        {
            string id = Path.GetFileName(dir);
            if (!Guid.TryParseExact(id, "N", out _) || mine.Exists(c => c.Book.SyncId == id)) continue;
            if (State.Base.ContainsKey(id)) { Gone++; continue; }           // deleted here
            if (Read<SyncBook>(Path.Combine(dir, "book.json"), out bool half) is { } cloud && cloud.SyncId == id) Get(Kind.New, cloud, "");
            else if (half) Note("A new logbook", Arriving);
        }
        SaveState();
        return arrivals;

        void Get(Kind kind, SyncBook cloud, string localHash)
        {
            if (Fetch(cloud) is { } files) arrivals.Add(new Arrival(kind, cloud, localHash, files));
            else Note(cloud.Name, $"{Arriving} from {cloud.Computer}");
        }
    }

    // ------------------------------------------------------------ files

    private static readonly Dictionary<string, (long Size, DateTime Time, string Hash)> Known = new();       // no need to read a file again
    private static string HashOf(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    /// <summary>The logbook with the hash of each file and of everything together.</summary>
    private static SyncBook Snap(Card c)
    {
        SyncBook b = c.Book;
        b.Files = new();
        if (Directory.Exists(c.Folder))
            foreach (string file in Directory.GetFiles(c.Folder, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetRelativePath(c.Folder, file).Replace('\\', '/');
                if (name.StartsWith("export/") || name.EndsWith(".tmp") || name.EndsWith(".broken")) continue;
                var info = new FileInfo(file);
                if (!Known.TryGetValue(file, out var k) || k.Size != info.Length || k.Time != info.LastWriteTimeUtc)
                    Known[file] = k = (info.Length, info.LastWriteTimeUtc, HashOf(File.ReadAllBytes(file)));
                b.Files[name] = k.Hash;
            }
        static string Day(DateTime? t) => t?.ToUniversalTime().ToString("yyyyMMddHHmmss") ?? "";
        var all = new StringBuilder($"{b.Name}|{b.Collection}|{b.Locked}|{Day(b.PinnedOn)}\n");
        foreach (var (name, hash) in b.Files.OrderBy(f => f.Key, StringComparer.Ordinal)) all.Append(name).Append(':').Append(hash).Append('\n');
        b.Hash = HashOf(Encoding.UTF8.GetBytes(all.ToString()));
        return b;
    }

    /// <summary>Puts the files of a logbook that are not in the folder yet.</summary>
    private static void SendFiles(string from, SyncBook b)
    {
        string files = Path.Combine(Dir(b.SyncId), "files");
        Directory.CreateDirectory(files);
        foreach (var (name, hash) in b.Files)
        {
            string to = Path.Combine(files, hash);
            if (File.Exists(to)) continue;
            byte[] data = File.ReadAllBytes(Path.Combine(from, name));
            if (HashOf(data) != hash) throw new IOException($"{b.Name} changed while it was copied. It tries again later.");
            WriteWhole(to, data);
        }
    }

    private static void Send(string from, SyncBook b, SyncBook old, string known)
    {
        SendFiles(from, b);
        b.Computer = Computer;
        b.Sent = DateTime.Now;
        b.History = (old?.History ?? new()).Append(old?.Hash).Append(known).Where(h => h != null && h != b.Hash).Distinct().TakeLast(200).ToList();
        State.Sending[b.SyncId] = b.Hash;
        SaveState();
        WriteWhole(Path.Combine(Dir(b.SyncId), "book.json"), JsonSerializer.SerializeToUtf8Bytes(b, Readable));
        State.Base[b.SyncId] = b.Hash;
        State.Sending.Remove(b.SyncId);
        SaveState();
        if (old == null) return;
        foreach (string gone in old.Files.Values.Except(b.Files.Values).Where(IsHash))           // the old pages are not needed any more
            try { File.Delete(Path.Combine(Dir(b.SyncId), "files", gone)); } catch (IOException) { }
    }

    private static bool IsHash(string s) => s.Length == 64 && s.All(char.IsAsciiHexDigitLower);


    /// <summary>Copies a logbook of the folder to this computer, beside the real one.
    /// null = not all of it has arrived yet.</summary>
    private static string Fetch(SyncBook b)
    {
        string to = Path.Combine(UserPath("sync_in"), b.SyncId);
        if (Directory.Exists(to)) Directory.Delete(to, true);
        Directory.CreateDirectory(to);
        foreach (var (name, hash) in b.Files)
        {
            // the names come from outside: they must stay inside the folder of the logbook
            string place = Path.GetFullPath(Path.Combine(to, name)), from = Path.Combine(Dir(b.SyncId), "files", hash);
            if (!IsHash(hash) || !place.StartsWith(Path.GetFullPath(to) + Path.DirectorySeparatorChar) || !File.Exists(from)) return null;
            byte[] data = File.ReadAllBytes(from);
            if (HashOf(data) != hash) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(place)!);
            File.WriteAllBytes(place, data);
        }
        return to;
    }

    /// <summary>Your own stickers: each side gets the ones it does not have.</summary>
    private static void Stickers(bool get)
    {
        string there = Path.Combine(Root, "stickers"), here = StickerLibrary.Dir;
        Directory.CreateDirectory(there);
        Copy(here, there);
        if (get) Copy(there, here);

        static void Copy(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from))
            {
                string name = Path.GetFileName(file), dest = Path.Combine(to, name);
                if (Path.GetExtension(name).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" && !File.Exists(dest)) WriteWhole(dest, File.ReadAllBytes(file));
            }
        }
    }

    // ------------------------------------------------------------ putting a logbook in its place (not in the background)

    private static bool Place(Arrival a)
    {
        Library lib = Library.Instance;
        ShelfBook b = lib.Books.Find(x => x.SyncId == a.Cloud.SyncId);
        if (a.Kind != Kind.New && (b == null || Snap(new Card(Library.FolderOf(b.Id), TagOf(b))).Hash != a.LocalHash)) return false;      // changed in the meantime: next time
        if (a.Kind == Kind.New) { b = lib.NewBook(a.Cloud.Name, ""); b.SyncId = a.Cloud.SyncId; }
        string folder = Library.FolderOf(b.Id);

        foreach (string file in Known.Keys.Where(k => k.StartsWith(folder)).ToList()) Known.Remove(file);

        if (a.Kind == Kind.Both)
        {
            // what was written here becomes a logbook of its own
            ShelfBook copy = lib.NewBook($"{b.Name} (from {Computer})", b.Collection);
            (copy.Locked, copy.Created, copy.PinnedOn, copy.SyncId) = (b.Locked, b.Created, b.PinnedOn, Guid.NewGuid().ToString("N"));
            string keep = Library.FolderOf(copy.Id);
            Directory.Delete(keep);                              // NewBook made it, empty
            Directory.Move(folder, keep);
            Directory.Move(a.Files, folder);
            lib.Save();
            Note(copy.Name, "both computers changed it: this is yours");
        }
        else
        {
            // the one that was here stays in user://sync_before until the next time
            string before = Path.Combine(UserPath("sync_before"), b.Id);
            if (Directory.Exists(before)) Directory.Delete(before, true);
            Directory.CreateDirectory(Path.GetDirectoryName(before)!);
            if (Directory.Exists(folder)) Directory.Move(folder, before);
            try { Directory.Move(a.Files, folder); }
            catch { if (Directory.Exists(before)) Directory.Move(before, folder); throw; }
            string pdfs = Path.Combine(before, "export");
            if (Directory.Exists(pdfs)) Directory.Move(pdfs, Path.Combine(folder, "export"));
        }

        SyncBook c = a.Cloud;
        if (c.Collection != "") { Collection tag = lib.AddCollection(c.Collection); if (a.Kind == Kind.New && Color.HtmlIsValid(c.CollectionColor)) tag.Color = c.CollectionColor; }
        (b.Name, b.Collection, b.Locked, b.PinnedOn, b.Created) = (c.Name, c.Collection, c.Locked, c.PinnedOn?.ToLocalTime(), c.Created);
        if (a.Kind == Kind.New) (b.Favorite, b.Frequent) = (c.Favorite, c.Frequent);
        if (lib.CurrentId == "") lib.CurrentId = b.Id;
        State.Base[b.SyncId] = c.Hash;
        Note(b.Name, $"got it from {c.Computer}", true);
        return true;
    }

    // ------------------------------------------------------------ reading and writing

    private static void SaveState() => WriteWhole(UserPath("sync.json"), JsonSerializer.SerializeToUtf8Bytes(State, Readable));

    /// <summary>Write, then swap: the other programs never see half a file. The cloud app may hold it for a moment.</summary>
    private static void WriteWhole(string path, byte[] data)
    {
        string tmp = path + ".tmp";
        for (int i = 0; ; i++)
            try
            {
                File.WriteAllBytes(tmp, data);
                File.Move(tmp, path, true);
                return;
            }
            catch (Exception e) when (i < 4 && e is IOException or UnauthorizedAccessException) { System.Threading.Thread.Sleep(80); }
    }

    private static T Read<T>(string path) where T : class => Read<T>(path, out _);

    /// <summary>null = there is no such file; half = there is one, but it cannot be read yet.</summary>
    private static T Read<T>(string path, out bool half) where T : class
    {
        half = false;
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path)); }
        catch (Exception e) when (e is JsonException or IOException) { half = true; return null; }
    }

    // ------------------------------------------------------------ for the developer drives

    /// <summary>Plays another computer: takes a logbook out of the folder, changes a file and sends it back.</summary>
    public static void OtherComputer(string syncId, string file, Func<string, string> edit, string name = null)
    {
        string book = Path.Combine(Dir(syncId), "book.json"), work = Path.Combine(UserPath("sync_other"), syncId);
        SyncBook b = Read<SyncBook>(book);
        if (Directory.Exists(work)) Directory.Delete(work, true);
        Directory.CreateDirectory(Path.GetDirectoryName(work)!);
        Directory.Move(Fetch(b), work);
        File.WriteAllText(Path.Combine(work, file), edit(File.ReadAllText(Path.Combine(work, file))));
        SyncBook old = Read<SyncBook>(book), now = Snap(new Card(work, b));
        if (name != null) { now.Name = name; now = Snap(new Card(work, now)); }
        var (bases, sending) = (new Dictionary<string, string>(State.Base), new Dictionary<string, string>(State.Sending));
        Send(work, now, old, old.Hash);
        (State.Base, State.Sending) = (bases, sending);
        SaveState();
        now.Computer = "OTHER-PC";
        WriteWhole(book, JsonSerializer.SerializeToUtf8Bytes(now, Readable));
    }
}
