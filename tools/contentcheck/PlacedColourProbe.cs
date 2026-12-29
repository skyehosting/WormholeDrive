using System.ComponentModel; using System.Reflection; using Keen.Game2.Client.GameSystems.BlockPlacement.BlockPlacer; using Keen.Game2.Simulation.GameSystems.BlockPlacement; using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils; using Keen.VRage.Multiplayer.Utils;
/// The plugin's colour for a block about to be placed (Game/Client/PlacedColour.cs), tried on what the game's placer makes of each of our drives and of a block of the game's:
/// a drive with a model of ours comes in its own, until the player has picked one while they hold it; every other block keeps what the palette gave it.
static class PlacedColourProbe {
  static readonly ColorHSV Palette = new(0.575f, 0.95f, 0.65f, 1);
  public static void Run() {
    try {
      var plugin = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("WormholeDrive.Game.Client.PlacedColour") != null); var way = plugin.GetType("WormholeDrive.Game.Client.PlacedColour"); SwitchOn(plugin);
      var own = ((System.Collections.IEnumerable)plugin.GetType("WormholeDrive.Rules.ShipColours").GetField("Own").GetValue(null)).Cast<object>().ToDictionary(p => p.GetType().GetProperty("Key").GetValue(p).ToString(), p => (ColorHSV)p.GetType().GetProperty("Value").GetValue(p));
      foreach (var drive in OurDrive.All) { drive.Load(out PrefabDefinition server, out _); Look(way, drive.Name, server, own.TryGetValue(drive.Size, out ColorHSV colour) ? colour : null, drive.Mirror || drive.Core); }
      var reactor = Singleton<DefinitionManager>.Instance.GetDefinitionsOfTypeAndDescendants<PrefabDefinition>().First(p => p.DebugName.Contains("Reactor750_Server")); Look(way, "a reactor of the game's", reactor, null, false);
    } catch (Exception e) { Console.WriteLine("FAIL|colour of placed blocks: " + e.ToString()[..Math.Min(1500, e.ToString().Length)]); }
  }
  static void Look(Type way, string name, PrefabDefinition prefab, ColorHSV? own, bool ours) {
    object Do(string what, params object[] with) => way.GetMethod(what, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, with); var wrong = new List<string>();
    void Expect(string when, ColorHSV? got, ColorHSV want) { if (got is not { } g || Math.Abs(g.H - want.H) + Math.Abs(g.S - want.S) + Math.Abs(g.V - want.V) > 1e-6f) wrong.Add($"{when} it is {got}, not {want}"); }
    if (ours != own.HasValue) wrong.Add(ours ? "it has no colour of its own" : "it has one of its own"); ColorHSV first = own ?? Palette;
    way.GetField("_picked", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
    var preview = Bundle(prefab); Do("Loads"); Do("OnShip", preview, null); Do("Loaded"); Expect("in the preview", Colour(preview.Bundle), first);
    var pasted = Bundle(prefab); Do("OnShip", pasted, null); Expect("pasted", Colour(pasted.Bundle), Palette);
    var ship = Bundle(prefab).Bundle; way.GetField("_building", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true); Do("OnItsOwn", (Detached<EntityBundle>)ship); Do("Built"); Expect("on a new ship", Colour(ship), first);
    var held = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(BlockPlacerPerPlayerData)); Do("OtherColour", held, new PropertyChangedEventArgs("PaletteIndex"));
    var picked = Bundle(prefab); Do("Loads"); Do("OnShip", picked, null); Do("Loaded"); Expect("once a colour is picked", Colour(picked.Bundle), Palette);
    Console.WriteLine(wrong.Count == 0 ? $"COLOUR OK {name}: comes in {(own == null ? "the palette's" : "its own")}, takes the one that is picked, a pasted one keeps its own" : $"FAIL|colour of {name}: {string.Join("; ", wrong)}");
  }
  /// As the game's placer makes it (BlockPlacerEntityComponent.LoadUpdatedBlockToPreview): a new grid with the block in it, in the palette's colour.
  static BlockPlacerEntityBundle Bundle(PrefabDefinition prefab) {
    var grid = Singleton<DefinitionManager>.Instance.GetDefinitionsOfTypeAndDescendants<BlockPlacerEntityComponentDefinition>().First(d => d.DefaultPrefabServerGrid != null).DefaultPrefabServerGrid.Get(); var block = prefab.Get();
    block.OB<CubeBlockComponent, CubeBlockObjectBuilder>().Color = Palette; grid.OB<HierarchyComponent, HierarchyComponentObjectBuilder>().AddChild(block);
    var all = new BlockPlacerEntityBundle(new EntityBundle(), block.Definition<CubeBlockComponent, CubeBlockDefinition>().BoundingBox); all.Add(grid, null, isRoot: true); all.Add(block, null); return all;
  }
  static ColorHSV? Colour(EntityBundle bundle) => bundle.Builders[bundle.Roots].OB<CubeBlockComponent, CubeBlockObjectBuilder>().Color;
  /// Nothing is patched here: only so that the plugin's code runs at all.
  static void SwitchOn(Assembly plugin) {
    string beside = Path.GetDirectoryName(plugin.Location); System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context, name) => File.Exists(Path.Combine(beside, name.Name + ".dll")) ? context.LoadFromAssemblyPath(Path.Combine(beside, name.Name + ".dll")) : null;
    var hooks = plugin.GetType("WormholeDrive.Game.Hooks").GetField("OwnColours"); var kind = hooks.FieldType; var feature = hooks.GetValue(null) ?? kind.GetMethod("Define").Invoke(null, ["tried out", Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(kind), typeof(PlacedColourProbe).GetMethod("Nothing", BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(kind)), Array.CreateInstance(kind, 0)]);
    kind.GetProperty("On").GetSetMethod(true).Invoke(feature, [true]); hooks.SetValue(null, feature);
  }
  static void Nothing<T>(T _) { }
}
