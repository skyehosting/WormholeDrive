namespace WormholeDrive.Rules;

/// <summary>What one drive is built from, by the names the game shows: first what it needs to work, then what finishes it.</summary>
public sealed record DriveRecipe
{
    public Dictionary<string, int> Needed { get; init; } = new();
    public Dictionary<string, int> Finishing { get; init; } = new();

    /// <summary>Without what isn't a part of the game, and without parts that are in there no times. Null if nothing is left to build it from.</summary>
    public DriveRecipe? Sane()
    {
        static Dictionary<string, int> Known(Dictionary<string, int>? list) => (list ?? new()).Select(p => (Name: Recipes.Name(p.Key), Amount: Math.Min(p.Value, 10_000)))
            .Where(p => p.Name != null && p.Amount > 0).GroupBy(p => p.Name!).ToDictionary(g => g.Key, g => g.First().Amount);
        var read = new DriveRecipe { Needed = Known(Needed), Finishing = Known(Finishing) };
        return read.Needed.Count > 0 ? read : null;
    }

    /// <summary>The same parts in the same amounts, in whatever order.</summary>
    public bool Equals(DriveRecipe? other) => other != null && Needed.Count == other.Needed.Count && Finishing.Count == other.Finishing.Count
        && Needed.All(p => other.Needed.GetValueOrDefault(p.Key) == p.Value) && Finishing.All(p => other.Finishing.GetValueOrDefault(p.Key) == p.Value);

    /// <summary>
    /// The same parts, but it works once about 0.7 of them are in: plates of those it needs finish it instead. The station drives with models of our
    /// own are built so, whatever a server has set for station drives (the older one stays as it is on players' stations).
    /// </summary>
    public DriveRecipe Eased()
    {
        const string Plate = "Ultra-Resistant Plate";
        const double Works = 0.71;
        int all = Needed.Values.Sum() + Finishing.Values.Sum(), over = (int)Math.Ceiling(Needed.Values.Sum() - Works * all - 0.5);
        int moved = Math.Clamp(over, 0, Math.Max(0, Needed.GetValueOrDefault(Plate) - 1));
        if (moved == 0)
            return this;
        return new DriveRecipe { Needed = new(Needed) { [Plate] = Needed[Plate] - moved }, Finishing = new(Finishing) { [Plate] = Finishing.GetValueOrDefault(Plate) + moved } };
    }

    public override int GetHashCode() => HashCode.Combine(Needed.Count, Finishing.Count, Needed.Values.Sum(), Finishing.Values.Sum());
}

