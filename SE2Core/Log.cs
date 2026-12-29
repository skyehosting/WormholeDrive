// SE2Core - shared prototype core. VENDORED into each plugin's SE2Core\ folder.
// The original lives in the prototype-engineers skill (core\) and changes only with a skill update;
// scripts\update-core.ps1 then refreshes every project. Do not edit either copy.
// THIS COPY DIFFERS, and update-core.ps1 would undo it: the file is made with the first line that is written, not at the start (Open).
using System.Collections.Concurrent;

namespace SE2Core;

/// <summary>
/// Thread-safe file log. Any thread may call <see cref="Write"/>; lines are queued and written by
/// <see cref="Flush"/> (the plugin's pump calls it), so game threads never wait on disk.
/// Output: %APPDATA%\SpaceEngineers2\&lt;Short&gt;\&lt;Short&gt;_&lt;time&gt;_&lt;pid&gt;.log - one file per process
/// (the game starts twice, so the newest file is the real game). It is made with the first lines: a process that is gone before the
/// first flush (the game's launcher, the check of the server's start command) left an empty one behind each time.
/// Never AllocConsole: a console window on the game's D3D12 present path can black-screen it.
/// </summary>
internal static class Log
{
    private static readonly ConcurrentQueue<string> Queue = new();
    private static readonly object WriterLock = new();
    private static StreamWriter? _writer;
    private static bool _closed;

    public static string Short { get; private set; } = "Plugin";
    public static string? Path { get; private set; }

    public static void Init(string shortName)
    {
        Short = shortName;
        try
        {
            string dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", shortName);
            Path = System.IO.Path.Combine(dir, $"{shortName}_{DateTime.Now:yyyyMMdd_HHmmss}_{Environment.ProcessId}.log");
        }
        catch
        {
            Path = null; // logging is best-effort; never take down the game
        }
    }

    /// <summary>Makes the file, once there is something to put in it. If it can't be made, nothing is written this time.</summary>
    private static void Open()
    {
        if (_writer != null || _closed || Path == null || Queue.IsEmpty)
            return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            _writer = new StreamWriter(Path, append: false) { AutoFlush = true };
        }
        catch
        {
            _closed = true;
        }
    }

    /// <summary>Queue a line. Prefixed with [Short] automatically.</summary>
    public static void Write(string message) => Queue.Enqueue($"{DateTime.Now:HH:mm:ss.fff} [{Short}] {message}");

    public static void Flush()
    {
        lock (WriterLock)
        {
            Open();
            while (Queue.TryDequeue(out var line))
            {
                try { _writer?.WriteLine(line); }
                catch { }
            }
        }
    }

    public static void Close()
    {
        Flush();
        lock (WriterLock)
        {
            try { _writer?.Dispose(); } catch { }
            _writer = null;
            _closed = true; // (made anew it would write over what is in it)
        }
    }
}
