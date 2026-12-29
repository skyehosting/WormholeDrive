/// <summary>What a player's plugin list can have in store for us as we are loaded.</summary>
/// <param name="Before">The Harmony that is loaded already, from another plugin's folder; null if there is none. Which ones those are: <see cref="OtherHarmony"/>.</param>
/// <param name="Bare">Our own 0Harmony.dll is missing.</param>
/// <param name="Works">Whether there can be wormholes. If not, the game has to start all the same.</param>
sealed record LoadCase(string Name, string Before, bool Bare, bool Works)
{
    public static readonly IReadOnlyList<LoadCase> All =
    [
        new("alone", null, Bare: false, Works: true),
        new("after Harmony 2.3.6", "2.3.6", Bare: false, Works: true),
        new("after Harmony 2.4.2", "2.4.2", Bare: false, Works: true),
        new("after Harmony 2.4.3", "2.4.3", Bare: false, Works: true),
        new("after a Harmony too old for us", OtherHarmony.TooOld, Bare: false, Works: false),
        new("after a Harmony that lacks something we use", OtherHarmony.Lacking, Bare: false, Works: false),
        new("without a Harmony", null, Bare: true, Works: false),
    ];
}
