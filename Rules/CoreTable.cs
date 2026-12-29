namespace WormholeDrive.Rules;

/// <summary>The balls of the station machines and the ways of the lightning on them. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>
public static class CoreTable
{
    public static readonly IReadOnlyDictionary<DriveSize, DriveCore> Cores = new Dictionary<DriveSize, DriveCore>
    {
        [DriveSize.StationCage] = new(new(0.125f, 0.245f, 0.005f), 0.84,
        [
            (new(-1.042f, -0.355f, -1.042f), new(-0.459f, -0.055f, -0.519f)),
            (new(-1.042f, 0.845f, -1.042f), new(-0.459f, 0.545f, -0.519f)),
            (new(-1.042f, -0.355f, 1.292f), new(-0.408f, -0.029f, 0.593f)),
            (new(-1.042f, 0.845f, 1.292f), new(-0.408f, 0.519f, 0.593f)),
            (new(1.292f, -0.355f, 1.292f), new(0.658f, -0.029f, 0.593f)),
            (new(1.292f, 0.845f, 1.292f), new(0.658f, 0.519f, 0.593f)),
            (new(1.292f, -0.355f, -1.042f), new(0.709f, -0.055f, -0.519f)),
            (new(1.292f, 0.845f, -1.042f), new(0.709f, 0.545f, -0.519f)),
        ]),
        [DriveSize.StationVessel] = new(new(0.125f, 0.095f, 0.025f), 1.18,
        [
            (new(-0.778f, 1.200f, -0.878f), new(-0.616f, 1.001f, -0.716f)),
            (new(-0.778f, 1.200f, -0.878f), new(-0.616f, 1.001f, -0.716f)),
            (new(-0.780f, 3.315f, -0.780f), new(-1.374f, 1.895f, -1.474f)),
            (new(-0.778f, 1.200f, 0.928f), new(-0.616f, 1.001f, 0.766f)),
            (new(-0.778f, 1.200f, 0.928f), new(-0.616f, 1.001f, 0.766f)),
            (new(-0.780f, 3.315f, 1.030f), new(-1.374f, 1.895f, 1.524f)),
            (new(1.028f, 1.200f, 0.928f), new(0.866f, 1.001f, 0.766f)),
            (new(1.028f, 1.200f, 0.928f), new(0.866f, 1.001f, 0.766f)),
            (new(1.030f, 3.315f, 1.030f), new(1.624f, 1.895f, 1.524f)),
            (new(1.028f, 1.200f, -0.878f), new(0.866f, 1.001f, -0.716f)),
            (new(1.028f, 1.200f, -0.878f), new(0.866f, 1.001f, -0.716f)),
            (new(1.030f, 3.315f, -0.780f), new(1.624f, 1.895f, -1.474f)),
        ]),
    };
}
