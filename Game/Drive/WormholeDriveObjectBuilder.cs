using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Library.Serialization;

namespace WormholeDrive.Game.Drive;

/// <summary>
/// What a wormhole drive keeps in the save. What is marked with <c>RestoreInSurvival</c> the game sets back to what a new block has where
/// a blueprint, a paste or a projection is built in survival, as it does with what is in its own batteries: a full drive can't be copied,
/// nor a hot one cooled that way. Saves, and a ship that falls apart, don't go by there and keep it all.
/// <para>These are the fields of 0.8.32, and there will never be one more or one less: a world with a field that the plugin doesn't have doesn't
/// load at all, in whichever version that is. A new setting goes behind the name (Rules/SavedName.cs).</para>
/// </summary>
[Serialize]
public partial class WormholeDriveObjectBuilder
{
    public float JumpKm = 500f;
    public float GateMetres = 25f;
    /// <summary>Stable name of this drive, for station gates to find each other after a reload, and behind it the settings that 0.8.32 has no field for.</summary>
    public string GateId = "";
    /// <summary>The station drive this one is linked to, by the whole name it is saved under itself, kept while the gate is open.</summary>
    [RestoreInSurvival]
    public string PartnerId = "";
    [RestoreInSurvival]
    public bool GateOpen;
    /// <summary>The drive's own charge, kJ.</summary>
    [RestoreInSurvival]
    public double StoredKj;
    [RestoreInSurvival]
    public float CooldownLeft;
    /// <summary>Where a station's gate stands against the drive (Rules/GatePlace.cs).</summary>
    public float GateRight;
    public float GateUp;
    public float GateAhead;
    public float GateTurn;
    /// <summary>The heat of its core (Rules/CoreHeat.cs).</summary>
    [RestoreInSurvival]
    public double Heat;
    [RestoreInSurvival]
    public double HeatClimb;
    [RestoreInSurvival]
    public bool HeatTripped;
    /// <summary>How much coolant a degree of it takes.</summary>
    [RestoreInSurvival]
    public double HeatLoad = 1;
    /// <summary>How long its wormholes stand open, in seconds; 0: as the server's rules have it.</summary>
    public float OpenSeconds;
    /// <summary>They close behind the first ship through.</summary>
    public bool CloseBehind;
    /// <summary>What cools it: "Ice" or "Hydrogen"; empty while nobody has chosen and neither was found aboard.</summary>
    public string Coolant = "";
    /// <summary>It doesn't turn to the other one when that runs out.</summary>
    public bool NoBackupCoolant;
    /// <summary>Ship lights near its wormholes stay steady as they tear open (kept the other way round, so that drives of older saves flicker).</summary>
    public bool NoLightFlicker;
    /// <summary>Which alarm it sounds (Rules/AlarmSounds.cs).</summary>
    public string Alarm = "";
}
