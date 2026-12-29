using System.Text.Json;
using System.Text.Json.Serialization;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// What is kept of a gate drive on a player's station: where it stands, whose it is, and who may find it. It is kept under a number of
/// its own, not the drive's, so that nobody can put two things together who is told only one of them.
/// </summary>
public sealed class GateMark
{
    /// <summary>Who can find it, as its owner chose: everyone by its station's name, everyone by a code, only the owner's faction.</summary>
    public const string ByName = "name", ByCode = "code", OwnOnly = "faction";

    /// <summary>The drive (its GateId). Empty: it stands here no more.</summary>
    public string Drive { get; set; } = "";
    /// <summary>What its station was last called.</summary>
    public string Name { get; set; } = "";
    /// <summary>What strangers read: "RT-41". It never changes.</summary>
    public string Code { get; set; } = "";
    public string Found { get; set; } = ByCode;
    /// <summary>Where the drive stands.</summary>
    public Spot At { get; set; }
    /// <summary>The middle of its station: that is what one flies to.</summary>
    public Spot Middle { get; set; }
    /// <summary>How far the safe zone round it reaches; 0: none.</summary>
    public double Zone { get; set; }
    /// <summary>The player it belongs to; empty: nobody.</summary>
    public string Owner { get; set; } = "";
    /// <summary>A gate has stood here once: before that there is nothing to find.</summary>
    public bool Stood { get; set; }
    /// <summary>Seconds this world has run without the drive at its place.</summary>
    public double GoneFor { get; set; }
    /// <summary>Seconds this world has run since only its owner's faction may find it.</summary>
    public double ClosedFor { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Whether somebody may choose this.</summary>
    public static bool IsChoice(string? found) => found is ByName or ByCode or OwnOnly;
}

/// <summary>A gate drive on a station, as it stands there at this moment.</summary>
/// <param name="Name">What its station is called.</param>
/// <param name="Stands">Its gate is open.</param>
public readonly record struct GateSeen(string Drive, string Name, string Owner, Vector3D At, Vector3D Middle, double Zone, bool Stands);
