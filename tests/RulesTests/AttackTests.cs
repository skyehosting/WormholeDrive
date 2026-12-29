using System.Globalization;
using Eyes;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The cases that two attackers of the design broke it with, each with a server, a network and an eye of their own (Eyes/): what they found is held
/// to what the rules do now. A case is made from its family and its number alone. Told are the worst of each kind of fault there may still be;
/// a kind that isn't told must not come up at all; the second list only where ships come out where they went in. In brackets: as it was before.
/// </summary>
public class AttackTests
{
    /// <summary>What counts: the picture in the player's own ship, turned round at once, set off by a jump, drawn through a ring's edge, two others in each other (metres; degrees),
    /// one within reach that isn't drawn there (seconds), and one gone from close by at once (pixels on a screen of 1,080 lines).</summary>
    private static readonly string[] Kinds = ["IN MY SHIP", "TURNS", "JUMP", "RING'S EDGE", "IN EACH OTHER", "THERE, NOT SEEN", "BACKWARDS", "OUTSIDER", "GONE NEAR BY"];

    [Theory]
    // eyes-1: a ship is destroyed, and all the others were gone with it. (GONE NEAR BY 977, 388, 689)
    [InlineData("dies", 188, "")]
    [InlineData("dies", 298, "")]
    [InlineData("dies", 130, "")]
    // eyes-2: side by side on the way in, and the tunnel's middle came over to the player's ship. (IN MY SHIP 21.6, 2.7, 9.2, 7.0, 7.0; IN EACH OTHER 16.1, -, 6.2, 9.4, 9.8)
    [InlineData("abreast", 238, "")]
    [InlineData("abreast", 13, "")]
    [InlineData("abreast", 204, "IN MY SHIP 1.8")]
    [InlineData("abreast", 258, "")]
    [InlineData("abreast", 121, "")]
    // (Two carriers of 300 m side by side in an opening of 80: there is no room for both, whatever is done. IN MY SHIP 44.1)
    [InlineData("abreast", 44, "IN MY SHIP 21; RING'S EDGE 16")]
    // eyes-3: turned round in one frame as it is let out. (TURNS 176, 95, 176, 109 and 164)
    [InlineData("short", 293, "")]
    [InlineData("base", 103, "")]
    [InlineData("early", 135, "")]
    [InlineData("early", 79, "IN EACH OTHER 6.3")]
    // eyes-4: past the edge of the ring, for the tunnel sways and the picture didn't. (RING'S EDGE 11.2, 14.0, 4.8, 8.3, 4.3)
    [InlineData("base", 96, "", "RING'S EDGE 0.8")] // (far ahead, in an opening of 10 m)
    [InlineData("base", 185, "")]
    [InlineData("base", 16, "")]
    [InlineData("base", 80, "")]
    [InlineData("base", 146, "IN EACH OTHER 1; THERE, NOT SEEN 0.7; BACKWARDS 1.9")]
    // eyes-5: one that comes in from the side, or stops before the opening, was gone as the player went in. (GONE NEAR BY 4,238 and 536)
    [InlineData("slant", 27, "JUMP 0.4")]
    [InlineData("falter", 98, "BACKWARDS 0.4")]
    // eyes-6 and 7: close behind one another, and drawn apart long before the first is let out; the server slow. (THERE, NOT SEEN 16.2, 6.7, 48.7, 3.9, 3.6)
    [InlineData("waits", 62, "THERE, NOT SEEN 6.4; JUMP 0.5; IN EACH OTHER 5")]
    [InlineData("base", 37, "THERE, NOT SEEN 6.8")]
    [InlineData("pace", 30, "THERE, NOT SEEN 26.5; JUMP 0.6")]
    [InlineData("base", 78, "THERE, NOT SEEN 3.5; IN EACH OTHER 0.4")]
    [InlineData("people", 76, "THERE, NOT SEEN 3.7; BACKWARDS 0.4")]
    // eyes-8: two others in each other. eyes-9 and 10: a jump of half a hundred metres where the word of the trip comes late, or a frame hangs. (JUMP 53.9)
    [InlineData("early", 1, "IN EACH OTHER 5.1")]
    [InlineData("short", 32, "JUMP 0.9", "RING'S EDGE 4.1")] // (a trip of one second from an opening of 80 m into one of 30: no time to come in from the edge)
    [InlineData("split", 46, "")]
    [InlineData("split", 10, "")]
    // Found with the first repair of that: in a wide opening the tunnel's own drift was taken for such a jump, and the others stood still sideways in one frame. (JUMP 4.2)
    [InlineData("sizes", 187, "", "JUMP 0.4")] // (an opening of 500 m, and places 300 m from its middle: all is moved across by that in the last three seconds)
    [InlineData("base", 1, "")]
    [InlineData("base", 9, "")]
    public void What_the_attackers_found(string family, int number, string allowed, string atPlaces = "")
    {
        Holds(family, number, allowed + ";" + atPlaces, middle: false);
        Holds(family, number, allowed, middle: true);
    }

    /// <param name="middle">With a server from before 0.9.6, which lets all out through the middle of the exit.</param>
    private static void Holds(string family, int number, string allowed, bool middle)
    {
        Play play = new Play(Eyes.Cases.Make(family, number, middle), fly: true).Run();
        Dictionary<string, double> may = allowed.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(a => a.Trim())
            .ToDictionary(a => a[..a.LastIndexOf(' ')], a => double.Parse(a[(a.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture));
        double mist = Course.Mist(play.Case.Server.R);
        IEnumerable<(string Kind, double Worst, string What)> all = play.Both.Select(b => (b.Key, b.Value.Worst, b.Value.When))
            .Concat(play.Pairs.SelectMany(p => p.Watcher.Faults.Select(f => (f.Key, f.Value.Worst, $"{p.Game.Me.Name} of {p.Watcher.Other.Name}: {f.Value.When}"))))
            // (A picture: what is simply out there may be hidden by the opening's own dark, as ever. And one that dies is gone.)
            .Concat(play.Pairs.SelectMany(p => p.Watcher.Changes.Where(c => c.Kind == "VANISH" && c.Off < 0.6 * mist && c.Px > 25 && !c.Why.Contains("dead")).Select(c => ("GONE NEAR BY", c.Px, $"{p.Game.Me.Name} of {p.Watcher.Other.Name}: {c.Why} at {c.At:0.00}"))));
        List<string> broken = all.Where(f => Kinds.Contains(f.Kind) && f.Worst > may.GetValueOrDefault(f.Kind)).Select(f => $"{f.Kind} {f.Worst:0.0}: {f.What}").ToList();
        Assert.True(broken.Count == 0, (middle ? "through the middle: " : "") + play.Case.Told + "\n" + string.Join("\n", broken));
        Assert.Contains(play.Pairs, p => p.Watcher.Ever);
    }
}
