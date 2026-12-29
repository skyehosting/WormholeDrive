using System.Reflection; using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Filesystem; using Keen.VRage.Library.Localization; using Keen.VRage.Library.Utils;
/// Does this build still understand everything that released versions have written into players' worlds (SavedRecord)? Nothing may be gone or be something else, but for a block that the plugin's
/// list replaces by one that fits exactly where it stood. What is new has to go on record before it is released: what isn't on it, the next version could lose unseen.
/// WORMHOLE_SAVED=new puts it there. Only what a generator saves of itself is closed for good: that has to be what 0.8.32 has, no more and no less (SavedRecord.GoBackTo),
/// and the generators that 0.8.32 knows get no part more either.
sealed class SavedProbe(Assembly plugin) {
  readonly List<SavedThing> _now = new SavedThings(plugin).All(), _record = SavedRecord.Read(); readonly Successors _successors = new(plugin); readonly HashSet<string> _wrong = [];

  public static void Run(Assembly plugin) { try { new SavedProbe(plugin).Judge(); } catch (Exception e) { Console.WriteLine($"FAIL|saved: it could not be looked at: {e.GetType().Name}: {e.Message}\n{e.StackTrace}"); } }
  void Wrong(string sentence) { if (_wrong.Add(sentence)) Console.WriteLine($"FAIL|saved: {sentence}"); }

  void Judge() {
    JudgeFields(); JudgeParts();
    var fresh = _now.Where(n => n.File != SavedRecord.Fields && !_record.Any(r => r.SameAs(n) && (r.Is == n.Is || !IsAnId(n)))).ToList();
    if (Environment.GetEnvironmentVariable("WORMHOLE_SAVED") == "new") { SavedRecord.Add(fresh); Console.WriteLine($"SAVED RECORD: {fresh.Count} lines added, {_record.Count} were there"); return; }
    if (_record.Count == 0) { Wrong("the record is empty (tools/contentcheck/saved)"); return; }
    var blocks = _record.Where(IsBlock).ToArray();
    foreach (var block in blocks) JudgeBlock(block, _record.Where(r => r.File == SavedRecord.Blocks && r.Of == block.Of && !IsBlock(r)));
    foreach (var was in _record.Where(r => r.File != SavedRecord.Blocks && !StillThere(r))) Wrong(Lost(was, _now.Find(was.SameAs)?.Is));
    foreach (var from in _successors.All.Keys.Where(id => !_record.Any(r => IsAnId(r) && r.Is == id.ToString()))) Wrong($"Rules/BlockSuccessors.cs replaces {from}, and nothing on record has that ID: a slip of the pen? The old one's real ID would go unreplaced");
    foreach (string file in SavedThings.Unlisted(plugin)) Wrong($"{file} goes into every save, and nobody here looks into it: put it into WorldFiles in tools/contentcheck/SavedThings.cs, with the type it is written from");
    foreach (var made in _now.Where(n => n is { File: SavedRecord.Blocks, Name: "definition" })) JudgeSize(made);
    foreach (string one in OlderModels.TooMany(_now.Where(IsBlock).Select(n => n.Of), name => IdOf(name) is { } id && _successors.Of(id) != id)) Wrong(one);
    foreach (var group in fresh.GroupBy(n => (n.File, n.Of))) Wrong($"new and not on record yet (WORMHOLE_SAVED=new bash tools/contentcheck/run.sh puts it in saved/{group.Key.File}.txt): {group.Key.Of}: {string.Join(", ", group.Take(6).Select(n => n.Name))}{(group.Count() > 6 ? $" and {group.Count() - 6} more" : "")}");
    if (_wrong.Count == 0) Console.WriteLine($"SAVED OK: all {_record.Count} things that worlds hold since {_record.Select(r => r.Since).MinBy(Version.Parse)} are there as they were ({blocks.Length} blocks, {string.Join(", ", _record.Where(r => r.File != SavedRecord.Blocks).GroupBy(r => r.File).Select(g => $"{g.Count()} {g.Key}"))}); {_successors.All.Count} IDs replaced");
  }
  /// The game refuses a world in which a generator has a field, or anything else of ours, that the plugin of that moment doesn't have. So who goes back to the version that is out would lose
  /// the whole world by any field that came since, and the new one can only be as that version is.
  void JudgeFields() {
    const string why = $"{SavedRecord.GoBackTo} doesn't open a world with it, so nobody could go back. A new setting goes behind the drive's name (Rules/SavedName.cs)";
    var was = _record.Where(r => r.File == SavedRecord.Fields).ToList(); var now = _now.Where(n => n.File == SavedRecord.Fields).ToList();
    foreach (var late in was.Where(r => r.Since != SavedRecord.GoBackTo)) Wrong($"saved/{SavedRecord.Fields}.txt has {late.Name} since {late.Since}: {why}");
    foreach (string type in new SavedThings(plugin).Saved.Where(t => was.All(r => r.Of != t))) Wrong($"{type} is saved, and is new: {why}");
    foreach (var more in now.Where(n => was.Any(r => r.Of == n.Of) && !was.Any(r => r.SameAs(n)))) Wrong($"the saved field {more.Name} of {more.Of.Split('.')[^1]} is new: {why}");
    foreach (string type in was.Select(r => r.Of).Distinct()) if (was.Where(r => r.Of == type).Select(r => r.Name) is var order && now.Where(n => n.Of == type).Select(n => n.Name) is var here && order.Order().SequenceEqual(here.Order()) && !order.SequenceEqual(here)) Wrong($"the saved fields of {type.Split('.')[^1]} stand in another order than in {SavedRecord.GoBackTo}");
  }

