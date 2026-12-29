# Cooling research: hydrogen, ice, alarm, large warhead (game 4.1.1.97)

DEC = the game's assemblies, decompiled, CONTENT = Steam SpaceEngineers2/GameData/Vanilla/Content.
Namespaces: R = Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources, G = Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources.

Correction to the brief: our block is NOT cloned from the gravity generator. tools/content/block_defs.py:50-64 builds it from
Templates/BasePowerableBlockBreakable (PowerableBlockDefinition b3c2c4c7-3ebe-44b7-9ebf-a9906897621f) plus the JumpDrive_750 model (a
model only; vanilla has no jump drive block). Its dummies are Rotor*, Particles, ConstructionParticles, ExplosionCentre, Terminal_01
and nothing else (block_defs.py:49-56). It has NO ConveyorComponent and NO conveyor port dummies and NO inventory.

## 1. Hydrogen

Resource: CONTENT/System/ResourceTypes/Hydrogen.def
- Guid a0e12811-7f81-4735-aef4-b74ef0c2d395, Name "ResourceHydrogen" (StringId.Get("ResourceHydrogen")).
- FlowRateUnits LitersPerSecond, StorageUnits Liters, RequiresConveyors **true**, no MassPerUnit (0).
- Electricity (bcded093-...) has RequiresConveyors false: that is why our electricity consumer works with no ports. Oxygen d129d38e..., Water aae86c3c... also true.

Who uses it:
- Hydrogen thrusters/engines are ordinary powerable blocks: PowerableBlockDefinition.ConsumedResource {Type a0e12811...} +
  ConsumptionPriority (CONTENT/Templates/Blocks/BaseDefinitions/HydrogenThrustersPowerableBlockDefinition.def, priority 5). Thruster
  draw is `ResourcesRequiredToThrust` L/s (50: 0.75, 200: 4, 250: 12, 750: 120; Hydrogen/*/..._HydrogenThrusterDefinition.def).
- Tanks: ResourceContainerComponent (R/ResourceContainerComponent.cs:6), def TanksResourceContainer. Capacity (L) / max discharge (L/s):
  Hydrogen/150 8000 / 2000, /500 32000 / 4000, /1250 1,280,000 / 100,000 (Blocks/Tanks/Hydrogen/*/*TanksResourceContainer.def).
- ContainerMode { Auto, Charge (stockpile), Discharge } (R/ContainerMode.cs). Auto = ResourceNode.CreateStorage; each tank's
  node entity holds `ResourceContainerData { CurrentChargeValue, MaxCapacity, Mode }` (ResourceContainerComponent.cs:63-72).

Units (G/ResourceUnit.cs:625-637): flow is per second; `ResourceUnit.FlowValueToFrameValue(f) = f * (1/60)`, `FrameValueToFlowValue(v) = v / (1/60)`.
Per frame at 60 fps. Our Charge job (WormholeDriveComponent.cs:121-123) multiplies by its SparseUpdate period (10) to get the energy of
that span; do the same for litres.

### 1a. ResourceNode.CreateConsumer for hydrogen: works the same API, but NOT without a conveyor connection
`ResourceNode.CreateConsumer(StringId type, FixedPoint maxConsumption, ushort priority, ResourceFlowType flowType)` (G/ResourceNode.cs:120).
Distribution is per conveyor group for resources with RequiresConveyors (ResourceDistributorComponent.cs:~415-470):
`_conveyor.TryGetGroup(block)`; if the block has no ConveyorComponent it gets `BuildFakeGroup(...)`, an isolated group containing only
that block, so the consumer would never see a tank. So the node route needs the ports from section 2c. Snippet (same shape as ours):
```csharp
public static readonly StringId Hydrogen = StringId.Get("ResourceHydrogen");
DEntityContext _coolant;   // in OnAddedToScene, server only, next to the electricity charger
_coolant = ResourceNode.CreateConsumer(Hydrogen, 0, 1, ResourceFlowType.Adaptive).AttachTo(this);
public void SetCoolantRate(double litresPerSecond) =>
    _coolant.Set(ResourceNode.CreateConsumer(Hydrogen, (FixedPoint)litresPerSecond, 1, ResourceFlowType.Adaptive));
// MarkEntityForClose(_coolant) in OnBeforeRemovedFromScene, as for _charger.
```
Caveat 1: AttachTo<T> binds the node entity to our component (ResourceNode.cs:93-98), so the existing `Charge(drive, in ResourceFlow)`
job would also fire for the hydrogen node and add litres as kJ. Add `in ResourceNode node` to the job signature and branch on
`node.ResourceType`, or write two jobs with distinct filters (not verified that `in ResourceNode` is accepted as a job parameter; the game's own
`ResourceEntity_AdjustCharge` takes `Writable<ResourceNode>` and `ResourceFlow flow`, so reading it should be fine).
Caveat 2: Adaptive = partial supply (what we want for cooling; AllOrNothing only consumes if the full max rate is available). Priority:
thrusters 5, our charger 0; pick 1-4 so cooling beats charging but a thruster beats cooling (or higher if overheating must win).
Caveat 3: only tanks in the same conveyor group (and groups linked via connectors) are reachable; that is the genuine "ship's tanks" behaviour.

