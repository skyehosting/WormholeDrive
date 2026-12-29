using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

/// <summary>
/// The players' GPS entries are theirs: the plugin neither makes, changes nor removes any. One class may look at them, to offer a player
/// their own as goals (<see cref="Reader"/>). Nothing else in the finished file may so much as name the place where the game keeps them,
/// and all that one may do at all is on a short list: every call it makes, whatever it is made on. (A list of entries can be handed on as
/// something else, whose name says nothing of them, and be emptied by it.)
/// </summary>
static class GpsStore
{
    /// <summary>The only class that may.</summary>
    public const string Reader = "OwnGps";

    // (The two lists of the game, whole words: by name also in a text, where something could be looked up by it.)
    private static readonly Regex Store = new(@"\bGPSMarkers(Server)?Data\b");
    // Whatever has to do with an entry, or a list of them.
    private static readonly Regex Entry = new(@"\bGPSMarker(s(Server)?Data)?\b");
    // Every call there may be: finding the player and what is kept for them, an entry's name, place and kind, going through the list from one
    // to the next, and writing down what was read, or that it couldn't be.
    private static readonly Regex Calls = new(@"^(" + string.Join('|',
        @"[\w.]+::GPSMarkers(Server)?Data\.get_GPSMarkers\(", @"[\w.]+::GPSMarker\.get_(Name|Position|Hidden|Identifier|GPSMarkerType)\(",
        @"[\w.]+::InProcessPerPlayerData(Base)?SessionComponent\.(GetIdentityIds\(\)|GetPerPlayerData<[\w.]+::GPSMarkersServerData>\()",
        @"[\w.]+::((Observable)?List|List\.Enumerator)<[\w.]+::GPSMarker>\.(GetEnumerator|get_Current|MoveNext)\(\)", @"System::IDisposable\.Dispose\(\)",
        @"System::Func<string, System::Nullable<[\w.]+::IdentityId>>\.Invoke\(", @"System::Nullable<[\w.]+::IdentityId>\.(get_HasValue|get_Value|GetValueOrDefault)\(\)", @"[\w.]+::IdentityId\.IsValid\(\)",
        @"[\w.]+::GameEntityExtensions\.TryGet<[\w.]+::InProcessPerPlayerDataSessionComponent>\(", @"System\.Linq::Enumerable\.Contains<[\w.]+::IdentityId>\(",
        @"[\w.]+::Singleton<[\w.]+::DefinitionManager>\.get_Instance\(\)", @"[\w.]+::DefinitionManager\.GetConfiguration<[\w.]+::GPSMarkersConfiguration>\(\)", @"[\w.]+::GPSMarkersConfiguration\.get_PlayerMadeMarkerType\(\)",
        @"System\.Collections\.Generic::List<(string|[\w.]+::GpsEntry)>\.(\.ctor|Add|Clear)\(", @"[\w.]+::GpsEntry\.\.ctor\(string, [\w.]+::Vector3D\)",
        @"System::Object\.\.ctor\(\)", @"System\.Runtime\.CompilerServices::DefaultInterpolatedStringHandler\.", @"SE2Core::Log\.Write\(string\)") + ")");
    // What it may keep for itself, and what it may give back.
    private static readonly Regex Keeps = new(@"::OwnGps\.(<session>P|<player>P|_failed) : ");
    private static readonly Regex Gives = new(@"\.\.ctor\([^)]*\)$|\) : System\.Collections\.Generic\.(IReadOnly)?List<(string|[\w.]+\.GpsEntry)>$");
    // All that is kept for a player, asked for by a name that isn't the store's own.
    private static readonly Regex Else = new(@"\.GetPerPlayerData<(?![\w.]+::PlayerCharacterData>)");

    /// <returns>How many of its types a file names.</returns>
    public static int Named(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        MetadataReader inside = pe.GetMetadataReader();
        return inside.TypeReferences.Select(t => inside.GetString(inside.GetTypeReference(t).Name)).Count(Store.IsMatch);
    }

    /// <summary>All that a file does with the players' GPS entries and may not, in words.</summary>
    public static List<string> Wrongs(string plugin)
    {
        var wrongs = new List<string>();
        using var file = new ProgramFile(plugin);
        using var none = new ProgramFiles(Path.GetTempPath()); // (what the game does inside isn't asked here)
        MetadataReader data = file.Data;
        foreach (TypeDefinitionHandle handle in data.TypeDefinitions)
        {
            TypeDefinition type = data.GetTypeDefinition(handle);
            string name = Names.Full(Names.Of(data, handle));
            bool reader = IsReader(data, handle);
            foreach (FieldDefinitionHandle field in type.GetFields())
                if ((reader ? Entry : Store).IsMatch(Names.Of(data, field)))
                    wrongs.Add($"{name} keeps {Names.Full(Names.Of(data, field))}");
            foreach (MethodDefinitionHandle method in type.GetMethods())
            {
                string called = Names.Full(Names.Of(data, method));
                if ((reader ? Entry : Store).IsMatch(called))
                    wrongs.Add($"{called} hands them on");
                else if (reader && !Gives.IsMatch(called))
                    wrongs.Add($"{called} may hand them on as something else");
                var steps = new List<Step>();
                new MethodCode(none, file, method, (_, _) => { }).AddTo(steps);
                wrongs.AddRange(steps.Where(s => reader ? !Allowed(s) : Store.IsMatch(s.With) || Else.IsMatch(s.With)).Select(s => $"{called}: {Names.Full(s.Text)}"));
            }
        }
        return wrongs;
    }

    /// <summary>In the one class: whether an instruction leaves everything as it is.</summary>
    private static bool Allowed(Step step) => step.Does switch
    {
        "call" or "callvirt" or "newobj" => Calls.IsMatch(step.With),
        "stfld" => Keeps.IsMatch(step.With),
        "calli" or "jmp" or "ldftn" or "ldvirtftn" or "stsfld" or "stobj" or "stind.ref" or "stelem" or "stelem.ref" => false, // (nothing is called or put away unseen)
        "ldloc" or "stloc" or "ldloca" or "constrained." => true, // (it has it in its hand)
        _ => !Entry.IsMatch(step.With),
    };

    /// <summary>The class itself, and what the compiler makes out of it.</summary>
    private static bool IsReader(MetadataReader data, TypeDefinitionHandle handle)
    {
        TypeDefinition type = data.GetTypeDefinition(handle);
        TypeDefinitionHandle outer = type.GetDeclaringType();
        return outer.IsNil ? data.GetString(type.Name) == Reader : IsReader(data, outer);
    }

    /// <param name="game">The game's folder: its own player half does name them, which shows that this check still finds what it looks for.</param>
    public static int Check(string game, string plugin)
    {
        int games = Named(Path.Combine(game, "Game2.Client.dll"));
        List<string> wrongs = Wrongs(plugin);
        Console.WriteLine($"GPS|the players' GPS entries: {wrongs.Count} things done with them beside {Reader} reading them (named {Named(plugin)} times; the game's own half {games})");
        foreach (string wrong in wrongs)
            Console.WriteLine($"FAIL|the players' own GPS entries: {wrong}");
        if (games == 0)
            Console.WriteLine("FAIL|the game keeps GPS entries under another name now: look it up in GpsStore.cs");
        return wrongs.Count + (games == 0 ? 1 : 0);
    }
}
