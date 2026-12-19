"""Saves the textures packed in an owner .blend file, byte for byte, into a folder: -- <folder>"""
import os
import sys

import bpy

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
for im in bpy.data.images:
    if im.packed_file is None:
        continue
    path = os.path.join(out, im.name)
    with open(path, "wb") as fh:
        fh.write(im.packed_file.data)
    print(f"[maps] {im.name} {im.size[0]}x{im.size[1]} -> {path}")
