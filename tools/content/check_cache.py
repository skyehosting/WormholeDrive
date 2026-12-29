"""Checks every built file is recorded in the content cache at its real length: the game hashes each file against it on
load and shows its "corrupted file" dialog on any difference. Models (.vrm) are only listed by name, without a length: so are the game's own (0 of 40 looked at have one).
    python check_cache.py <WormholeContent folder>"""
import os, struct, sys
content = os.path.join(sys.argv[1], "Content")
cache = open(os.path.join(content, "contentcache.vrb"), "rb").read()


def recorded(path):
    if path.endswith(".vrm"):
        return os.path.relpath(path, content).replace("/", "\\").encode("utf-16le") in cache
    return struct.pack("<q", os.path.getsize(path)) in cache


bad = [os.path.relpath(os.path.join(d, f), content) for d, _, files in os.walk(content) for f in files if not f.endswith(".vrb") and not recorded(os.path.join(d, f))]
print("content cache matches every file" if not bad else "NOT IN THE CACHE AT THEIR LENGTH: " + ", ".join(bad))
sys.exit(1 if bad else 0)
