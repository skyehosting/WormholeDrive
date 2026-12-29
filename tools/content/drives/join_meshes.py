"""Puts together what each share of make_models.py says it made: python join_meshes.py <folder>. Leaves one meshes.json there."""
import glob
import json
import os
import sys

folder = sys.argv[1]; whole = {"drives": {}, "meshes": {}}; shares = sorted(glob.glob(os.path.join(folder, "meshes_*.json")))
for share in shares:
    with open(share, encoding="utf-8") as f:
        for what, made in json.load(f).items():
            whole[what].update(made)
with open(os.path.join(folder, "meshes.json"), "w", newline="\n") as f:
    json.dump(whole, f, indent=1)
for share in shares:
    os.remove(share)
print(f"JOINED {len(shares)} shares: {len(whole['drives'])} drives, {len(whole['meshes'])} meshes")
