"""Everything the game needs to know of one of our drives as a block: definitions, tile in the build menu, compositions, prefabs."""
from definitions import CATEGORIES, CB, SLOT_BLOCK, SLOT_BREAK, SLOT_MODEL, TERMINAL, BuildStages, G, base, dummy
from ice_storage import IceStorage

CONVEYORS = "Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors.ConveyorComponent"
CONVEYOR_RULES, CONVEYOR_HOLE = "aac92875-aa46-4d0f-af17-4b95e80364c6", "29d45e5b-2ddf-4ba5-9031-885260550947"    # the game's own: how any block with ports works, and what a port is
ELECTRICITY, REACTOR = "bcded093-f5c0-4997-af3a-a6fbd853ad66", "b3c2c4c7-3ebe-44b7-9ebf-a9906897621f"
MIDDLE, INSIDE = 0.125, 0.02                        # a block's middle in cells' measure; how far a port lies within its side, as on the game's blocks
SMALL, LARGE = (.5, .5, .05), (1.5, 1.5, .05)
HALF = .5 ** .5
FACING = {"-z": (0, 0, 0, 1), "+z": (0, 1, 0, 0), "-x": (0, HALF, 0, HALF), "+x": (0, -HALF, 0, HALF), "+y": (HALF, 0, 0, HALF), "-y": (-HALF, 0, 0, HALF)}
SKIN = {"VesperGrey", "VesperPearl", "VesperBlack", "VesperOrange", "VesperOrangeEdge", "VesperPlastic", "VesperPlasticDark",
        "VesperGreyShip", "VesperOrangeShip", "VesperOrangeEdgeShip", "VesperOliveShip", "VesperOliveEdgeShip", "VesperProtoPlateShip", "VesperProtoRim", "VesperPrimer"}   # bare metal until the drive is built


