using System.Text.Json;
/// Everything about a drive block that a ship built with it leans on. The sheets in reference\ are those of the block as
/// players have it; a new model may only take its place if CompareWith finds nothing in Broken.
record BlockSheet(
  string Block, int[] Box, int[][] Cells, float Mass, float MaxHealth, string[] Price, int Pcu, float WorksFrom,
  Dictionary<string, FaceSheet[]> Faces, PieceSheet[] Pieces, string[] PieceLinks, PlaceSheet[] Places, string[] MovingParts, float[] BuildStages) {

  static readonly JsonSerializerOptions Layout = new() { WriteIndented = true };
  public static string PathOf(string block) => Path.Combine(AppContext.BaseDirectory.Split("tools")[0], "tools", "contentcheck", "reference", block + ".json");
  public static BlockSheet Read(string block) => JsonSerializer.Deserialize<BlockSheet>(File.ReadAllText(PathOf(block)));
  public void Write() { Directory.CreateDirectory(Path.GetDirectoryName(PathOf(Block))); File.WriteAllText(PathOf(Block), JsonSerializer.Serialize(this, Layout)); }

  /// This sheet is the old block. Broken: a ship that carries the drive could fall apart, weigh or cost something else, load its damage
  /// wrongly, or stand with a pipe that leads nowhere. Changed: everything else that isn't the same, for a person to read and agree with.
  public (List<string> Broken, List<string> Changed) CompareWith(BlockSheet now) {
    var broken = new List<string>(); var changed = new List<string>();
    if (!Box.SequenceEqual(now.Box)) broken.Add($"outer box: {Text(Box)} -> {Text(now.Box)}");
    var (cells, nowCells) = (Expand(Cells), Expand(now.Cells));
    if (!cells.SetEquals(nowCells)) broken.Add($"cells: {cells.Count} -> {nowCells.Count}, {cells.Except(nowCells).Count()} lost, {nowCells.Except(cells).Count()} new");
    if (Mass != now.Mass) broken.Add($"weight: {Mass} -> {now.Mass}");
    if (MaxHealth != now.MaxHealth) broken.Add($"hit points: {MaxHealth} -> {now.MaxHealth}");
    if (!Price.SequenceEqual(now.Price)) broken.Add($"price: {string.Join(", ", Price)} -> {string.Join(", ", now.Price)}");
    if (WorksFrom != now.WorksFrom) broken.Add($"works from this share built: {WorksFrom} -> {now.WorksFrom}");
    if (Pcu != now.Pcu) broken.Add($"PCU: {Pcu} -> {now.Pcu}");
    foreach (string side in Faces.Keys.Union(now.Faces.Keys).Order()) CompareFaces(side, now, broken);
    if (!Ports.SequenceEqual(now.Ports)) broken.Add($"conveyor ports: {string.Join(", ", Ports)} -> {string.Join(", ", now.Ports)}");
    ComparePieces(now, broken, changed);
    CompareLists("piece holds on to piece", PieceLinks, now.PieceLinks, changed);
    CompareLists("moving part", MovingParts, now.MovingParts, changed);
    CompareLists("place", Places.Select(p => p.ToString()), now.Places.Select(p => p.ToString()), changed);
    CompareLists("build stage from", BuildStages.Select(s => s.ToString("0.####")), now.BuildStages.Select(s => s.ToString("0.####")), changed);
    return (broken, changed);
  }

  /// Where pipes are joined to it and which way they lead, whatever each is called.
  string[] Ports => [.. Places.Where(p => p.Type.Contains("Conveyor")).Select(p => $"{string.Join(" ", p.At)} turned {string.Join(" ", p.Turn)}").Order()];

  void CompareFaces(string side, BlockSheet now, List<string> broken) {
    var old = ByCell(Faces, side); var fresh = ByCell(now.Faces, side);
    int lost = old.Keys.Except(fresh.Keys).Count(), added = fresh.Keys.Except(old.Keys).Count(), moved = old.Keys.Intersect(fresh.Keys).Count(c => old[c] != fresh[c]);
    if (lost > 0) broken.Add($"mount faces {side}: {lost} of {old.Count} LOST, e.g. {string.Join(" ", old.Keys.Except(fresh.Keys).Take(3))}");
    if (added > 0) broken.Add($"mount faces {side}: {added} new, e.g. {string.Join(" ", fresh.Keys.Except(old.Keys).Take(3))}");
    if (moved > 0) broken.Add($"mount faces {side}: {moved} of {old.Count} go with another piece when it breaks: {string.Join(", ", old.Keys.Intersect(fresh.Keys).Where(c => old[c] != fresh[c]).GroupBy(c => old[c] + " -> " + fresh[c]).Select(g => g.Key + " x" + g.Count()))}");
  }

  void ComparePieces(BlockSheet now, List<string> broken, List<string> changed) {
    CompareLists("piece", Pieces.Select(p => p.Name), now.Pieces.Select(p => p.Name), broken);
    foreach (var (old, fresh) in Pieces.Join(now.Pieces, p => p.Name, p => p.Name, (a, b) => (a, b))) {
      if (old.Critical != fresh.Critical) broken.Add($"{old.Name}: critical {old.Critical} -> {fresh.Critical}");
      if (MathF.Abs(old.Health - fresh.Health) > 0.02f * MaxHealth) changed.Add($"{old.Name}: {old.Health:0} -> {fresh.Health:0} hit points of the block's {MaxHealth:0}");
      if (Distance(old.Middle, fresh.Middle) > 0.75f) changed.Add($"{old.Name}: its middle moved {Distance(old.Middle, fresh.Middle):0.00} m, from {Text(old.Middle)} to {Text(fresh.Middle)}");
    }
  }

  static void CompareLists(string what, IEnumerable<string> old, IEnumerable<string> now, List<string> into) {
    into.AddRange(old.Except(now).Select(x => $"{what} gone: {x}")); into.AddRange(now.Except(old).Select(x => $"{what} new: {x}"));
  }
  static float Distance(float[] a, float[] b) => MathF.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
  static string Text<T>(T[] a) => "(" + string.Join(" ", a) + ")";
  static HashSet<(int, int, int)> Expand(int[][] boxes) => boxes.SelectMany(CellsOf).ToHashSet();
  static IEnumerable<(int, int, int)> CellsOf(int[] b) => from x in Enumerable.Range(b[0], b[3] - b[0] + 1) from y in Enumerable.Range(b[1], b[4] - b[1] + 1) from z in Enumerable.Range(b[2], b[5] - b[2] + 1) select (x, y, z);
  static Dictionary<(int, int, int), string> ByCell(Dictionary<string, FaceSheet[]> faces, string side) {
    var map = new Dictionary<(int, int, int), string>();
    foreach (var f in faces.GetValueOrDefault(side) ?? []) foreach (var c in CellsOf(f.Box)) map[c] = f.Piece;
    return map;
  }
}
/// A rectangle of 25 cm cells other blocks can hang on, and the piece of the block it breaks off with. Box: from x y z to x y z.
record FaceSheet(int[] Box, string Piece);
record PieceSheet(string Name, bool Critical, float Health, float[] Middle);
record PlaceSheet(string Name, string Type, float[] At, float[] Turn, string Piece) {
  public override string ToString() => $"{Name} ({Type}) at {string.Join(" ", At)} turned {string.Join(" ", Turn)}, held by {Piece ?? "nothing"}";
}
