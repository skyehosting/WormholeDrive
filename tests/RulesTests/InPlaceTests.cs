using System.Collections.ObjectModel;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class InPlaceTests
{
    [Fact]
    public void It_ends_up_the_same_whatever_changed_and_touches_nothing_that_stands_still()
    {
        string[] all = Enumerable.Range(0, 12).Select(i => $"row {i}").ToArray();
        var chance = new Random(3);
        var shown = new ObservableCollection<string>();
        for (int i = 0; i < 300; i++)
        {
            string[] wanted = all.Where(_ => chance.Next(4) > 0).OrderBy(_ => chance.Next()).ToArray();
            InPlace.Make(shown, wanted);
            Assert.Equal(wanted, shown);
        }
        int changes = 0;
        shown.CollectionChanged += (_, _) => changes++;
        InPlace.Make(shown, shown.ToArray());
        Assert.Equal(0, changes);
        InPlace.Make(shown, [.. shown.Skip(1), shown[0]]);
        Assert.InRange(changes, 1, 2 * shown.Count);
    }
}
