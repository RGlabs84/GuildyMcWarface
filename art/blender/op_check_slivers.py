"""Count the triangles of an FBX that a vertex weld would collapse (two corners closer than a threshold) or that have almost no
area. Unity's ModelImporter (weldVertices on, GmwImport.cs) drops such triangles, so its count can be lower than Blender's.

    blender -b --factory-startup --python-exit-code 1 -P op_check_slivers.py -- <fbx>
"""
import sys

import bmesh
import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
total = 0
for ob in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    n = len(bm.faces)
    weld = sum(1 for f in bm.faces if min((f.verts[i].co - f.verts[(i + 1) % 3].co).length for i in range(3)) < 1e-4)
    tiny = sum(1 for f in bm.faces if f.calc_area() < 1e-8)
    total += n
    print(f"OP_SLIVER {ob.name}: {n} tris, {weld} with two corners within 0.1 mm, {tiny} under 1e-8 m2")
    bm.free()
print(f"OP_SLIVER total {total}")
