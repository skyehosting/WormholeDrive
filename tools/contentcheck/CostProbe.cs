using Keen.VRage.DCS.ObjectBuilders; using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils;
/// What a server's config asks for is what a block costs from then on, also in the next world: for one with other mods the game makes all its definitions anew.
static class CostProbe {
  const string Asked = "{ \"Recipes\": { \"Small\": { \"Needed\": { \"Steel Plate\": 30, \"Motor\": 10 }, \"Finishing\": { \"Glass\": 10 } } } }";

  public static void Run(Action anew) {
    var costs = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("WormholeDrive.Game.BlockCosts")).FirstOrDefault(t => t != null);
    if (costs == null) { Console.WriteLine("FAIL|costs: the plugin isn't loaded"); return; }
    var config = costs.Assembly.GetType("WormholeDrive.Rules.WormholeConfig");
    var parse = config.GetMethods().Single(m => m.Name == "Parse" && m.GetParameters().Length == 1);
    void Use(string json) => costs.GetMethod("Apply").Invoke(null, new[] { config.GetProperty("Recipes").GetValue(parse.Invoke(null, new object[] { json })) });
    var first = Small();
    Use(Asked);
    Say("from the config", first);
    anew();
    var next = Small();
    if (ReferenceEquals(first, next)) Console.WriteLine("FAIL|cost in the next world: its definitions weren't made anew, so nothing was tried");
    Use(Asked);
    Say("in the next world", next);
    Use("{}");
  }

  static CubeBlockDefinition Small() {
    Singleton<DefinitionManager>.Instance.TryGetDefinition(new Guid("6d3463ab-a799-51eb-af2d-65174a75a7ae"), out PrefabDefinition small);
    return small.Composition.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>();
  }

  static void Say(string when, CubeBlockDefinition now) =>
    Console.WriteLine($"{(now.Items.Length == 3 && now.TotalItemAmount == 50 && now.OptionalItemAmount == 10 && now.MinFunctionalBuildProgress is > 0.79f and < 0.81f ? "COST OK" : "FAIL|cost")} {when}: {now.Items.Length} kinds, {now.TotalItemAmount} parts, works at {now.MinFunctionalBuildProgress:0.000}");
}
