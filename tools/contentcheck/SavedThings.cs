using System.Reflection; using System.Text.Json; using System.Text.Json.Serialization.Metadata; using System.Text.RegularExpressions;
using Keen.Game2.Simulation.GameSystems.Toolbars.Actions; using Keen.Game2.Simulation.StreamedUI.Categories; using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails; using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Extensions; using Keen.VRage.Library.Serialization; using Keen.VRage.Library.Utils;
/// Everything of ours that a world can hold, read off the loaded content and the built plugin and not off a list: what is new shows up by itself. Only two things have to be named here:
/// our files in a world's folder (Unlisted finds one that isn't), and what a saved text may say (NamedWords).
sealed class SavedThings(Assembly plugin) {
  /// The files of ours that lie in a world's folder, and the type each of them is written from.
  static readonly (string File, string Holds)[] WorldFiles = [("wormholedrive-trips.json", "WormholeDrive.Rules.TripJournal+Stored"), ("wormholedrive-places.json", "WormholeDrive.Rules.PlacesFile")];
  /// What the generator saves by its name: the field it stands in, and how the plugin gives the names.
  static readonly (string Field, Func<Assembly, IEnumerable<string>> Names)[] NamedWords = [
    ("Alarm", p => ((System.Collections.IEnumerable)p.GetType("WormholeDrive.Rules.AlarmSounds")?.GetField("All").GetValue(null))?.Cast<object>().Select(a => (string)a.GetType().GetProperty("Name").GetValue(a))),
    ("Coolant", p => p.GetType("WormholeDrive.Rules.CoolantKind") is { } kinds ? Enum.GetValues(kinds).Cast<object>().Select(k => (string)p.GetType("WormholeDrive.Rules.CoolantPlan").GetMethod("Name").Invoke(null, [k])) : null)];

  /// (The assembly's own version stands still, for the sake of servers and players of two versions.)
  readonly string _version = Version.Parse(plugin.GetCustomAttribute<AssemblyFileVersionAttribute>().Version).ToString(3);
  /// (Only what the game itself knows how to write.)
  Type[] Written => [.. plugin.GetTypes().Where(t => typeof(ISerializable).IsAssignableFrom(t) && !t.IsAbstract).OrderBy(t => t.FullName, StringComparer.Ordinal)];

  /// Every type of ours that a world can hold, those without anything in them too: a world with one is refused just the same where it isn't known.
  public IEnumerable<string> Saved => Written.Where(t => !IsPanel(t)).Select(t => t.FullName);

  /// Our blocks by the composition of their server's half, which is what a world names a block by.
  public EntityCompositeDefinition[] Blocks => [.. Kinds.SelectMany(k => k.Blocks).Where(b => b.Types.ToArray().Any(t => t.Assembly == plugin)).Distinct().OrderBy(NameOf, StringComparer.Ordinal)];
  static IEnumerable<BlockKindDefinition> Kinds => Singleton<DefinitionManager>.Instance.GetDefinitionsOfTypeAndDescendants<BlockKindDefinition>();
  public static string NameOf(Definition of) => Regex.Replace(of.DebugName.Split('\\', '/')[^1].Trim(), @"(_ServerComposition)?\.def.*$", "");

