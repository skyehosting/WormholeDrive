using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>The ball of a station machine with a small wormhole in it, as its block has it (<see cref="CoreTable"/>).</summary>
/// <param name="Heart">Its middle, in metres.</param>
/// <param name="Ball">Its radius.</param>
/// <param name="Arcs">Where lightning jumps on the machine: from where to where.</param>
public sealed record DriveCore(Vector3 Heart, double Ball, IReadOnlyList<(Vector3 From, Vector3 To)> Arcs);
