using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// config.json in the plugin's data folder, written with every setting the first time so it is easy to edit, and read again
/// when it changes, so a server can retune while running.
/// </summary>
internal sealed class ConfigFile
{
    private readonly string _path = Path.Combine(PluginPaths.Data, "config.json");
    private DateTime _seen;
    private double _checkedAt = double.NegativeInfinity;
    private bool _first = true;
    // Every look at the disk after the first is done off the game's thread: a server's disk can stall for a second, and
    // the game would stall with it. A change made in the game bumps the generation, so a look started before it is dropped.
    private int _generation;
    private Task<Reading>? _reading;
    private Task<(int Generation, DateTime Stamp)>? _writing;

    private sealed record Reading(int Generation, DateTime Stamp, WormholeConfig? Rules, List<string> Notes, string? Problem = null)
    {
        /// <summary>The rules as the file has them, not held in range, and the file's own text: what a change made in the game is written over.</summary>
        public (WormholeConfig Rules, string Text)? File { get; init; }
    }

    private (WormholeConfig Rules, string Text)? _file;

    /// <summary>What is wrong with the file, in words for whoever runs the server. Told once for each time it is saved.</summary>
    public event Action<string>? Problem;
    /// <summary>That, for as long as it is so.</summary>
    public string? Wrong { get; private set; }

    public WormholeConfig Current { get; private set; } = new();

    /// <summary>The rules the running world uses, for the parts of the plugin that aren't handed them.</summary>
    public static WormholeConfig Live { get; private set; } = new();

    /// <summary>Whether this game runs a world whose rules have been read (single player, or the server itself).</summary>
    public static bool Here { get; private set; }

    /// <summary>The world closed.</summary>
    public static void Gone() => Here = false;

    /// <summary>Changed from within the game: in force at once, and written down (off the game's thread).</summary>
    public void Change(WormholeConfig rules)
    {
        WormholeConfig before = Current;
        Live = Current = rules.Sane();
        int generation = ++_generation;
        if (Wrong != null)
        {
            // (Writing now would put a default over the value the admin mistyped.)
            Log.Write("The change holds only until the world closes: something in config.json has to be mended before it can be written down.");
            return;
        }
        // Only what was switched changes in the file: every other value stays as the admin typed it, also one the mod holds in range,
        // and whatever it doesn't know stays too.
        WormholeConfig written = _file is { } file ? SettingsText.Apply(file.Rules, before, rules, WormholeConfig.FileFormat) : Current;
        string json = written.ToJson(), path = _path;
        if (_file is { } had)
        {
            json = SettingsText.Keep(had.Text, json, SettingsText.Names(new WormholeConfig(), WormholeConfig.FileFormat));
            _file = (written, json);
        }
        _writing = Task.Run(() =>
        {
            SafeFile.Write(path, json);
            return (generation, File.GetLastWriteTimeUtc(path));
        });
    }

    /// <summary>True when the rules have just been read, the first time or again.</summary>
    public bool Refresh(double now)
    {
        if (_first)
        {
            _first = false; // the first read waits: the world shouldn't start on rules it was not given
            return Apply(Read(_path, _generation, default));
        }
        if (_writing is { IsCompleted: true } wrote)
        {
            _writing = null;
            if (wrote.IsCompletedSuccessfully && wrote.Result.Generation == _generation)
                _seen = wrote.Result.Stamp;
            else if (!wrote.IsCompletedSuccessfully)
                Log.Write($"The change holds only until the world closes, it couldn't be written down: {wrote.Exception?.GetBaseException().Message}");
        }
        if (_reading is { IsCompleted: true } read)
        {
            _reading = null;
            if (read.IsCompletedSuccessfully && read.Result.Generation == _generation && _writing == null && Apply(read.Result))
                return true;
        }
        if (now - _checkedAt < 5 || _reading != null || _writing != null)
            return false;
        _checkedAt = now;
        (string path, int generation, DateTime seen) = (_path, _generation, _seen);
        _reading = Task.Run(() => Read(path, generation, seen));
        return false;
    }

    private bool Apply(Reading reading)
    {
        foreach (string note in reading.Notes)
            Log.Write(note);
        _seen = reading.Stamp; // (a broken one too: it isn't read again until it is saved again)
        if (reading.Rules != null || reading.Problem != null)
            Wrong = reading.Problem;
        if (reading.Problem != null)
            Problem?.Invoke(reading.Problem);
        if (reading.Rules == null)
            return false;
        Live = Current = reading.Rules;
        _file = reading.File;
        Here = true;
        return true;
    }

    /// <summary>Looks at the file (any thread): new rules if it changed since <paramref name="seen"/>, else none.</summary>
    private static Reading Read(string path, int generation, DateTime seen)
    {
        var notes = new List<string>();
        DateTime stamp = seen;
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, new WormholeConfig().ToJson());
                notes.Add($"Wrote the default rules to {path}");
            }
            stamp = File.GetLastWriteTimeUtc(path);
            if (stamp == seen)
                return new Reading(generation, seen, null, notes);
            string text = File.ReadAllText(path), carried = MovedSettings.Carry(text, out string moved);
            WormholeConfig asWritten = WormholeConfig.AsWritten(carried, out bool updated, out IReadOnlyList<string> wrong);
            WormholeConfig rules = asWritten.Sane();
            notes.Add($"Rules read from {path}");
            string? problem = wrong.Count == 0 ? null : $"config.json: {string.Join("; ", wrong)}. Everything else in it counts. Mend it and save: it is read again at once.";
            string kept = carried;
            if (moved.Length > 0)
                notes.Add(moved);
            if ((updated || moved.Length > 0) && wrong.Count == 0) // (not while something in it is wrong: that would write over what was meant)
            {
                // Written as the admin typed it (not as held in range), with what the mod doesn't know kept: only the new settings are added.
                string again = SettingsText.Keep(carried, asWritten.ToJson(), SettingsText.Names(new WormholeConfig(), WormholeConfig.FileFormat));
                try
                {
                    string old = SafeFile.KeepOld(path, text); // (their own comments are only in there: the mod writes its own)
                    SafeFile.Write(path, again);
                    (kept, stamp) = (again, File.GetLastWriteTimeUtc(path));
                    notes.Add($"The rules file was from an older version: the new settings were added and every value that was set was kept. What was written in it otherwise (comments of your own) is in {old}.");
                }
                catch (Exception ex)
                {
                    // (Read-only, or locked: the rules in it count all the same, only the new settings aren't written in.)
                    notes.Add($"The rules file is from an older version, but the new settings couldn't be written into it ({ex.Message}). The rules in it count all the same.");
                }
            }
            return new Reading(generation, stamp, rules, notes, problem) { File = (asWritten, kept) };
        }
        catch (System.Text.Json.JsonException ex)
        {
            return new Reading(generation, stamp, null, notes, $"config.json can't be read, {LenientJson.Where(ex)} {(seen == default ? "ALL RULES ARE AT THEIR DEFAULTS" : "The rules from before stay in force")} until it is mended and saved: it is read again at once, no restart needed.");
        }
        catch (Exception ex)
        {
            notes.Add($"Rules not read, keeping the ones in use: {ex.Message}");
            return new Reading(generation, seen, null, notes);
        }
    }
}
