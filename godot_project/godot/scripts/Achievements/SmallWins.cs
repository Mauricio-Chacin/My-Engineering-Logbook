using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>A small achievement on the way to finish a logbook: one short note on the board.</summary>
public class SmallWin
{
    public const int MostLetters = 48;
    public string Text { get; set; } = "";
    public DateTime When { get; set; } = DateTime.Now;
}

/// <summary>The small achievements of a logbook, saved as small_wins.json in its own folder.</summary>
public static class SmallWins
{
    private static string FileOf(string id) => Path.Combine(Library.FolderOf(id), "small_wins.json");

    public static List<SmallWin> Of(string id)
    {
        try { if (File.Exists(FileOf(id))) return JsonSerializer.Deserialize<List<SmallWin>>(File.ReadAllText(FileOf(id))) ?? new(); }
        catch (Exception e) { GD.PrintErr($"small_wins.json of {id} unreadable: {e.Message}"); }
        return new();
    }

    private static void Save(string id, List<SmallWin> wins) => File.WriteAllText(FileOf(id), JsonSerializer.Serialize(wins, new JsonSerializerOptions { WriteIndented = true }));

    /// <summary>Logbooks that are not on the board yet: they can get small achievements.</summary>
    public static List<ShelfBook> OpenBooks => Library.Instance.Books.FindAll(b => !b.Pinned);

    public static void Add(string id, string text)
    {
        List<SmallWin> wins = Of(id);
        wins.Add(new SmallWin { Text = text });
        Save(id, wins);
    }

    /// <summary>Changes a note: another text, another logbook, or null = take it off.</summary>
    public static void Change(string id, SmallWin win, string text, string toId)
    {
        List<SmallWin> wins = Of(id);
        int i = wins.FindIndex(w => w.When == win.When && w.Text == win.Text);
        if (i < 0) return;
        SmallWin w = wins[i];
        if (text == null || toId != id) wins.RemoveAt(i);
        if (text != null)
        {
            w.Text = text;
            if (toId != id) Save(toId, Of(toId).Append(w).OrderBy(x => x.When).ToList());
        }
        Save(id, wins);
    }
}
