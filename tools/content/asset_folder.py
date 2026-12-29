"""A folder of the content project's source: every file gets the id its name always had, and says what the builder may let pass."""
import json
import os
import shutil
import uuid

NS = uuid.UUID("6c0f3d52-7d0e-4d0f-9a51-5e2f1c9b7a10")
BUNDLES = {"System.Runtime": "1.0.0.0", "VRage": "4.1.1.97"}
META = "VRage:Keen.VRage.ContentPipeline."


def asset_id(name):
    return str(uuid.uuid5(NS, name))


class AssetFolder:
    def __init__(self, folder, within):
        self.folder, self._within = folder, within   # within: what its files' ids are made from
        os.makedirs(folder, exist_ok=True); self._note(folder, asset_id("folder:" + within))

    def path(self, file): return os.path.join(self.folder, file)
    def id_of(self, file): return asset_id(self._within + ":" + file)

    def named(self, file, settings=None):
        """Registers a file that lies here already. settings: what its maker in Keen's builder is told (type, values)."""
        self._note(self.path(file), self.id_of(file), settings); return self.id_of(file)

    def copy(self, source):
        """Gives back what other files name it by."""
        file = os.path.basename(source); shutil.copyfile(source, self.path(file)); return "{G}" + self.named(file)

    def write(self, file, kind, value, settings=None, bundles=BUNDLES):
        self._write(self.path(file), {"$Bundles": bundles, "$Type": kind, "$Value": value}); return self.named(file, settings)

    @staticmethod
    def _write(path, value):
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(value, f, indent=2)

    def _note(self, path, asset, settings=None):
        items = [{"$Type": META + "Project.Features.AssetProcessing.ProcessorSettingsMetadataItem", "Settings": {settings[0]: {"$Type": settings[0], **settings[1]}}}] if settings else []
        self._write(path + ".meta", {"$Bundles": BUNDLES, "$Type": META + "Metafiles.MetaData", "$Value": {"AssetID": asset, "InternalItems": items}})
