"""The storage for ice in our generators: an inventory of the game's own, as its gas generator has one, with which it fits itself into pipes, inventory screen,
saves and weight. It takes nothing but ice. No machine of the game fills or empties it: the plugin does, while the generator cools (Game/Server/Coolant.cs), and players can by hand.

It is a file of its own because no model hangs on it: after a change in here Blender has nothing to do (build_drives.sh)."""
from definitions import G

ITEMS = "Game2:Keen.Game2.Simulation.WorldObjects.Items."
ICE = "6ae64849-8c10-4341-88da-dbe385cbb3bb"            # the game's ice, 1 kg a piece
# The key under which every world keeps what is in it: never to be changed. The storage has to be the last part of a block, or whoever plays with a version
# without it would send the server a block in which every part after it is taken for another one. (So no other part may ask the game for this one as it is made: it would be put before that.)
SLOT, TAG = G("slotIceStorage"), "WormholeIce"
# Kilograms: about what the longest jump of the ship it is made for takes (Rules/CoreHeat.cs), for a station machine as much as the game's large gas generator holds.
HOLDS = {"Performance": 3500, "Industrial": 9000, "Military": 20000, "PrototechPerformance": 5000, "PrototechIndustrial": 15000, "PrototechMilitary": 35000,
         "StationCage": 16800, "StationVessel": 16800, "StationWall": 16800}


class IceStorage:
    """The storage of one generator. Only the server's half of a block has it, as with the game's gas generator."""

    def __init__(self, block, drive):
        """block: the name of its block; drive: its name in the line-up (line_up.py)."""
        self.name, self.holds = block + "_IceStorage", HOLDS[drive]

    def write(self, defs):
        """No limit of stacks: with one, ice could get lost on its way in. PreventStockpiling: gas generators and the like leave it alone."""
        defs.write(self.name, ITEMS + "InventoryDefinitionObjectBuilder", {"MaxStacks": None, "MaxMass": self.holds, "WhitelistedItems": [ICE], "WhitelistedTypes": "PresetAll", "InventoryName": "WormholeIceStorage",
                   "PreventStockpilingFromRemovingItems": True, "PreventStockpilingFromAddingItems": True, "ExcludeFromCapacityStats": False})

    @property
    def part(self):
        """For the composition (definitions.py)."""
        return SLOT, ITEMS + "InventoryComponent", G(self.name), TAG

    @property
    def empty(self):
        """For the prefab. A generator out of a world without the storage gets this one: so it has to be a real, empty one, never None."""
        return SLOT, {"$Type": ITEMS + "InventoryObjectBuilder", "Items": [], "DynamicFilter": {"WhitelistedItems": None, "WhitelistedTypes": "PresetAll"}, "IsLootGenerated": False}
