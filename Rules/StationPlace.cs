using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>One of the game's own stations, as far as it is known now.</summary>
/// <param name="Name">Its fast-travel name: it never changes, so it is also what the station is known by.</param>
/// <param name="Middle">The point its gates stand round; without gates the middle of its safe zone.</param>
/// <param name="Zone">How far its safe zone reaches from there.</param>
/// <param name="GatesTo">The stations its gates lead to, whether they stand at this moment or not.</param>
/// <param name="Down">It has gates, and all of them have been collapsed: they build themselves again.</param>
public sealed record StationPlace(string Name, Vector3D Middle, double Zone, IReadOnlyList<string> GatesTo, bool Down)
{
    public string Id => PlaceBook.Station + Name;
}
