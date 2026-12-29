namespace WormholeDrive.Rules;

/// <summary>Who can find the gate of a station's drive, for its panel. It is sent to its owner and their faction only.</summary>
/// <param name="Choice"><see cref="GateMark.ByName"/>, <see cref="GateMark.ByCode"/> or <see cref="GateMark.OwnOnly"/>.</param>
/// <param name="Name">What others read by name.</param>
/// <param name="Code">What others read by its code.</param>
public sealed record GateFinds(string Choice, string Name, string Code)
{
    public const string Title = "Who can find this gate";

    /// <summary>The choices as they stand in the panel, by their ids.</summary>
    public IReadOnlyList<PlaceRow> Rows() =>
    [
        new(GateMark.ByName, "everyone, by name", $"others see \"{Name}\""),
        new(GateMark.ByCode, "everyone, by a code", $"others see \"{Code}\""),
        new(GateMark.OwnOnly, "only my faction", "others don't find it"),
    ];
}
