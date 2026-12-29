using System.Reflection;
using Keen.VRage.Library.Serialization.Migrations;
using Keen.VRage.Library.Utils;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Drive;

/// <summary>
/// Reads the drives that 0.13.0 to 0.13.13 have written, which had two fields of their own for what stands behind the name now
/// (<see cref="SavedName"/>).
/// <para>The game's own way, and on the type itself, so that it holds wherever a drive is read: in worlds, in blueprints, and in what a server
/// of those versions sends its players. (A <see cref="DataMigrationBase"/> like <see cref="BlockSwap"/> is asked for the first two only. And in
/// the type itself the game's generator passes such a method over without a word: it has to be a class of its own.)</para>
/// </summary>
[Migrations(typeof(WormholeDriveObjectBuilder))]
public partial class WormholeDriveMigrations
{
    private static readonly HashSet<string> Known = [.. typeof(WormholeDriveObjectBuilder).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name)];

    /// <summary>One later than what every version of ours writes into its files (VRageBundleVersion in the project file, which has to stay as it is), so that it sees every drive there is.</summary>
    [Migration("1.0.0.1")]
    public static void AsItIsNow(ref dynamic instance)
    {
        if ((object)instance is not GenericObject drive)
            return;
        // (Those versions go by the fields alone, whatever stands behind the name: so the fields are what holds.)
        if (drive.TryGetValue("NoFailsafe", out object? off) | drive.TryGetValue("WormholeScale", out object? scale))
            drive["GateId"] = (SavedName.Read(drive.TryGetValue("GateId", out object? name) ? name as string : null) with { Failsafe = off is not true, WormholeScale = scale is float wide ? wide : 0 }).Write();
        // A field of a version later than this one is left out: the world loads without it.
        foreach (string field in drive.Keys.Where(k => !Known.Contains(k)).ToArray())
            drive.Remove(field);
    }
}
