namespace WormholeDrive.Rules;

/// <summary>What players read about places: on the left of a drive's panel, and on screen.</summary>
public static class PlaceTexts
{
    /// <summary>What a drive's next jump goes to, for its panel.</summary>
    /// <param name="metres">How near to it one comes out.</param>
    /// <param name="above">It lies in a planet's pull: one comes out so many metres above it. 0: it doesn't.</param>
    public static string Goal(string name, NextJump next, double metres, double above, WormholeConfig rules)
    {
        string whole = RoughKm.Text(next.Aim == JumpAim.Towards || next.Reach == InReach.TooFar ? RoughKm.Up(next.Whole) : next.Whole);
        if (next.Aim == JumpAim.Towards)
            return $"Goal: {name}, {whole}. This jump: {RoughKm.Text(next.Along)} towards it, then {More(next, rules)}.";
        return next.Reach switch
        {
            InReach.TooFar => $"Goal: {name}, {whole}. Too far for this generator: {Count(NextJump.Jumps(next.Whole, rules), "jump")}.",
            InReach.TooNear => $"Goal: {name}, {whole}. Too near for a jump: fly there.",
            _ => $"Goal: {name}, {whole}. Point anywhere: you come out {(above > 0 ? $"about {Near(above / 1000)} above it, where the gravity ends" : $"about {Near(metres / 1000)} from it")}.",
        };
    }

    /// <summary>For the ship that has arrived where its drive was set to go.</summary>
    /// <param name="away">How far its middle is, in metres.</param>
    /// <param name="zone">How far its safe zone reaches; 0: none.</param>
    public static string Arrived(string name, double away, double zone) =>
        $"{name}: {Near(away / 1000)}.{(zone > 0 && away - zone is > 50 and var ahead ? $" Its safe zone begins {Near(ahead / 1000)} ahead." : "")}";

    /// <summary>For the ship that has come a part of the way.</summary>
    /// <param name="left">Kilometres still to go.</param>
    public static string Closer(string name, double left, WormholeConfig rules) => NextJump.Judge(left, rules) == InReach.TooNear
        ? $"{name}: {RoughKm.Text(left)} left. Fly there."
        : $"{name}: {RoughKm.Text(RoughKm.Up(left))} left. {(NextJump.Jumps(left, rules) is 1 ? "One more jump" : $"{NextJump.Jumps(left, rules):N0} more jumps")}.";

    public static string Discovered(string name, int known, int all) => $"Discovered: {name}. {known} of {Count(all, "station")} known.";

    /// <summary>The one line for who can read a list, but not fly by it.</summary>
    public const string StationDrive = "A station generator opens gates. To fly to a place, pick it in your ship's generator.";
    public const string OneDrive = "Several blocks are selected. Select one generator to pick where it goes.";
    public const string OlderServer = "This server's WormholeDrive is older. It has no list of places yet.";
    /// <summary>Where a drive goes that somebody else has set to a place this player doesn't know.</summary>
    public const string NotListed = "A place that isn't in your list";
    /// <summary>The panel can be opened from further away than the server tells anybody a list.</summary>
    public const string NoAnswer = "Your places show here when you are aboard, or within 50 m of the generator.";

    /// <summary>In place of a list that has nothing in it.</summary>
    public static string Empty(double discoverKm, bool marks) => "Nothing here yet." + ((discoverKm > 0, marks) switch
    {
        (true, true) => $" Fly within {discoverKm:0.#} km of a station with your generator on and an antenna working, or set a point where you are.",
        (true, false) => $" Fly within {discoverKm:0.#} km of a station with your generator on and an antenna working.",
        (false, true) => " Set a point where you are.",
        _ => "",
    });
    public const string InTunnel = "You can't set a point in a tunnel.";
    public const string NoPoints = "This server doesn't let you set points.";
    public const string NoWormholes = "None open that you know of";
    public const string NoGps = "None yet: save a place as GPS in the game";
    public const string OnlyAhead = "This server lets ships fly straight ahead only.";
    public const string NeverLeft = "This ship hasn't been through a wormhole yet.";

    /// <summary>The list's last line: whether this ship finds stations it flies past and notices wormholes that open. Null: on this server none does.</summary>
    /// <param name="hearsKm">How far away it notices them; 0: not at all.</param>
    public static string? Antenna(double discoverKm, bool drive, bool antenna, double hearsKm = 0)
    {
        bool finds = discoverKm > 0, hears = hearsKm > 0;
        if (!finds && !hears)
            return null;
        if (!drive || !antenna)
            return $"{(drive ? "Antenna: none works. Nobody here" : "The generator isn't running: nobody here")} {Both("finds new stations", "notices wormholes", " or ")}.";
        return $"Antenna: working. {(finds ? $"Stations you pass within {discoverKm:0.#} km come into this list" : "")}{(finds && hears ? ", and so do wormholes" : hears ? "Wormholes" : "")}{(hears ? $" that open within {hearsKm:N0} km{(finds ? "" : " come into this list")}" : "")}.";

        string Both(string one, string other, string between) => string.Join(between, new[] { finds ? one : null, hears ? other : null }.OfType<string>());
    }

    /// <summary>A gate that isn't there, or isn't open, or isn't to be found any more: never which of them.</summary>
    public static string NoReply(string name) => Capital($"{name} does not answer. Nothing was used.");
    public static string DiscoveredGate(string name) => $"Discovered: {name}.";
    /// <summary>A drive that others can use would show them the way to a gate that isn't theirs to know.</summary>
    public const string OwnShipsOnly = "Only its owner's faction may find that gate. Pick it in a generator of yours that isn't shared with everyone.";
    internal static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>A gate, on the screen of who has just arrived beside it.</summary>
    public static string GateMark(string to) => $"to {Short(to)}";

    /// <summary>Among stations nobody needs to be told that it is one.</summary>
    public static string Short(string station) => station.EndsWith(" Station", StringComparison.OrdinalIgnoreCase) ? station[..^8] : station;

    public static string TooManyPoints(int most) => $"You have {Count(most, "point")}. Delete one first.";
    public static string PointSet(string name) => $"Point set: {name}.";
    public static string MayNot(string who) => $"{who} may not use this generator any more. Pick a place again.";

    private static string More(NextJump next, WormholeConfig rules) => NextJump.Jumps(next.Whole - next.Along, rules) is 1 ? "one more" : $"{NextJump.Jumps(next.Whole - next.Along, rules):N0} more";
    /// <summary>Short distances to the tenth of a kilometre, where whole ones say too little.</summary>
    internal static string Near(double kilometres) => kilometres < 9.95 ? $"{kilometres:0.#} km" : RoughKm.Text(kilometres);
    internal static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number:N0} {thing}s";
}
