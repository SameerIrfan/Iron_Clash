# Prints every add-on model's parts and their extents in the robot's own space (forward is -Y), for ArtSource/tools/make_fittings.py
import bpy,sys,glob,os
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "OwnerArtPacks", "Weapons", "FBX", "")
for f in sorted(glob.glob(D+"*/*.fbx")):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    print("##",os.path.basename(f)[:-4])
    for o in bpy.data.objects:
        w=o.matrix_world
        if o.type=="MESH":
            P=[w@v.co for v in o.data.vertices]
            b=[(round(min(p[i] for p in P),2),round(max(p[i] for p in P),2)) for i in range(3)]
            print("   M",o.name,"<",o.parent.name if o.parent else "-",b,len(o.data.polygons),[m.name for m in o.data.materials])
        else: print("   E",o.name,"<",o.parent.name if o.parent else "-",[round(x,2) for x in w.translation],"scale",[round(x,2) for x in w.to_scale()])