  public List<SavedThing> All() => [.. Blocks.SelectMany(OfBlock), .. OfMenu(), .. Fields(SavedRecord.Fields, t => !IsPanel(t)), .. Fields(SavedRecord.Panel, t => IsPanel(t) && !IsPanel(t.BaseType)), .. Slots(), .. WorldFiles.SelectMany(OfFile), .. Words()];
  /// The files that the plugin puts into a world's folder (Game/Server/SavedText.cs) and that WorldFiles doesn't have: what is in them would be on no record.
  public static string[] Unlisted(Assembly plugin) {
    System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(Path.GetDirectoryName(plugin.Location), "0Harmony.dll")); // (some of its fields can't be named without)
    return [.. plugin.GetTypes().SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)).Where(f => f.FieldType.FullName == "WormholeDrive.Game.Server.SavedText")
      .Select(f => (string)f.FieldType.GetProperty("File").GetValue(f.GetValue(null))).Except(WorldFiles.Select(w => w.File))];
  }

  /// A block is its composition; what a part of it had to save hangs on that part's key; and the name it goes by in the panel holds the key of a text and the ID of the
  /// block's definition (the game can't write out the size of a block whose definition it doesn't know, and throws). A hotbar slot is saved with the picture it shows.
  IEnumerable<SavedThing> OfBlock(EntityCompositeDefinition block) {
    var cube = block.Definition<CubeBlockComponent, CubeBlockDefinition>(); SavedThing Is(string what, object value) => new(SavedRecord.Blocks, _version, NameOf(block), what, value.ToString());
    yield return Is("block", block.Guid); yield return Is("definition", cube.Guid); yield return Is("text", Regex.Match(cube.LocalizableBlockTypeDisplayName.RawText, @"^\{Loc:(.+?)\}").Groups[1].Value); yield return Is("icon", cube.UIData.Icon.GetGuid());
    foreach (var (part, key) in block.Types.ToArray().Zip(block.Ids.ToArray())) yield return Is("part " + part.Name, key);
  }
  /// The hotbar names the tiles of the G menu, and a slot for "all blocks of a kind" the kind.
  IEnumerable<SavedThing> OfMenu() {
    var kinds = Kinds.Where(k => k.Blocks.Any(Blocks.Contains)).ToArray();
    return kinds.Select(k => (What: "kind", Entry: (Definition)k)).Concat(kinds.SelectMany(k => k.BlockGroups).Select(g => (What: "tile", Entry: (Definition)g))).DistinctBy(m => m.Entry.Guid).OrderBy(m => m.What).ThenBy(m => NameOf(m.Entry), StringComparer.Ordinal)
      .Select(m => new SavedThing(SavedRecord.Menu, _version, m.What, NameOf(m.Entry), m.Entry.Guid.ToString()));
  }
  /// (The server's half of the panel has nothing of its own that it sends: its base is the panel, and the base of that is the game's.)
  bool IsPanel(Type type) => typeof(BlockDetailModel).IsAssignableFrom(type) && type.Assembly == plugin;
  IEnumerable<SavedThing> Fields(string file, Func<Type, bool> which) => Written.Where(which).SelectMany(t => SerializationHelper.GetSchema(t).Members.ToArray().Select(m => new SavedThing(file, _version, t.FullName, m.Key, Text(m.Value.Type))));
  /// What a player can put on a hotbar, or a timer can press: saved by the name it has in our code.
  IEnumerable<SavedThing> Slots() => plugin.GetTypes().Where(t => t.IsDefined(typeof(BlockDetailProviderAttribute))).SelectMany(t => new ToolbarActionInfo(t).Actions.Select(a => a switch {
    DetailModelButtonToolbarAction press => new SavedThing(SavedRecord.Slots, _version, t.FullName, "press " + press.MethodName, "button"),
    DetailModelToggleToolbarAction flip => new(SavedRecord.Slots, _version, t.FullName, "flip " + flip.PropertyName, Text(t.GetProperty(flip.PropertyName).PropertyType)),
    DetailModelSetToolbarAction set => new(SavedRecord.Slots, _version, t.FullName, "set " + set.PropertyName, Text(t.GetProperty(set.PropertyName).PropertyType)),
    _ => new(SavedRecord.Slots, _version, t.FullName, a.ToString(), a.GetType().Name) }));

  IEnumerable<SavedThing> OfFile((string File, string Holds) one) {
    foreach (var (name, holds) in InFile(one.Holds)) yield return new(SavedRecord.Files, _version, one.File, name, Text(holds));
  }
  IEnumerable<(string Name, Type Is)> InFile(string holds) {
    if (plugin.GetType(holds) is not { } type) return []; // (0.8.32 had no list of places)
    var how = (type.DeclaringType ?? type).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Select(f => f.GetValue(null)).OfType<JsonSerializerOptions>().First();
    return InJson(type, "", new JsonSerializerOptions(how) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() }, []);
  }
  /// Every value that can stand in such a file: "Ends[].Exit" is the exit of each of its ends.
  static IEnumerable<(string Name, Type Is)> InJson(Type type, string before, JsonSerializerOptions how, Type[] above) {
    if (Nullable.GetUnderlyingType(type) is { } maybe) return InJson(maybe, before, how, above);
    var info = how.GetTypeInfo(type);
    if (info.ElementType is { } each) return InJson(each, before + "[]", how, above);
    if (info.Kind != JsonTypeInfoKind.Object || above.Contains(type)) return [];
    return info.Properties.Where(p => !p.IsExtensionData && (p.Get ?? (object)p.Set) != null).SelectMany(p => InJson(p.PropertyType, $"{before}.{p.Name}".TrimStart('.'), how, [.. above, type]).Prepend(($"{before}.{p.Name}".TrimStart('.'), p.PropertyType)));
  }
  /// Every choice of our own code (an enum) that a generator or one of our files saves, by its name or by its number: neither may change. And what a saved text may say.
  IEnumerable<SavedThing> Words() =>
    Written.Where(t => !IsPanel(t)).SelectMany(t => SerializationHelper.GetSchema(t).Members.ToArray().Select(m => m.Value.Type)).Concat(WorldFiles.SelectMany(w => InFile(w.Holds)).Select(m => m.Is)).SelectMany(Choices).Distinct().OrderBy(c => c.Name, StringComparer.Ordinal)
      .SelectMany(c => Enum.GetValues(c).Cast<object>().Select(v => new SavedThing(SavedRecord.Words, _version, c.Name, v.ToString(), Convert.ToInt64(v).ToString())))
      .Concat(NamedWords.SelectMany(w => (w.Names(plugin) ?? []).Select(name => new SavedThing(SavedRecord.Words, _version, w.Field, name, "name"))));
  static IEnumerable<Type> Choices(Type type) => type.IsEnum ? [type] : type.IsArray ? Choices(type.GetElementType()) : type.GetGenericArguments().SelectMany(Choices);
  static string Text(Type type) => Nullable.GetUnderlyingType(type) is { } maybe ? Text(maybe) + "?" : type.IsArray ? Text(type.GetElementType()) + "[]" : type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(Text))}>" : type.Name;
}
