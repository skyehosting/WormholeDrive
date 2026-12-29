using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Keen.VRage.Library.Serialization.Migrations;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// Has saves that name a block another one has taken the place of (<see cref="BlockSuccessors"/>) read as if the new one had always stood there.
/// <para>It is the game's own way, with nothing patched: for every world, stored ship or blueprint it opens, the game makes one of each class
/// that derives from <see cref="DataMigrationBase"/>, in plugins too, and lets it change what was saved before anything is built of it. Its
/// own block replacements work the same way (EntityMigrations), but only in saves older than the replacement's game version; ours come with
/// the plugin's versions, so this one counts as newer than any save. After loading would be too late: the game has dropped the blocks it
/// doesn't know by then.</para>
/// With an empty list the game puts it aside at once and reads everything as it always did. As it is made for every save, nothing of the game
/// that may be gone one day is named here: that is all in <see cref="SuccessorReader"/>, which nobody touches before the list has an entry.
/// </summary>
public sealed class BlockSwap : DataMigrationBase
{
    private static readonly Version OlderThanAnySave = new(0, 0), NewerThanAnySave = new(int.MaxValue, 0, 0, 0);
    private static readonly Lazy<bool> Works = new(() => BlockSuccessors.All.Count > 0 && Fits());

    private SuccessorReader? _reader;

    public override Version Version => Works.Value ? NewerThanAnySave : OlderThanAnySave;

    public override ImmutableArray<MigrationInfo> GetMigrations(Type type) => (_reader ??= new SuccessorReader(NewerThanAnySave)).For(type);

    /// <summary>In a game that keeps its saves otherwise by now, they are left alone. The log says so as the features are checked (Hooks.cs).</summary>
    private static bool Fits()
    {
        try
        {
            return Missing().Count == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IReadOnlyList<string> Missing() => SuccessorReader.Missing();
}
