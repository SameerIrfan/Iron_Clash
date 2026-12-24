"""
Shared steps of the import_owner_*.py scripts: the repo's folder, the FBX export into Unity and the hierarchy check.
"""
import os
import sys

import bpy

LOW = "_LOW"  # X_LOW is the lighter mesh of X for far away: Unity makes it X's second detail level (DetailBuilder.cs)


def repo_root():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--out" in argv:
        return os.path.abspath(argv[argv.index("--out") + 1])
    return os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def export_fbx(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.data.objects:
        o.select_set(not o.name.startswith("_"))
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        colors_type="SRGB",
        add_leaf_bones=False,
        bake_anim=False,
    )


def check_hierarchy(root_name):
    """Everything exported must sit under the model's root, or Unity gets stray objects."""
    strays = [o.name for o in bpy.data.objects if not o.name.startswith("_") and o.parent is None and o.name != root_name]
    if strays:
        raise RuntimeError(f"Objects outside {root_name}: {strays[:10]}")
