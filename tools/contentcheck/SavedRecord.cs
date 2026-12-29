using System.Text.RegularExpressions;
/// The record of everything that released versions have written into players' worlds: the text files in saved\, a line for each thing. Read here, and lengthened by what is new.
static class SavedRecord {
  /// The version that every world has to be able to go back to: the public one from before 0.13. Nothing is added to what its generators save.
  public const string GoBackTo = "0.8.32";
  public const string Blocks = "blocks", Menu = "menu", Fields = "fields", Files = "files", Slots = "slots", Words = "words", Panel = "panel";
  /// What stands at the top of each file. In none of them is a line ever changed or taken out by a program.
  static readonly (string File, string Says)[] Heads = [
    (Blocks, "Our blocks as a world names them. Without its \"block\" a generator is gone from every ship; without a \"part\" what that part had saved is lost;\n# the name a player reads is saved as the key of a text and the ID of the definition; a hotbar slot is saved with the \"icon\" it shows, and is empty without it."),
    (Menu, "The entries of the G menu that a hotbar can hold: without its tile or kind that slot is empty."),
    (Fields, "What a generator saves of itself. A world with a field that the game no longer finds in the plugin DOES NOT LOAD AT ALL.\n# So this one is closed: who goes back to 0.8.32 has a plugin with just these. A new setting goes behind the drive's name (Rules/SavedName.cs)."),
    (Files, "What stands in our own files in a world's folder: the trips under way and the lists of places."),
    (Slots, "What can lie on a hotbar or be pressed by a timer: saved by its name in our code."),
    (Words, "What a saved word or number stands for: an alarm, a coolant, a choice of our own code. Under another name or number, what is saved would mean something else. New ones go to the end."),
    (Panel, "What the server sends to the players' panels. In no world, but a server and a player of two versions would no longer understand each other.")];
  const string Rule = "Written by: WORMHOLE_SAVED=new bash tools/contentcheck/run.sh (it only adds). No release goes out while something in here is gone or is\n# something else (SavedProbe.cs). If that is really wanted, take its line out by hand and say why in the commit.\n# since  whose  what  is";
  const string Gap = "  ";

  static string PathOf(string file) => Path.Combine(AppContext.BaseDirectory.Split("tools")[0], "tools", "contentcheck", "saved", file + ".txt");

  public static List<SavedThing> Read() => [.. Heads.Where(h => File.Exists(PathOf(h.File))).SelectMany(h => File.ReadLines(PathOf(h.File)).Where(l => l.Trim() != "" && l[0] != '#').Select(l => Regex.Split(l.Trim(), " {2,}") is [var since, var of, var name, var what] ? new SavedThing(h.File, since, of, name, what) : throw new InvalidDataException($"not a line of the record: {l}")))];

  /// What was there stays as it is; what is new goes to the end of whose it is.
  public static void Add(List<SavedThing> more) {
    var all = Read().Concat(more).ToList(); Directory.CreateDirectory(Path.GetDirectoryName(PathOf(Blocks)));
    foreach (var (file, says) in Heads) {
      var here = all.Where(t => t.File == file).GroupBy(t => t.Of).SelectMany(g => g).ToArray(); int Widest(Func<SavedThing, string> of) => here.Select(t => of(t).Length).DefaultIfEmpty().Max();
      File.WriteAllText(PathOf(file), $"# {says}\n# {Rule}\n" + string.Concat(here.Select(t => t.Since.PadRight(Widest(x => x.Since)) + Gap + t.Of.PadRight(Widest(x => x.Of)) + Gap + t.Name.PadRight(Widest(x => x.Name)) + Gap + t.Is + "\n")));
    }
  }
}
