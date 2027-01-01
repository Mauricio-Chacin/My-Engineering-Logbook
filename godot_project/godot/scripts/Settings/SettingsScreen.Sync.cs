using System;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Sync;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>SettingsScreen, the Sync tab: the folder that carries the logbooks to your other computers.</summary>
public partial class SettingsScreen
{
    /// <summary>"Sync now" (Main saves everything first).</summary>
    public event Action SyncAsked;

    /// <summary>For the developer drives.</summary>
    public void AskSync() => SyncAsked?.Invoke();
    public bool LoggedIn => _layer.Visible && _logged;

    private void ListenToSync() => SyncFolder.Changed += () => RenderIf(Page.Sync);

    private void UseFolder(string folder)
    {
        SyncFolder.Use(folder);
        Say(folder == "" ? "calm" : "synced");
        if (folder != "") SyncAsked?.Invoke();
        Render();
    }

    private void SyncList()
    {
        void Pick() => FilePicker.Open(this, "The folder that your computers share", FileDialog.FileModeEnum.OpenDir, UseFolder);
        bool on = SyncFolder.On;
        Row("Shared folder", on ? SyncFolder.State.Folder : "A folder that OneDrive, Google Drive or Dropbox keeps the same on your computers. Pick the same one on each.",
            Push(on ? "Change" : "Choose", Pick, !on, "Choose the shared folder"));
        if (!on)
        {
            foreach (var (name, folder) in SyncFolder.Found().DistinctBy(f => f.Name))
                Row($"{name} is on this computer", folder, Push("Use it", () => UseFolder(folder), false, $"Use {name}"), true);
            return;
        }
        string last = SyncFolder.State.Last is { } t ? $" Last time: {(t.Date == DateTime.Today ? "today" : t.ToString("MMM d"))} at {t:h:mm tt}." : "";
        Row("Sync now", (SyncFolder.Text == "" ? "Sends what is new here and gets what is new there." : SyncFolder.Text) + last,
            Push(SyncFolder.Working ? "Working…" : "Sync", () => SyncAsked?.Invoke(), true, "Sync now"));
        Row("Sync on its own", "At the desk, and when you close the app.", Switch(SyncFolder.State.Auto, v => { SyncFolder.SetAuto(v); Render(); }, "Sync on its own"));
        if (SyncFolder.Gone > 0)
            Row(SyncFolder.Gone == 1 ? "1 deleted logbook is still in the folder" : $"{SyncFolder.Gone} deleted logbooks are still in the folder", "Deleting one here never deletes it there.",
                Push("Bring back", () => { SyncFolder.BringBack(); SyncAsked?.Invoke(); }, false, "Bring the deleted logbooks back to this shelf"));
        Row("Stop syncing", "Nothing is deleted, here or there.", Push("Stop", () => UseFolder(""), false, "Stop syncing"));
        if (_narrow) foreach (var (name, what) in SyncFolder.Rows) Row(name, what, null, true);
    }

    private void SyncSide(VBoxContainer side)
    {
        if (SyncFolder.Rows.Count > 0)
        {
            Add(side, Heading("Your logbooks"));
            foreach (var (name, what) in SyncFolder.Rows)
            {
                var one = Add(side, new VBoxContainer());
                one.AddThemeConstantOverride("separation", 0);
                Add(one, Text(name, T(22), Ink, Bold, true));
                Add(one, Text(what, T(19), Teal, null, true));
            }
        }
        Add(side, Heading("How it works"));
        foreach (string line in new[]
        {
            "Your computers share one folder, and your cloud app carries it. There is no other server and nothing to pay.",
            "Write on one computer at a time. If two change the same logbook, both versions are kept.",
            "Your GitHub key and these settings stay on this computer.",
        }) Add(side, Text(line, T(20), Ink, null, true));
    }
}