### 1b. Reading and draining tanks directly (no ports required; same technique as DrivePower.cs:19-40 for batteries)
```csharp
static readonly StringId H2 = StringId.Get("ResourceHydrogen");
List<ResourceContainerComponent> Tanks(CubeGridComponent grid) {          // grid-wide, includes subgrids (includeSubgrids default true)
    var l = new List<ResourceContainerComponent>();
    grid.VisitAllBlocksWithComponent<ResourceContainerComponent>(b => { if (b.ResourceType.Name.Equals(H2)) l.Add(b); });
    return l; }
double HeldL  = tanks.Sum(t => (double)t.CurrentChargeValue);   // litres (FixedPoint); MaxChargeValue = capacity; CurrentChargeLevel = 0..1
// drain `litres` (returns what could not be taken):
foreach (var t in tanks) { var take = FixedPoint.Min((FixedPoint)litres, t.CurrentChargeValue); if (take <= 0) continue;
    t.ResourceEntity.GetWritePtr<ResourceContainerComponent.ResourceContainerData>().CurrentChargeValue -= take; litres -= (double)take; if (litres <= 0) break; }
```
Direct write is safe: `ResourceEntity_AdjustCharge` (ResourceContainerComponent.cs ~598) only adds `flow/60` each frame to that same field;
the write is picked up by NotifyChargeChanged (mass, UI). It ignores Mode (works on stockpiled tanks) and conveyor connectivity (a tank
on the grid but cut off from the drive still counts; to respect that, require the drive's ConveyorComponent and test
`grid.Entity.Get<ConveyorSystemComponent>().TryGetGroup(drive.DEntity)?.Blocks.Contains(tank.DEntity)`).
In creative (CreativeTag) tanks with InfiniteSourceInCreative are not drained by flow, but a direct write still drains them; skip if
you want creative to be free. Not checked: tanks on a different grid joined by a connector (grid-wide visit does not reach them).

## 2. Ice and cargo containers

Item: CONTENT/Items/Ores/IceOre/IceOreItem.def, ItemDefinition **6ae64849-8c10-4341-88da-dbe385cbb3bb**, DisplayName "OreIce",
MassPerUnit 1, VolumePerUnit 0.0001 (iron ore: 0.0002), Type Ore. Look it up: `Singleton<DefinitionManager>.Instance.TryGetDefinition(new Guid("6ae64849-8c10-4341-88da-dbe385cbb3bb"), out ItemDefinition ice)`
(same call we use for ExplosionDefinition in DarkPassage.cs:134).

