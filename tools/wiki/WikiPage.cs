using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Wiki;

/// <summary>
/// The wiki: the words of wiki.template.html, and in its {{places}} what the mod itself says: every setting with its default, and the
/// prices and parts worked out by the same rules the game runs.
/// </summary>
internal sealed class WikiPage(string version, IceStorages ice)
{
    private static readonly double[] Widths = [30, 60, 120, 240], GateWidths = [25, 50, 100];
    private static readonly double[] Jumps = [100, 500, 1000, 2000, 3000], Links = [500, 1000, 4000, 8000, 14000]; // (the two sectors furthest apart: 14,172 km)
    private readonly WormholeConfig _rules = new();

    public string Fill(string template)
    {
        JsonObject config = JsonSerializer.SerializeToNode(_rules)!.AsObject(), effects = JsonSerializer.SerializeToNode(new EffectSettings())!.AsObject();
        var places = new Dictionary<string, string>
        {
            ["version"] = version,
            ["drives"] = Drives(),
            ["drive-data"] = DriveData("The three classes", ShipDrive.Classes),
            ["prototech-data"] = DriveData("The three Prototech generators", ShipDrive.Prototechs),
            ["drive-longest"] = LongestJumps(),
            ["cage-ice"] = ice.Of(DriveSize.StationCage),
            ["vessel-ice"] = ice.Of(DriveSize.StationVessel),
            ["power-shares"] = string.Join(", ", ShipDrive.All.Where(d => _rules.For(d.Size).Drive.PowerFactor != 1).Select(d => $"{(d.Name[0] is 'I' ? "an" : "a")} {d.Name} {100 * _rules.For(d.Size).Drive.PowerFactor:0}%")),
            ["ship-power"] = Ships($"Power to open a wormhole and keep it open for {_rules.OpenSeconds:0} seconds, in MWh", Jumps, (km, m) => Two(Quote(km, m).TotalKwh / 1000)),
            ["ship-hold"] = Ships("Each extra minute it stays open, in MWh", Jumps[1..], (km, m) => Two(new PowerPrice(_rules).ToHold(km, m, 60) / 1000)),
            ["ship-coolant"] = Ships("Coolant for one jump: ice in tonnes, or below it the litres of hydrogen you can use instead", Jumps[1..], (km, m) => Coolant(Quote(km, m).Ice, Quote(km, m).Hydrogen)),
            ["gate-open"] = Gates("Power to open a gate, in MWh", (km, m) => One(new PowerPrice(_rules).ToOpenGate(km, m) / 1000)),
            ["gate-power"] = Gates("Power to keep it open, in MW", (km, m) => Whole(new PowerPrice(_rules).ToHoldGate(km, m) / 1000)),
            ["gate-opening"] = Gates("Coolant to open a gate: ice in tonnes, or below it the litres of hydrogen you can use instead", GateOpening),
            ["gate-coolant"] = Gates("Coolant for every hour it stands: ice in tonnes, or below it the litres of hydrogen you can use instead", GateCoolant),
            ["recipes"] = Parts([.. ShipDrive.Classes.Select(d => (d.Name, _rules.Recipes.For(d.Size))), ("Station", _rules.Recipes.For(DriveSize.StationCage))]),
            ["prototech-recipes"] = Parts([.. ShipDrive.Prototechs.Select(d => (d.Name, _rules.Recipes.For(d.Size)))]),
            ["config"] = Settings(SettingNotes.Config, config, "config-"),
            ["config-contents"] = string.Concat(SettingNotes.Config.Select(g => $"<li><a href=\"#config-{Slug(g.Title)}\">{Html(g.Title)}</a></li>")),
            ["effects"] = Settings(SettingNotes.Effects, effects, "effects-"),
        };
        foreach ((string name, JsonNode? value) in config)
            if (value is JsonValue)
                places.TryAdd(name, value.ToJsonString());
        foreach ((string name, string text) in places)
            template = template.Replace("{{" + name + "}}", text);
        if (template.IndexOf("{{", StringComparison.Ordinal) is >= 0 and var left)
            throw new InvalidOperationException("Nothing fills " + template.Substring(left, Math.Min(40, template.Length - left)));
        return template;
    }

    private JumpQuote Quote(double km, double metres) => JumpQuote.For(_rules, km, metres, 0);

