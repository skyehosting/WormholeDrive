using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils;
/// One of our drives as it is found in the content: its name there, in recipes.json and in the plugin (Rules/DriveSize.cs), its two prefabs, and how many conveyor ports it has.
/// Mirror: it has a model of our own with one, whole, dented and broken. Core: the same with a ball that has a wormhole in it. Moving: how many parts of it move.
/// Ice: how many kilograms of it its own storage holds (tools/content/drives/ice_storage.py); 0: it has none.
/// InMenu: not one of those that are only there for what is built with them. Standby: not given to players yet, neither in the menu nor to be built in survival.
/// OlderOf: it is the older look of that one, kept for the worlds it stands in (OlderModels.cs).
record OurDrive(string Name, string Size, Guid Server, Guid Client, int Ports = 0, bool Mirror = false, bool Core = false, int Moving = 0, int Ice = 0, bool InMenu = true, bool Standby = false, string OlderOf = null) {
  /// Which recipe in recipes.json it is built by: the newer station machines share theirs.
  public string Recipe => Size.StartsWith("Station") && Size != "Station" ? "StationMachine" : Size;

  public static readonly OurDrive[] All = {
    new("WormholeDrive", "Large", new("79b66adb-326f-5271-8891-5c82d8894afb"), new("c0e949ea-d2ab-5c3d-bc64-085889734dec"), InMenu: false),
    new("WormholeDriveSmall", "Small", new("6d3463ab-a799-51eb-af2d-65174a75a7ae"), new("3d57559e-d1eb-5ec2-8370-73a960833755"), InMenu: false),
    new("WormholeDriveStation", "Station", new("7be2c7b1-8340-5658-99bd-9d287bc7e67f"), new("0ebc074e-5949-5d09-854a-cdb1a93abc43"), InMenu: false),
    new("WormholeDrivePerformance", "Performance", new("e7fb6114-ec20-5209-87e9-62bb68f564cc"), new("361b062a-d03e-588b-aac9-0f6dd7d00f54"), Ports: 1, Mirror: true, Moving: 1, Ice: 3_500),
    new("WormholeDriveIndustrial", "Industrial", new("3c849d4d-2e31-5223-8403-71a645b1ea34"), new("51e964de-c445-5229-9d03-d555ec4bfea5"), Ports: 1, Mirror: true, Moving: 7, Ice: 9_000),
    new("WormholeDriveMilitary", "Military", new("4bd21a69-15b6-525a-94ee-4515b365dec7"), new("ace42188-2127-5448-974f-d34a1665df2d"), Ports: 2, Mirror: true, Moving: 19, Ice: 20_000),
    new("WormholeDrivePrototechPerformance", "PrototechPerformance", new("5e14bfb1-a431-50b9-a426-d0b37a5f2411"), new("d85cfe3d-d989-5c17-ad34-509e4c4b24ec"), Ports: 1, Mirror: true, Moving: 15, Ice: 5_000),
    new("WormholeDrivePrototechIndustrial", "PrototechIndustrial", new("6758743f-d027-58eb-875c-08433d07b627"), new("2cd83219-939b-5578-beb9-075c053e8f7e"), Ports: 1, Mirror: true, Moving: 12, Ice: 15_000),
    new("WormholeDrivePrototechMilitary", "PrototechMilitary", new("bf1a2cbc-3e11-5d82-961e-fddfcb7abf7a"), new("1b4bc8f7-871b-5a98-823b-0567817f0346"), Ports: 1, Mirror: true, Moving: 34, Ice: 35_000),
    new("WormholeDriveStationCage", "StationCage", new("04e5a3fb-76f1-5de3-a799-0f747ba5b4aa"), new("9f174dad-b987-5353-a672-840900a50a58"), Ports: 5, Core: true, Moving: 6, Ice: 16_800),
    new("WormholeDriveStationVessel", "StationVessel", new("43da9317-62d5-5b79-9a1f-e832c6948554"), new("3d376375-81dc-591e-bc81-329cbebbaddd"), Ports: 3, Core: true, Moving: 23, Ice: 16_800),
    new("WormholeDriveStationWall", "StationWall", new("b683d96c-29cf-5e02-a6bc-1f1b4d768334"), new("3003e9a1-e5da-5180-ba62-170291a80024"), Ports: 3, Mirror: true, Moving: 3, Ice: 16_800, InMenu: false, Standby: true) };

  /// How many lines of each check there have to be (tools/package.sh): one for each drive, one for each port on either side, one for each model with a mirror, one for each drive with moving parts, one for each model with a core.
  public static void Count() => Console.WriteLine($"OURS {All.Length} {All.Sum(d => 2 * d.Ports)} {All.Count(d => d.Mirror) * 3} {All.Count(d => d.Moving > 0)} {All.Count(d => d.Core) * 3}");

  public bool Load(out PrefabDefinition server, out PrefabDefinition client) =>
    Singleton<DefinitionManager>.Instance.TryGetDefinition(Server, out server) & Singleton<DefinitionManager>.Instance.TryGetDefinition(Client, out client);
}
