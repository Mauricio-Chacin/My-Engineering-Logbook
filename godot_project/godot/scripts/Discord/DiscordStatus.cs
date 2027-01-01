using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Settings;

namespace MyEngineeringLogbook.Discord;

/// <summary>
/// Your friends see on Discord that you use the app, and what you are doing in it
/// (Discord calls it Rich Presence). The app writes short messages to the Discord
/// app of this computer, through a local pipe: no server, no sign-in, no key.
/// Off until it is turned on in the Settings menu. Only the lines of
/// <see cref="Lines"/> are sent: never what you write.
///
/// A message is: kind (int), length (int), JSON. First HELLO with our id, then
/// SET_ACTIVITY each time something changes. When the pipe closes, Discord takes
/// the status away by itself.
/// https://docs.discord.com/developers/topics/rpc
/// </summary>
public partial class DiscordStatus : Node
{
    /// <summary>The application made in discord.com/developers. Everybody can know it, it is not a key.</summary>
    private const string AppId = "1588614131676619035";
    private const int Hello = 0, Message = 1, Closed = 2, Ping = 3, Pong = 4;

    // the developer drives make these shorter, and use a pretend Discord
    public static string PipeName = "discord-ipc-";
    public static double IdleAfter = 300;                // seconds without touching anything
    public static int Between = 4500;                    // milliseconds: Discord takes 5 changes every 20 seconds

    /// <summary>What you are doing now, and the logbook (null = none). Set by Main.</summary>
    public Func<(string Doing, string Book)> Now = () => ("", null);
    /// <summary>How it goes, for the Settings menu.</summary>
    public string Text { get; private set; } = "";
    public event Action Changed;

    private static DiscordPrefs P => Prefs.Now.Discord;
    private readonly long _start = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private double _untouched;
    private CancellationTokenSource _stop;               // null = not running
    private volatile string _wanted = "", _how = "";     // the message to send; how it went (written in the background)

    /// <summary>The two lines that friends see under the name of the app.</summary>
    public (string First, string Second) Lines()
    {
        var (doing, book) = _untouched > IdleAfter ? ("Just wasting time", null) : Now();
        return (doing, P.ShowName ? book : null);
    }

    public override void _Ready()
    {
        var often = new Godot.Timer { WaitTime = 1, Autostart = true };
        often.Timeout += Look;
        AddChild(often);
        Prefs.Changed += Turn;
        Turn();
    }

    public override void _ExitTree()
    {
        Prefs.Changed -= Turn;
        _stop?.Cancel();
    }

    public override void _Input(InputEvent ev) => _untouched = 0;

    private void Turn()
    {
        SetProcessInput(P.On);
        if (P.On == (_stop != null)) { Look(); return; }
        if (P.On)
        {
            _untouched = 0;
            _how = "Looking for Discord…";
            _stop = new CancellationTokenSource();
            Look();
            CancellationToken stop = _stop.Token;
            Task.Run(() => Talk(stop));
        }
        else
        {
            _stop.Cancel();
            _stop = null;
            _how = "";
            Look();
        }
    }

    /// <summary>Every second: writes the message of now (nothing is sent if it did not change).</summary>
    private void Look()
    {
        _untouched += 1;
        if (P.On)
        {
            var (first, second) = Lines();
            var activity = new Dictionary<string, object> { ["type"] = 0, ["details"] = first, ["timestamps"] = new { start = _start } };
            if (second != null) activity["state"] = second.Length > 120 ? second[..119] + "…" : second;
            _wanted = JsonSerializer.Serialize(new { cmd = "SET_ACTIVITY", args = new { pid = System.Environment.ProcessId, activity }, nonce = "status" });
        }
        if (Text == _how) return;
        Text = _how;
        Changed?.Invoke();
    }

    // ------------------------------------------------------------ in the background

