using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WormholeDrive.Rules;

/// <summary>
/// Settings of config.json that have another place or another name now. Until 0.9.9 the numbers of the large and the small ship drive stood
/// among the rules, and one travel time held for every trip; since then each drive has a section of its own. What somebody had set is
/// carried over. What was left as the mod came with it isn't: there the drives' new numbers count.
/// </summary>
public static class MovedSettings
{
    /// <param name="AsItCame">What it was by default in any version there has been: a file that says so was never touched.</param>
    /// <param name="Now">Where it stands now: "Setting" or "Section.Setting".</param>
    /// <param name="Turned">What becomes of the number on its way there, with the file's own <see cref="WormholeConfig.MouthScale"/>; null: nothing.</param>
    private sealed record Move(string Was, double[] AsItCame, string Now, Func<double, double, double>? Turned = null);

    /// <summary>A server that had set its own travel time keeps it for its gates and for an Industrial drive, and the others lie round that as they were made to.</summary>
    private static readonly double Usual = new IndustrialRules().SecondsPer1000Km;

    private static readonly Move[] All =
    [
        new("ShipMaxKm", [2000], "MilitaryDrive.MaxKm"),
        new("ChargeMW", [20], "MilitaryDrive.ChargeMW"),
        new("CapacitorMWh", [4], "MilitaryDrive.CapacitorMWh"),
        new("SmallMaxKm", [500], "PerformanceDrive.MaxKm"),
        new("SmallMaxShipMetres", [40], "PerformanceDrive.MaxWormholeMetres", (ship, scale) => Math.Round(ship * scale, 2)),
        new("SmallChargeMW", [5], "PerformanceDrive.ChargeMW"),
        new("SmallCapacitorMWh", [0.75], "PerformanceDrive.CapacitorMWh"),
        new("SmallPowerFactor", [0.6], "PerformanceDrive.PowerFactor"),
        new("SmallHeatFactor", [1.1, 1.5], "PerformanceDrive.HeatFactor"),
        // (It held for every drive there was.)
        new("CoolingPerSecond", [10], "MilitaryDrive.CoolingPerSecond"),
        new("CoolingPerSecond", [10], "PerformanceDrive.CoolingPerSecond"),
        new("CoolingPerSecond", [10], "StationCoolingPerSecond"),
        new("SecondsPer1000Km", [10], "TravelTime", (seconds, _) => Math.Round(Math.Clamp(seconds, 0.1, 3600) / Usual, 6)),
        new("SecondsPer1000Km", [10], "GateSecondsPer1000Km", (_, _) => Usual),
    ];

    /// <summary>The first file that has a section for each drive.</summary>
    private const int Sections = 26;

    /// <summary>The names that are gone.</summary>
    public static IEnumerable<string> Gone => All.Select(m => m.Was).Distinct();

    /// <summary>
    /// The text of a settings file with everything where it stands now. A number somebody has set in the new place already stays, whatever the old one says.
    /// </summary>
    /// <param name="told">What went where, for the log; empty if there was nothing to move. The text is as it was then, and also if it can't be read.</param>
    public static string Carry(string json, out string told)
    {
        told = "";
        if (Read(json) is not { } file)
            return json;
        bool gone = Gone.Any(file.ContainsKey);
        double? wide = gone || (Number(file[nameof(WormholeConfig.FileVersion)]) ?? 1) < Sections ? Wider(file) : null;
        if (!gone && wide == null)
            return json;
        JsonObject made = JsonSerializer.SerializeToNode(new WormholeConfig(), WormholeConfig.FileFormat)!.AsObject();
        var said = new List<string>();
        var travel = new List<string>();
        bool drives = false; // whether a number of a drive's has been carried over
        foreach (IGrouping<string, Move> old in All.GroupBy(m => m.Was))
        {
            if (Number(file[old.Key]) is { } value && !Same(value, old.First().AsItCame))
            {
                List<(string Now, string Text)> put = [];
                foreach (Move move in old)
                    if (Put(file, made, move.Now, move.Turned?.Invoke(value, Scale(file)) ?? value) is { } written)
                        put.Add((move.Now, written));
                if (old.Key == "SecondsPer1000Km")
                    travel.AddRange(Travel(value, file, put.Select(p => p.Now).ToList()));
                else
                    said.AddRange(put.Select(p => $"{old.Key} {Text(value)} is {p.Now} {p.Text} now"));
                drives |= put.Any(p => p.Now.Contains('.'));
            }
            if (file[old.Key] is { } odd && Number(odd) == null)
                said.Add($"{old.Key} was no number and is left out");
            file.Remove(old.Key);
        }
        if (wide is { } metres && Put(file, made, "MilitaryDrive.MaxWormholeMetres", metres) is { } most)
        {
            said.Add($"MilitaryDrive.MaxWormholeMetres is {most} now, as MaxMouthMetres let the large drive open one that wide before");
            drives = true;
        }
        if (!gone && said.Count == 0)
            return json;
        var line = new List<string> { "Each drive has its own settings now." };
        if (said.Count > 0)
            line.Add($"Carried over: {string.Join(", ", said)}.");
        line.AddRange(travel);
        if (drives)
            line.Add("The new drives have their own numbers: look at IndustrialDrive and the three Prototech sections.");
        if (line.Count == 1)
            line.Add("None of the old ones had been changed, so the new drives' numbers count.");
        told = string.Join(" ", line);
        return file.ToJsonString(WormholeConfig.FileFormat);
    }

