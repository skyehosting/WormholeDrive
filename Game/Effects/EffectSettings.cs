namespace WormholeDrive.Game.Effects;

/// <summary>How the wormhole looks and sounds on this PC. Read from effects.json while the game runs, so it can be tuned in flight.</summary>
public sealed class EffectSettings
{
    /// <summary>Multiplies the glow of the mouths and the tunnel.</summary>
    public float Brightness { get; set; } = 1f;
    /// <summary>How bright the tunnel's clouds and its blue are, 0 to 10.</summary>
    public float TunnelGlow { get; set; } = 1f;
    /// <summary>The light of the tunnel streaming back along ships in it, 0 to 10. 0 turns it off.</summary>
    public float HullLight { get; set; } = 1f;
    /// <summary>The faint streamers of wind off the back corners of your ship in the tunnel, 0 to 3. 0 turns them off.</summary>
    public float Streamers { get; set; } = 1f;
    /// <summary>
    /// The tunnel as one strand of a web: in the Classic style side branches open in its walls and now and then the ride banks hard
    /// into one; in the Citizen style its wall is carved with funnels. false draws the tunnel without them. Counts only with
    /// WebFromServer false, or on a server that doesn't say.
    /// </summary>
    public bool TunnelBranches { get; set; } = true; // (on as it comes, to be seen: the operator, 21 Dec)
    /// <summary>How much of that web shows, 0 to 5: how many branches or funnels. 0 is the same as TunnelBranches false.</summary>
    public float TunnelWeb { get; set; } = 1f;
    /// <summary>How the tunnel looks on this PC: Server (as the server sets it), Classic or Citizen. Set in the drive panel's Visuals too. Citizen is held back (TunnelRoute.CitizenReleased).</summary>
    public string TunnelStyle { get; set; } = "Server";
    /// <summary>After a trip, puts what is docked to your ship back in its place in this player's own game (by LordXaosa). Only in a game that runs its server itself.</summary>
    public bool DockedShipRepair { get; set; }
    /// <summary>How finely the Citizen tunnel is drawn: Auto (all of it, less while the graphics card can't keep up), High or Low. Set in the drive panel's Visuals too.</summary>
    public string TunnelDetail { get; set; } = "Auto";
    /// <summary>How often the graphics card works out the Citizen tunnel's picture: Auto (Full, and Half once the graphics card can't keep up; always Half with TunnelDetail Low), Full (for every pixel) or Half (for every two side by side).</summary>
    public string TunnelShading { get; set; } = "Auto";
    /// <summary>
    /// The web as the server sets it (its TunnelWeb and TunnelWebDensity) rather than TunnelBranches and TunnelWeb above. Where a server
    /// doesn't say (one older than 0.8.27), those above count. Set in the drive panel's Visuals too.
    /// </summary>
    public bool WebFromServer { get; set; } = true;
    /// <summary>0 turns the lights that mouths cast off.</summary>
    public float LightStrength { get; set; } = 1f;
    public float Volume { get; set; } = 1f;
    /// <summary>Show a notice in the game when a newer release is out (looked for on GitHub every twelve hours).</summary>
    public bool CheckForUpdates { get; set; } = true;
    /// <summary>As you fly up to a wormhole somebody opened: how far it leads, and that they can shut it while you are inside.</summary>
    public bool EntryNotes { get; set; } = true;
    /// <summary>How many signatures the HUD shows at a time.</summary>
    public int SignatureMarks { get; set; } = 5;
    /// <summary>On how many trips you have been told that switching your own drive off shuts its tunnel. It is said three times, then no more.</summary>
    public int SwitchNotesSeen { get; set; }
    /// <summary>Red, green and blue, 0 to 1.</summary>
    public float[] Colour { get; set; } = [0.316f, 0.648f, 1f];
    /// <summary>How hard space bends round a wormhole as it tears open, pulling the stars behind it into arcs, 0 to 2. 0 keeps only the gentle bending round its rim.</summary>
    public float TearBend { get; set; } = 1f;
    /// <summary>Thin streaks of dark dust drawn in out of the space round an entrance, 0 to 2. 0 turns them off.</summary>
    public float Dust { get; set; } = 0f; // (off unless asked for: the operator, 21 Dec)
    /// <summary>How much the view kicks wider as you pass a mouth and while you race through the tunnel, 0 to 2. 0 keeps your own field of view.</summary>
    public float ViewStretch { get; set; } = 1f;
    /// <summary>How much the view shakes: in the tunnel, as you pass a mouth, and near one that tears open or falls shut, 0 to 3. 0 keeps it still.</summary>
    public float Rumble { get; set; } = 1f;
    /// <summary>Light, uneven bumps of the view now and then while you travel in a tunnel, 0 to 3. 0 keeps it to the steady rumble.</summary>
    public float TunnelBumps { get; set; } = 1f;
    /// <summary>How hard the wave a collapsing wormhole sends out shakes the view as it reaches you, 0 to 3. 0 = only the old knock as it ends.</summary>
    public float ShockHit { get; set; } = 1f;
    /// <summary>The world darkens as you near a wormhole, as if its light were drawn into it; the wormhole itself keeps its light.</summary>
    public bool DarkenNear { get; set; } = true;
    /// <summary>How far from a wormhole's opening the darkening begins, in its radii (1 to 50).</summary>
    public float DarkenFrom { get; set; } = 6f;
    /// <summary>How much of the light is gone at its horizon, 0 to 0.9.</summary>
    public float DarkenMost { get; set; } = 0.3f; // (0.8 at first; "a little less dark, up to 30%": the operator, 21 Dec)
    /// <summary>A hush before a wormhole tears open nearby: the game's other sounds dip for half a second, then its crack breaks it.</summary>
    public bool SilenceBeforeTear { get; set; } = true;
    /// <summary>Now and then, with one of the tunnel's light bumps, the ship's hull groans and scrapes: the game's own metal sounds, quietly.</summary>
    public bool HullStrain { get; set; } = true;
    /// <summary>The lights of ships near a wormhole flicker and dim as it tears open (if its drive's panel allows it). false keeps them steady on this PC.</summary>
    public bool LightFlicker { get; set; } = true;
    /// <summary>The faint blue light as you pass a mouth, 0 to 2. Lower it if flashes bother you.</summary>
    public float Flash { get; set; } = 1f;
    /// <summary>Draws wormholes into the scene itself first, so nothing on their far side is left in the picture, not even by a station's shield.</summary>
    public bool HideOutside { get; set; } = true;
    /// <summary>
    /// How long the sky drawn in an exit takes to fade once the ship is back in the world, in seconds: what stands on the far side
    /// (stations, asteroids, ships) seems to fade in out of it. Near the opening it is gone in any case.
    /// </summary>
    public float ExitFade { get; set; } = 0.9f;
    /// <summary>Leaves out the markers on the screen (places, signals, ore) while the player is in a wormhole: they fade out as the player passes through its opening, and back in at the exit.</summary>
    public bool HideMarkers { get; set; } = true;
    /// <summary>A sign at the top of the screen while the player's ship is on course for the back of a wormhole, in time to turn round (BackWarning).</summary>
    public bool BackWarning { get; set; } = true;
    /// <summary>Ships that go through a wormhole just ahead of the player, or just behind, are seen flying on all the way, though the server takes them in one by one.</summary>
    public bool ShipsFlyOn { get; set; } = true;
    /// <summary>How far round the exit this game loads the world while you are still in the tunnel, in km. 0 turns that off.</summary>
    public float LoadAheadKm { get; set; } = 4f;
    /// <summary>Steps of the march through the clouds, 8 to 64. Lower it if wormholes cost too many frames.</summary>
    public int Steps { get; set; } = 28;
    /// <summary>Uses the game's own safe-zone material instead of our cloud shader. For graphics problems.</summary>
    public bool SimpleMaterial { get; set; }
    /// <summary>
    /// Measures what wormholes cost on this PC: they blink once a second while you look at one or fly through it, until there is
    /// enough to go by. The result is in benchmark.txt beside this file.
    /// </summary>
    public bool Benchmark { get; set; }
    /// <summary>Whether what each setting does is written into the file, above it (SettingNotes).</summary>
    public bool Comments { get; set; } = true;