    private async Task Talk(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using Stream pipe = await Connect(stop);
                if (pipe == null) Say("Discord is not open on this computer. It connects by itself when you open it.");
                else
                {
                    await Send(pipe, Hello, JsonSerializer.Serialize(new { v = 1, client_id = AppId }), stop);
                    await Answer(pipe, stop);
                    string sent = "";
                    long last = 0;
                    while (true)
                    {
                        string wanted = _wanted;
                        // once a minute also without changes: that is how we notice that Discord was closed
                        if (wanted != sent || System.Environment.TickCount64 - last > 60_000)
                        {
                            await Send(pipe, Message, wanted, stop);
                            await Answer(pipe, stop);
                            (sent, last) = (wanted, System.Environment.TickCount64);
                            Say("Connected. Your friends can see it.");
                        }
                        await Task.Delay(Between, stop);
                    }
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (DiscordSaysNo e) { Say($"Discord said no: {e.Message}"); }
            catch (Exception) { Say("Discord was closed. It connects by itself when you open it again."); }
            try { await Task.Delay(Between * 3, stop); } catch (OperationCanceledException) { return; }
        }

        void Say(string how) { if (!stop.IsCancellationRequested) _how = how; }
    }

    private class DiscordSaysNo(string why) : Exception(why);

    /// <summary>Discord listens on number 0, or on another one if it is open several times. null = not open.</summary>
    private static async Task<Stream> Connect(CancellationToken stop)
    {
        for (int i = 0; i < 10; i++)
            if (OperatingSystem.IsWindows())
            {
                var pipe = new NamedPipeClientStream(".", PipeName + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                try { await pipe.ConnectAsync(50, stop); return pipe; }
                catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { await pipe.DisposeAsync(); }
            }
            else
                foreach (string dir in SocketDirs())
                {
                    string path = Path.Combine(dir, PipeName + i);
                    if (!File.Exists(path)) continue;
                    var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                    try { await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), stop); return new NetworkStream(socket, true); }
                    catch (SocketException) { socket.Dispose(); }
                }
        return null;
    }

    /// <summary>Linux: where Discord keeps its socket (also the Flatpak and Snap ones).</summary>
    private static IEnumerable<string> SocketDirs()
    {
        foreach (string name in new[] { "XDG_RUNTIME_DIR", "TMPDIR", "TMP", "TEMP", "" })
        {
            string dir = name == "" ? "/tmp" : System.Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(dir)) continue;
            yield return dir;
            yield return Path.Combine(dir, "app/com.discordapp.Discord");
            yield return Path.Combine(dir, "snap.discord");
        }
    }

    private static async Task Send(Stream pipe, int kind, string json, CancellationToken stop)
    {
        byte[] text = Encoding.UTF8.GetBytes(json), all = new byte[8 + text.Length];
        BitConverter.TryWriteBytes(all.AsSpan(0), kind);
        BitConverter.TryWriteBytes(all.AsSpan(4), text.Length);
        text.CopyTo(all, 8);
        await pipe.WriteAsync(all, stop);
        await pipe.FlushAsync(stop);
    }

    /// <summary>Waits for the answer to what was sent (10 seconds at most).</summary>
    private static async Task Answer(Stream pipe, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(10_000);
        byte[] head = new byte[8];
        while (true)
        {
            await pipe.ReadExactlyAsync(head, limit.Token);
            int kind = BitConverter.ToInt32(head, 0), length = BitConverter.ToInt32(head, 4);
            if (length is < 0 or > 1_000_000) throw new InvalidDataException();
            byte[] body = new byte[length];
            await pipe.ReadExactlyAsync(body, limit.Token);
            string json = Encoding.UTF8.GetString(body);
            if (kind == Ping) { await Send(pipe, Pong, json, limit.Token); continue; }
            using JsonDocument answer = JsonDocument.Parse(json);
            JsonElement root = answer.RootElement;
            if (kind == Closed) throw new DiscordSaysNo(WhyOf(root));
            if (root.TryGetProperty("evt", out JsonElement evt) && evt.ValueKind == JsonValueKind.String && evt.GetString() == "ERROR")
                throw new DiscordSaysNo(root.TryGetProperty("data", out JsonElement data) ? WhyOf(data) : "?");
            return;
        }
    }

    private static string WhyOf(JsonElement e) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out JsonElement m) ? m.ToString() : "?";
}
