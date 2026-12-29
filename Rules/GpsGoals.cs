using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>One of a player's own GPS entries, as it was read.</summary>
public readonly record struct GpsEntry(string Name, Vector3D At);

/// <summary>
/// A player's own GPS entries as places to fly to: only read, only for whoever they belong to, and never kept in a file of ours (but for
/// the name of one that is picked). They have no lasting number, so each goes by what it says: one that is moved, renamed or deleted is
/// another place, and a drive set to it doesn't follow.
/// </summary>
/// <param name="read">Reads a player's entries, by the id they are kept under.</param>
public sealed class GpsGoals(Func<string, IReadOnlyList<GpsEntry>> read, Func<WormholeConfig> config, Func<double> now)
{
    /// <summary>How their ids begin.</summary>
    public const string Gps = "gps:";
    private const double Fresh = 1, Furthest = 1e10; // seconds a reading is good for; metres from the middle of the world
    private const int Most = 1000;

    private readonly Dictionary<string, (double At, Dictionary<string, GpsEntry> Entries)> _read = new();

    /// <summary>A player's entries by their ids. The same one twice is one.</summary>
    public IReadOnlyDictionary<string, GpsEntry> Of(string player)
    {
        if (!config().OwnGpsAsGoals)
            return new Dictionary<string, GpsEntry>();
        if (_read.TryGetValue(player, out var last) && now() - last.At is >= 0 and < Fresh)
            return last.Entries;
        foreach (string old in _read.Where(r => now() - r.Value.At is < 0 or >= Fresh).Select(r => r.Key).ToList())
            _read.Remove(old);
        var entries = new Dictionary<string, GpsEntry>();
        foreach (GpsEntry entry in read(player).Take(Most).Select(e => e with { Name = e.Name is not { } name ? "" : name.Length > LongestRead ? name[..LongestRead] : name }))
            if (entry.At.Length() < Furthest && TransitLanes.LaneAt(entry.At) < 0)
                entries.TryAdd(Id(entry), entry with { Name = PlaceBook.Clean(entry.Name) is { Length: > 0 } name ? name : "GPS" });
        _read[player] = (now(), entries);
        return entries;
    }

    private const int LongestRead = 200;

    public static bool Is(string id) => id.StartsWith(Gps, StringComparison.Ordinal);

    private static string Id(GpsEntry entry)
    {
        byte[] says = new byte[24 + Encoding.UTF8.GetByteCount(entry.Name)];
        BinaryPrimitives.WriteDoubleLittleEndian(says, entry.At.X);
        BinaryPrimitives.WriteDoubleLittleEndian(says.AsSpan(8), entry.At.Y);
        BinaryPrimitives.WriteDoubleLittleEndian(says.AsSpan(16), entry.At.Z);
        Encoding.UTF8.GetBytes(entry.Name, says.AsSpan(24));
        return Gps + Convert.ToHexString(SHA256.HashData(says), 0, 8);
    }
}
