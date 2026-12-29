using Keen.Game2.Simulation.GameSystems.Factions;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Permissions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Server;

/// <summary>Whose a drive is and who may use it, by the game's own rules. Where it can't be told, the answer is the careful one.</summary>
internal sealed class DriveAccess(Session session)
{
    private static readonly StringId FullUse = StringId.Get("Unrestricted");
    /// <summary>What the game calls a block its owner has opened to all (PermissionsConfig.def).</summary>
    private const string Everyone = "Everyone";
    /// <summary>What SE2 Online calls a whole ship or station that its owner has shared with everyone (its WorldSocial).</summary>
    private const string EveryoneOnline = "Y51.Everyone";
    private bool _failed;

    /// <summary>Whether a player may use it: it is theirs, their faction's, or shared with everyone.</summary>
    public bool MayUse(WormholeDriveComponent drive, IdentityId player) => Ask(drive, () =>
        drive.Entity.TryGet<BlockPermissionsComponent>() == null ? Friendly(drive, player)
            : session.TryGet<PermissionsSessionComponent>()?.CanUseBlockAction(drive.Entity, drive.Grid.Entity, player, FullUse) == true);

    /// <summary>Whether it is this player's own, or their faction's.</summary>
    public bool Theirs(WormholeDriveComponent drive, IdentityId player) => Ask(drive, () => Friendly(drive, player));

    /// <summary>Whether its owner has shared it with everyone, strangers too. One without an owner, or an NPC's, counts as its users' own. Where
    /// it can't be told it is taken for shared: then nobody inside is dropped out by somebody who may not.</summary>
    public bool OpenToAll(WormholeDriveComponent drive) => Ask(drive, () => drive.Grid.Entity.TryGet<OwnershipComponent>() is { } owned && owned.Owner != default
        && !session.Get<IdentitiesSessionComponent>().IsNPC(owned.Owner) && drive.Entity.TryGet<BlockPermissionsComponent>()?.AccessGroup.String == Everyone, otherwise: true);

    /// <summary>Whether strangers can use it: it is shared with everyone itself, or the whole ship is. Where it can't be told, they can.</summary>
    public bool StrangersMayUse(WormholeDriveComponent drive) => OpenToAll(drive)
        || Ask(drive, () => drive.Grid.Entity.TryGet<GridPermissionsComponent>()?.BuildPermissions.String is Everyone or EveryoneOnline, otherwise: true);

    /// <summary>The player a drive's ship or station belongs to, as they are kept in files (<see cref="Asker.Key"/>); empty: nobody.</summary>
    public string OwnerOf(WormholeDriveComponent drive)
    {
        IdentityId owner = default;
        Ask(drive, () =>
        {
            owner = drive.Grid.Entity.TryGet<OwnershipComponent>()?.Owner ?? default;
            return true;
        });
        return owner == default ? "" : ((long)owner).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Whether two drives have one owner, or owners in one faction.</summary>
    public bool Together(WormholeDriveComponent a, WormholeDriveComponent b) => GateLinks.Allied(session, a.Grid.Entity, b.Grid.Entity);

    private bool Friendly(WormholeDriveComponent drive, IdentityId player) =>
        drive.Grid.Entity.TryGet<OwnershipComponent>() is { } owned && (owned.Owner == player || session.Get<IFactions>().InSameFaction(owned.Owner, player));

    private bool Ask(WormholeDriveComponent drive, Func<bool> question, bool otherwise = false)
    {
        try
        {
            return question();
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"Who may use {drive.Name} couldn't be told: {ex.Message}");
            _failed = true;
            return otherwise;
        }
    }
}
