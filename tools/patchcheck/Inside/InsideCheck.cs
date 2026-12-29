using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

/// <summary>
/// Whether Keen changed what a method does that we hook or count on: by its name and what it takes it still fits then, and a hook of ours
/// may do something else without a word. Said in plain words for someone to look at; it never stops a release.
/// </summary>
/// <param name="game">The game's program files.</param>
/// <param name="folder">Where the versions we looked at are written down.</param>
/// <param name="used">The methods, each with what of ours uses it.</param>
internal sealed class InsideCheck(string game, string folder, IEnumerable<(MethodBase Method, List<string> By)> used) : IDisposable
{
    private readonly record struct Used(ProgramFile File, MethodDefinitionHandle Method, string Name, Inside Inside, string By)
    {
        public string Space => Name.Split("::")[0];
        public string Title => Names.Short(Name).Split('(')[0];
    }

    private readonly ProgramFiles _game = new(game);

    /// <summary>What has changed inside since the version we last looked at.</summary>
    public void Compare(Action<string> say)
    {
        if (Known.Latest(folder, _game.Version) is not { } known)
        {
            say("No version of the game is written down yet to compare the inside of its methods with: tools\\patchcheck does that with --write.");
            return;
        }
        List<Used> all = Read();
        HashSet<string> names = NamesOf(all);
        List<string> changed = [], unknown = [];
        foreach (Used one in all)
            if (known.Of(Names.Full(one.Name), names) is not var (fingerprint, steps))
                unknown.Add(one.Title);
            else if (fingerprint != one.Inside.Fingerprint())
                changed.Add($"  {one.Title} in {one.Space} ({one.Inside.Steps.Count} instructions, {(steps == one.Inside.Steps.Count ? "as many as before" : $"{steps} before")}): {one.By}");
        IReadOnlyList<string> gone = known.Gone(names);
        if (gone.Count > 0)
            say($"NO LONGER FOUND: {gone.Count} of the {known.Count} game methods written down for {known.Game}: {Listed(gone)}. Renamed or gone in the game, and then what of ours looks for them by name does nothing any more; or we no longer use them.");
        string since = $"since {known.Game}, the version we last looked at{(known.Game == _game.Version ? "" : $" (the game is {_game.Version} now)")}";
        say(changed.Count == 0
            ? $"Nothing changed inside the {(gone.Count > 0 ? "other " : "")}{all.Count - unknown.Count} game methods we hook or count on {since}."
            : $"KEEN CHANGED the inside of {changed.Count} of the {all.Count} game methods we hook or count on {since}. It stops nothing, but look whether what of ours uses them still does what it should:");
        changed.ForEach(say);
        if (unknown.Count > 0)
            say($"Not written down for {known.Game}, so nothing can be said of: {string.Join(", ", unknown)}.");
        if (changed.Count > 0)
            say($"tools\\patchcheck shows what changed with --show \"<Game2 folder of {known.Game}>\", and writes it down as looked at with --write. (docs/DEVELOPING.md, \"After a game update\")");
        else if (unknown.Count > 0 || gone.Count > 0 || known.Game != _game.Version)
            say("tools\\patchcheck writes this version down with --write. (docs/DEVELOPING.md, \"After a game update\")");
    }

    /// <summary>Writes this version down as looked at.</summary>
    public void Write(Action<string> say)
    {
        var known = new Known(_game.Version);
        foreach (Used one in Read())
            known.Add(Names.Full(one.Name), one.Inside, one.File.Name);
        say($"{known.Count} methods of {_game.Version} written down in {known.Write(folder)}");
    }

    /// <summary>What changed since an older version, side by side.</summary>
    /// <param name="older">The program files of that version.</param>
    /// <param name="name">Only methods with this in their name; null for all.</param>
    public void Show(string older, string name, TextWriter to)
    {
        using var before = new ProgramFiles(older);
        var reader = new InsideReader(before);
        string was = $"{before.Version}", now = $"{_game.Version}";
        int changed = 0, same = 0;
        List<Used> all = Read();
        foreach (Used one in all.Where(u => name == null || u.Title.Contains(name, StringComparison.OrdinalIgnoreCase)))
        {
            Inside old = before.Same(one.File, one.Method) is var (file, method) ? reader.Read(file, method) : null;
            if (old?.Fingerprint() == one.Inside.Fingerprint())
            {
                same++;
                continue;
            }
            changed++;
            to.WriteLine($"{Names.Short(one.Name)}\n  in {one.Space}, {one.File.Name}.dll\n  {one.By}");
            if (old == null)
                to.WriteLine($"  {was} has no such method.");
            else
                SideBySide.Of(old, one.Inside).Print(to, was, now);
            to.WriteLine();
        }
        to.WriteLine($"{changed} changed inside between {was} and {now}, {same} the same{(name == null ? "" : $", of those with \"{name}\" in their name")}.");
        // (What the plugin no longer finds isn't among those: only what was written down tells of it.)
        if (Known.Latest(folder, before.Version) is { } known && known.Gone(NamesOf(all)) is { Count: > 0 } gone)
            to.WriteLine($"No longer found, or no longer used by us, of those written down for {known.Game}: {Listed(gone)}.");
    }

    private static HashSet<string> NamesOf(List<Used> all) => [.. all.Select(u => Names.Full(u.Name))];

    private static string Listed(IEnumerable<string> methods) => string.Join(", ", methods.Select(m => m.Split('(')[0]));

    private List<Used> Read()
    {
        var reader = new InsideReader(_game);
        return [.. used.Select(u =>
        {
            ProgramFile file = _game.Open(u.Method.Module.Assembly.GetName().Name!);
            var handle = (MethodDefinitionHandle)MetadataTokens.EntityHandle(u.Method.MetadataToken);
            return new Used(file, handle, new Numbering().Fill(Names.Of(file.Data, handle)), reader.Read(file, handle), string.Join("; ", u.By));
        })];
    }

    public void Dispose() => _game.Dispose();
}
