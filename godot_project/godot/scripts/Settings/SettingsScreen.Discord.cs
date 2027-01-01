using Godot;
using MyEngineeringLogbook.Discord;
using static MyEngineeringLogbook.Settings.SettingsLook;

namespace MyEngineeringLogbook.Settings;

/// <summary>SettingsScreen, the Discord tab: what your friends see.</summary>
public partial class SettingsScreen
{
    private DiscordStatus _discord;

    public void ListenTo(DiscordStatus discord)
    {
        _discord = discord;
        discord.Changed += () => RenderIf(Page.Discord);
    }

    /// <summary>Something changed in the background: draws the page again if it is the open one.</summary>
    private void RenderIf(Page page)
    {
        if (IsOpen && LoggedIn && Tab == page && _ask == Ask.Nothing && _drop == null) Render();
    }

    private static DiscordPrefs D => Prefs.Now.Discord;

    private void DiscordList()
    {
        Row("Show it on Discord", D.On ? _discord.Text : "Your friends see that you use the app, and what you are doing in it.",
            Switch(D.On, v => Change(() => D.On = v, v ? "friends" : "calm"), "Show it on Discord"));
        Row("Show the name of the logbook", "Its name and tag, while you write or customize.",
            Switch(D.ShowName, v => Change(() => D.ShowName = v), "Show the name of the logbook"));
        if (!_narrow) return;
        var margin = Add(_items, new MarginContainer());
        foreach (string side in new[] { "left", "right", "top" }) margin.AddThemeConstantOverride("margin_" + side, 12);
        DiscordCard(Add(margin, new VBoxContainer()));
    }

    private void DiscordSide(VBoxContainer side) => DiscordCard(side);

    /// <summary>An example of the card that friends see.</summary>
    private void DiscordCard(VBoxContainer side)
    {
        side.AddThemeConstantOverride("separation", 12);
        Add(side, Heading("What friends see"));
        var card = Add(side, new PanelContainer());
        card.AddThemeStyleboxOverride("panel", Box(Ink, 3, 12, null, 18, 14));
        if (!D.On) card.Modulate = new Color(1, 1, 1, 0.55f);
        var row = Add(card, new HBoxContainer());
        row.AddThemeConstantOverride("separation", 16);
        Add(row, new TextureRect
        {
            Texture = Icon("gear"), Modulate = Gold, CustomMinimumSize = new Vector2(72, 72), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var words = Add(row, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        words.AddThemeConstantOverride("separation", 0);
        Add(words, Text("My Engineering Logbook", T(22), Cream, Bold, true));
        Add(words, Text("Logging an entry", T(20), Cream, null, true));
        if (D.ShowName && Shelf.Library.Instance.Current is { } b) Add(words, Text($"{b.Name} · Tag No. {b.Tag:000}", T(20), Cream, null, true));
        Add(words, Text("00:42:10", T(19), Gold));
        Add(side, Text(D.On ? "What you write is never sent." : "It is off: nothing is sent.", T(20), Ink, null, true));
    }
}