  /// A part more on a block that this version has would be dropped there without a word, with all that is in it. The blocks that came later it doesn't know at all: they are left out whole,
  /// so only they may get more parts, as they got the storage for ice in 0.14.0.
  void JudgeParts() {
    foreach (var block in _record.Where(r => IsBlock(r) && r.Since == SavedRecord.GoBackTo))
      foreach (var more in _now.Where(n => n.File == SavedRecord.Blocks && n.Of == block.Of && n.Name.StartsWith("part ") && !_record.Any(r => r.SameAs(n) && r.Since == SavedRecord.GoBackTo)))
        Wrong($"{block.Of} has a {more.Name[5..]} that it didn't have in {SavedRecord.GoBackTo}: what is saved in it would be lost to who goes back. Only blocks that {SavedRecord.GoBackTo} doesn't know may get another part");
  }

  static bool IsBlock(SavedThing thing) => thing is { File: SavedRecord.Blocks, Name: "block" };
  /// (A block that is replaced under the same name has another ID, definition and text, and a tile of the menu another ID: the old ones stay on record beside the new. A part's key may not change.)
  static bool IsAnId(SavedThing thing) => thing.File == SavedRecord.Menu || thing.File == SavedRecord.Blocks && !thing.Name.StartsWith("part ");
  bool StillThere(SavedThing was) => was.File == SavedRecord.Menu ? _successors.Of(Guid.Parse(was.Is)).ToString() is var id && _now.Any(n => n.File == SavedRecord.Menu && n.Is == id) : _now.Find(was.SameAs)?.Is == was.Is;
  Guid? IdOf(string block) => _now.Concat(_record).FirstOrDefault(t => IsBlock(t) && t.Of == block) is { } found ? Guid.Parse(found.Is) : null;

  static string Lost(SavedThing was, string now) {
    string what = was.File switch { SavedRecord.Fields => $"the saved field {was.Name} of {was.Of.Split('.')[^1]}", SavedRecord.Files => $"{was.Name} in {was.Of}", SavedRecord.Slots => $"the hotbar action \"{was.Name}\"", SavedRecord.Menu => $"the G menu's {was.Of} {was.Name}", SavedRecord.Words => $"\"{was.Name}\" of {was.Of}", _ => $"{was.Name} of {was.Of.Split('.')[^1]}, which servers send to players," };
    string so = was.File switch { SavedRecord.Fields => "a world saved with it would not load", SavedRecord.Files => "what worlds have written there would be lost", SavedRecord.Slots or SavedRecord.Menu => "the hotbar slots of players that hold it would do nothing", SavedRecord.Words => "what is saved with it would mean something else", _ => "a server and a player of two versions would not understand each other" };
    return now == null ? $"{what} is gone ({was.Is}, since {was.Since}): {so}" : $"{what} was {was.Is} since {was.Since} and is {now} now: {so}";
  }

