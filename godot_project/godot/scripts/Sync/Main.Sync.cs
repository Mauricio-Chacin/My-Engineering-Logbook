using Godot;
using MyEngineeringLogbook.Sync;

namespace MyEngineeringLogbook;

/// <summary>Main, when the logbooks are synced (see SyncFolder): on arriving at the desk, every
/// few minutes there, with the button of the Settings menu, and when the app closes.</summary>
public partial class Main
{
    private const ulong BetweenSyncs = 20_000;            // milliseconds
    private ulong _nextSync;

    /// <summary>No menu is using a logbook, so one may change.</summary>
    private bool LogbooksFree => _spot == Spot.Desk && _state is State.Facing or State.InSettings;

    private void AddSync()
    {
        _settings.SyncAsked += () => SyncNow(true);
        var often = new Timer { WaitTime = 180, Autostart = true };
        often.Timeout += () => SyncNow(false);
        AddChild(often);
    }

    private async void SyncNow(bool asked)
    {
        if (!SyncFolder.On || SyncFolder.Working || !LogbooksFree) return;
        if (!asked && (!SyncFolder.State.Auto || Time.GetTicksMsec() < _nextSync)) return;
        _nextSync = Time.GetTicksMsec() + BetweenSyncs;
        SaveAll();
        if (!await SyncFolder.RunAsync(() => LogbooksFree)) return;
        LoadCurrentLogbook();
        _board.Refresh();
    }
}
