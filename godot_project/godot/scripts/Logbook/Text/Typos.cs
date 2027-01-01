using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Godot;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>
/// Finds English words that look wrong. The words are looked up in the dictionary
/// that Windows has, on a thread of its own and only once each, so writing never
/// waits for it. A word we don't know about yet is simply not marked; when the
/// answer arrives <see cref="Found"/> is raised and the page draws the red line.
/// On other systems there is no dictionary yet: nothing is marked.
/// </summary>
public static class Typos
{
    public static bool Supported => OperatingSystem.IsWindows();
    public static bool On => Supported && Prefs.Now.Access.Typos && !_broken;

    /// <summary>New typos were found, or a word was added to your dictionary.</summary>
    public static event Action Found;

    private const int Most = 3;                      // suggestions
    private static readonly ConcurrentDictionary<string, string[]> Known = new();       // word, suggestions (null = it is right)
    private static readonly BlockingCollection<string> Ask = new();
    private static Thread _thread;
    private static volatile bool _broken;

    // ------------------------------------------------------------ your own words

    private static string MinePath => ProjectSettings.GlobalizePath("user://my_words.txt");
    private static HashSet<string> Mine => _mine ??= new(File.Exists(MinePath) ? File.ReadAllLines(MinePath) : Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> _mine;

    /// <summary>Words of engineers: many are not in the dictionary of Windows, and when
    /// a typo is one letter away from one of them it is the first suggestion.</summary>
    private static readonly HashSet<string> Trade = new(StringComparer.OrdinalIgnoreCase)
    {
        "arduino", "raspberry", "breadboard", "breadboards", "microcontroller", "microcontrollers", "datasheet", "datasheets", "multimeter", "opamp", "opamps",
        "firmware", "netlist", "baud", "pinout", "pinouts", "potentiometer", "servo", "servos", "stepper", "perfboard", "protoboard", "heatsink", "flyback", "pullup",
        "pulldown", "debounce", "debounced", "debouncing", "bootloader", "toolchain", "github", "gerber", "gerbers", "ngspice", "verilog", "testbench", "godot", "python",
        "solder", "soldered", "soldering", "flux", "farad", "millis", "buzzer", "optocoupler", "snubber", "demux", "mux", "framerate", "config", "params", "init", "async",
        "gearbox", "filament", "extruder", "setpoint", "feedforward", "quadrature", "encoder", "encoders", "gyroscope", "accelerometer", "lidar", "loria",
        "motor", "motors", "voltage", "voltages", "current", "resistor", "resistors", "capacitor", "capacitors", "circuit", "sensor", "sensors", "battery", "driver", "measured",
    };

    private static bool OneLetterAway(string a, string b)
    {
        if (a.Length > b.Length) (a, b) = (b, a);
        if (b.Length - a.Length > 1) return false;
        int i = 0, end = 0;
        while (i < a.Length && a[i] == b[i]) i++;
        while (end < a.Length - i && a[^(end + 1)] == b[^(end + 1)]) end++;
        return b.Length - i - end <= 1;
    }

    public static void Add(string word)
    {
        if (!Mine.Add(word)) return;
        File.AppendAllText(MinePath, word + "\n");
        Found?.Invoke();
    }

    // ------------------------------------------------------------ asking

    /// <summary>The typos of a text: where each starts and ends, and what it could be.</summary>
    public static IEnumerable<(int Start, int End, string[] Better)> In(string text)
    {
        if (!On) yield break;
        foreach (var (a, b) in Words(text))
            if (Check(text[a..b]) is { } better) yield return (a, b, better);
    }

    /// <summary>The typo at a place of a paragraph, or null.</summary>
    public static (int Start, int End, string[] Better)? At(Paragraph para, int offset)
    {
        foreach (var t in In(para.PlainText))
            if (offset >= t.Start && offset <= t.End) return t;
        return null;
    }

    private static string[] Check(string word)
    {
        if (Mine.Contains(word) || Trade.Contains(word)) return null;
        if (Known.TryGetValue(word, out string[] better)) return better;
        Known[word] = null;                          // asked: right until we hear otherwise
        if (_thread == null)
        {
            _thread = new Thread(Work) { IsBackground = true, Name = "Typos", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }
        Ask.Add(word);
        return null;
    }

    /// <summary>The words worth a look. Not: short ones, names of parts and files, links,
    /// numbers and anything with capitals inside (ENB, MOSFET, LoRa).</summary>
    public static IEnumerable<(int A, int B)> Words(string text)
    {
        for (int i = 0; i < text.Length;)
        {
            if (char.IsWhiteSpace(text[i])) { i++; continue; }
            int end = i;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
            if (!IsCode(text.AsSpan(i, end - i)))
                for (int a = i; a < end;)
                {
                    if (!char.IsLetter(text[a])) { a++; continue; }
                    int b = a;
                    while (b < end && (char.IsLetter(text[b]) || (text[b] is '\'' or '’' && b + 1 < end && char.IsLetter(text[b + 1])))) b++;
                    if (b - a > 2 && !text[(a + 1)..b].Any(char.IsUpper)) yield return (a, b);
                    a = b;
                }
            i = end;
        }
    }

    private static bool IsCode(ReadOnlySpan<char> s)
    {
        for (int i = 0; i < s.Length; i++)
            if (char.IsDigit(s[i]) || s[i] is '_' or '@' or '/' or '\\' or '=' or '<' or '>' || (s[i] is '.' or ':' && i + 1 < s.Length && char.IsLetter(s[i + 1]))) return true;
        return false;
    }

    // ------------------------------------------------------------ the thread

    private static void Work()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var speller = new WindowsSpeller("en-US");
            bool any = false;
            foreach (string word in Ask.GetConsumingEnumerable())
            {
                string plain = word.Replace('’', '\'');
                if (!speller.IsRight(plain))
                {
                    Known[word] = Trade.Where(t => char.IsLower(plain[0]) && OneLetterAway(plain, t)).Concat(speller.Suggest(plain, Most)).Distinct().Take(Most).ToArray();
                    any = true;
                }
                if (!any || Ask.Count > 0) continue;
                any = false;
                Callable.From(() => Found?.Invoke()).CallDeferred();
            }
        }
        catch (Exception e)
        {
            _broken = true;                          // no English dictionary here: write without it
            GD.Print($"[Typos] off: {e.Message}");
        }
    }
}
