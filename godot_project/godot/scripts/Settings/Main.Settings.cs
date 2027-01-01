using Godot;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook;

/// <summary>
/// Main, part 3: the Settings menu and the helpers that put the settings to
/// work (Picture, Comfort, Speaker). See scripts/Settings.
/// </summary>
public partial class Main
{
    private SettingsScreen _settings;
    private Speaker _speaker;

    public SettingsScreen Settings => _settings;
    public Speaker Speaker => _speaker;

    /// <summary>Called at the end of _Ready.</summary>
    private void AddSettings()
    {
        _speaker = new Speaker { Name = "Speaker", Room = SayRoom };
        AddChild(_speaker);
        _settings = new SettingsScreen { Name = "Settings", Speaker = _speaker };
        AddChild(_settings);
        _settings.Setup(_camera, GetNode<Node3D>("Room/Laptop"), DeskPose);
        _settings.Closed += OnArrivedAtDesk;
        AddChild(new Picture { Name = "Picture" });
        AddChild(new Comfort { Name = "Comfort" });
        Prefs.Changed += _hints.QueueRedraw;             // the hints show the keys of now
        void Tooltips() => Logbook.UI.PaperStyle.Tooltips(GetWindow());
        Prefs.Changed += Tooltips;
        GetViewport().SizeChanged += Tooltips;
        Tooltips();
    }

    private void OpenSettings()
    {
        _state = State.InSettings;
        _hints.HideAll();
        foreach (PaperButton b in _buttons) b.Disappear();
        _settings.Open();
    }

    /// <summary>What the speaker says when the mouse is on something of the room.</summary>
    private string SayRoom()
    {
        if (_state == State.WaitingForStart) return "My Engineering Logbook. Press any key to start";
        if (_state == State.InLog) return _logbook.HelpReady ? "Page of your logbook" : null;
        if (_state == State.Facing && _stack.Hovered is { } book) return $"{book.Name}. Click to use it";
        if (_state != State.Facing || PaperButton.Hovered is not { } b) return null;
        return b.Id switch
        {
            "settings" => "Settings menu",
            "log" => b.Enabled ? $"Logging menu: {Library.Instance.Current?.Name}" : "Logging menu: add a logbook in the bookshelf first",
            "custom" => b.Enabled ? "Customize menu" : Library.Instance.Current?.Locked == true ? "Customize menu: this logbook is finished" : "Customize menu: add a logbook in the bookshelf first",
            "bookshelf" => "Bookshelf menu",
            "achievements" => "Achievements board",
            "exit" => "Exit: save and close the app",
            _ => b.Title,
        };
    }
}
