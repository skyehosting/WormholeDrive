namespace WormholeDrive.Rules;

public enum Landmark { Nothing, Bridge, Crossed, Fork }

/// <summary>
/// What a trip flies past inside the tunnel: bridges of bent space from wall to wall, and forks where another tunnel peels
/// away. Only to look at: the ship can't steer in there, so the tunnel itself drifts to take it over, under or into a branch.
/// The trip is cut into stretches with at most one landmark in the middle of each. WormholeField.hlsli (WhatLies) draws the
/// same route from the same seed.
/// </summary>
public static class TunnelRoute
{
    /// <summary>How long a stretch is and how fast the walls go by, in the tunnel's radii (and radii a second).</summary>
    public const double Stretch = 30, Speed = 6;
    /// <summary>Nothing this close to the end: the last of it is past before the exit is near, and never seen standing in the opening.</summary>
    private const double ClearEnd = 20;
    /// <summary>The exit of a short trip comes up faster, so its one bridge may be closer to the end.</summary>
    private const double ClearEndShort = 15, ShortTrip = 11;
    private const int MostStretches = 63;
    /// <summary>How finely how far along is told, in steps a radius (WormholePixel.hlsl reads it the same).</summary>
    public const double PathSteps = 32;
    /// <summary>The furthest along that can be told, in radii: at <see cref="Speed"/>, some 22 minutes.</summary>
    public const double LongestPath = ((1 << 18) - 1) / PathSteps;

    public static Landmark WhatLies(int stretch, int seed)
    {
        if (stretch <= 0)
            return Landmark.Nothing;
        if (stretch == 1)
            return Landmark.Bridge;
        if (stretch == 3)
            return Landmark.Crossed;
        if (stretch % 6 == 2)
            return Landmark.Fork;
        double h = MouthCycle.KnotHash(seed, stretch, 200);
        return h < 0.45 ? Landmark.Bridge : h < 0.80 ? Landmark.Crossed : Landmark.Nothing;
    }

    /// <summary>How many stretches may hold something on a trip this long, from the one it begins in.</summary>
    /// <param name="begins">Where on the tunnel's way it begins, in radii (<see cref="SharedWay"/>).</param>
    public static int Stretches(double seconds, double begins = 0) =>
        (int)Math.Clamp(Math.Floor((begins + seconds * Speed - (seconds < ShortTrip ? ClearEndShort : ClearEnd)) / Stretch + 0.5) - Math.Floor(begins / Stretch), 0, MostStretches);

    /// <summary>The first stretch that may hold something on a trip that begins there: nothing stands in the entrance, or right behind it. (WormholePixel.hlsl, look.first)</summary>
    public static int First(double begins) => (int)Math.Ceiling((begins + 5) / Stretch);

    /// <summary>And the first that may not any more, with so many <see cref="Stretches"/>.</summary>
    public static int End(double begins, int stretches) => stretches <= 0 ? 0 : (int)Math.Floor(begins / Stretch) + stretches;

    /// <summary>
    /// What a tunnel's material tells its shader beside which way it flows (<paramref name="flow"/>, 1 or 3): where on the way the trip begins,
    /// in the steps the way itself is told in. Whole numbers, that the shader takes apart exactly (WormholePixel.hlsl, HighlightFalloffPower).
    /// </summary>
    public static float PackBegins(float flow, double begins) => flow + 4f * (float)Math.Clamp(Math.Round(Whole(begins) * PathSteps), 0, (1 << 18) - 1);

    /// <summary>
    /// For the shader, the tunnel's per-object colour: how far along (bits 0-17, in 1/32 radii) and where the end it shows is
    /// in the tunnel's gas (18-31, in 1/160 radii). In a mouth's plane there is nothing to come, and the first field carries
    /// the age of a ship's ripple over it instead (<see cref="PackRipple"/>).
    /// </summary>
    public static uint Pack(double elapsed, double held, int stretches) =>
        (uint)(ToldPath(elapsed, stretches) * PathSteps) | (uint)Math.Clamp(Math.Round(Math.Abs(Whole(held)) * 160), 0, (1 << 14) - 1) << 18;

    /// <summary>How far along the shader is told the ship is, in radii: a whole number of steps (<see cref="PathSteps"/>), and 0 with nothing along the way.</summary>
    public static double ToldPath(double elapsed, int stretches) =>
        stretches > 0 ? Math.Clamp(Math.Round(Whole(elapsed) * Speed * PathSteps), 0, (1 << 18) - 1) / PathSteps : 0;

