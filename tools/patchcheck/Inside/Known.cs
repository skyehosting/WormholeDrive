/// <summary>
/// What is kept of a version of the game that was looked at: of each of its methods we use, a fingerprint of the inside and how many
/// instructions that had. None of the game's code is in it.
/// </summary>
internal sealed class Known
{
    private const string Reading = "# read by: 1"; // another number once the same code gives another fingerprint than before
    private readonly SortedDictionary<string, (string Fingerprint, int Steps, string From)> _methods = new(StringComparer.Ordinal);

    public Known(Version game) => Game = game;

    public Version Game { get; }
    public int Count => _methods.Count;

    /// <param name="method">In full, with what it takes and gives back.</param>
    /// <param name="from">The program file it is in.</param>
    public void Add(string method, Inside inside, string from) => _methods[method] = (inside.Fingerprint(), inside.Steps.Count, from);

    /// <summary>What a method was. One that takes something else now is known by its name, if no other goes by that; null where it isn't in here.</summary>
    /// <param name="all">All that we use now.</param>
    public (string Fingerprint, int Steps)? Of(string method, IReadOnlySet<string> all)
    {
        return Was(method, all) is { } was ? (_methods[was].Fingerprint, _methods[was].Steps) : null;
    }

    /// <summary>Those in here that none of what we use now was: renamed or gone in the game, or no longer used by us.</summary>
    /// <param name="all">All that we use now.</param>
    public IReadOnlyList<string> Gone(IReadOnlySet<string> all) => [.. _methods.Keys.Except(all.Select(m => Was(m, all)))];

    /// <summary>What a method went by in here; null where that can't be told.</summary>
    private string Was(string method, IReadOnlySet<string> all)
    {
        string[] was = _methods.ContainsKey(method) ? [method] : [.. _methods.Keys.Where(m => m.Split('(')[0] == method.Split('(')[0] && !all.Contains(m))];
        return was.Length == 1 ? was[0] : null;
    }

    /// <summary>The version last looked at: this one, else the newest before it, else the first after it; null where none was.</summary>
    public static Known Latest(string folder, Version game)
    {
        List<Version> all = [.. (Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt") : []).Select(f => Version.TryParse(Path.GetFileNameWithoutExtension(f), out Version v) ? v : null).Where(v => v != null).Order()];
        return (all.LastOrDefault(v => v <= game) ?? all.FirstOrDefault()) is { } last ? Read(folder, last) : null;
    }

    private static Known Read(string folder, Version game)
    {
        var known = new Known(game);
        string[] lines = File.ReadAllLines(PathOf(folder, game));
        if (!lines.Contains(Reading))
            throw new InvalidDataException($"{PathOf(folder, game)} was written by another version of this check, or isn't whole: --write writes it anew.");
        for (int i = 0; i < lines.Length; i++)
            // (Where branches were joined, marks may be left in it, or a method twice.)
            if (lines[i].Length > 0 && lines[i][0] != '#'
                && !(lines[i].Split(' ', 4, StringSplitOptions.RemoveEmptyEntries) is [var fingerprint, var steps, var from, var method] && int.TryParse(steps, out int count) && known._methods.TryAdd(method, (fingerprint, count, from))))
                throw new InvalidDataException($"{PathOf(folder, game)} is damaged in line {i + 1} (\"{lines[i]}\"): --write writes it anew.");
        return known;
    }

    /// <returns>Where it is.</returns>
    public string Write(string folder)
    {
        Directory.CreateDirectory(folder);
        int width = _methods.Values.Max(m => m.From.Length);
        File.WriteAllText(PathOf(folder, Game), string.Join('\n', [
            $"# The methods of the game, version {Game}, that this plugin hooks or counts on: a fingerprint of the inside, how many instructions",
            "# that is, the program file, the method. None of the game's code. Written by tools\\patchcheck with --write once we have looked at",
            "# what changed in them (docs/DEVELOPING.md, \"After a game update\").",
            Reading,
            .. _methods.Select(m => $"{m.Value.Fingerprint} {m.Value.Steps,5} {m.Value.From.PadRight(width)} {m.Key}"), ""]));
        return PathOf(folder, Game);
    }

    private static string PathOf(string folder, Version game) => Path.Combine(folder, game + ".txt");
}
