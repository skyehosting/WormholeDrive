using System.Reflection; using Keen.Game2.Client.WorldObjects.CubeBlocks.Effects; using Keen.VRage.Core; using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.DCS.Accessors; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Game.Components.Models; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Memory;
/// What the plugin moves on a drive stays on it, wherever on a ship the drive is (Game/Client/HungPart.cs): each such part is hung on a drive on a ship in a scene of
/// the game's own, read and moved as ArmourPlates.cs, GimbalRings.cs and BlastBlades.cs do it, and the game is asked where it stands then. (In 0.10.1 all plates stood off their drives.)
static class HungProbe {
  static readonly Vector3[] Places = [new(0, 0, 0), new(12.5f, -2.5f, 40), new(-60, 7.5f, 3)];
  public static void Run() {
    // (The game numbers the kinds of data as it first meets them; until then a scene takes one for another.)
    foreach (Type kind in new[] { typeof(ParentData), typeof(WorldTransform), typeof(RelativeTransform) }) Keen.VRage.DCS.Internal.RuntimeDataInfo.Of(kind);
    try {
      var plugin = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("WormholeDrive.Game.Client.HungPart") != null); var wrong = new List<string>(); int parts = 0; double most = 0;
      var read = plugin.GetType("WormholeDrive.Game.Client.HungPart").GetMethod("OnBlock"); var ways = (System.Collections.IDictionary)plugin.GetType("WormholeDrive.Rules.PlateTable").GetField("Ways").GetValue(null);
      var rings = (System.Collections.IDictionary)plugin.GetType("WormholeDrive.Rules.GimbalTable").GetField("Parts").GetValue(null);
      var blades = (HashSet<Guid>)plugin.GetType("WormholeDrive.Game.Client.BlastBlades").GetField("Models", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
      foreach (var drive in OurDrive.All.Where(d => d.Moving > 0)) {
        drive.Load(out _, out PrefabDefinition client); var model = client.Composition.TryGetDefinition<ModelComponent, ModelComponentDefinition>();
        using var hung = Keen.VRage.Library.Memory.Buffer.Inline16<EntityObjectBuilder>("HungProbe"); client.Composition.TryGetDefinition<ConditionalSubPartsComponent, ConditionalSubPartsDefinition>().CollectSubparts(model, hung);
        var whole = Rings(plugin, rings, hung.ToArray().Where(p => rings.Contains(Model(p))).ToDictionary(p => rings[Model(p)].ToString() + Model(p) + Lies(p).Orientation, p => (rings[Model(p)], Lies(p).Orientation)));
        foreach (var part in hung) {
          var looks = part.Definition<ModelComponent, ModelComponentDefinition>(); object plate = ways[looks.Guid], ring = rings[looks.Guid]; if (plate == null && ring == null && !blades.Contains(looks.Guid)) continue;
          Func<RelativeTransform, double, (Vector3, Quaternion)> way = plate != null ? Plate(plugin, plate, drive) : ring != null ? (h, open) => whole(ring, h, open) : (h, _) => (h.Position, h.Orientation);
          parts++; var lies = part.OBsOfType<ChildTransformComponentObjectBuilder>().First().Transform;
          foreach (var place in Places) if (Off(lies, place, read, way, ref most) is { } fault) { wrong.Add($"{drive.Name} {looks.DebugName} at {place}: {fault}"); break; }
        }
      }
      if (parts < ways.Count + rings.Count) wrong.Add($"only {parts} parts were tried");
      Console.WriteLine(wrong.Count == 0 && parts > 0 ? $"HUNG OK: {parts} parts the plugin moves stay on their drives at {Places.Length} places on a ship, {most:0.00} m at most from where they lie" : $"FAIL|{wrong.Count} of {parts} parts leave their drives: {string.Join("; ", wrong.Take(4))}");
    } catch (Exception e) { Console.WriteLine($"FAIL|where moving parts hang: {(e.InnerException ?? e).GetType().Name} {(e.InnerException ?? e).Message}"); }
  }
  static Guid Model(EntityObjectBuilder part) => part.Definition<ModelComponent, ModelComponentDefinition>().Guid;
  static RelativeTransform Lies(EntityObjectBuilder part) => part.OBsOfType<ChildTransformComponentObjectBuilder>().First().Transform;
  /// The ball in its rings, as the plugin turns it (Rules/Gimbal.cs): where one of its parts stands after it has worked for so many times four seconds; at 0 it hasn't begun.
  static Func<object, RelativeTransform, double, (Vector3, Quaternion)> Rings(Assembly plugin, System.Collections.IDictionary rings, Dictionary<string, (object Which, Quaternion Lies)> hung) {
    if (hung.Count == 0) return null;
    Type kind = plugin.GetType("WormholeDrive.Rules.Gimbal"); object active = Enum.Parse(plugin.GetType("WormholeDrive.Rules.Lamp"), "Active"); var move = kind.GetMethod("Move"); var stand = kind.GetMethod("Stand");
    object[] ways = [.. new[] { "Outer", "Middle", "Inner", "Ball" }.Select(n => (object)hung.Values.First(h => h.Which.ToString() == n).Lies)];
    return (which, h, open) => {
      object ball = Activator.CreateInstance(kind, ways); for (double now = 0; now < 4 * open; now += 1 / 60.0) move.Invoke(ball, [active, now, 1.0]);
      return ((Vector3, Quaternion))stand.Invoke(ball, [which, h.Position, h.Orientation]);
    };
  }
  /// A plate as the plugin opens it (Rules/PlateWay.cs), and on a machine with a ball as it stands after four seconds under full pressure (Rules/PlateHold.cs).
  static Func<RelativeTransform, double, (Vector3, Quaternion)> Plate(Assembly plugin, object way, OurDrive drive) {
    object heart = null; Type kind = plugin.GetType("WormholeDrive.Rules.PlateHold");
    if (drive.Core) {
      object core = ((System.Collections.IDictionary)plugin.GetType("WormholeDrive.Rules.CoreTable").GetField("Cores").GetValue(null))[Enum.Parse(plugin.GetType("WormholeDrive.Rules.DriveSize"), drive.Size)];
      heart = core.GetType().GetProperty("Heart").GetValue(core);
    }
    return (h, open) => {
      var opened = ((Vector3 At, Quaternion Turned))way.GetType().GetMethod("Open").Invoke(way, [h.Position, h.Orientation, open]); if (heart == null) return opened;
      object hold = Activator.CreateInstance(kind, h.Position - (Vector3)heart, h.Orientation); for (double now = 0; now < 4; now += 1 / 60.0) kind.GetMethod("Move").Invoke(hold, [1.0, now]);
      return ((Vector3, Quaternion))kind.GetMethod("Hold").Invoke(hold, [opened.At, opened.Turned, open, way.GetType().GetProperty("Lift").GetValue(way)]);
    };
  }
  static string Off(RelativeTransform lies, Vector3 place, MethodInfo read, Func<RelativeTransform, double, (Vector3, Quaternion)> way, ref double most) {
    using var scene = new Keen.VRage.DCS.Scenes.Scene([], [], []); var sits = new RelativeTransform(place, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2)); var at = new WorldTransform(new Vector3D(4_000, -250, 90_000), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f));
    DEntityContext ship = scene.AddEntity(at), drive = scene.AddEntity(new ParentData { ParentEntity = ship }, sits), plate = scene.AddEntity(new ParentData { ParentEntity = drive }, lies); scene.DoSync();
    // (A scene that mixes things up must not pass for a good one.)
    Vector3D lay = plate.GetWorldTransform().Position, should = at.Position + Vector3D.Transform((Vector3D)(place + Vector3.Transform(lies.Position, sits.Orientation)), at.Orientation);
    if ((lay - should).Length() > 0.01) return $"the scene is wrong by {(lay - should).Length():0.00} m";
    var hung = (RelativeTransform)read.Invoke(null, [plate]);
    foreach (double open in new[] { 0, 0.13, 0.5, 1, 0 }) {
      (Vector3 to, Quaternion turned) = way(hung, open);
      plate.Set(new RelativeTransform(to, turned)); scene.DoSync(); double off = (plate.GetWorldTransform().Position - lay).Length(); most = Math.Max(most, off);
      if (off > (open == 0 ? 0.01 : 0.6)) return $"{off:0.00} m off when {open:0.00} open";
    }
    return null;
  }
}