O2/H2 generator: Blocks/O2H2Generator/{150,250}/*_ItemToResourceConverter.def: per 1 ice -> **4 L hydrogen** (ResourcesProduced rate 4 for
a0e12811, 2 L for oxygen d129d38e); 150 handles up to 25 ice/s (100 L/s), 250 up to 225 ice/s (1000 L/s), needing 800 / 1600 kW.
So "1 ice = 4 L H2" is the vanilla equivalence to use for the ice cooling option.

### 2a. Count / remove ice (InventoryComponent, DEC/Game2.Simulation/Keen.Game2.Simulation.WorldObjects.Items/InventoryComponent.cs)
- `FixedPoint CountItem(ItemDefinition)` (l.1411), `bool HasItem(ItemDefinition)`, `ItemStack RemoveItemByDef(ItemDefinition, FixedPoint? amount)` (l.1381,
  returns the removed stack: check `.Amount`), `ReadOnlySpan<ItemStack> Items` (stack has `Definition`, `Amount`, `MetaData`).
```csharp
double TakeIce(IEnumerable<InventoryComponent> invs, ItemDefinition ice, double want) {
    double got = 0; foreach (var inv in invs) { if (got >= want) break;
        var have = inv.CountItem(ice); if (have <= 0) continue;
        got += (double)inv.RemoveItemByDef(ice, FixedPoint.Min((FixedPoint)(want - got), have)).Amount; }
    return got; }
```
Not verified whether run-time writes need a particular job phase; our server code after Session.Update is the same situation as the battery
writes in DrivePower, so expect it to work. Inventory changes raise ItemChange signals for the conveyor/UI themselves.

### 2b. Containers attached through conveyor ports (API)
- Per grid: `ConveyorSystemComponent sys = drive.Grid.Entity.Get<ConveyorSystemComponent>()` (DEC/.../Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors/ConveyorSystemComponent.cs).
  `int node = sys.GetNodeBySubgraphId(drive.DEntity, 0)` (l.1311), `sys.HasNodeWithSubgraphId(...)` (l.1319),
  `sys.ConveyorGraph` (l.1078) -> `ConveyorNode n = graph.GetNode(node)` (ConveyorGraph.cs:45): `n.Edges` is `Dictionary<int neighbourNodeId, EdgeInfo>`,
  `graph.GetNode(id).Owner` is the neighbour's DEntity, `graph.GetInventoriesByNode(id)` (l.84) gives its inventories. That is the direct-neighbour query:
```csharp
foreach (int other in graph.GetNode(node).Edges.Keys) foreach (InventoryComponent inv in graph.GetInventoriesByNode(other)) yield return inv;
```
  (A plain filter/line node between has no inventory; walk through it if you want transitive reach.)
- Transitive: `ConveyorSystemComponent.IterateReachableInventories(int startNodeIdx, ConveyorSystemComponent sys, ItemDefinition? filterItem, followEdgeDirection: true, mustContainTheItem: true)` (l.2427)
  returns every inventory reachable by conveyor (whole network, struct enumerator, `using`/Dispose). `TryGetGroup(DEntity block, int subgraphId=0)` -> `ConveyorGroup.Blocks` (HashSet<DEntity>), `.Nodes`.
- Cargo containers register ConveyorComponent + tag "Inventory" (CargoContainers/*/..._ServerComposition.def l.19-23); inventory by tag:
  `block.Entity.TryGet<InventoryComponent>(StringId.Get("Inventory"))`.

### 2c. Does our block have ports? No. What it needs (all verified in decompile, nothing verified in-game)
1. Composition (both server and client; Barrel125 does exactly this): a component entry
   `{Definition: aac92875-aa46-4d0f-af17-4b95e80364c6 (Blocks/Conveyors/Shared/AutogeneratedConveyorComponent.def, ConveyorSubgraph null), Type: Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors.ConveyorComponent}`
   -> in block_defs.py add to the `comp(...)` extras lists (like `anim`). ConveyorComponent needs ModelComponent + CubeBlockComponent (already there).
2. Dummies in WormholeDrive_BlockModel (the `dummies` list, block_defs.py:49-56) with Type **29d45e5b-2ddf-4ba5-9031-885260550947** ("UseConveyor": both pipeable
   and interactable; ConveyorHole e4203734-4c68-4490-a77e-7e299ad6839d is pipe-only), a unique non-empty Name (e.g. "ConveyorFront"), Scale (X,Y,0.05).
   Autogeneration is in ConveyorGraphPostProcessor.cs:80-130 (every dummy of a Pipeable/Interactable type with a Name becomes an edge; Breakable blocks always become a node, not a line).
   Config: CONTENT/System/GridConveyorSystem.def.
3. Matching rule (ConveyorElementTranslator.cs:318-420): from the port, target cell = `Vector3I.Round(4*pos + 0.5*forward)` (cell = 0.25 m); the neighbour block must have a
   pipeable dummy within 0.0625 m (sq-dist <= 0.00390625) of the SAME world point with identical X/Y scale (Z ignored). So port size must match:
   large = **1.5 x 1.5**, small = **0.5 x 0.5** (CargoContainer150: ConveyorFront/Back 1.5, ConveyorLeft/Right 0.5; tank500 top/bottom 1.5). Different size = no link.
   Port forward = dummy orientation forward, pointing OUT of the block; position on the cell face, depth tolerance validated in ConveyorCompositionValidator.cs:236 (a hint, not an error).
   Reference: tank500 `ConveyorTop01` pos (0.125, 2.6135, 0.125), orientation (0.7071,0,0,0.7071), scale (1.5,1.5,0.05), SupportingFracture "Fracture_01" (optional).
   Our dummy positions use 0.125 as the block centre (block_defs.py:50), so a face-centre port = centre +/- halfsize on one axis. UNKNOWN: our model's exact extents,
   and which face real containers will touch; measure in the editor or from JumpDrive_750 bounds.
