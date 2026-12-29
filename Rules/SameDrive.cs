using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Which of the drives in this player's game the server speaks of (<see cref="DriveLightNews"/>). A drive set down by itself always stands at
/// the same place in its grid, so of several like that only its class and where it is in the world tell which is which; and the one meant
/// may not have arrived in this game yet, with others like it standing by.
/// </summary>
public static class SameDrive
{
    /// <summary>
    /// Metres. In the grid: the smallest of these drives is five times as wide. In the world, at rest: nothing else stands that near. In the
    /// world, flying: what a fast ship goes on by until the news is here.
    /// </summary>
    private const double InGrid = 0.3, Sure = 1, Near = 100;

    /// <param name="Held">Another drive of the server's was taken to be this one.</param>
    public readonly record struct Here(string Id, DriveSize Size, Vector3D InGrid, Vector3D At, bool Held);

    /// <summary>
    /// Its place in the list, or -1: it isn't here yet. One that is it for sure is given even if it is <see cref="Here.Held"/> by another: that
    /// was a mistake, to be taken back.
    /// </summary>
    /// <param name="own">The one it was taken to be until now, or -1. It stays that as long as no other is it for sure.</param>
    public static int Of(DriveLightNews news, IReadOnlyList<Here> here, int own = -1)
    {
        double Off(int i) => (here[i].At - (Vector3D)news.At).LengthSquared();
        List<int> like = Enumerable.Range(0, here.Count)
            .Where(i => (news.Size == null || here[i].Size == news.Size) && (here[i].InGrid - (Vector3D)news.InGrid).LengthSquared() < InGrid * InGrid && Off(i) < Near * Near).OrderBy(Off).ToList();
        foreach (int i in like)
            if (here[i].Id == news.Drive && news.Drive.Length > 0 || Off(i) < Sure * Sure)
                return i;
        return own >= 0 ? own : like.Where(i => !here[i].Held).DefaultIfEmpty(-1).First();
    }
}
