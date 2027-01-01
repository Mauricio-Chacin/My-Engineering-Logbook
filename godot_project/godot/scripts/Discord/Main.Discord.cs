using MyEngineeringLogbook.Discord;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook;

/// <summary>Main, what the friends on Discord see (see DiscordStatus).</summary>
public partial class Main
{
    private void AddDiscord()
    {
        var discord = new DiscordStatus { Name = "Discord", Now = DoingNow };
        AddChild(discord);
        _settings.ListenTo(discord);
    }

    private (string Doing, string Book) DoingNow()
    {
        ShelfBook b = Library.Instance.Current;
        string book = b == null ? null : $"{b.Name} · Tag No. {b.Tag:000}";
        return _state switch
        {
            State.InLog => (_logbook.ReadOnly ? "Reading a finished logbook" : "Logging an entry", book),
            State.InCustom => ("Customizing a logbook", book),
            State.InPinFlow => ("Finishing a project", null),
            State.InShelf or State.InBoard => ("Looking at old projects", null),
            _ => ("Just wasting time", null),
        };
    }
}
