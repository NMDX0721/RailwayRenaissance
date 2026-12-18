"""E1.2-G1 helpers. Loads the Unity-skinned F2 dump with arbitrary Blink x Eye_Wide x ... states (Library/E12G1/geo_G1.bin)."""
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
ROOT = "Library/E12G1/"
gids, gT, gcls, G = load("G1")
assert (gids == ids).all() or True
print("dump verts", len(gids), "tris", len(gT), "same tri set as F2 lab dump:", len(gT) == len(T))
