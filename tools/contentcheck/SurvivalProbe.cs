using Keen.Game2.Simulation.WorldObjects.Items; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Serialization; using Keen.VRage.Library.Utils;
/// A blueprint of a full, hot drive with an open gate and ice in its storage, made ready for survival by the game's own code (GameModeSessionComponent.PrepareForSpawn
/// runs this over every paste, blueprint and projection there): what must come out empty, and what the player has set must stay.
static class SurvivalProbe {
  static readonly Dictionary<string, object> Goes = new() { ["StoredKj"] = 5e6, ["CooldownLeft"] = 30f, ["Heat"] = 700.0, ["HeatClimb"] = 4.0, ["HeatTripped"] = true, ["HeatLoad"] = 3.0, ["GateOpen"] = true, ["PartnerId"] = "other" };
  static readonly Dictionary<string, object> Stays = new() { ["JumpKm"] = 777f, ["GateMetres"] = 40f, ["GateId"] = "mine;failsafe=off;size=4", ["CloseBehind"] = true, ["OpenSeconds"] = 45f, ["Coolant"] = "Ice" };

  public static void Run() {
    var prefabs = Singleton<DefinitionManager>.Instance.GetPostProcessor<DefaultPrefabsPostProcessor>();
    foreach (var (name, id, holds) in OurDrive.All.Select(d => (d.Size.ToLower(), d.Server, d.Ice)))
      try {
        if (!Singleton<DefinitionManager>.Instance.TryGetDefinition(id, out PrefabDefinition prefab)) { Console.WriteLine($"FAIL|blueprint of a {name} drive: its prefab is missing"); continue; }
        var block = prefab.Get(); object ours = Ours(block), fresh = Ours(prefabs.GetDefaultOBFor(block.Definition));
        if (ours == null || fresh == null) { Console.WriteLine($"FAIL|blueprint of a {name} drive: no data of ours in {(ours == null ? "it" : "the default block: a paste in survival would fail")}"); continue; }
        foreach (var (field, value) in Goes.Concat(Stays)) Field(ours, field).SetValue(ours, value);
        if (holds > 0) Storage(block).Items.Add(new() { Definition = Ice, Amount = holds });
        Keen.Game2.Simulation.GameSystems.Player.SurvivalClearing.RunOn(prefabs, (IAccessible)block);
        ours = Ours(block);
        var wrong = Goes.Keys.Where(f => !Equals(Field(ours, f).GetValue(ours), Field(fresh, f).GetValue(fresh))).Select(f => f + " is kept: " + Field(ours, f).GetValue(ours))
          .Concat(Stays.Where(s => !Equals(Field(ours, s.Key).GetValue(ours), s.Value)).Select(s => s.Key + " is lost")).ToList();
        if (holds > 0 && Storage(block)?.Items is not { Count: 0 }) wrong.Add("the ice in its storage comes along");
        Console.WriteLine(wrong.Count == 0 ? $"BLUEPRINT OK {name}: charge, heat and gate as in a new block{(holds > 0 ? ", its storage empty" : "")}, all settings kept" : $"FAIL|blueprint of a {name} drive: {string.Join(", ", wrong)}");
      }
      catch (Exception e) { Console.WriteLine($"FAIL|blueprint of a {name} drive: {e.ToString()[..Math.Min(1500, e.ToString().Length)]}"); }
  }
  static ItemDefinition Ice => Singleton<DefinitionManager>.Instance.TryGetDefinition(new Guid("6ae64849-8c10-4341-88da-dbe385cbb3bb"), out ItemDefinition ice) ? ice : throw new Exception("the game has no ice under this ID any more");
  static InventoryObjectBuilder Storage(Keen.VRage.DCS.ObjectBuilders.EntityObjectBuilder block) => block.ObjectBuilders.OfType<InventoryObjectBuilder>().SingleOrDefault();
  static object Ours(Keen.VRage.DCS.ObjectBuilders.EntityObjectBuilder block) => block.ObjectBuilders.Cast<object>().FirstOrDefault(o => o?.GetType().Name == "WormholeDriveObjectBuilder");
  static System.Reflection.FieldInfo Field(object ours, string name) => ours.GetType().GetField(name) ?? throw new Exception("no field " + name);
}
