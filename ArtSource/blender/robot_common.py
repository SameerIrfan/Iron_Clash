"""
Shared steps for every robot script: clear scene, build, count triangles, export FBX into Unity,
render the review turnaround and write a report. Each robot script only defines its build() function.
"""
import os
import sys

import bpy
import parts as P
import render

TRI_BUDGET = 10000  # robot with weapons, close-up detail (workflow Appendix B)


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
    """Everything exported must sit under the robot's root, or Unity gets stray objects."""
    strays = [o.name for o in bpy.data.objects if not o.name.startswith("_") and o.parent is None and o.name != root_name]
    if strays:
        raise RuntimeError(f"Objects outside {root_name}: {strays[:10]}")


LOW = "_LOW"


def build_distant(build):
    """The model for far away: the same build with fewer bevels and facets. Only its meshes stay, renamed X_LOW."""
    P.DISTANT = True
    build()
    P.DISTANT = False
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in meshes:
        o.parent = None
        o.name = o.data.name = o.name + LOW
    for o in [o for o in bpy.data.objects if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    return meshes


def place_distant(meshes):
    """Puts every X_LOW where X is. Unity makes it X's second detail level (DetailBuilder.cs)."""
    for o in meshes:
        full = bpy.data.objects[o.name[:-len(LOW)]]
        o.parent = full.parent
        o.matrix_parent_inverse = full.matrix_parent_inverse
        o.matrix_basis = full.matrix_basis


def run(asset_name, folder, build, height=1.0, distance=4.2, subtitle="", render_dir=None, category="Robots", budget=None):
    """category: the Art subfolder (Robots, Weapons, Shields). budget: triangle limit for non-robot assets."""
    repo = repo_root()
    P.clear_scene()
    far = build_distant(build) if category != "Arenas" else []
    build()
    place_distant(far)
    check_hierarchy(asset_name)
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.endswith(LOW)]
    tris = P.triangle_count(meshes)
    far_tris = P.triangle_count(far)

    fbx = os.path.join(repo, "IronClash", "Assets", "_Game", "Art", category, folder, asset_name + ".fbx")
    export_fbx(fbx)

    for o in far:
        o.hide_render = True
    out_dir = render_dir or os.path.join(repo, "ArtSource", "out", folder)
    engine = render.setup_stage(int(os.environ.get("IRONCLASH_RENDER_SIZE", "1024")))
    shots = render.render_turnaround(height, out_dir, asset_name, distance=distance)

    report = (f"{asset_name}\n{subtitle}\n"
              f"triangles: {tris} (robot+weapons budget {TRI_BUDGET}; body target <= {int(TRI_BUDGET * 0.6)})\n"
              f"triangles from far away: {far_tris or 'same'}\n"
              f"meshes: {len(meshes)}, sockets: {len([o for o in bpy.data.objects if o.type == 'EMPTY']) - 1}\n"
              f"render engine: {engine}\nfbx: {fbx}\n")
    if budget:
        report += f"budget for this asset: {budget}\n"
    if (budget and tris > budget) or (not budget and tris > TRI_BUDGET * 0.6):
        report += "WARNING: body is over 60% of the robot budget\n"
    with open(os.path.join(out_dir, "report.txt"), "w") as fh:
        fh.write(report)
    print(report)
    return shots