/// <summary>What each kind of drive costs to build. The server's counts, on every player's screen too.</summary>
public sealed record Recipes
{
    // The same amounts as in tools/content/recipes.json, which the blocks themselves are made with. The six ship drives need about 0.7 of their
    // parts to work, like the game's dearest blocks: so much of a block has to be whole, and one that needs nearly all fails at the first hits.
    public DriveRecipe Small { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 8, ["Gravity Core"] = 1, ["Mainframe"] = 2, ["Ion Accelerator"] = 1, ["Advanced Compressor"] = 1, ["Laser"] = 2, ["Superconductor"] = 4 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 4 } };
    public DriveRecipe Large { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 36, ["Gravity Core"] = 7, ["Mainframe"] = 6, ["Ion Accelerator"] = 3, ["Advanced Compressor"] = 4, ["Laser"] = 6, ["Superconductor"] = 20, ["Titanium Blades"] = 4, ["Radiation Shielding"] = 6, ["Enriched Uranium"] = 6 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 18 } };
    public DriveRecipe Station { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 36, ["Gravity Core"] = 12, ["Mainframe"] = 10, ["Ion Accelerator"] = 6, ["Advanced Compressor"] = 8, ["Laser"] = 10, ["Superconductor"] = 32, ["Titanium Blades"] = 6, ["Radiation Shielding"] = 10, ["Enriched Uranium"] = 12, ["Reactor Core"] = 4 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 20 } };

    public DriveRecipe Performance { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 3, ["Gravity Core"] = 1, ["Mainframe"] = 2, ["Ion Accelerator"] = 1, ["Advanced Compressor"] = 1, ["Laser"] = 2, ["Superconductor"] = 4 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 6 } };

    public DriveRecipe Industrial { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 14, ["Gravity Core"] = 3, ["Mainframe"] = 4, ["Ion Accelerator"] = 2, ["Advanced Compressor"] = 3, ["Laser"] = 4, ["Superconductor"] = 12, ["Titanium Blades"] = 2 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 18 } };

    public DriveRecipe Military { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 12, ["Gravity Core"] = 12, ["Mainframe"] = 9, ["Ion Accelerator"] = 6, ["Advanced Compressor"] = 5, ["Laser"] = 8, ["Superconductor"] = 30, ["Titanium Blades"] = 8, ["Radiation Shielding"] = 12, ["Enriched Uranium"] = 12, ["Reactor Core"] = 2 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 48 } };

    public DriveRecipe PrototechPerformance { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 8, ["Gravity Core"] = 13, ["Mainframe"] = 9, ["Ion Accelerator"] = 6, ["Advanced Compressor"] = 3, ["Laser"] = 8, ["Superconductor"] = 4, ["Enriched Uranium"] = 11, ["Reactor Core"] = 4 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 4, ["Superconductor"] = 24 } };

    public DriveRecipe PrototechIndustrial { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 24, ["Gravity Core"] = 32, ["Mainframe"] = 26, ["Ion Accelerator"] = 24, ["Advanced Compressor"] = 12, ["Laser"] = 24, ["Superconductor"] = 15, ["Titanium Blades"] = 6, ["Radiation Shielding"] = 10, ["Enriched Uranium"] = 36, ["Reactor Core"] = 16 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 12, ["Superconductor"] = 75 } };

    public DriveRecipe PrototechMilitary { get; init; } = new() { Needed = new() { ["Ultra-Resistant Plate"] = 50, ["Gravity Core"] = 56, ["Mainframe"] = 44, ["Ion Accelerator"] = 40, ["Advanced Compressor"] = 22, ["Laser"] = 40, ["Superconductor"] = 10, ["Titanium Blades"] = 14, ["Radiation Shielding"] = 30, ["Enriched Uranium"] = 80, ["Reactor Core"] = 36 },
        Finishing = new() { ["Ultra-Resistant Plate"] = 25, ["Superconductor"] = 150 } };

    public DriveRecipe For(DriveSize size) => size switch { DriveSize.Small => Small, DriveSize.Performance => Performance,
        DriveSize.Industrial => Industrial, DriveSize.Military => Military,
        DriveSize.PrototechPerformance => PrototechPerformance, DriveSize.PrototechIndustrial => PrototechIndustrial, DriveSize.PrototechMilitary => PrototechMilitary, DriveSize.Station => Station, _ when size.IsStation() => Station.Eased(), _ => Large };

    public Recipes Sane()
    {
        var d = new Recipes();
        return new Recipes { Small = Small?.Sane() ?? d.Small, Large = Large?.Sane() ?? d.Large, Station = Station?.Sane() ?? d.Station, Performance = Performance?.Sane() ?? d.Performance,
            Industrial = Industrial?.Sane() ?? d.Industrial, Military = Military?.Sane() ?? d.Military,
            PrototechPerformance = PrototechPerformance?.Sane() ?? d.PrototechPerformance, PrototechIndustrial = PrototechIndustrial?.Sane() ?? d.PrototechIndustrial, PrototechMilitary = PrototechMilitary?.Sane() ?? d.PrototechMilitary };
    }

    /// <summary>A part by its name, however it is written. Null if the game has none of that name.</summary>
    public static string? Name(string written) => Parts.Keys.FirstOrDefault(k => k.Equals(written?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Every part a block can be built from, and the game's number for it.</summary>
    public static readonly IReadOnlyDictionary<string, Guid> Parts = new Dictionary<string, Guid>
    {
        ["Advanced Compressor"] = new("b9597c67-6f50-46c4-97ae-82d545c1e94e"),
        ["Chemical Synthesizer"] = new("c736b732-4ef4-4728-be76-5cfbc6d6c01d"),
        ["Chrome Coating"] = new("8d847ff1-7dae-473e-8234-83170492af3f"),
        ["Combustion Chamber"] = new("4e01c4bc-9cfa-4dec-a76a-209ed6aa10f4"),
        ["Compressor"] = new("119b310d-0bc2-4139-87f3-62fc012423b5"),
        ["Construction Component"] = new("824e331b-a798-479e-9276-5d35dc02df35"),
        ["Electronic Parts"] = new("3df97616-e714-4ddc-baa6-d8fa2df800ce"),
        ["Enriched Uranium"] = new("677cc316-b5d8-4967-ad1e-712cf56295a6"),
        ["Glass"] = new("f882a509-434f-4d05-ad2d-41491f6591b5"),
        ["Gold Thread"] = new("d92a5083-ff39-4fd9-a876-fef754d08c13"),
        ["Gravity Core"] = new("9acbe3d1-5f4f-498c-a9d2-b6dad770eae1"),
        ["Hard Drive"] = new("616013e6-bbe2-44df-b762-9bcb79771238"),
        ["Heavy-Duty Plate"] = new("471510bf-8796-4252-b2c4-536782f91fd6"),
        ["Ion Accelerator"] = new("47c67c0d-e811-4cd5-836f-d038bbd6335a"),
        ["Ion Chamber"] = new("1a7feb54-b4e3-4f5e-b850-2639f33ce251"),
        ["Laser"] = new("6349a444-c59e-4478-9f0c-bac84690feb8"),
        ["Lead Bar"] = new("942cffbd-9836-44a1-84e9-b10953ada571"),
        ["Magnesium Bar"] = new("69839789-a548-4173-818b-521894e74091"),
        ["Magnesium Powder"] = new("1441250f-0df3-43ff-9224-dd3a935866a0"),
        ["Mainframe"] = new("bfe7e4fb-0d2e-4ab7-9eab-da62414828ca"),
        ["Metal Grid"] = new("17344722-ff9a-4db4-a8ad-31d341992d26"),
        ["Motherboard"] = new("828c2c1e-25e0-44c7-870a-a20810725726"),
        ["Motor"] = new("13fe6b89-4d27-4291-88c0-d0ba06065fa0"),
        ["Permanent Magnet"] = new("bbf8a94d-da71-407f-9910-335a3591cad5"),
        ["Platinum Electrode"] = new("a97511dc-b3a9-4761-8249-7a48ab329e53"),
        ["Power Cell"] = new("089240e7-2ad9-4ec9-adef-cceeda83666e"),
        ["Power Module"] = new("c8f857ea-30eb-44bd-82bc-9957d764a38e"),
        ["Pressure Pipe"] = new("3f66c1a3-6272-405a-b6f5-0799ed572f7e"),
        ["Radiation Shielding"] = new("f40fb282-ca03-49ae-a0e6-cb8e4b3b26b5"),
        ["Radio-Comm Module"] = new("8d182ce6-7806-49bd-ac72-827bb697d24a"),
        ["Reactor Core"] = new("34ccd0d7-e9be-4154-ac93-5c6a0fa63733"),
        ["Silver Rod"] = new("4fce2b3e-0b52-4dc1-84bb-5d82c0796078"),
        ["Stainless Steel"] = new("aeeaef61-786a-43ed-9fbb-f44d5def6627"),
        ["Steel Plate"] = new("292eba9e-e5f8-4951-8038-e476a677b584"),
        ["Steel Tube"] = new("b4216d5c-5c05-4788-a737-e6cd42c9f635"),
        ["Superconductor"] = new("396fb13b-d437-41dc-92ad-2578656e1f6b"),
        ["Titanium Blades"] = new("e1e751c2-d6a3-468e-9402-a84052050105"),
        ["Titanium Sheet"] = new("25708e8a-c097-434c-96c2-56641fb0c3d1"),
        ["Turbine Blades"] = new("cc7e3d12-b44e-43f8-8c21-ab30e45728c2"),
        ["Ultra-Resistant Plate"] = new("62bca1f8-0804-4b60-bc36-86b7ee574162"),
        ["Wire"] = new("e1f56096-b043-4f8e-aca0-40423c54b603"),
    };
}
