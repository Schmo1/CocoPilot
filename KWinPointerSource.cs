using System.Diagnostics;
using Avalonia;
using Tmds.DBus.Protocol;

namespace CocoPilot;

/// <summary>
/// Global mouse position under KDE Plasma (Wayland), where X11/XWayland cannot see it.
/// Loads a tiny KWin script that sends every cursor movement to this process over D-Bus.
/// </summary>
public sealed class KWinPointerSource : IMethodHandler, IDisposable
{
    private const string ObjectPath = "/org/cocopilot/Pointer";
    private const string Interface = "org.cocopilot.Pointer";
    // Fixed name: a script left behind by a crashed run is replaced on the next start.
    private readonly string _pluginName = "cocopilot-pointer";

    private Connection? _connection;
    private Connection? _closing;
    private string? _scriptFile;
    private volatile bool _hasPosition;
    private int _x;
    private int _y;

    public static bool IsKdeWayland =>
        OperatingSystem.IsLinux()
        && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 }
        && (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase);

    public PixelPoint? Position => _hasPosition ? new PixelPoint(Volatile.Read(ref _x), Volatile.Read(ref _y)) : null;

    public async Task StartAsync()
    {
        try
        {
            _connection = new Connection(Address.Session!);
            await _connection.ConnectAsync();
            _connection.AddMethodHandler(this);

            // The script calls back to our unique bus name – no well-known name needed.
            _scriptFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), _pluginName + ".js");
            await File.WriteAllTextAsync(_scriptFile, $$"""
                function send() {
                    var p = workspace.cursorPos;
                    callDBus("{{_connection.UniqueName}}", "{{ObjectPath}}", "{{Interface}}", "Update",
                             Math.round(p.x), Math.round(p.y));
                }
                workspace.cursorPosChanged.connect(send);
                send();
                """);

            await _connection.CallMethodAsync(KWinCall("/Scripting", "org.kde.kwin.Scripting", "unloadScript", _pluginName));
            var id = await _connection.CallMethodAsync(
                KWinCall("/Scripting", "org.kde.kwin.Scripting", "loadScript", _scriptFile, _pluginName),
                static (Message m, object? _) => m.GetBodyReader().ReadInt32(), null);
            if (id < 0) throw new InvalidOperationException($"KWin refused the script ({id}).");

            await _connection.CallMethodAsync(KWinCall($"/Scripting/Script{id}", "org.kde.kwin.Script", "run"));
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"CocoPilot: KWin pointer tracking unavailable: {ex.Message}");
            Dispose();
        }
    }

    /// <summary>Builds a call to KWin whose arguments are all strings.</summary>
    private MessageBuffer KWinCall(string path, string iface, string member, params string[] args)
    {
        // MessageWriter is a struct: keep it in one place, never pass it around by value.
        using var writer = (_connection ?? _closing)!.GetMessageWriter();
        writer.WriteMethodCallHeader("org.kde.KWin", path, iface, member,
            args.Length == 0 ? null : new string('s', args.Length),
            MessageFlags.None);
        foreach (var arg in args) writer.WriteString(arg);
        return writer.CreateMessage();
    }

    // ------------------------------------------------------------------ IMethodHandler

    public string Path => ObjectPath;

    public bool RunMethodHandlerSynchronously(Message message) => true;

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        var request = context.Request;
        if (request.InterfaceAsString == Interface && request.MemberAsString == "Update")
        {
            var reader = request.GetBodyReader();
            switch (request.SignatureAsString)
            {
                case "ii":
                    Store(reader.ReadInt32(), reader.ReadInt32());
                    break;
                case "dd":
                    Store((int)reader.ReadDouble(), (int)reader.ReadDouble());
                    break;
                case "xx":
                    Store((int)reader.ReadInt64(), (int)reader.ReadInt64());
                    break;
            }

            if (!context.NoReplyExpected)
            {
                using var writer = context.CreateReplyWriter(null!);
                context.Reply(writer.CreateMessage());
            }
        }
        else if (!context.NoReplyExpected)
        {
            context.ReplyError("org.freedesktop.DBus.Error.UnknownMethod", "Unknown method");
        }

        return ValueTask.CompletedTask;
    }

    private void Store(int x, int y)
    {
        Volatile.Write(ref _x, x);
        Volatile.Write(ref _y, y);
        _hasPosition = true;
    }

    public void Dispose()
    {
        var connection = _connection;
        _connection = null;
        if (connection is not null)
        {
            _closing = connection;
            try
            {
                // Wait briefly so the message is really sent before the connection closes.
                connection.CallMethodAsync(KWinCall("/Scripting", "org.kde.kwin.Scripting", "unloadScript", _pluginName))
                    .Wait(TimeSpan.FromMilliseconds(500));
            }
            catch
            {
                // best effort
            }
            connection.Dispose();
            _closing = null;
        }

        if (_scriptFile is not null)
        {
            try { File.Delete(_scriptFile); } catch { /* ignore */ }
            _scriptFile = null;
        }
    }
}
