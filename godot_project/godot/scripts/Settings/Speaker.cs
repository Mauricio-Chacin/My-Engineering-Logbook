using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

namespace MyEngineeringLogbook.Settings;

/// <summary>A menu that draws itself can say what is under the mouse (null = nothing).
/// Buttons don't need it: their tooltip or text is read.</summary>
public interface ISays
{
    string SayAt(Vector2 mouse);
}

/// <summary>
/// The speaker of the Accessibility settings: a voice says what is under the
/// mouse, and the same words are written at the bottom of the window. It uses
/// the voice of the computer (Windows, macOS and most Linux systems have one),
/// so nothing is downloaded or sent anywhere.
/// </summary>
public partial class Speaker : Node
{
    private const float Pause = 0.2f;               // the mouse must rest this long, so passing by says nothing

    public static Speaker Now { get; private set; }
    /// <summary>What the room says when the mouse is on no menu (set by Main).</summary>
    public Func<string> Room = () => null;
    /// <summary>A control with this meta says it, instead of its tooltip or text.</summary>
    public static readonly StringName SayMeta = "say";
    /// <summary>The last words said (for the tests).</summary>
    public string Said { get; private set; } = "";
    /// <summary>False = this computer has no voice installed: the words are only written.</summary>
    public static bool HasVoice => Voice() != "" || _asked < 5;

    private static AccessPrefs A => Prefs.Now.Access;
    private Label _caption;
    private string _under;
    private float _rest;
    private bool _silent;                            // the last words were only written

    public override void _Ready()
    {
        Now = this;
        var layer = new CanvasLayer { Layer = 96 };
        AddChild(layer);
        _caption = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
        _caption.AddThemeFontOverride("font", Logbook.UI.PaperStyle.Jost);
        _caption.AddThemeColorOverride("font_color", Logbook.UI.PaperStyle.Ink);
        layer.AddChild(_caption);
        Prefs.Changed += Quiet;
    }

    public override void _ExitTree() => Prefs.Changed -= Quiet;

    private void Quiet()
    {
        if (A.Speaker) return;
        StopReading();
        if (_caption.Visible) DisplayServer.TtsStop();
        _caption.Visible = false;
        _under = null;
    }

    public override void _Process(double delta)
    {
        if (!A.Speaker) return;
        if (Reading) { ReadOn(delta); return; }          // the mouse doesn't interrupt it
        string now = UnderMouse();
        if (now != _under) { _under = now; _rest = 0; if (string.IsNullOrEmpty(now)) _caption.Visible = false; }
        if (string.IsNullOrEmpty(_under)) return;
        if (_rest > Pause)
        {
            if (_silent && Voice() != "") Say(_under);        // the voice just woke up
            return;
        }
        _rest += (float)delta;
        if (_rest > Pause) Say(_under);
    }

    /// <summary>Says something now, instead of what it was saying.</summary>
    public void Say(string text)
    {
        if (!A.Speaker) return;
        Said = text;
        Write(text);
        string voice = Voice();
        _silent = voice == "";
        if (!_silent) DisplayServer.TtsSpeak(text, voice, A.Volume, 1, A.Speed, 0, true);
    }

    // ------------------------------------------------------------ reading a page

    private readonly Queue<string> _toRead = new();
    private Func<bool> _keep;                        // false = that page is not open any more
    private double _saying;                          // seconds since this sentence started

    /// <summary>A page is being read out loud.</summary>
    public bool Reading { get; private set; }

    /// <summary>Reads a longer text, sentence by sentence (each one is also written at the
    /// bottom). It stops at the end, with StopReading, or when "keep" says no.</summary>
    public void Read(IEnumerable<string> texts, Func<bool> keep)
    {
        StopReading();
        if (!A.Speaker) return;
        foreach (string text in texts)
            foreach (string sentence in Regex.Split(text.Trim(), @"(?<=[.!?…])\s+"))
                if (sentence != "") _toRead.Enqueue(sentence);
        if (_toRead.Count == 0) return;
        Reading = true;
        _keep = keep;
        NextSentence();
    }

    public void StopReading()
    {
        if (!Reading) return;
        Reading = false;
        _toRead.Clear();
        DisplayServer.TtsStop();
        _caption.Visible = false;
        _under = UnderMouse();                       // don't say the button that was just clicked
        _rest = Pause * 2;
        _silent = false;
    }

    private void NextSentence()
    {
        _saying = 0;
        Say(_toRead.Dequeue());
    }