  /// A block is there as it was, or its successor is, and then with all its parts, in the same shape.
  void JudgeBlock(SavedThing block, IEnumerable<SavedThing> its) {
    var next = _successors.Of(Guid.Parse(block.Is)); bool replaced = next.ToString() != block.Is; string old = $"{block.Of} ({block.Is}, in worlds since {block.Since})";
    if (_now.Find(n => IsBlock(n) && n.Is == next.ToString()) is not { } there) {
      Wrong(replaced ? $"{old} is replaced by {next}, and the content has no such block of ours: it would vanish from every world" : $"{old} is gone and nothing replaces it: it would vanish from every world. Keep it, or name its successor in Rules/BlockSuccessors.cs"); return;
    }
    foreach (var thing in its) {
      var now = _now.Find(n => n.File == thing.File && n.Of == there.Of && n.Name == thing.Name);
      if (IsAnId(thing) ? StillKnown(thing) : now?.Is == thing.Is) continue;
      if (thing.Name == "icon") Wrong($"the picture {thing.Is} of {block.Of} is gone from the content: every hotbar slot that has shown it since {thing.Since} would be empty. Let it keep its ID, or leave the old one in");
      else if (IsAnId(thing)) Wrong($"the {thing.Name} {thing.Is} is gone, and the name of every {block.Of} in players' worlds since {thing.Since} is written with it");
      else Wrong($"{(replaced ? there.Of + ", which replaces " + old : old)}, {(now == null ? "has no" : "has another key for its")} {thing.Name[5..]}: what players' generators saved in it would be lost");
    }
    if (replaced && Fits(block.Of, there.Of).ToArray() is { Length: > 0 } ways) Wrong($"{there.Of} can't stand in for {old}: {string.Join("; ", ways.Take(3).Select(w => w.Length > 70 ? w[..70] + "..." : w))}{(ways.Length > 3 ? $" and {ways.Length - 3} more ways" : "")}");
  }
  bool StillKnown(SavedThing thing) => thing.Name == "text" ? Singleton<TextManager>.Instance.HasText(LocKey.FromString(thing.Is))
    : thing.Name == "icon" ? Singleton<FileSystem>.Instance.ContentCache.TryTranslateResourceHandle(new ResourceHandle(Guid.Parse(thing.Is)), out _) : Guid.Parse(thing.Is) is var id && (Known(id) || Known(_successors.Of(id)));
  static bool Known(Guid id) => Singleton<DefinitionManager>.Instance.TryGetDefinition(id, out CubeBlockDefinition _);

  /// The plugin tells its generators apart by the ID of their definition, and takes one it doesn't know for the oldest, large one: a block under a new ID has to be told to it.
  void JudgeSize(SavedThing made) {
    string known = SizeOf(Guid.Parse(made.Is)), due = OurDrive.All.FirstOrDefault(d => d.Name == made.Of)?.Size;
    if (known == null) Wrong($"the plugin doesn't know {made.Of} by its definition {made.Is}, and would take it for the oldest generator, with that one's size, price and looks: put it into WormholeDriveComponent.Blocks (an older look under the size of the present one)");
    else if (due != null && known != due) Wrong($"the plugin takes {made.Of} for {known}, not for {due} (WormholeDriveComponent.Blocks)");
  }
  string SizeOf(Guid definition) => plugin.GetType("WormholeDrive.Game.Drive.WormholeDriveComponent", true).GetMethod("SizeOf").Invoke(null, [definition])?.ToString();

  static IEnumerable<string> Fits(string name, string successor) {
    if (!File.Exists(BlockSheet.PathOf(name))) return ["its sheet is gone from tools/contentcheck/reference, so nobody can tell"];
    if (OurDrive.All.FirstOrDefault(d => d.Name == successor) is not { } drive || !drive.Load(out var server, out var client)) return ["it isn't in tools/contentcheck/OurDrives.cs, so nobody can tell"];
    return BlockSheet.Read(name).CompareWith(BlockSheetProbe.Of(successor, server, client)).Broken;
  }
}
