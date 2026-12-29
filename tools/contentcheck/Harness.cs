using Keen.VRage.Core; using Keen.VRage.Core.EngineComponents; using Keen.VRage.Core.Extensions; using Keen.VRage.Core.Project; using Keen.VRage.Core.Platform.CrashReporting;
using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils; using Keen.VRage.Library.Filesystem; using Keen.VRage.Library.Localization; using Keen.VRage.Library.Diagnostics;
using Keen.VRage.Physics.Extensions; using Keen.VRage.Physics.Havok; using Keen.VRage.Platform.Windows; using System.Runtime.CompilerServices;
class Host : VRageCore {
  public Host(in CoreSettings s, string[] a) : base(in s, a) { }
  public EngineBuilder NewBuilder() => CreateEngineBuilder();
}
static class Harness {
  [MethodImpl(MethodImplOptions.NoInlining)]
  public static int Run(string[] args) {
    Keen.VRage.Library.Utils.Singleton<Keen.VRage.Library.Reflection.MetadataManager>.Instance.PushContext(System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(Entry.G, "SpaceEngineers2.dll")));
    string data = args[0]; var extra = args.Skip(2).ToArray();
    // As the game's PluginHost does: the plugin's types join the game's before any content loads.
    Keen.VRage.Library.Utils.Singleton<Keen.VRage.Library.Reflection.MetadataManager>.Instance.PushContext(System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1])));
    var cs = new CoreSettings { ApplicationName = "WormholeHarness", PlatformFactory = new VRageWindows(), SingleInstance = false, ShowMessageBoxOnCrash = false, CustomUserDataPath = data };
    var host = new Host(in cs, new[] { "-nosplash" });
    var eb = host.NewBuilder();
    var projects = new List<VRageProject> { LocalProjectLocator.GetProject(new FileInfo(Path.Combine(Entry.G, @"..\GameData\Vanilla\Vanilla.vrgproj"))) };
    foreach (var e in extra) { var p = LocalProjectLocator.GetProject(new FileInfo(e)); if (p.Exception != null) Console.WriteLine("vrgproj error " + p.Exception); Console.WriteLine($"append {p.Data.Name} type={p.Data.Type} id={p.Data.ProjectID.Guid}"); projects.Add(p); }
    var loc = new LocalProjectLocator(); projects.ForEach(loc.CacheProjectPaths);
    eb.AddLibrary(new LibraryEngineComponent.ObjectBuilder { ContentSetup = new RootPathSetup(), ValidateContentIntegrity = true, CrashReportingSetup = new CrashReportingSetup { GameID = "WormholeHarness", Options = CrashReportingOptions.Disabled, GameVersion = "0" } });
    eb.AddProjectManager(new ProjectManagerEngineComponent.ObjectBuilder { ProjectLocators = new Dictionary<string, IProjectLocator> { { "", loc } },
      CodeProviders = new Dictionary<ProjectType, IProjectCodeProvider> { { ProjectType.Vanilla, new GameCodeProvider { GlobalSearchPaths = new[] { Entry.G } } } } });
    eb.AddDefinitionSetManager();
    eb.AddEngineDataLoader(new EngineDataLoaderComponent.ObjectBuilder { Projects = projects });
    eb.AddPhysicsServer(new HavokPhysicsEngineComponentObjectBuilder());
    eb.AddLocalization();
    eb.Add<Keen.VRage.Core.StreamingResources.StreamingResourceManagerEngineComponent>(new Keen.VRage.DCS.Builders.EntityBuilder.ComponentBuildInfo { ObjectBuilder = new Keen.VRage.Core.StreamingResources.StreamingResourceManagerEngineComponentObjectBuilder { MemoryPoolBudgets = new Keen.VRage.Core.StreamingResources.MemoryPoolSize(1000000000L, 0L) } });
    eb.Add<Keen.VRage.Audio.EngineComponents.MinimalAudioEngineComponent>();
    eb.Dispose();
    Console.WriteLine("engine up; loaded projects: " + string.Join(", ", host.Engine.Get<ProjectManagerEngineComponent>().LoadedProjects.Select(p => p.Data.Name)));
    var sets = host.Engine.Get<DefinitionSetManagerEngineComponent>();
    Console.WriteLine("sets: " + string.Join(", ", sets.AvailableDefinitionSets));
    Probe.Merged(sets);
    IDefinitionSet Push(string s) {
      var b = ServiceLocatorContext.Builder.Create(default(ReadOnlySpan<object>));
      foreach (var c in host.Engine.Components) if (c is IDefinitionLoadingServiceProvider sp) sp.AddServices(ref b);
      GameServices.Add(host, ref b);
      var t = sets.PushDefinitionSetAsync(s, new Keen.VRage.Library.Serialization.ObjectBuilders.ObjectBuilderLoadingContext(b)); var sw = System.Diagnostics.Stopwatch.StartNew();
      while (!t.IsCompleted && sw.Elapsed.TotalMinutes < 5) { host.UpdateQueue.ProcessQueue(); Thread.Sleep(2); }
      var set = t.GetAwaiter().GetResult(); Console.WriteLine($"PUSHED {s} in {sw.Elapsed.TotalSeconds:0.0}s"); return set;
    }
    foreach (var s in new[] { "Core", "World" }) {
      try { var set = Push(s); if (s == "Core") Probe.Core(); else { SavedProbe.Run(System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]))); Probe.World(); OurDrive.Count(); MovingProbe.Run(); HungProbe.Run(); PlacedColourProbe.Run(); DriveProbe.Run(); SurvivalProbe.Run(); StorageProbe.Run(); BlockSheetProbe.Run(); PortProbe.Run(); BalanceReport.Run(); ModelReport.Run(Path.GetDirectoryName(Path.GetFullPath(extra[0]))); EscortProbe.Run(System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1])));
          // (Last: as for a world with other mods, all of the game's definitions are thrown away and made anew.)
          CostProbe.Run(() => { IDisposable old = null; Singleton<DefinitionManager>.Instance.PopDefinitionSet(set, d => old = d); old?.Dispose(); Push(s); }); } }
      catch (Exception e) { Console.WriteLine($"FAIL|the game can't load our content ({s}): " + e.ToString()[..Math.Min(6000, e.ToString().Length)]); break; }
    }
    // (Whether each file is the one that was built, the game finds out on the side, and writes what isn't into its log: run.sh looks there.)
    var files = FileSystem.Content.Validator; var since = System.Diagnostics.Stopwatch.StartNew(); bool all;
    do host.UpdateQueue.ProcessQueue(); while (!(all = files.WaitForPendingFileIntegrityChecks(TimeSpan.FromMilliseconds(50))) && since.Elapsed.TotalMinutes < 1);
    host.UpdateQueue.ProcessQueue(); if (!all) Console.WriteLine("FAIL|the game was not done looking at our files after a minute");
    Log.Default?.Flush(); Console.Out.Flush();
    Environment.Exit(0); return 0;
  }
}
