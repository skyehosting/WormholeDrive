namespace WormholeDrive.Rules;

/// <summary>The drives that stand on a station and hold gates. They do the same and cost the same; only their looks differ.</summary>
public static class StationDrives
{
    /// <summary>The first of them, with a model of the game's, has left the build menu for the cage and the vessel. The wall is built in, but not
    /// offered yet: it is in no tile of the menu (tools/content/drives/drive_block.py).</summary>
    public static bool IsStation(this DriveSize size) => size is DriveSize.Station or DriveSize.StationCage or DriveSize.StationVessel or DriveSize.StationWall;
}
