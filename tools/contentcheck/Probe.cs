using Keen.VRage.Core.EngineComponents; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils; using Keen.VRage.Library.Filesystem; using Keen.VRage.Library.Localization;
using Keen.VRage.DCS.ObjectBuilders; using Keen.Game2.Simulation.StreamedUI.Categories; using Keen.Game2.Simulation.GameSystems.Progression; using Keen.Game2.Client.UI.TerminalScreen.GScreen; using Keen.Game2.Client.UI.TerminalScreen.GScreen.CentralPanel;
static class Probe {
  static readonly Guid Kind = new("7c8287e9-245d-528a-a52e-08caaf6c47f5"), Icon = new("16613c85-ff2f-5902-9fea-b1f0e0acc9b9"), Power = new("c669c459-2221-5805-8a6e-1c88c00051d0"), ServerPrefab = new("79b66adb-326f-5271-8891-5c82d8894afb"), ClientPrefab = new("c0e949ea-d2ab-5c3d-bc64-085889734dec"), Unlock = new("c7b8e669-e76b-4edb-aa18-8067d0340b96"), Group = new("4d56007b-e484-45a4-bf78-8e0226d535aa"), Ours = new("66328f18-49d0-5cce-8151-df9fec7b4a77"), Prototechs = new("abf40f95-d07d-5f9c-8634-0d05e9ae7d12"), Stations = new("7c780a16-85f1-585b-ba19-fbb5ebf23085");
  public static void Merged(DefinitionSetManagerEngineComponent m) {
    foreach (var s in m.AvailableDefinitionSets) {
      var t = m.GetDefinitionLocator(s).GetDefinitionsAsync(); var d = t.GetAwaiter().GetResult();
      Console.WriteLine($"  {s}: {d.Count} definitions");
      foreach (var g in new[] { Kind, Power, Unlock }) if (d.TryGetValue(g, out var x)) Console.WriteLine($"    {g} {x.Type.Name} partial={x.PartialKind} flags={x.Flags} prio=[{string.Join(",", x.PriorityOverrides)}] partials={x.PartialDefinitions.Length}");
      foreach (var g in new[] { "e5a38bd7-892b-46b3-a4ac-e8bc4f3f2a3c" }) if (d.TryGetValue(new Guid(g), out var x)) Console.WriteLine($"    jumpdrive rotor1 model def in {s}");
    }
    var cc = Singleton<FileSystem>.Instance.ContentCache;
    Console.WriteLine("  icon -> " + (cc.TryTranslateResourceHandle(new ResourceHandle(in Icon), out var fh) ? fh.ToString() + " exists=" + fh.Exists() : "MISSING"));
  }
  public static void Core() { TextManager tm = Singleton<TextManager>.Instance; tm.InitializeBaseCulture(); Console.WriteLine("  text WormholeDrive = '" + tm.GetText(LocKey.FromString("WormholeDrive")) + "', vanilla GravityGenerator = '" + tm.GetText(LocKey.FromString("GravityGenerator")) + "'"); }
  static void Block() {
    var dm = Singleton<DefinitionManager>.Instance;
    if (!dm.TryGetDefinition(ServerPrefab, out Keen.VRage.Core.Game.Definitions.PrefabDefinition sp)) return;
    var cube = sp.Composition.TryGetDefinition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>();
    Console.WriteLine($"  block '{cube.UIData.Name}' size={cube.DisplaySize} pcu={cube.PCU} kind={cube.BlockKind?.Name} items={string.Join("; ", cube.Items.Select(i => i.Item.DebugName + " x" + i.Amount))}");
    foreach (var m in cube.GetType().GetProperties().Where(x => x.Name.Contains("Occup") || x.Name.Contains("Mass") || x.Name.Contains("Health") || x.Name.Contains("Bound"))) { try { Console.WriteLine("    " + m.Name + " = " + m.GetValue(cube)); } catch { } }
    foreach (var (name, id) in new[] { ("server", ServerPrefab), ("client", ClientPrefab) }) {
      if (!dm.TryGetDefinition(id, out Keen.VRage.Core.Game.Definitions.PrefabDefinition pf)) { Console.WriteLine("  " + name + " prefab MISSING"); continue; }
      Console.WriteLine("  " + name + " components: " + string.Join(", ", pf.Composition.Types.Select(t => t.Name)));
      Console.WriteLine("  " + name + " drive component present=" + pf.Composition.Types.Any(t => t.FullName == "WormholeDrive.Game.Drive.WormholeDriveComponent"));
    }
    Console.WriteLine("  unlocked at start in survival=" + dm.GetPostProcessor<ProgressionInitialUnlockPostProcessor>().AllBlocks.Contains(sp.Composition));
    dm.TryGetDefinition(Group, out BlockGroupDefinition g); Console.WriteLine("  subcategories: " + string.Join(", ", g.Subcategories.Select(x => x.Name + " tiles=" + x.Tiles.Length)));
  }
  /// What players type to find our generators ("drive" and "jump" are what they were called before, and what the game calls its own), and which tile each has to bring: the three classes', their Prototechs', the station's.
  static readonly (string Search, bool Classes, bool Prototech, bool Station)[] Words = [("wormhole", true, true, true), ("generator", true, true, true), ("wormhole generator", true, true, true), ("drive", true, true, true), ("jump", true, true, true), ("jump drive", true, true, true), ("wormhole drive", true, true, true),
    ("performance", true, true, false), ("industrial", true, true, false), ("military", true, true, false), ("prototech", false, true, false), ("prototech military", false, true, false), ("station", false, false, true), ("cage", false, false, true), ("vessel", false, false, true), ("gravity", false, false, false)];
  /// Whether the game's own search box, with this typed into it, shows a tile that goes by these names.
  static bool Finds(string typed, string names) {
    object Bare(Type t) => System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t); const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var box = (CentralPanelControlsViewModel)Bare(typeof(CentralPanelControlsViewModel)); typeof(CentralPanelControlsViewModel).GetField("_searchQuery", Own).SetValue(box, typed);
    var tile = (TileModel)Bare(typeof(BlockGroupTileModel)); typeof(TileModel).GetProperty("SearchNames").SetValue(tile, names); return box.SearchFunc(tile);
  }
  /// What the G menu does (GScreen BlockGroupTileModel): a tile per group, searched by the group's name and the block names of its first kind.
  public static bool Menu() {
    var dm = Singleton<DefinitionManager>.Instance; var tm = Singleton<TextManager>.Instance; bool good = true;
    string NamesOf(BlockGroupDefinition t) => tm.GetText(t.Name) + " " + string.Join(" ", t.BlockKinds[0].Blocks.Select(b => b.Definition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>().UIData.Name.ToString()));
    var tiles = dm.GetDefinitionsOfTypeAndDescendants<CategoryDefinition>().SelectMany(c => c.Subcategories.SelectMany(s => s.Tiles.OfType<BlockGroupDefinition>().Where(t => t.BlockKinds.Length > 0 && t.BlockKinds[0].Blocks.Length > 0).Select(t => (Where: tm.GetText(c.Name) + " > " + tm.GetText(s.Name), Tile: t)))).ToList();
    foreach (var (search, classes, prototech, station) in Words) {
      var hits = tiles.Where(t => Finds(search, NamesOf(t.Tile))).ToList(); bool Hit(Guid tile) => hits.Any(h => h.Tile.Guid == tile);
      Console.WriteLine($"  search '{search}': " + string.Join("; ", hits.Select(h => h.Where + " > " + tm.GetText(h.Tile.Name).Replace("\n", " | "))));
      if ((Hit(Ours), Hit(Prototechs), Hit(Stations)) != (classes, prototech, station)) { Console.WriteLine($"FAIL|'{search}' in the G menu finds the wrong tiles"); good = false; }
    }
    foreach (OurDrive drive in OurDrive.All) {
      if (!drive.Load(out var server, out _)) { good = false; continue; }
      var kind = server.Composition.TryGetDefinition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>()?.BlockKind;
      bool there = tiles.Any(t => t.Tile.BlockKinds.Contains(kind)), open = dm.GetPostProcessor<ProgressionInitialUnlockPostProcessor>().AllBlocks.Contains(server.Composition);
      Console.WriteLine($"  {drive.Name}: {(there ? "in the menu" : "not in the menu")}, {(open ? "can be built from the start" : drive.Standby ? "on standby" : "LOCKED in survival")}"); good &= open != drive.Standby && there == drive.InMenu;
      string own = tm.GetText(kind.Description), terminal = kind.BlockGroups.FirstOrDefault()?.BlockKinds.FirstOrDefault()?.Description is { } text ? tm.GetText(text) : ""; // (as the game's own terminal looks it up: ControlPanelViewModel)
      if (terminal != own || own.Length < 60 || own.Contains("Description")) { Console.WriteLine($"FAIL|the terminal says of {drive.Name}: '{terminal}'"); good = false; }
      else Console.WriteLine($"    in a terminal: {terminal}");
    }
    dm.TryGetDefinition(Group, out BlockGroupDefinition g); good &= g.BlockKinds.Length == 1; // the gravity generator's tile is its own again
    Console.WriteLine(good ? "G MENU OK" : "FAIL|the block can't be found in the G menu"); return good;
  }
  /// What the dark passage asks the game for (Game/Server/DarkPassage.cs).
  static void Blast() {
    var dm = Singleton<DefinitionManager>.Instance;
    bool a = dm.TryGetDefinition(new Guid("613fb81e-fe8d-40a7-9058-61c93c7cca4a"), out Keen.Game2.Simulation.GameSystems.Explosions.ExplosionDefinition blast);
    bool b = dm.TryGetDefinition(new Guid("84bbadcf-c97b-4a26-81b2-941d35e4dd3b"), out Keen.VRage.DCS.Definitions.EntityCompositeDefinition look);
    Console.WriteLine(a && b && blast.CollisionMaterial == null ? $"BLASTS OK: {blast.ExplosionRadius} m, wave x{blast.BlastWaveCoefficient}, {look.DebugName}" : $"FAIL|the small warhead: blast={a} look={b} material={blast?.CollisionMaterial}");
  }
  static void Jump() {
    var dm = Singleton<DefinitionManager>.Instance; var cc = Singleton<FileSystem>.Instance.ContentCache;
    foreach (var d in dm.GetDefinitionsOfTypeAndDescendants<Definition>()) if (cc.TryTranslateResourceHandle(new ResourceHandle(d.Guid), out var f) && f.Path.Contains("jumpdrive", StringComparison.OrdinalIgnoreCase)) Console.WriteLine($"  JD {d.Guid} {d.GetType().Name} {f.GetName()}");
  }
  public static void World() { Jump(); Block(); Menu(); Blast();
    var dm = Singleton<DefinitionManager>.Instance;
    Console.WriteLine("  kind found=" + dm.TryGetDefinition(Kind, out BlockKindDefinition k) + " blocks=" + k?.Blocks.Length);
    dm.TryGetDefinition(Group, out BlockGroupDefinition g); Console.WriteLine("  vanilla gravity group kinds: " + string.Join(", ", g.BlockKinds.Select(x => x.Name)));
    dm.TryGetDefinition(Power, out Definition p); Console.WriteLine("  powerable copy: " + p);
    var u = dm.GetConfiguration<ProgressionInitialUnlockConfiguration>(); Console.WriteLine("  initial unlock kinds=" + u.BlockKinds.Count + " contains ours=" + (k != null && u.BlockKinds.Contains(k)));
    Console.WriteLine("  initial unlock blocks total=" + dm.GetPostProcessor<ProgressionInitialUnlockPostProcessor>().AllBlocks.Count);
  }
}
/// The ship that comes as a test escort, read by the plugin's own code from this PC's workshop folder (Game/Server/Shipyard.cs).
static class EscortProbe {
  public static void Run(System.Reflection.Assembly plugin) {
    var yard = plugin.GetType("WormholeDrive.Game.Server.Shipyard", true); var any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    string shop = Path.GetFullPath(Path.Combine(Entry.G, @"..\..\..\workshop\content\1133870"));
    foreach (string id in new[] { "3759515974", "3837457715", "3826894160", "3664853177", "3649990662" }) {
      string folder = Path.Combine(shop, id); if (!File.Exists(Path.Combine(folder, "grid.json.vrb"))) { Console.WriteLine($"  escort {id}: not installed"); continue; }
      try { var b = (Keen.VRage.Core.Game.Systems.EntityBundle)System.Threading.Tasks.Task.Run(() => yard.GetMethod("Read", any).Invoke(null, new object[] { folder })).GetAwaiter().GetResult(); // on an ordinary thread, as in the game
        var r = (Keen.VRage.Core.Game.Systems.EntityBundle)yard.GetMethod("Ready", any).Invoke(null, new object[] { b, new Keen.VRage.Library.Mathematics.Vector3D(1000, 2000, 3000), new Keen.VRage.Library.Mathematics.Vector3(1, 2, 3), "test" });
        var r2 = (Keen.VRage.Core.Game.Systems.EntityBundle)yard.GetMethod("Ready", any).Invoke(null, new object[] { b, default(Keen.VRage.Library.Mathematics.Vector3D), default(Keen.VRage.Library.Mathematics.Vector3), "test 2" });
        if (r.Entities.Any(x => x != null && (r2.Entities.Contains(x) || b.Entities.Contains(x)))) throw new Exception("two copies share an entity: only one could be spawned");
        var g = r.RootBuilders[0].ObjectBuilders.Select(x => ((dynamic)x) is object v && v.GetType().GetProperty("Value") is { } vp ? vp.GetValue(v) : (object)x).Where(c => c != null).Select(c => c.GetType().Name + (c is Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss.GridPhysicsObjectBuilder p ? $" {p.MotionType} {p.LinearVelocity}" : c is Keen.VRage.Core.Game.Components.WorldTransformComponentObjectBuilder w ? $" {w.Transform.Position}" : c is Keen.Game2.Simulation.WorldObjects.CubeGrids.CubeGridObjectBuilder n ? $" \"{n.DisplayName}\"" : ""));
        Console.WriteLine($"ESCORT OK {id}: {r.Roots} grids, {r.Builders.Count} entities: {string.Join(", ", g)}"); }
      catch (Exception e) { Console.WriteLine($"FAIL|escort {id}: {(e.InnerException ?? e).ToString()[..Math.Min(1500, (e.InnerException ?? e).ToString().Length)]}"); }
    }
  }
}
/// Our drives as the game sees them: size, cost (exactly the recipe), tile, and the plugin's part on both sides.
static class DriveProbe {
  public static void Run() {
    var dm = Singleton<DefinitionManager>.Instance; var tm = Singleton<TextManager>.Instance;
    using var wanted = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory.Split("tools")[0], "tools", "content", "recipes.json")));
    foreach (var drive in OurDrive.All) {
      string name = drive.Size.ToLowerInvariant(), key = drive.Recipe;
      if (!drive.Load(out var sp, out _)) { Console.WriteLine($"FAIL|{name} drive: a prefab is missing"); continue; }
      var cube = sp.Composition.TryGetDefinition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>();
      var r = wanted.RootElement.GetProperty(key); double recipe = r.GetProperty("critical").EnumerateObject().Concat(r.GetProperty("optional").EnumerateObject()).Sum(p => p.Value.GetDouble()), cost = cube.Items.Sum(i => double.Parse(i.Amount.ToString()));
      bool ours = sp.Composition.Types.Any(t => t.FullName == "WormholeDrive.Game.Drive.WormholeDriveComponent"), old = sp.Composition.Types.Any(t => t.Name is "GyroscopeComponent" or "GravityGeneratorComponent");
      // (The game's dearest blocks work once 0.70 or 0.71 of their parts are in. A block that needs nearly all of them fails at the first hits: it works while that share of it is whole.)
      bool good = ours && !old && Math.Abs(recipe - cost) < 0.5, stands = !(drive.Mirror || drive.Core) || cube.MinFunctionalBuildProgress is >= 0.68f and <= 0.75f;
      Console.WriteLine($"{(good && stands ? "DRIVE OK" : "FAIL|drive")} {name}: '{tm.GetText(cube.UIData.Name)}' {cube.DisplaySize} m, {cost} parts (recipe {recipe}), works at {cube.MinFunctionalBuildProgress:0.000}, tile {tm.GetText(cube.BlockKind.Name)}, plugin part={ours}, old function={old}");
    }
  }
}