    /// <summary>What that leaves out of how far along it really is, in radii: half a step at the most, either way (<see cref="Glide"/>).</summary>
    public static double LeftOut(double elapsed, int stretches) =>
        stretches > 0 ? Math.Clamp(Whole(elapsed) * Speed, 0, LongestPath) - ToldPath(elapsed, stretches) : 0;

    /// <summary>The same at a mouth's plane: no end further off, and the ripple's age in 1/1024 s plus 1 (0 = none).</summary>
    public static uint PackRipple(double? age) =>
        age is { } a && a >= 0 && a < Wake.Seconds ? (uint)Math.Round(a * 1024) + 1 : 0;

    /// <summary>
    /// The same on the way out of an exit, with the ship back in the world: the ripple's age, how far the sky drawn in the opening has
    /// cleared since (bits 18-24, 0 to 1), and how far off that sky begins (bits 25-31, 0 to 1 of the mist's distance): behind those who
    /// flew out ahead and were in sight all along (<see cref="Spares"/>); 0: at the opening. The size then says so with "flies" though
    /// nothing lies along the way.
    /// </summary>
    public static uint PackOut(double? rippleAge, double cleared, double spares = 0) =>
        PackRipple(rippleAge) | (uint)Math.Round(Math.Clamp(Whole(cleared), 0, 1) * 127) << 18 | (uint)Math.Ceiling(Math.Clamp(Whole(spares), 0, 1) * 127) << 25;

    /// <summary>How far off the sky laid over an exit's hole is to begin so that nobody this far ahead of the eye is behind it, 0 to 1 of the mist's distance.</summary>
    public static double Spares(double ahead, double radius) => ahead > 0 ? Math.Min(1, Math.Sqrt(ahead * ahead + radius * radius) / Course.Mist(radius)) : 0;

    /// <summary>
    /// Added to <see cref="PackRipple"/> on the way in while the opening isn't at rest: its stage (bits 18-25, 0..2) and its seed (26-31). It is
    /// red as it tears open and orange as it fails, one side before the other, and the tunnel begins in just those colours.
    /// </summary>
    public static uint PackStage(double stage, int seed) => (uint)Math.Round(Math.Clamp(Whole(stage) / 2, 0, 1) * 255) << 18 | (uint)(seed & 63) << 26;

    /// <summary>How far that light has cleared, from its middle outwards, this long after the ship was put back into the world.</summary>
    /// <param name="fade">How long it takes, in seconds.</param>
    public static double Cleared(double since, double fade) => fade > 0 ? Math.Clamp(Whole(since) / fade, 0, 1) : 1;

    /// <summary>
    /// The tunnel's radius with its last 13 bits (a 1000th of it) saying what the mesh stands on (0-1), how many stretches may
    /// hold something (2-7) and which route (8-11), whether the viewer is inside a ship (12): the tunnel's light isn't laid
    /// over the cabin round them; and whether the ship flies the tunnel itself (13, <see cref="TunnelFlight"/>). Everything
    /// placed by the radius must use the number returned here. Out in the world, at a mouth's plane, there are no stretches and no
    /// route, and bit 8 says instead that the tunnel has to be masked, bit 9 that it begins in its opening's colours (<see cref="PackStage"/>),
    /// and bit 10 that only what is seen out of its open end is to be masked: everything solid on the tunnel's own side of the
    /// opening is out of the picture, so nothing stands behind its walls there, and the game's haze has nothing to lie on.
    /// </summary>
    public static float PackSize(double radius, TunnelAnchor anchor, int stretches, int seed, bool indoors = false, bool flies = false, bool masked = false, bool tinted = false, bool outsideOnly = false)
    {
        if (stretches <= 0)
            seed = (masked ? 1 : 0) | (tinted ? 2 : 0) | (masked && outsideOnly ? 4 : 0);
        int bits = BitConverter.SingleToInt32Bits((float)Math.Clamp(double.IsFinite(radius) ? radius : 60, 1, 5000)) & ~0x3FFF;
        return BitConverter.Int32BitsToSingle(bits | (int)anchor | Math.Clamp(stretches, 0, MostStretches) << 2 | (seed & 15) << 8 | (indoors ? 1 << 12 : 0) | (flies ? 1 << 13 : 0));
    }