class DriveBlock:
    """Writes the definitions of one drive. order: its place among them in the tile it shares."""

    def __init__(self, defs, drive, files, order):
        self.name = "WormholeDrive" + drive.name; self._defs, self._drive, self._files, self._order = defs, drive, files, order
        self._moving_parts(); self._model(); self._block(); self._halves()

    @property
    def kind(self): return G(self.name + "_BlockKind")

    @property
    def tile(self):
        """Which tile of the build menu it is in (block_defs.py), unless it is on standby."""
        return G(next((group for start, group in (("Prototech", "WormholePrototech"), ("Station", "WormholeStation")) if self._drive.name.startswith(start)), "WormholeDrive") + "_BlockGroup")

    def _moving_parts(self):
        models = {name: self._files.moving(name) for name in self._drive.models()}
        def write(part): return self._defs.moving_part(f"{self.name}_{part.name}", models[part.model], part.movement, write(part.rider) if part.rider else None, painted=self._drive.takes_paint(part.model))
        for part in self._drive.moving:
            self._defs.write(f"{self.name}_{part.name}_DummyType", "VRage:Keen.VRage.Core.Model.DummyTypeDefinitionObjectBuilder", {}); write(part)
        self.plates = {G(f"{self.name}_{p.name}_Model"): (p.name, p.way) for p in self._drive.moving if p.way}   # what the plugin opens (plugin_tables.py)
        self.gimbal = {G(f"{self.name}_{p.name}_Model"): p.turns for p in self._drive.moving if p.turns}   # and what it turns
        self._defs.write(self.name + "_ConditionalSubParts", "Game2:Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsDefinitionObjectBuilder", {
            "SubParts": {G(f"{self.name}_{p.name}_DummyType"): G(f"{self.name}_{p.name}") for p in self._drive.moving},
            "MeshPartsToHideWhenActive": [{"Key": G("hide" + n), "Value": n} for n in self._files.resting]})

    def _dummies(self):
        middle = (MIDDLE,) * 3; out = [dummy(p.name + (str(i) if i else ""), G(f"{self.name}_{p.name}_DummyType"), tuple(MIDDLE + v + b for v, b in zip(at.at, p.begins)), q=at.quaternion) for p in self._drive.moving for i, at in enumerate(p.places)]
        out += [dummy(n, kind, middle) for n, kind in (("Particles", "e9f28118-a0cf-4c6c-b6ad-2e0719e6cf5a"), ("ConstructionParticles", "82c73d56-c77f-4ba7-a0a5-7f1438dd576b"), ("ExplosionCentre", "71e91ef6-11a4-4ba2-b034-9c8f77bee482"))]
        out += [dummy(n, TERMINAL, tuple(MIDDLE + v for v in p["at"]), p["size"]) for n, p in sorted(self._drive.terminals().items())]
        return out + [self._port(p) for p in self._drive.ports]

    def _port(self, port):
        at = self._drive.port_place(port); way = "xyz".index(port.side[1]); sign = 1 if port.side[0] == "+" else -1
        inside = [MIDDLE + v for v in at]; inside[way] -= sign * INSIDE
        return dummy(port.name, CONVEYOR_HOLE, inside, SMALL if port.size == "small" else LARGE, q=FACING[port.side], fr=self._drive.pieces.piece_at(at), section=False)

    def _model(self):
        f = self._files
        self._defs.write(self.name + "_BlockModel", "Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models.BlockModelComponentDefinitionObjectBuilder", {
            "Model": f.whole, "Dummies": self._dummies(), "FractureModel": f.broken, "DamagedModel": f.dented,
            "BuildProgressModels": BuildStages().of(f.parts, SKIN, f.whole, f.broken, True), "DamagedReplacementModels": [], "FractureReplacementModels": []})
        self._defs.write(self.name + "_Breakable", CB + "BreakableBlockDefinitionObjectBuilder", {"CriticalFractures": [{"Id": n} for n in self._drive.pieces.critical]})

    def _block(self):
        self._defs.own_group(self.name); self._defs.write(self.name + "_BlockKind", CATEGORIES + "BlockKindDefinitionObjectBuilder", {"Name": self.name, "Description": self.name + "Description", "OrderingPriority": self._order, "BlockGroups": [{"Key": G("grpOwn"), "Value": G(self.name + "_OwnGroup")}] + ([] if self._drive.standby else [{"Key": G("grp"), "Value": self.tile}])})
        self._defs.recipe(self.name + "_Recipe", self._drive.cost); block = base(REACTOR)
        block.update({"UIData": {"Name": self.name, "Icon": self._files.icon()}, "Recipe": G(self.name + "_Recipe"), "BlockKind": self.kind, "PCU": 100,
                      "ConsumedResource": {"Type": ELECTRICITY, "Amount": 50}, "ConsumptionPriority": {"Priority": 4}, "MountPointsGroupsPerDirection": {}})
        self._defs.write(self.name + "_Block", CB + "PowerableBlockDefinitionObjectBuilder", block)

    def _halves(self):
        """The server's and the client's: the reactor's, with who may use it, conveyors, its storage for ice and what moves put in (the drive itself: add_plugin_parts.py)."""
        n = self.name; own = {SLOT_BLOCK: n + "_Block", SLOT_MODEL: n + "_BlockModel", SLOT_BREAK: n + "_Breakable"}; permissions, animation, parts, conveyors = (G("slot" + s) for s in ("Permissions", "Anim", "Subparts", "Conveyors"))
        moves = (animation, "Game2:Keen.Game2.Simulation.GameSystems.RigidAnimations.FunctionalBlockAnimationControllerComponent", None, "FunctionalBlockAnimationControllerComponent"); ports = (conveyors, CONVEYORS, CONVEYOR_RULES, "ConveyorComponent"); ice = IceStorage(n, self._drive.name); ice.write(self._defs)
        self._defs.composition(n + "_ServerComposition", "d6b1a072-ef93-47fe-836d-165b00dac2dc", own, [(permissions, CB + "BlockPermissionsComponent", None, "BlockPermissionsComponent"), moves, ports, ice.part])
        self._defs.composition(n + "_ClientComposition", "5931874e-15e7-4b21-aee9-68a125b76778", own, [(parts, "Game2:Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsComponent", G(n + "_ConditionalSubParts"), "ConditionalSubPartsComponent"), moves, ports])
        self._defs.prefab(n + "_Server", "1fa87190-7256-4125-9fda-29ce92b98f86", n + "_ServerComposition", [(permissions, {"$Type": CB + "BlockPermissionsObjectBuilder", "AccessType": None, "AccessGroup": None}), (animation, None), (conveyors, None), ice.empty])
        self._defs.prefab(n + "_Client", "57ffe0a6-678c-4090-afc8-b344b970f474", n + "_ClientComposition", [(parts, None), (animation, None), (conveyors, None)]); self._defs.binding(n)
