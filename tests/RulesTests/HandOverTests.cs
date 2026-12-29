using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A trip that is handed from one wormhole to another: nobody is counted twice, or lost.</summary>
public class HandOverTests
{
    private readonly Riders _old = new(), _new = new(), _third = new();

    private Seat Rider()
    {
        var seat = new Seat();
        seat.Take(_old);
        return seat;
    }

    [Fact]
    public void Handed_over_in_the_moment_it_went_in_while_others_still_board()
    {
        Seat first = Rider();
        Assert.True(first.HandTo(_new, leaving: false));
        Assert.Equal((0, 1), (_old.Count, _new.Count));
        Seat next = Rider();                       // half in as the first was handed over, and taken in after: it is the old one's
        Assert.Equal((1, 1), (_old.Count, _new.Count));
        next.Leave();
        first.Leave();
        Assert.Equal((0, 0), (_old.Count, _new.Count));
    }

    [Fact]
    public void Those_waiting_for_their_turn_at_the_exit_go_too_and_the_others_stay()
    {
        Seat[] line = [Rider(), Rider(), Rider()];
        line[0].Leave();                           // out already
        Assert.True(line[1].HandTo(_new, leaving: false));
        Assert.Equal((1, 1), (_old.Count, _new.Count));
        line[1].Leave();
        Assert.Equal((1, 0), (_old.Count, _new.Count));   // the old one still has the last of them, and stays
    }

    [Fact]
    public void One_that_is_leaving_already_goes_on_as_it_began()
    {
        Seat steered = Rider(), gone = Rider();
        Assert.False(steered.HandTo(_new, leaving: true));
        gone.Leave();
        Assert.False(gone.HandTo(_new, leaving: false));
        Assert.Equal((1, 0), (_old.Count, _new.Count));
        Assert.False(new Seat().HandTo(_new, leaving: false));   // a ship found stranded belongs to none
        Assert.Equal(0, _new.Count);
    }

    [Fact]
    public void Handed_over_twice_it_is_in_the_last_one_only()
    {
        Seat seat = Rider();
        Assert.True(seat.HandTo(_new, leaving: false));
        Assert.True(seat.HandTo(_third, leaving: false));
        Assert.True(seat.HandTo(_third, leaving: false));        // told again: nothing changes
        Assert.Equal((0, 0, 1), (_old.Count, _new.Count, _third.Count));
        seat.Leave();
        seat.Leave();                                            // a trip that failed as it ended was counted out twice before
        Assert.Equal(0, _third.Count);
    }
}
