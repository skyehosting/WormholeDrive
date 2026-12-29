using System.Text.Json;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>effects.json: how wormholes look and sound on this PC. Read again when it changes.</summary>
internal sealed class EffectsFile
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, PropertyNameCaseInsensitive = true };
    private readonly string _path = Path.Combine(PluginPaths.Data, "effects.json");
    private DateTime _seen;
    private double _checkedAt = double.NegativeInfinity;

    public EffectSettings Current { get; private set; } = new();

    /// <summary>True when the settings changed, so what is drawn must be made again.</summary>
    private void Complain(string problem)
    {
        Problem = problem;
        Log.Write("PROBLEM: " + problem);
    }

    /// <summary>What is wrong with the file, until the player has been told.</summary>
    public string? Problem { get; set; }

    /// <summary>
    /// Changed from within the game (the drive panel's Visuals): in force at once and written into the file, every other value in it
    /// staying as it was typed, and whatever the mod doesn't know staying too. If the file can't be written, it counts until the game ends.
    /// </summary>
    /// (Called from the panel, on the game's interface thread: in force at once, written by <see cref="WriteChanges"/> on the game's own
    /// thread once a slider has stood still for half a second, so a drag writes the file once, not at every step.)
    public void Change(Action<EffectSettings> change)
    {
        lock (_gate)
        {
            _pending.Add(change);
            _changedAt = Environment.TickCount64;
            EffectSettings now = Current.Copy();
            change(now);
            Current = now.Sane();
        }
    }

    private readonly object _gate = new();
    private readonly List<Action<EffectSettings>> _pending = new();
    private long _changedAt;

    /// <summary>Writes what was changed in the game into the file, once it has been still for half a second. Once a frame.</summary>
    public void WriteChanges()
    {
        List<Action<EffectSettings>> changes;
        lock (_gate)
        {
            if (_pending.Count == 0 || Environment.TickCount64 - _changedAt < 500)
                return;
            changes = _pending.ToList();
            _pending.Clear();
        }
        try
        {
            string text = File.Exists(_path) ? File.ReadAllText(_path) : new EffectSettings().ToJson(Format);
            EffectSettings typed = LenientJson.Read<EffectSettings>(text, Format, out IReadOnlyList<string> wrong);
            if (wrong.Count > 0) // (writing now would put a default over the value they mistyped)
            {
                Log.Write($"effects.json: {string.Join("; ", wrong)}. Until that is mended, what is changed in the game counts only until it ends.");
                return;
            }
            if (EffectSettings.OwnWebIn(text))
                typed.WebFromServer = false;
            foreach (Action<EffectSettings> change in changes)
                change(typed);
            SafeFile.Write(_path, SettingsText.Keep(text, typed.ToJson(Format), SettingsText.Names(new EffectSettings(), Format)));
            lock (_gate)
                _seen = File.GetLastWriteTimeUtc(_path); // (our own writing isn't read again)
        }
        catch (Exception ex)
        {
            Log.Write($"effects.json couldn't be written ({ex.Message}): the change counts until the game ends.");
        }
    }

    public bool Refresh(double now)
    {
        if (now - _checkedAt < 3)
            return false;
        bool first = double.IsNegativeInfinity(_checkedAt); // nothing has been made with them yet
        _checkedAt = now;
        try
        {
            if (!File.Exists(_path))
            {
                Directory.CreateDirectory(PluginPaths.Data);
                File.WriteAllText(_path, new EffectSettings().ToJson(Format));
            }
            DateTime stamp = File.GetLastWriteTimeUtc(_path);
            lock (_gate)
                if (stamp == _seen || _pending.Count > 0)
                    return false; // (unchanged, or changed in the game and not yet written: then the game's change counts)
            string text = File.ReadAllText(_path);
            _seen = stamp; // (a broken one isn't read again until it is saved again)
            EffectSettings read = LenientJson.Read<EffectSettings>(text, Format, out IReadOnlyList<string> wrong);
            bool ownWeb = EffectSettings.OwnWebIn(text);
            if (ownWeb)
                read.WebFromServer = false; // (a web of their own from before WebFromServer stays theirs, whatever else is wrong in the file)
            if (wrong.Count > 0)
                Complain($"effects.json: {string.Join("; ", wrong)}. Everything else in it counts.");
            else if (NewSettings.MissingFrom(text, SettingNotes.Effects) || first && NewSettings.OldNotesIn(text, read.ToJson(Format)))
            {
                // From before there was as much to set: the new settings are written in beside what the player has chosen (as typed,
                // and with whatever the mod doesn't know kept). If the file can't be written, what is in it counts all the same.
                try
                {
                    SafeFile.KeepOld(_path, text); // (their own comments are only in there: the mod writes its own)
                    SafeFile.Write(_path, SettingsText.Keep(text, read.ToJson(Format), SettingsText.Names(new EffectSettings(), Format)));
                    _seen = File.GetLastWriteTimeUtc(_path);
                }
                catch (Exception ex)
                {
                    Log.Write($"effects.json is from an older version, but the new settings couldn't be written into it ({ex.Message}). What is in it counts all the same.");
                }
            }
            lock (_gate)
                Current = read.Sane();
            return !first;
        }
        catch (JsonException ex)
        {
            Complain($"effects.json can't be read, {LenientJson.Where(ex)} The settings from before stay in force until it is mended and saved.");
            return false;
        }
        catch (Exception ex)
        {
            Log.Write($"effects.json not read, keeping the settings in use: {ex.Message}");
            return false;
        }
    }
}
