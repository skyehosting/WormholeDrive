using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Server;

/// <summary>
/// A drive's own storage for ice: an inventory of the game's own that is a part of its block, as its gas generator has one
/// (tools/content/drives/ice_storage.py). The three oldest drives have none.
/// </summary>
internal sealed class IceStorage(InventoryComponent store, ItemDefinition ice)
{
    public static IceStorage? Of(WormholeDriveComponent drive, ItemDefinition ice) => drive.Entity.TryGet<InventoryComponent>(StoragePart.Tag) is { } store ? new IceStorage(store, ice) : null;

    /// <summary>What is in it. Counted straight: asked as for any other container (<see cref="IceStores.Holds"/>) it has nothing, for no machine may take from it.</summary>
    public double Holds => store.Entity.Gone() ? 0 : (double)store.CountItem(ice);

    public double Most => (double)store.Mass.Max; // (a piece of ice weighs 1 kg)

    /// <summary>Moves ice over from these until it has so much, by the game's own way of doing so: nothing gets lost.</summary>
    public void Fill(IEnumerable<InventoryComponent> from, double upTo)
    {
        foreach (InventoryComponent box in from)
        {
            var room = (FixedPoint)(upTo - Holds);
            if (room <= 0 || store.Mass.Current >= store.Mass.Max)
                return;
            FixedPoint has = IceStores.Holds(box, ice);
            if (has > 0)
                box.TransferByDef(store, ice, null, FixedPoint.Min(room, has), allowPartial: true);
        }
    }

    /// <summary>Puts ice in from nowhere, for testing. How much fitted.</summary>
    public double Put(double wanted) => (double)store.AddItem(new ItemStack(ice, (FixedPoint)Math.Floor(wanted)));

    /// <summary>Takes up to so much out of it. How much it got.</summary>
    public double Take(double wanted) => Holds > 0 ? (double)store.RemoveItemByDef(ice, (FixedPoint)wanted).Amount : 0;

    public void Empty() => store.RemoveItemByDef(ice, null);
}
