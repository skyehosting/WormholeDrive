using System.Reflection;
/// The plugin's own list of replaced blocks (Rules/BlockSuccessors.cs), asked in the built plugin. A build that has none replaces nothing.
sealed class Successors(Assembly plugin) {
  readonly Type _list = plugin.GetType("WormholeDrive.Rules.BlockSuccessors");
  public IReadOnlyDictionary<Guid, Guid> All => _list == null ? new Dictionary<Guid, Guid>() : (IReadOnlyDictionary<Guid, Guid>)(_list.GetProperty("All")?.GetValue(null) ?? _list.GetField("All").GetValue(null));
  /// The block that stands for this one now: itself, if it wasn't replaced.
  public Guid Of(Guid id) => _list == null ? id : (Guid)_list.GetMethod("Of", [typeof(Guid)]).Invoke(null, [id]);
}
