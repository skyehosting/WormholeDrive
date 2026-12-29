/// How many older looks of our generators may stay in the mod: the operator's limit is one set beside the present one, or each change would make the download bigger for good.
/// Counted like this: a set is what ONE change of looks leaves behind, so at most one older block for each generator. Older is a block of ours that no longer is in the menu, or
/// that the list of replaced blocks swaps for another and that is still in the content all the same. It says whose older look it is (OurDrive.OlderOf).
static class OlderModels {
  /// Those that count for nobody, and why.
  static readonly Dictionary<string, string> Exceptions = new() {
    ["WormholeDrive"] = "of 0.8.32, before there were classes, and it stands in players' worlds. No generator of today can stand in for it: Military is as big, but nothing holds on to its front",
    ["WormholeDriveSmall"] = "of 0.8.32 too: none of today's has its cells",
    ["WormholeDriveStation"] = "of 0.8.32 too: none of today's has its cells",
    ["WormholeDriveStationWall"] = "not an older one but one to come: built, and not given to players yet (Standby)" };

  /// What is wrong, each as a sentence.
  public static List<string> TooMany(IEnumerable<string> blocks, Func<string, bool> replaced) {
    var wrong = new List<string>(); var older = new List<OurDrive>();
    foreach (string block in blocks.Where(b => !Exceptions.ContainsKey(b))) {
      if (OurDrive.All.FirstOrDefault(d => d.Name == block) is not { } drive) { wrong.Add($"{block} is in the content but not in tools/contentcheck/OurDrives.cs: nothing here would check it"); continue; }
      if (drive.InMenu && !replaced(block)) continue;
      if (OurDrive.All.Any(d => d.Name == drive.OlderOf && d.InMenu)) older.Add(drive);
      else wrong.Add($"{block} is out of the menu and doesn't say which generator of the menu it is the older look of (OlderOf in tools/contentcheck/OurDrives.cs)");
    }
    wrong.AddRange(older.GroupBy(d => d.OlderOf).Where(g => g.Count() > 1).Select(g => $"{g.Count()} older looks of {g.Key} are kept ({string.Join(", ", g.Select(d => d.Name))}): one set is the limit. Replace the oldest by the present one (Rules/BlockSuccessors.cs) or take it out"));
    if (wrong.Count == 0) Console.WriteLine($"  older looks kept: {older.Count}{string.Concat(older.Select(d => $", {d.Name} of {d.OlderOf}"))}; not counted: {string.Join("; ", Exceptions.Select(e => $"{e.Key} ({e.Value})"))}");
    return wrong;
  }
}