    private string GateCoolant(double km, double metres)
    {
        var core = new CoreHeat(_rules);
        double degrees = 3600 * core.HoldingGate(km) * core.GateLoad(km, metres);
        return Coolant(degrees * _rules.IcePerDegree, degrees * _rules.HydrogenPerDegree);
    }

    private string GateOpening(double km, double metres)
    {
        HeatState heat = new CoreHeat(_rules).OpenedGate(km, metres);
        return Coolant(heat.Degrees * heat.Load * _rules.IcePerDegree, heat.Degrees * heat.Load * _rules.HydrogenPerDegree);
    }

    private static string Coolant(double ice, double hydrogen) => $"{ice / 1000:0.0}<br><small>{Math.Round(hydrogen / 100) * 100:N0}</small>";

    private static string Ships(string caption, double[] distances, Func<double, double, string> cell) => Grid(caption, "Wormhole width", distances, Widths, cell);
    private static string Gates(string caption, Func<double, double, string> cell) => Grid(caption, "Gate width", Links, GateWidths, cell);

    private static string Grid(string caption, string across, double[] distances, double[] widths, Func<double, double, string> cell)
    {
        var html = new StringBuilder($"<table class=\"num\"><caption>{Html(caption)}</caption><tr><th scope=\"col\">{across}</th>");
        foreach (double width in widths)
            html.Append($"<th scope=\"col\">{width:0} m</th>");
        html.Append("</tr>");
        foreach (double km in distances)
        {
            html.Append($"<tr><td>{km:N0} km</td>");
            foreach (double width in widths)
                html.Append($"<td>{cell(km, width)}</td>");
            html.Append("</tr>");
        }
        return html.Append("</table>").ToString();
    }

    private string Drives() => $"""
        <table class="pair drives"><tr><th scope="col">Generator</th><th scope="col">Size</th><th scope="col">Reach</th></tr>
        {string.Join("\n", ShipDrive.All.Select(d => $"<tr><td>Wormhole Generator - {d.Name}</td><td>{d.Metres} m, ship</td><td>{Reach(d)}</td></tr>"))}
        <tr><td>Wormhole Station Generator</td><td>Cage 5 x 5 x 5 m, Vessel 5 x 7.5 x 5 m, station</td><td>{(_rules.StationMaxKm > 0 ? $"{_rules.StationMaxKm:N0} km" : "any distance")}, from one station to another</td></tr></table>
        """;

    private string Reach(ShipDrive drive)
    {
        WormholeConfig own = _rules.For(drive.Size);
        return $"{own.Drive.MaxKm:N0} km, with a wormhole up to {own.MaxMouthMetres:0} m wide";
    }

    private string DriveData(string caption, ShipDrive[] drives)
    {
        var html = new StringBuilder($"<table class=\"pair classes\"><caption>{Html(caption)}</caption><tr><th scope=\"col\"></th>");
        foreach (ShipDrive drive in drives)
            html.Append($"<th scope=\"col\">{drive.Name}</th>");
        html.Append("</tr>");
        Row("Made for", d => d.For);
        Row("Good at", d => DriveClass.GoodAt(d.Size));
        Row("Made by", d => d.Maker);
        Row("Wide, high, long", d => d.Metres + " m");
        Rules("Longest jump", own => $"{own.Drive.MaxKm:N0} km");
        Rules("Widest wormhole", own => $"{own.MaxMouthMetres:0} m");
        Rules("Ships up to", own => $"{Math.Floor(own.WidestShip):0} m wide");
        Rules("Time in the tunnel, for 1,000 km", own => $"{own.TripSeconds(1000):0} s");
        Rules("Charges with", own => $"{own.Drive.ChargeMW:0.#} MW");
        Rules("Stores", own => $"{new PowerPrice(own).Store() / 1000:0.##} MWh");
        Rules("From empty to full", own => $"{60 * new PowerPrice(own).Store() / 1000 / own.Drive.ChargeMW:0} min");
        Rules("Cools", own => $"{own.Drive.CoolingPerSecond:0.#} degrees a second");
        Row("Its own ice storage", d => ice.Of(d.Size));
        Row("Conveyor ports", d => d.Ports);
        Row("Parts", d => _rules.Recipes.For(d.Size) is var parts ? $"{parts.Needed.Values.Sum()} + {parts.Finishing.Values.Sum()}" : "");
        return html.Append("</table>").ToString();

        void Rules(string name, Func<WormholeConfig, string> of) => Row(name, d => of(_rules.For(d.Size)));

        void Row(string name, Func<ShipDrive, string> of)
        {
            html.Append($"<tr><td>{name}</td>");
            foreach (ShipDrive drive in drives)
                html.Append($"<td>{Html(of(drive))}</td>");
            html.Append("</tr>");
        }
    }

