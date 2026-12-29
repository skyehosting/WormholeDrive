using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The gates on players' stations: each with its code, and with what its owner chose about who can find it. A mark belongs to a place
/// and not to the block: a drive that settles somewhere else gets a new one there, so that nobody who knew the old place is led to the new.
/// </summary>
public sealed class GateBook
{
    private const double SamePlace = 100; // metres a drive may be put aside without being somewhere else
    private const double SameBase = 1000; // metres within which a new gate is as hidden as the one its owner has there, or had
    private const double KeptFor = 86_400, NeverStood = 600; // seconds a mark is kept whose drive is gone
    private readonly PlacesFile _file;
    private readonly Random _chance;
    private readonly Func<string, string, bool> _together;
    private readonly Dictionary<string, string> _byDrive = new();

    /// <param name="together">Whether two players are one and the same, or in one faction.</param>
    public GateBook(PlacesFile file, Random chance, Func<string, string, bool> together)
    {
        (_file, _chance, _together) = (file, chance, together);
        HashSet<string> codes = new();
        foreach ((string key, GateMark mark) in file.Gates)
        {
            if (mark.Drive.Length > 0 && !_byDrive.TryAdd(mark.Drive, PlaceBook.Gate + key))
                mark.Drive = "";
            if (mark.Code.Length == 0 || !codes.Add(mark.Code))
                codes.Add(mark.Code = SignatureCodes.New(chance, codes)); // (only in a file somebody had their hands in)
        }
    }

    /// <summary>Codes that something else goes by at this moment: no gate gets one of them.</summary>
    public Func<IEnumerable<string>> OtherCodes { get; set; } = () => [];
    public IEnumerable<string> Codes => _file.Gates.Values.Select(g => g.Code);

    public IEnumerable<(string Id, GateMark Mark)> All => _file.Gates.Select(g => (PlaceBook.Gate + g.Key, g.Value));
    public GateMark? Of(string id) => id.StartsWith(PlaceBook.Gate, StringComparison.Ordinal) ? _file.Gates.GetValueOrDefault(id[PlaceBook.Gate.Length..]) : null;
    /// <summary>The place a drive stands at; null: none that is known.</summary>
    public string? IdOf(string drive) => _byDrive.GetValueOrDefault(drive);

    /// <summary>A gate drive stands on a station. Its place's id.</summary>
    public string See(GateSeen seen)
    {
        string? id = IdOf(seen.Drive);
        GateMark? mark = id == null ? null : Of(id);
        // Whoever has got it from somebody else hasn't chosen to be found by name.
        if (mark is { Found: GateMark.ByName } && !_together(mark.Owner, seen.Owner))
            mark.Found = GateMark.ByCode;
        if (mark is { Stood: true } && ((Vector3D)mark.At - seen.At).Length() > SamePlace)
        {
            mark.Drive = "";
            (id, mark) = Add(seen.Drive, mark.Found);
        }
        if (mark == null)
            (id, mark) = Add(seen.Drive, HiddenHere(seen) ? GateMark.OwnOnly : GateMark.ByCode);
        (mark.Name, mark.Owner, mark.At, mark.Middle, mark.Zone, mark.GoneFor) = (PlaceBook.Clean(seen.Name), seen.Owner, seen.At, seen.Middle, seen.Zone, 0);
        mark.Stood |= seen.Stands;
        return id!;
    }

    /// <summary>Its owner says who can find it. False: no such gate, or no such choice.</summary>
    public bool Choose(string id, string? found)
    {
        if (Of(id) is not { } mark || !GateMark.IsChoice(found))
            return false;
        (mark.Found, mark.ClosedFor) = (found!, found == mark.Found ? mark.ClosedFor : 0);
        return true;
    }

    /// <summary>So many seconds have gone by. Marks whose drive has been gone for a day go.</summary>
    /// <param name="there">The places where a drive stands now.</param>
    /// <returns>The ids of those that went.</returns>
    public List<string> Pass(double seconds, IReadOnlySet<string> there)
    {
        var gone = new List<string>();
        foreach ((string id, GateMark mark) in All.ToList())
        {
            mark.GoneFor = there.Contains(id) ? 0 : mark.GoneFor + seconds;
            mark.ClosedFor = mark.Found == GateMark.OwnOnly ? mark.ClosedFor + seconds : 0;
            if (mark.GoneFor <= (mark.Stood ? KeptFor : NeverStood))
                continue;
            _file.Gates.Remove(id[PlaceBook.Gate.Length..]);
            if (IdOf(mark.Drive) == id)
                _byDrive.Remove(mark.Drive);
            gone.Add(id);
        }
        return gone;
    }

    /// <summary>Whether it has been its owner's faction's alone for so long that everybody else forgets it.</summary>
    public static bool Closed(GateMark mark) => mark.Found == GateMark.OwnOnly && mark.ClosedFor > KeptFor;

    /// <summary>Whether its owner has a gate here that only their faction may find: another one, or one built again, doesn't give the base away.</summary>
    private bool HiddenHere(GateSeen seen) => _file.Gates.Values.Any(g => g.Found == GateMark.OwnOnly && g.Owner.Length > 0 && ((Vector3D)g.At - seen.At).Length() <= SameBase && _together(g.Owner, seen.Owner));

    private (string Id, GateMark Mark) Add(string drive, string found)
    {
        string key;
        do
            key = Guid.NewGuid().ToString("N")[..12];
        while (_file.Gates.ContainsKey(key));
        var mark = new GateMark { Drive = drive, Found = found, Code = SignatureCodes.New(_chance, Codes.Concat(OtherCodes()).ToHashSet()) };
        _file.Gates[key] = mark;
        _byDrive[drive] = PlaceBook.Gate + key;
        return (PlaceBook.Gate + key, mark);
    }
}
