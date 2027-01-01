using System;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>The file window of the computer, for a file or a folder.</summary>
public static class FilePicker
{
    public static void Open(Node owner, string title, FileDialog.FileModeEnum mode, Action<string> onPicked, params string[] filters)
    {
        var dlg = new FileDialog
        {
            FileMode = mode,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = title,
            Filters = filters,
        };
        dlg.FileSelected += path => { onPicked(path); dlg.QueueFree(); };
        dlg.DirSelected += path => { onPicked(path); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        owner.AddChild(dlg);
        dlg.PopupCentered(new Vector2I(900, 600));
    }
}