    /// <summary>
    /// Whether a file from before WebFromServer had a web of the player's own: TunnelBranches or TunnelWeb set to something else than
    /// they come as. Then WebFromServer goes in false, and what they chose stays what they see (an update never changes a setting).
    /// </summary>
    public static bool OwnWebIn(string json)
    {
        try
        {
            using var text = System.Text.Json.JsonDocument.Parse(json, new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (text.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                return false;
            bool own = false, told = false;
            foreach (var p in text.RootElement.EnumerateObject())
            {
                if (p.Name.Equals(nameof(WebFromServer), StringComparison.OrdinalIgnoreCase))
                    told = true;
                else if (p.Name.Equals(nameof(TunnelBranches), StringComparison.OrdinalIgnoreCase))
                    own |= p.Value.ValueKind == System.Text.Json.JsonValueKind.False;
                else if (p.Name.Equals(nameof(TunnelWeb), StringComparison.OrdinalIgnoreCase))
                    own |= p.Value.ValueKind != System.Text.Json.JsonValueKind.Number || !p.Value.TryGetDouble(out double v) || v != 1;
            }
            return own && !told;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    /// <summary>A copy to change, leaving this one as it is.</summary>
    public EffectSettings Copy()
    {
        var copy = (EffectSettings)MemberwiseClone();
        copy.Colour = (float[])Colour.Clone();
        return copy;
    }

    /// <summary>The file as it is written for the player.</summary>
    public string ToJson(System.Text.Json.JsonSerializerOptions format) => Comments
        ? Rules.CommentedJson.Write(this, Rules.SettingNotes.Effects, $"WormholeDrive: how wormholes look and sound on this PC.\nRead again within 3 seconds of saving. Everything is explained at {Rules.SettingNotes.Wiki}", format)
        : System.Text.Json.JsonSerializer.Serialize(this, format);

    /// <summary>Holds every number inside what the picture can take, whatever was typed.</summary>
    public EffectSettings Sane()
    {
        var d = new EffectSettings();
        Brightness = In(Brightness, 0.01f, 20, d.Brightness);
        TunnelGlow = In(TunnelGlow, 0, 10, d.TunnelGlow);
        HullLight = In(HullLight, 0, 10, d.HullLight);
        Streamers = In(Streamers, 0, 3, d.Streamers);
        TunnelWeb = In(TunnelWeb, 0, Rules.TunnelRoute.MostWeb, d.TunnelWeb);
        TunnelStyle = string.Equals(TunnelStyle?.Trim(), Rules.TunnelRoute.AsServer, StringComparison.OrdinalIgnoreCase) || TunnelStyle == null
            ? Rules.TunnelRoute.AsServer : Rules.TunnelRoute.Style(TunnelStyle);
        TunnelDetail = Rules.TunnelDetail.Named(TunnelDetail);
        TunnelShading = Rules.TunnelShading.Named(TunnelShading);
        TearBend = In(TearBend, 0, 2, d.TearBend);
        Dust = In(Dust, 0, 2, d.Dust);
        LightStrength = In(LightStrength, 0, 10, d.LightStrength);
        Volume = In(Volume, 0, 2, d.Volume);
        ViewStretch = In(ViewStretch, 0, 2, d.ViewStretch);
        Rumble = In(Rumble, 0, 3, d.Rumble);
        SignatureMarks = Math.Clamp(SignatureMarks, 0, 50);
        SwitchNotesSeen = Math.Clamp(SwitchNotesSeen, 0, 1000);
        TunnelBumps = In(TunnelBumps, 0, 3, d.TunnelBumps);
        DarkenFrom = In(DarkenFrom, 1, 50, d.DarkenFrom);
        DarkenMost = In(DarkenMost, 0, 0.9f, d.DarkenMost);
        ShockHit = In(ShockHit, 0, 3, d.ShockHit);
        Flash = In(Flash, 0, 2, d.Flash);
        ExitFade = In(ExitFade, 0, 10, d.ExitFade);
        LoadAheadKm = In(LoadAheadKm, 0, 20, d.LoadAheadKm);
        Steps = Math.Clamp(Steps, 8, 64);
        Colour = Colour is { Length: 3 } c ? c.Select((v, i) => In(v, 0, 1, d.Colour[i])).ToArray() : d.Colour;
        return this;
    }

    private static float In(float value, float low, float high, float otherwise) => float.IsFinite(value) ? Math.Clamp(value, low, high) : otherwise;
}