    /// <summary>What becomes of the one travel time there was, in words.</summary>
    /// <param name="put">What has been written for it. (What somebody had set in the new place already stayed.)</param>
    private static IEnumerable<string> Travel(double seconds, JsonObject file, List<string> put)
    {
        bool gates = put.Contains(nameof(WormholeConfig.GateSecondsPer1000Km));
        if (put.Contains(nameof(WormholeConfig.TravelTime)))
        {
            double times = Number(file[nameof(WormholeConfig.TravelTime)])!.Value;
            bool other = !Same(times, [1]);
            if (other)
                yield return $"Trips here take {times.ToString("0.##", CultureInfo.InvariantCulture)} times as long as the drives are made for (TravelTime), because this file had {Text(seconds)} s for each 1,000 km.";
            if (gates)
                yield return "Gates take as long as before (GateSecondsPer1000Km).";
            if (other)
                yield return "Set TravelTime to 1 for the drives' own speeds.";
        }
        else if (gates)
            yield return $"GateSecondsPer1000Km is {Text(Usual)} now, before TravelTime.";
    }

    /// <summary>The widest wormhole the large drive opened, where a server let wider ships through than the mod did as it came (400 m): how wide an opening may
    /// be was all that counted then. Null: no wider than that.</summary>
    private static double? Wider(JsonObject file)
    {
        var made = new WormholeConfig();
        double Is(string name, double low, double high, double otherwise) => Math.Clamp(Number(file[name]) is { } set && double.IsFinite(set) ? set : otherwise, low, high);
        double metres = Is(nameof(WormholeConfig.MaxMouthMetres), 5, 5000, made.MaxMouthMetres);
        return metres / Scale(file) > 400.01 ? Math.Round(metres, 2) : null;
    }

    private static double Scale(JsonObject file) => Math.Clamp(Number(file[nameof(WormholeConfig.MouthScale)]) is { } set && double.IsFinite(set) ? set : new WormholeConfig().MouthScale, 1.1, 10);

    /// <summary>The file by its names, however they are written; one written twice counts as it stands last, as everywhere. Null if it can't be read.</summary>
    private static JsonObject? Read(string json)
    {
        try
        {
            using JsonDocument text = JsonDocument.Parse(json, AsPeopleWrite);
            return text.RootElement.ValueKind == JsonValueKind.Object ? Lenient(text.RootElement) : null;
        }
        catch (JsonException)
        {
            return null; // (whoever reads the settings out of it says what is wrong with it)
        }
    }

    private static readonly JsonDocumentOptions AsPeopleWrite = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static JsonObject Lenient(JsonElement from)
    {
        var all = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach (JsonProperty p in from.EnumerateObject())
            all[p.Name] = p.Value.ValueKind == JsonValueKind.Object ? Lenient(p.Value) : JsonNode.Parse(p.Value.GetRawText(), documentOptions: AsPeopleWrite);
        return all;
    }

    /// <summary>Puts a number in its place, if nobody has set another there. What was written, or null.</summary>
    private static string? Put(JsonObject file, JsonObject made, string place, double value)
    {
        string[] steps = place.Split('.');
        foreach (string section in steps[..^1])
        {
            if (file[section] is not JsonObject)
                file[section] = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
            (file, made) = (file[section]!.AsObject(), made[section]!.AsObject());
        }
        if (file.ContainsKey(steps[^1]) && !(Number(file[steps[^1]]) is { } there && Same(there, [Number(made[steps[^1]])!.Value])))
            return null;
        file[steps[^1]] = value;
        return Text(value);
    }

    private static double? Number(JsonNode? value) => value is JsonValue one && one.GetValueKind() == JsonValueKind.Number ? one.Deserialize<double>() : null;

    private static bool Same(double value, double[] any) => any.Any(a => Math.Abs(a - value) < 1e-9);

    private static string Text(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
