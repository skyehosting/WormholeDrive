namespace WormholeDrive.Rules;

/// <summary>
/// The one way that all ships in a tunnel fly: the same bends and the same landmarks, each ship at its own place along it. So whoever
/// follows makes the turns of those ahead a moment later, by as much as they are behind, and whoever crosses over from one ship to
/// another flies along the walls between the two. It runs on by itself from the moment the first ship goes in: nothing has to be
/// worked out while nobody is in there, and a ship need only be told once where on it its trip begins (<see cref="RideNews.Begins"/>).
/// </summary>
/// <param name="Start">Where the first ship was on it as it went in, in the tunnel's radii: somewhere else each time.</param>
/// <param name="Route">Which way it is (<see cref="TunnelRoute.WhatLies"/>).</param>
/// <param name="Since">When that was.</param>
/// <param name="Radius">The entrance's radius: what a metre between two ships is on it.</param>
public readonly record struct SharedWay(double Start, int Route, double Since, double Radius)
{
    /// <summary>It begins between these, and earlier if need be: what is left of it is for the trip, and for whoever follows so many seconds later.</summary>
    private const double Least = 50, Most = 2_050, Followers = 300;

    /// <summary>A new one, for the first in a tunnel, on a trip of so many seconds.</summary>
    public static SharedWay Dug(Random chance, double now, double radius, double seconds)
    {
        double most = Math.Clamp(TunnelRoute.LongestPath - TunnelRoute.Speed * (seconds + TunnelFlight.Settles + Followers), Least, Most);
        return new(Least + (most - Least) * chance.NextDouble(), chance.Next(16), now, Math.Max(1, radius));
    }

    /// <summary>The way a ship was on when the world was saved.</summary>
    public static SharedWay Again(double begins, int route, double since, double started, double home, double radius) =>
        new(begins - TunnelRoute.Speed * (started - since) - home / Math.Max(1, radius), route, since, Math.Max(1, radius));

    /// <summary>Where on it a ship's trip begins that goes in now, for a place in the line so many metres ahead of the first one's (<see cref="Course.Home"/>; behind: below 0).</summary>
    public double Begins(double now, double home) => Math.Max(0, Start + TunnelRoute.Speed * (now - Since) + home / Radius);

    /// <summary>
    /// Whether a trip of so many seconds would run past its end, though it wouldn't on a new one: there has been somebody in the tunnel for some ten minutes
    /// without a break, and the next one in digs another. (A trip too long for any joins the others all the same: they all fly straight on from there.)
    /// </summary>
    public bool RunsOut(double now, double seconds)
    {
        double needs = TunnelRoute.Speed * (seconds + TunnelFlight.Settles);
        return Begins(now, 0) + needs >= TunnelRoute.LongestPath && Least + needs < TunnelRoute.LongestPath;
    }
}
