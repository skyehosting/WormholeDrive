using Keen.VRage.Core.Game.Systems;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Everybody's places in the world's save: read as the world starts, written with every save. One that can't be read is put aside, never written over.</summary>
internal static class PlacesSave
{
    /// <summary>What this world's save holds; an empty one if it has none.</summary>
    /// <param name="tidy">Called before each save.</param>
    public static PlacesFile Open(Session session, Action tidy)
    {
        if (!WormholeDrive.Game.Hooks.SaveTrips.On)
        {
            WormholeDrive.WormholePlugin.Say("Lists of places can't be kept in this version of the game's saves: they last until the next restart.");
            return new PlacesFile();
        }
        PlacesFile? file = null;
        (_, string? text) = TripSave.Places.Register(session, () =>
        {
            tidy();
            return file!.Write();
        });
        file = PlacesFile.Read(text);
        if (file != null)
            return file;
        file = new PlacesFile();
        PutAside(text!);
        return file;
    }

    private static void PutAside(string text)
    {
        string aside = Path.Combine(PluginPaths.Data, $"places-broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        try
        {
            File.WriteAllText(aside, text);
            WormholeDrive.WormholePlugin.Say($"PROBLEM: the lists of places in this save can't be read, so they begin empty. What was in there is in {aside}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            WormholeDrive.WormholePlugin.Say($"PROBLEM: the lists of places in this save can't be read, so they begin empty, and couldn't be put aside either: {ex.Message}");
        }
    }
}
