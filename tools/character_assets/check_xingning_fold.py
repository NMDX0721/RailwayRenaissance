"""Run with Blender after XingningSetup.Batch -xingningHands.

Check the held V pose. Exclude mixed-boundary faces so adjacent skin at
the finger webs does not count as an intersection between separate digits.
"""
from pathlib import Path

import numpy as np
from mathutils.bvhtree import BVHTree


def inspect_hand(folder, side, triangles):
    data = np.fromfile(folder / f"hand{side}.bin", "<f4").reshape(-1, 4)
    bones = (folder / f"bones{side}.txt").read_text(encoding="utf-8-sig").splitlines()
    tags = np.array([bone.split("_")[2] for bone in bones]+["Other"])[data[:,3].astype(int)]
    nearby = np.linalg.norm(data[:,:3], axis=1) < 90
    trees = {}
    failures = []
    for digit in ("Pinky", "Ring", "Thumb", "Other"):
        faces = triangles[(nearby & (tags == digit))[triangles].all(1)]
        if not len(faces):
            raise ValueError(f"Missing {side} {digit} triangles")
        ids, indices = np.unique(faces, return_inverse=True)
        tree = BVHTree.FromPolygons(data[ids,:3].tolist(), indices.reshape(-1,3).tolist(),
                                   all_triangles=True)
        for name, previous in trees.items():
            hits = len(previous.overlap(tree))
            print(f"{side} {name}/{digit} intersections={hits}")
            if hits and (digit != "Other" or name == "Pinky"):
                failures.append((side,name,digit,hits))
        trees[digit] = tree
    return failures


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[2] / "Library" / "XN"
    failures = []
    for hand in ("Left", "Right"):
        faces = np.fromfile(root / f"tri{hand}.bin", "<i4").reshape(-1,3)
        failures.extend(inspect_hand(root, hand, faces))
    if failures:
        raise ValueError(f"Folded digit or pinky contact regression: {failures}")
