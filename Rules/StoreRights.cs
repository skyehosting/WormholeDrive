namespace WormholeDrive.Rules;

/// <summary>
/// Out of whose batteries, tanks and containers a drive may help itself, on a ship that is made of several: docked ones, and what rotors,
/// pistons and hinges carry. A stranger's ship that is docked keeps what it has.
/// </summary>
public static class StoreRights
{
    /// <param name="drives">Whose the drive's ship is.</param>
    /// <param name="stores">Whose the part with the stores is.</param>
    /// <param name="nobody">How an owner that isn't there is written: what belongs to nobody is lost to nobody.</param>
    /// <param name="together">Whether two owners are in one faction.</param>
    public static bool MayTake<T>(T drives, T stores, T nobody, Func<T, T, bool> together) where T : IEquatable<T> =>
        stores.Equals(nobody) || stores.Equals(drives) || !drives.Equals(nobody) && together(drives, stores);
}