    /// <summary>
    /// The same size with bit 10 said again (<see cref="PackSize"/>): once a frame's hiding is known, after the tunnel was drawn. Only
    /// where it is masked out in the world, with no stretches; anything else is given back as it was.
    /// </summary>
    public static float Remask(float size, bool outsideOnly)
    {
        int bits = BitConverter.SingleToInt32Bits(size);
        if ((bits & 0x1FC) != 0x100)
            return size;
        return BitConverter.Int32BitsToSingle(outsideOnly ? bits | 0x400 : bits & ~0x400);
    }

    /// <summary>
    /// With the web on (effects.json TunnelBranches), a fork at least this many stretches before the last that may hold anything is a
    /// hard turn: the tunnel swings aside into the branch and the view banks into it (TURN_CLEAR in WormholeField.hlsli). Nearer the end
    /// a fork stays as it was, so no turn is left when the exit comes into view.
    /// </summary>
    public const int TurnClear = 4;
    /// <summary>How far past a fork's middle a hard turn has straightened out again, in radii (Swung in WormholeField.hlsli).</summary>
    public const double TurnSettled = 34;
    /// <summary>How far ahead the tunnel is seen from inside it, in radii (TUNNEL_REACH in WormholeField.hlsli): the exit shows from there.</summary>
    public const double Reach = 46;

    /// <summary>Whether the fork in this stretch is a hard turn, on a trip with this many stretches that may hold something, with the web on.</summary>
    public static bool HardTurn(int stretch, int stretches) => WhatLies(stretch, 0) == Landmark.Fork && stretch + TurnClear <= stretches;

    /// <summary>
    /// How much of the web the tunnel is one strand of, 0 to 5, from the player's TunnelBranches and TunnelWeb: what its material
    /// carries to the shader (WormholePixel.hlsl, CollisionHighlightDistance). 0 draws it exactly as it was without the web.
    /// </summary>
    public static float Web(bool branches, float strength) => branches && float.IsFinite(strength) ? Math.Clamp(strength, 0f, MostWeb) : 0f;

    /// <summary>The most web there can be: at 5 the Citizen tunnel's wall is all but riddled with funnels.</summary>
    public const float MostWeb = 5f;

    /// <summary>
    /// What the tunnel's material tells its shader (WormholePixel.hlsl, CollisionHighlightDistance): how much web, 16 more for the
    /// Citizen style, 8 more there where the ship sways and leans of itself, so that its way goes round the bridges with the ship's as ever,
    /// and 32 for every step of detail left out of its walls (<see cref="TunnelDetail"/>).
    /// </summary>
    public static float Told(float web, bool citizen, int leftOut = 0, bool sways = false) =>
        Math.Clamp(web, 0f, MostWeb) + (citizen ? 16f + (sways ? 8f : 0f) + 32f * Math.Clamp(leftOut, 0, TunnelDetail.Most) : 0f);

    /// <summary>The tunnel styles, as the settings name them: the glowing cloud tube, and the dark cavern of funnels.</summary>
    public const string Classic = "Classic", Citizen = "Citizen", AsServer = "Server";

    /// <summary>
    /// Whether players get the Citizen style. False: it is held back, and everybody sees Classic, whatever a server or a player has set
    /// (<see cref="Shown"/>). The settings and their values stay in the files, its rows in the drive's panel don't show and its shaders
    /// aren't made. To let it out this is the one line to change; its texts (SettingNotes, tools/wiki) are in the commit that held it back.
    /// </summary>
    public static readonly bool CitizenReleased = false;

    /// <summary>The style the tunnel is drawn in: the player's own, or with <see cref="AsServer"/> the server's.</summary>
    /// <param name="citizen">Whether there is a Citizen style at all; as <see cref="CitizenReleased"/> has it if left out.</param>
    public static string Shown(string? own, string? server, bool? citizen = null) =>
        citizen ?? CitizenReleased ? Style(string.Equals(own?.Trim(), AsServer, StringComparison.OrdinalIgnoreCase) ? server : own) : Classic;

    /// <summary>A style as written (any case, or nonsense): one of the two, Classic if it is neither.</summary>
    public static string Style(string? written) => string.Equals(written?.Trim(), Citizen, StringComparison.OrdinalIgnoreCase) ? Citizen : Classic;

    private static double Whole(double value) => double.IsFinite(value) ? value : 0;
}