    private string LongestJumps()
    {
        var html = new StringBuilder("<table class=\"num\"><caption>The longest jump of each, for a ship of a usual width</caption><tr><th scope=\"col\">Generator</th><th scope=\"col\">Trip</th><th scope=\"col\">Power</th><th scope=\"col\">Charging takes</th><th scope=\"col\">Cooling takes</th><th scope=\"col\">Coolant</th></tr>");
        foreach (ShipDrive drive in ShipDrive.All)
        {
            WormholeConfig own = _rules.For(drive.Size);
            JumpQuote jump = JumpQuote.For(own, own.Drive.MaxKm, drive.Usual * own.MouthScale, 0);
            html.Append($"<tr><td>{drive.Name}<br><small>{own.Drive.MaxKm:N0} km, a ship {drive.Usual:0} m wide</small></td><td>{own.InsideSeconds(own.Drive.MaxKm):0} s</td><td>{One(jump.TotalKwh / 1000)} MWh</td>");
            html.Append($"<td>{One(60 * jump.TotalKwh / 1000 / own.Drive.ChargeMW)} min</td><td>{One(jump.Heat.Degrees / own.Drive.CoolingPerSecond / 60)} min</td><td>{Coolant(jump.Ice, jump.Hydrogen)}</td></tr>");
        }
        return html.Append("</table>").ToString();
    }

    private static string Parts((string Name, DriveRecipe Recipe)[] drives)
    {
        var html = new StringBuilder($"<table class=\"num\"><tr><th scope=\"col\">Part</th>{string.Concat(drives.Select(d => $"<th scope=\"col\">{d.Name}</th>"))}</tr>");
        foreach (string part in drives.SelectMany(d => d.Recipe.Needed.Keys.Concat(d.Recipe.Finishing.Keys)).Distinct())
        {
            html.Append($"<tr><td>{Html(part)}</td>");
            foreach ((_, DriveRecipe drive) in drives)
            {
                int needed = drive.Needed.GetValueOrDefault(part), finishing = drive.Finishing.GetValueOrDefault(part);
                html.Append($"<td>{(needed + finishing == 0 ? "" : finishing > 0 ? $"{needed} + {finishing}" : needed)}</td>");
            }
            html.Append("</tr>");
        }
        return html.Append("</table>").ToString();
    }

    private static string Settings(IReadOnlyList<SettingGroup> groups, JsonObject defaults, string prefix)
    {
        var html = new StringBuilder();
        foreach (SettingGroup group in groups)
        {
            html.Append($"<div class=\"group\" id=\"{prefix}{Slug(group.Title)}\"><h3>{Html(group.Title)}</h3><p>{Html(group.About)}</p><dl class=\"settings\">\n");
            foreach (SettingNote note in group.Notes)
                html.Append($"<div class=\"setting\"><dt>{note.Name}<span>{Default(note.Name, defaults[note.Name])}</span></dt><dd>{Html(note.Text)}</dd></div>\n");
            html.Append("</dl></div>\n");
        }
        return html.ToString();
    }

    private static string Default(string name, JsonNode? value) => value switch
    {
        JsonObject drive when drive.ContainsKey("MaxKm") => Html(string.Join(", ", drive.Select(p => $"{p.Key} {p.Value}"))),
        JsonObject => "<a href=\"#parts\">see building costs</a>",
        JsonArray list => Html("[" + string.Join(", ", list.Select(v => v!.ToJsonString())) + "]"),
        _ => Html(value?.ToJsonString() ?? "null"),
    };

    private static string Slug(string title) => string.Join("-", title.ToLowerInvariant().Split([' ', ','], StringSplitOptions.RemoveEmptyEntries));
    private static string Html(string text) => WebUtility.HtmlEncode(text);
    private static string Two(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string One(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    private static string Whole(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
}