4. "Any size, small or large": a dummy has ONE scale, so a face accepts only one size. To accept both you need two dummies (1.5 and 0.5) at the matching positions of the
   neighbours' ports; real containers put a 1.5 port at the face centre and 0.5 ports at the side offsets, so you would add both at the centre plus offsets. This is fiddly.

### 2d. Simplest fallback: containers physically touching the block (no ports, no content change)
Needs no ConveyorComponent; hydrogen cannot use it, ice can. Neighbour blocks via `CubeGridComponent.GetBlock(Vector3I)` (CubeGridComponent.cs:1684, returns Entity?),
cells of our block from `CubeBlockComponent.GetTransformedOccupiedCellGroup(int)` -> BoundingBoxI (l.4315; check inclusive/exclusive Max) or `GetFirstOccupiedCell()` (l.4310).
```csharp
foreach (var d in new[]{new Vector3I(1,0,0),new(-1,0,0),new(0,1,0),new(0,-1,0),new(0,0,1),new(0,0,-1)})
  foreach (Vector3I c in cellsOfDrive)  { var e = grid.GetBlock(c + d); if (e == null || e == driveEntity) continue;
      var inv = e.TryGet<InventoryComponent>(StringId.Get("Inventory")); if (inv != null) found.Add(inv); }
```
Cell size is 0.25 m (the `4 *` in the matcher), so a big block spans many cells; loop over the bounding box faces, not just one cell.
Use a HashSet<Entity> to dedupe. Also accepts any container size and ignores conveyor "enabled" state. Works for the user's "any port wall attached" wording as "touching the block".
Hybrid: do 2d now, add ports later.

## 3. Alarm

Vanilla sound block (Game2.Client/.../Sound/SoundBlockComponent.cs): the block's client composition holds `VRage.Audio.Components.SpatialAudioComponent`
(in Templates/BasePowerableBlockBreakable_ClientComposition.def:55, so our client block already has it). Play = `AudioEvent.FromString("event:/...")` then
`_audioComponent.Play(evt, volume)` (DEC/VRage.Audio/.../SpatialAudioComponent.cs:136), `Stop(evt, fadeOut)`, `SetVolume`, `IsPlaying`, `TryGetInstance`.
The instance is `AttachEntity(block)`, i.e. 3D at the block and follows it. The server only sends `PlayStateData`/loop flag; each client plays locally. "Looping" is the
sound block re-requesting a new instance after `_loopDelay` (OnLoopJob l.~157), i.e. events are one-shots, not authored loops.
Candidate vanilla events (SoundBlock25_SoundBlockDefinition.def AvailableEvents; whether any is a short alarm loop is not knowable from defs, FMOD banks are binary):
- `event:/UI/SoundBlock/Warning` (key 2a7782c7-bea0-4021-a65a-8ac24e0cdc9a)
- `event:/UI/SoundBlock/SoundBlockAlert_0505_3|4|6|7|8` (keys e6e9b1b3-6885-4010-a8a0-725a0f0b2f4a, 47553212-c598-4ee2-b4e0-d18a72c840ea, f6695b42-c813-4d42-8900-f158b78ee540, 777c6d52-6816-4242-8844-deb6a784b297, 0b61dead-55b1-47de-ac38-ee02e117fae4)
- voice: `SoundBlock_voc_WarningWarheadActivated` (4152cc97-ae43-4e76-82cf-0632cbad40bc), `_HydrogenLow` (54083c6c-3957-4abf-91f7-a4ff73712152), `_HydrogenStorageDepleted` (927ebfaf-ccec-4813-8410-11012c982f7c), `_LowPower`
- cockpit: `event:/UI/CockpitStallWarning`.
Our own: SoundBoard.Play(name, Vector3D? place, volume, loop, near, reach, fadeIn) (Game/Effects/SoundBoard.cs:50) returns a Voice with SetVolume/FadeOut/Place; real
loop (MODE.LOOP_NORMAL), no doppler, follows the listener. **Simpler = our own path**: nothing to author on the block, loop is native, volume changes per frame, we already ship it.
FYI it is already in the tree: Game/Client/Alarms.cs (uses `sounds.Play("alarm", pos, vol, loop: true, near: 12, reach: 260)`, driven by `AlarmNews` from the server)
and Sounds/alarm.ogg exist. Vanilla route needs the drive's client component to take `[Component] SpatialAudioComponent` and a replicated flag; only worth it for matching the game's mixing.

