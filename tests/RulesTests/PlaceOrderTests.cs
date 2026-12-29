using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PlaceOrderTests
{
    private static readonly PlaceRow
        Shop = new("s:Shop", "Shop", "station, gates to Palatine") { Km = 1200, Star = true, Own = true },
        Home = new("p:1", "Home", "set point") { Km = 86, Star = true, Own = true },
        Near = new("s:Near", "Vallis Reach", "station") { Km = 310, Own = true },
        Next = new("s:Next", "Byblos Station", "station") { Km = 310, Own = true },
        Far = new("s:Far", "Caligo Station", "station") { Km = 3380, Why = "too far: 2 jumps", Own = true },
        Mine = new("p:2", "Old Mine", "set point") { Km = 4, Why = "too near: fly there", Own = true },
        Back = new(PlaceBook.Back, "Back to where I came from", "") { Km = 520 };
    private static readonly PlaceRow[] All = [Far, Near, Back, Mine, Shop, Next, Home];

    private static string Text(IEnumerable<PlaceLine> lines) => string.Join(" | ", lines.Select(l => l.Row?.Name ?? l.Heading.ToUpperInvariant()));

    [Fact]
    public void Blind_then_back_favourites_in_reach_out_of_reach_and_the_nearest_first() =>
        Assert.Equal("Blind | Back to where I came from | FAVOURITES | Home | Shop | IN REACH | Byblos Station | Vallis Reach | OUT OF REACH | Old Mine | Caligo Station", Text(PlaceOrder.Lines(All, true)));

    [Fact]
    public void In_a_list_that_is_only_read_nothing_is_offered_or_out_of_reach() =>
        Assert.Equal("FAVOURITES | Home | Shop | OTHERS | Old Mine | Byblos Station | Vallis Reach | Caligo Station", Text(PlaceOrder.Lines([.. All.Where(r => r != Back)], false)));

    [Fact]
    public void One_group_in_a_list_that_is_only_read_needs_no_heading() => Assert.Equal("Old Mine | Vallis Reach", Text(PlaceOrder.Lines([Near, Mine], false)));

    [Fact]
    public void An_empty_heading_never_stands_there() => Assert.Equal("Blind", Text(PlaceOrder.Lines([], true)));

    [Fact]
    public void Open_wormholes_and_GPS_entries_have_their_headings_even_with_nothing_in_them()
    {
        static string Told(IEnumerable<PlaceLine> lines) => string.Join(" | ", lines.Select(l => l.Note ?? l.Row?.Name ?? l.Heading.ToUpperInvariant()));
        PlaceRow open = new("t:1", "Wormhole", "") { Heard = 1, Km = 5 }, closed = new("t:2", "Trace", "") { Heard = 2, Shut = true }, gps = new("gps:1", "Ore", "") { Gps = true, Km = 9 };
        Assert.Equal("Blind | OPEN WORMHOLES | none open | YOUR GPS ENTRIES | none yet", Told(PlaceOrder.Lines([], true, "none open", "none yet")));
        Assert.Equal("Blind | IN REACH | Vallis Reach | OPEN WORMHOLES | none open | CLOSED WORMHOLES | Trace | YOUR GPS ENTRIES | none yet | OUT OF REACH | Caligo Station",
            Told(PlaceOrder.Lines([Near, Far, closed], true, "none open", "none yet")));
        Assert.Equal("Blind | OPEN WORMHOLES | Wormhole | YOUR GPS ENTRIES | Ore", Told(PlaceOrder.Lines([open, gps], true, "none open", "none yet")));
        PlaceRow gate = new("g:1", "Red Harbour", "") { Open = true, Km = 9000, Why = "too far: 5 jumps" };
        Assert.Equal("Blind | OPEN WORMHOLES | Wormhole | Red Harbour", Told(PlaceOrder.Lines([gate, open], true, "none open")));
        Assert.Equal("Blind | FAVOURITES | Red Harbour", Told(PlaceOrder.Lines([gate with { Star = true }], true)));
        Assert.Equal("Blind | IN REACH | Vallis Reach", Told(PlaceOrder.Lines([Near], true))); // (a server that has neither, or is older)
    }

    [Fact]
    public void While_somebody_points_at_the_list_only_its_numbers_change()
    {
        List<PlaceLine> before = PlaceOrder.Lines(All, true);
        PlaceRow nearer = Far with { Km = 90, Why = null }, added = Near with { Id = "s:New", Name = "New" };
        List<PlaceLine> held = PlaceOrder.Held(before, [.. All.Where(r => r != Far && r != Mine), nearer, added]);
        Assert.Equal(Text(before).Replace("Old Mine | ", ""), Text(held));
        Assert.Equal(nearer, held[^1].Row);
    }
}
