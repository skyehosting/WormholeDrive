using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class BlockSuccessorsTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a"), B = new("00000000-0000-0000-0000-00000000000b"), C = new("00000000-0000-0000-0000-00000000000c"),
        Other = new("00000000-0000-0000-0000-0000000000ff");

    [Fact]
    public void A_block_that_was_not_replaced_stands_for_itself() => Assert.Equal(Other, BlockSuccessors.Of(Other));

    [Fact]
    public void A_block_replaced_twice_becomes_the_last_one()
    {
        var list = new Dictionary<Guid, Guid> { [A] = B, [B] = C };
        Assert.Equal((C, C, C, Other), (BlockSuccessors.End(list, A), BlockSuccessors.End(list, B), BlockSuccessors.End(list, C), BlockSuccessors.End(list, Other)));
    }

    [Fact]
    public void A_list_that_leads_round_in_a_circle_replaces_nothing()
    {
        var list = new Dictionary<Guid, Guid> { [A] = B, [B] = A, [C] = C };
        Assert.Equal((A, B, C), (BlockSuccessors.End(list, A), BlockSuccessors.End(list, B), BlockSuccessors.End(list, C)));
    }

    /// <summary>An entry that leads nowhere, or back to where it began, would do nothing and nobody would see it.</summary>
    [Fact]
    public void Every_entry_of_the_list_leads_to_another_block() => Assert.All(BlockSuccessors.All.Keys, id => Assert.NotEqual(id, BlockSuccessors.Of(id)));
}
