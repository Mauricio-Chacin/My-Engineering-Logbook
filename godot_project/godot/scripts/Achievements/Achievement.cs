using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// One finished logbook on the achievements board: its project title (written
/// on the polaroid) and the stats shown on the "Logbook Stats" card.
/// Saved as achievement.json in the logbook's own folder, next to:
///   story.json    the story sheet (a one-page notebook, editable until Pin It!)
///   story.png     the story sheet, drawn once at Pin It! (it never changes again)
///   polaroid.png  the photo, cropped / zoomed / turned as the user fitted it
/// </summary>
public class Achievement
{
    public string Title { get; set; } = "";
    public DateTime PinnedOn { get; set; } = DateTime.Now;
    public int Entries { get; set; }
    public int Pages { get; set; }
    public int Streak { get; set; }
    public int Problems { get; set; }

    // not saved: filled in when loaded
    [System.Text.Json.Serialization.JsonIgnore] public ShelfBook Book;
    [System.Text.Json.Serialization.JsonIgnore] public Texture2D Story, Photo;

    public static string FileOf(string id) => Path.Combine(Library.FolderOf(id), "achievement.json");
    public static string StoryJson(string id) => Path.Combine(Library.FolderOf(id), "story.json");
    public static string StoryPng(string id) => Path.Combine(Library.FolderOf(id), "story.png");
    public static string PolaroidPng(string id) => Path.Combine(Library.FolderOf(id), "polaroid.png");

    public void Save(string id) =>
        File.WriteAllText(FileOf(id), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));

    public static Achievement Load(ShelfBook b)
    {
        Achievement a = null;
        try
        {
            if (File.Exists(FileOf(b.Id)))
                a = JsonSerializer.Deserialize<Achievement>(File.ReadAllText(FileOf(b.Id)));
        }
        catch (Exception e) { GD.PrintErr($"achievement.json of {b.Id} unreadable: {e.Message}"); }
        a ??= new Achievement { Title = b.Name, PinnedOn = b.PinnedOn ?? DateTime.Now };
        a.Book = b;
        a.Story = LoadTexture(StoryPng(b.Id));
        a.Photo = LoadTexture(PolaroidPng(b.Id));
        return a;
    }

    /// <summary>The story as text, for the speaker: the title, then each question that has an answer.</summary>
    public List<string> Words()
    {
        var words = new List<string> { Title + "." };
        string question = null;
        foreach (Entry e in NotebookStore.LoadFrom(StoryJson(Book.Id))?.Entries ?? new())
            foreach (Paragraph p in e.Paragraphs)
            {
                string text = p.PlainText.Trim();
                if (text == "") continue;
                if (Array.IndexOf(PinFlow.Headings, text) >= 0) { question = text; continue; }
                if (question != null) words.Add(question);
                question = null;
                words.Add(text);
            }
        if (words.Count == 1) words.Add("No story was written.");
        return words;
    }

    /// <summary>Loads a picture from disk with mipmaps (it is drawn small on the board).</summary>
    public static Texture2D LoadTexture(string path)
    {
        if (!File.Exists(path)) return null;
        Image img = Image.LoadFromFile(path);
        if (img == null) return null;
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>The pinned logbooks of one year, oldest pin first.</summary>
    public static List<Achievement> OfYear(int year)
    {
        var list = new List<Achievement>();
        foreach (ShelfBook b in Library.Instance.Books)
            if (b.PinnedOn is { } d && d.Year == year) list.Add(Load(b));
        list.Sort((a, b) => a.PinnedOn.CompareTo(b.PinnedOn));
        return list;
    }

    /// <summary>The first year with a pin (or this year when there is none).</summary>
    public static int FirstYear()
    {
        int y = DateTime.Now.Year;
        foreach (ShelfBook b in Library.Instance.Books)
            if (b.PinnedOn is { } d && d.Year < y) y = d.Year;
        return y;
    }

    // ------------------------------------------------------------ stats

    /// <summary>Counts the stats of a logbook from its pages (at Pin It! time).</summary>
    public static Achievement FromLogbook(ShelfBook b, string title)
    {
        var a = new Achievement { Title = title.Trim(), PinnedOn = DateTime.Now, Book = b };
        Notebook nb = NotebookStore.LoadFrom(Path.Combine(Library.FolderOf(b.Id), "notebook.json")) ?? new Notebook();
        var days = new SortedSet<DateTime>();
        int lastPage = Notebook.FirstEntryPage - 1;
        var problem = new Regex(@"\bproblem", RegexOptions.IgnoreCase);
        foreach (Entry e in nb.Entries)
        {
            if (IsEmpty(e)) continue;                      // the blank entry waiting after the last one
            a.Entries++;
            lastPage = Math.Max(lastPage, e.LastPage);
            days.Add(e.Created.Date);
            foreach (Paragraph p in e.Paragraphs)
                a.Problems += problem.Matches(p.PlainText).Count;
        }
        a.Pages = Math.Max(0, lastPage - Notebook.FirstEntryPage + 1);
        a.Streak = LongestStreak(days);
        return a;
    }

    public static bool IsEmpty(Entry e)
    {
        if (e.Items.Count > 0) return false;
        foreach (Paragraph p in e.Paragraphs) if (p.Length > 0) return false;
        return true;
    }

    /// <summary>Most days in a row with at least one entry.</summary>
    public static int LongestStreak(IEnumerable<DateTime> sortedDays)
    {
        int best = 0, run = 0;
        DateTime? prev = null;
        foreach (DateTime d in sortedDays)
        {
            run = prev != null && (d - prev.Value).TotalDays <= 1.01 ? run + 1 : 1;
            best = Math.Max(best, run);
            prev = d;
        }
        return best;
    }
}
