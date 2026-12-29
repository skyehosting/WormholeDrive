using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>For testing: writes a player's list into the log as the server has it, with who is where at that moment, and empties it. Only while Debug is on.</summary>
internal sealed class ListDebug(PlaceBook book, GateSights sights, WhoIsWhere people, Requests requests, Func<WormholeConfig> config, Func<double> now)
{
    /// <summary>A list has been emptied.</summary>
    public event Action<Asker>? Changed;
    public required Action<Asker, WormholeDriveComponent, string> Say { get; init; }

    /// <summary>What else a player's list is made of goes with it.</summary>
    public Action<string> Forget { get; init; } = _ => { };

    public void Serve()
    {
        requests.On("showlist", (asker, drive, _) => Do(asker, drive, Show));
        requests.On("clearlist", (asker, drive, _) => Do(asker, drive, Clear));
    }

    /// <summary>(A hotbar doesn't say whose list is meant.)</summary>
    private void Do(Asker? asker, WormholeDriveComponent drive, Func<Asker, string> does)
    {
        if (asker != null)
            Say(asker, drive, config().Debug ? does(asker) : "Debug is off in this server's config.json.");
    }

    private string Show(Asker who)
    {
        Log.Write($"The list of {who.Name} ({who.Key}): {book.Written(who.Key)}");
        Log.Write($"Gates of their own and of their faction: {Listed(sights.GivenTo(who.Key).Select(id => $"{id} {sights.NameFor(who.Key, id)}"))}");
        Log.Write($"Who is where: {Listed(people.All(now()).Select(p => $"{requests.WhoIs(p.Client)?.Name ?? $"player {p.Client.Id}"} {(p.Grid is { } grid && !grid.Gone() ? $"on {grid.Get<CubeGridComponent>().DisplayName.EvaluateText()}" : "on no ship")}"))}");
        return "Your list is in the server's log.";
    }

    private string Clear(Asker who)
    {
        book.Clear(who.Key);
        Forget(who.Key);
        Changed?.Invoke(who);
        return "Your list is empty. Gates of your own and of your faction stay in it.";
    }

    private static string Listed(IEnumerable<string> all) => string.Join("; ", all.DefaultIfEmpty("none"));
}
