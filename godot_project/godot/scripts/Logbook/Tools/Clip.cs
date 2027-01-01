using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Logbook.Tools;

/// <summary>A place where you write (the logbook, the story of a finished one), for pasting.</summary>
public interface IWritingDesk
{
    /// <summary>The page on screen where new things go.</summary>
    int InsertPage { get; }
    void InsertPicture(string path);
}

/// <summary>
/// Copy and paste. Text goes through the clipboard of the computer, so it works
/// with other programs; pasted back here it keeps its looks. Pictures from other
/// programs can be pasted too. A picture, drawing or sticker copied here is kept
/// by the app (also for another logbook), with a short text in the clipboard that
/// says it is the newest thing copied.
/// </summary>
public static class Clip
{
    private static string _text;                     // what we put in the clipboard of the computer
    private static List<Paragraph> _paragraphs;      // the same text with its looks, or...
    private static string _item, _picture;           // ...an item as JSON, and the file of a picture

    /// <summary>Copies the picked item or the selected text; false if there is none.</summary>
    public static bool Copy(LogbookSession s)
    {
        if (s.Items.Selected is { } item)
        {
            _item = JsonSerializer.Serialize(item);
            _picture = item is ImageItem img ? Path.Combine(NotebookStore.ImagesDir, img.File) : null;
            _paragraphs = null;
            _text = "(from My Engineering Logbook)";
        }
        else if (s.Text.HasSelection)
        {
            _paragraphs = s.Text.CopySelection();
            _item = null;
            _text = string.Join("\n", _paragraphs.Select(p => p.PlainText));
        }
        else return false;
        DisplayServer.ClipboardSet(_text);
        return true;
    }

    public static void Paste(LogbookSession s, IWritingDesk desk)
    {
        string text = Clean(DisplayServer.ClipboardGet());
        bool ours = _text != null && text == Clean(_text);
        s.Checkpoint();                              // undo takes away the paste, not what was typed before it
        if (ours && _item != null) PasteItem(s, desk);
        else if (text.Length > 0)
        {
            s.Items.Select(null);
            s.Items.Current = Tool.Text;
            if (ours) s.Text.Paste(_paragraphs); else s.Text.Insert(text);
        }
        else if (DisplayServer.ClipboardHasImage() && DisplayServer.ClipboardGetImage() is { } img && !img.IsEmpty())
        {
            string file = ProjectSettings.GlobalizePath("user://pasted.png");
            img.SavePng(file);
            desk.InsertPicture(file);                // makes its own copy
            File.Delete(file);
        }
        s.Checkpoint();
    }

    private static void PasteItem(LogbookSession s, IWritingDesk desk)
    {
        var item = JsonSerializer.Deserialize<Item>(_item);
        if (item is ImageItem img && Path.GetDirectoryName(_picture) != NotebookStore.ImagesDir)
        {
            if (!File.Exists(_picture)) return;      // copied from a logbook that is gone
            img.File = NotebookStore.ImportImage(_picture);
        }
        if (item.Page == desk.InsertPage) item.Offset(new Vector2(24, 24));       // beside the first one
        item.Page = desk.InsertPage;
        item.FitInto(Pages.PageGeometry.Size);
        s.Items.Add(item);
        _item = JsonSerializer.Serialize(item);      // the next paste goes beside this one
    }

    /// <summary>Only what a page can hold: line ends are \n, no control characters except tabs.</summary>
    private static string Clean(string text)
        => new(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00A0', ' ').Where(c => c >= ' ' || c is '\n' or '\t').ToArray());
}