    private void ReadOn(double delta)
    {
        if (!_keep()) { StopReading(); return; }
        _saying += delta;
        // the voice needs a moment to start; without a voice, leave time to read the words
        bool busy = _silent ? _saying < 1.2 + Said.Length * 0.06 : _saying < 0.4 || DisplayServer.TtsIsSpeaking();
        if (busy) return;
        if (_toRead.Count > 0) NextSentence(); else StopReading();
    }

    // ------------------------------------------------------------ the voice

    /// <summary>An English voice (the app is in English), or any other.</summary>
    private static string Voice()
    {
        // Linux needs a moment to wake the voice up, so ask a few times. After that only now and
        // then: a computer without voices answers with an error every time.
        ulong wait = _asked == 0 ? 0ul : _asked < 5 ? 500ul : 10000ul;
        if (_voice != "" || Time.GetTicksMsec() - _askedAt < wait) return _voice;
        _asked++;
        _askedAt = Time.GetTicksMsec();
        return _voice = FindVoice();
    }
    private static string _voice = "";
    private static int _asked;
    private static ulong _askedAt;

    private static string FindVoice()
    {
        var all = DisplayServer.TtsGetVoices();
        foreach (string wanted in new[] { "en_us", "en_ca", "en_gb", "en" })
            foreach (var v in all)
                if (v["language"].AsString().ToLowerInvariant().Replace('-', '_').StartsWith(wanted)) return v["id"].AsString();
        return all.Count > 0 ? all[0]["id"].AsString() : "";
    }

    private void Write(string text)
    {
        Vector2 window = _caption.GetViewportRect().Size;
        float u = Letters.Unit(window);
        int size = (int)(Mathf.Max(22, A.TextSize) * u);
        var box = new StyleBoxFlat { BgColor = new Color("F4E27A"), BorderColor = Logbook.UI.PaperStyle.Ink };
        box.SetCornerRadiusAll((int)(8 * u));
        box.SetBorderWidthAll((int)Mathf.Max(1, 2 * u));
        box.ContentMarginLeft = box.ContentMarginRight = 18 * u;
        box.ContentMarginTop = box.ContentMarginBottom = 6 * u;
        _caption.AddThemeStyleboxOverride("normal", box);
        _caption.AddThemeFontSizeOverride("font_size", size);
        float most = window.X * 0.6f, wide = Logbook.UI.PaperStyle.Jost.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + 40 * u;
        _caption.AutowrapMode = wide > most ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        _caption.Text = text;
        _caption.Size = new Vector2(Mathf.Min(wide, most), 0);
        _caption.Size = new Vector2(Mathf.Min(wide, most), _caption.GetMinimumSize().Y);
        _caption.Position = new Vector2((window.X - _caption.Size.X) / 2, window.Y - 66 * u - _caption.Size.Y);
        _caption.Visible = true;
    }

    /// <summary>The words for the thing under the mouse: the menu itself knows, or the
    /// tooltip or text of a button, or the text of a label.</summary>
    private string UnderMouse()
    {
        foreach (Window popup in GetViewport().GetEmbeddedSubwindows())
            if (popup.Visible && popup.GuiGetHoveredControl() is { } inside) return InPopup(inside);
        Control hovered = GetViewport().GuiGetHoveredControl();
        if (hovered == null) return Room();
        for (Control c = hovered; c != null; c = c.GetParent() as Control)
        {
            if (c.HasMeta(SayMeta)) return c.GetMeta(SayMeta).AsString();
            if (c is ISays s) return s.SayAt(c.GetLocalMousePosition()) ?? (c == hovered ? Room() : null);
            if (c.TooltipText != "") return c.TooltipText;
            if (c is Button { Text: var text } && text.Trim() != "") return text.Trim();
            if (c is LineEdit field) return field.Text != "" ? field.Text : field.PlaceholderText;
            if (c is Button or Logbook.UI.Toolbar) return null;       // never the page behind it
        }
        return Room();                               // an empty layer over the room
    }

    /// <summary>In a popup with a color wheel: the name of the color, wherever the mouse is.</summary>
    private static string InPopup(Control hovered)
    {
        if (hovered is Button { Text: var text } && text.Trim() != "") return text.Trim();
        for (Node n = hovered; n != null; n = n.GetParent())
            if (n.HasMeta(SayMeta)) return n.GetMeta(SayMeta).AsString();
        return hovered.TooltipText != "" ? hovered.TooltipText : null;
    }
}
