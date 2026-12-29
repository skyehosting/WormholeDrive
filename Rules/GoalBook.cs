using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where each drive goes next: a place that somebody picked in its panel, by the number of that pick, or straight ahead. The goal
/// belongs to the drive, so a hotbar needs not say who pressed it. It is used up when the drive's own ship arrives there through the
/// wormhole that was opened for that very pick, and by nothing else.
/// </summary>
public sealed class GoalBook(PlacesFile file)
{
    private const double GoneFor = 86_400; // seconds after which a drive nobody has seen is forgotten

    public DriveGoal? Of(string drive) => file.Drives.GetValueOrDefault(drive);

    /// <summary>What is picked for a drive; null: straight ahead.</summary>
    public DriveGoal? Picked(string drive) => Of(drive) is { Goal: not null } goal ? goal : null;

    /// <param name="from">Whoever shares it with whoever picks it; null: it is in their own list.</param>
    public DriveGoal Pick(string drive, string place, string name, string by, bool towards, string? from = null)
    {
        DriveGoal goal = Make(drive);
        (goal.Goal, goal.Name, goal.By, goal.Towards, goal.Pick) = (place, PlaceBook.Clean(name), by, towards, file.NextPick++);
        (goal.At, goal.From) = (place == PlaceBook.Back ? goal.Back : null, from);
        return goal;
    }

    /// <summary>So far the round of somebody's favourites has got at this drive.</summary>
    public void Reached(string drive, string favourite) => Make(drive).Round = favourite;

    /// <summary>Back to straight ahead. False: it was already.</summary>
    public bool Ahead(string drive)
    {
        if (Picked(drive) is not { } goal)
            return false;
        (goal.Goal, goal.Name, goal.By, goal.Towards, goal.At, goal.From) = (null, "", "", false, null, null);
        return true;
    }

    /// <summary>The drive's ship came out at the end of the wormhole that was opened for a pick.</summary>
    /// <param name="leg">It ended on the way there: the goal stays.</param>
    public void Arrived(string drive, long pick, bool leg)
    {
        if (!leg && Picked(drive)?.Pick == pick)
            Ahead(drive);
    }

    /// <summary>The drive's ship went into a tunnel here.</summary>
    public void Left(string drive, Vector3D at) => Make(drive).Back = at;

    /// <summary>So many seconds have gone by: drives nobody has seen for a day are gone.</summary>
    public void Pass(double seconds, IReadOnlySet<string> seen)
    {
        foreach ((string drive, DriveGoal goal) in file.Drives.ToList())
        {
            goal.Gone = seen.Contains(drive) ? 0 : goal.Gone + seconds;
            if (goal.Gone > GoneFor)
                file.Drives.Remove(drive);
        }
    }

    private DriveGoal Make(string drive) => Of(drive) ?? (file.Drives[drive] = new DriveGoal());
}