## 4. Largest warhead (explosion + look)

Warhead dir names are size codes; the big one is **Blocks/Warheads/250** (Warhead250).
- ExplosionDefinition **e17de747-821c-419d-913f-d396302c2a12** (Warhead250_ExplosionDefinition.def): ExplosionRadius **18**, BlastWaveCoefficient 2.5 (blast-wave radius 45 m),
  MaximumVoxelHardnessAffected 9, damage by type: Block 14000 (235c92de-...), Player_Character 300, Flora 80000, FloatingObject 400, NPC_Character 300.
  Small (Warhead50, 613fb81e-...): radius 8, coef 3 (24 m), Block 4000, Character 250, Flora 8000, FloatingObject 200, NPC 250, hardness 8.
  The 250 is therefore ~2.25x radius, 3.5x block damage. No larger explosion exists (largest other ExplosionRadius: hydrogen tank 6, meteor 10).
- Look = EntityCompositeDefinition **369adcdc-cae9-4910-9deb-db895f7c550c** (Warhead250_ServerComposition, used as `ItsLook` equivalent: 84bbadcf is Warhead50_ServerComposition).
  Prefab binding e85fee60-98c5-4687-96b1-2999b7e719d9 (ClientPrefab 1db0a9c8-...); effect chain ExplosiveBlockEffects 21ae3045 -> AudioVisualEffect 29d677e0-7d8d-44ba-bc09-4398468cea5c
  (`event:/SFX/Explosions/ExplosionWarhead250`, particles 4391c4ae-8536-4f15-99c3-d017433a7fe6). Block timer def 7f4efd69-... (not needed).
- Setting it off exactly like DarkPassage.cs:111-117, only the two GUIDs change:
```csharp
static readonly Guid BigWarhead = new("e17de747-821c-419d-913f-d396302c2a12"), BigLook = new("369adcdc-cae9-4910-9deb-db895f7c550c");
var hit = new ExplosionHit(blast, at, damageScalar: 1f, radiusScalar: 1f);      // ctor: ExplosionHit(def, center, fromProjectile=false, damageScalar=1, radiusScalar=1, destroyInRange=false, normal=null)
session.Get<IExplosions>().CreateExplosionAsync(hit, (PhysicsMaterialDefinition)null!, applyDamage: true).SkipWait();
session.Get<IExplosionEffects>().CreateExplosionEffect(at, Vector3.Up, (float)(blast.ExplosionRadius * radiusScalar), look, null, false);
```
  Overloads (IExplosions.cs:16,21): `(ExplosionHit, PhysicsMaterialDefinition, applyDamage, useExtendedLightRadius)`; `(ExplosionHit, Entity explosiveProvider, applyDamage, AudioParameter?, useExtendedLightRadius)`
  where the provider's own composition supplies the look/sound (so it needs an entity whose composition carries the explosive effects, e.g. a spawned warhead; our drive's would play nothing).
  Radius/damage scale linearly with the scalars (Radius = ExplosionRadius * radiusScalar, BlastWaveRadius = Radius * coefficient); a "very large" blast = radiusScalar 2-3 on the 250 def.
  The blast applies physics-query damage to every body in BlastWaveRadius (ExplosionsServerSessionComponent.cs ApplyExplosionAsync ~l.152-215), with cover checks via `CoverLayers`.

## Not found / open
- Exact model extents of JumpDrive_750 and hence port coordinates (needs editor/measurement).
- Whether any vanilla alarm event loops, and its FMOD parameters (banks are binary; only event names are in .def files).
- Whether `in ResourceNode` is accepted as a job parameter next to `in ResourceFlow` (likely; unverified).
- Hydrogen tanks on other grids via connector/rotor are not covered by grid-wide `VisitAllBlocksWithComponent`.
- Item volume/mass unit scale (m3/kg assumed); only the relative values (ice 0.0001 vs iron 0.0002, mass 1) are certain.
