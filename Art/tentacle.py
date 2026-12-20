# Makes the tentacle that throws players back, from "tentacle-rigged" (a Sketchfab download): its straight base shape with
# fewer triangles, in the same file format as the huts. WorldTentacle.cs gives it bones and moves it.
# blender -b --factory-startup -Y -P tentacle.py -- <tentacle_sketchfab_v0.06.blend> <2048_diffuse_col.png> <Props folder>
import bpy, bmesh, struct, sys
source, picture, props = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=source, use_scripts=False)
o = bpy.data.objects["sketchfab.temp"]
for c in o.users_collection: c.hide_viewport = False
o.hide_viewport = False; o.hide_set(False)
o.shape_key_clear(); o.modifiers.clear()
bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
m = o.modifiers.new("fewer", "DECIMATE"); m.ratio = 0.3; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=m.name)
me = o.data
# Straight stretches came out as single long triangles, which cannot bend: cut those across.
bm = bmesh.new(); bm.from_mesh(me)
zs = [v.co.z for v in bm.verts]; foot, top = min(zs), max(zs); step = (top - foot) / 44
for k in range(1, 44):
    z = foot + step * k
    through = [f for f in bm.faces if min(v.co.z for v in f.verts) < z - 1e-5 and max(v.co.z for v in f.verts) > z + 1e-5 and max(v.co.z for v in f.verts) - min(v.co.z for v in f.verts) > step * 1.6]
    if through: bmesh.ops.bisect_plane(bm, geom=through + list({e for f in through for e in f.edges}) + list({v for f in through for v in f.verts}), dist=1e-5, plane_co=(0, 0, z), plane_no=(0, 0, 1))
bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()
print("## longest triangle", max(max(me.vertices[v].co.z for v in p.vertices) - min(me.vertices[v].co.z for v in p.vertices) for p in me.polygons) / (top - foot))
for p in me.polygons: p.use_smooth = True
co = [v.co for v in me.vertices]
low, high = min(v.z for v in co), max(v.z for v in co)
mid = [sum(v[i] for v in co) / len(co) for i in (0, 1)]
thick = []
for k in range(13):
    ring = [v for v in co if abs(v.z - (low + (high - low) * k / 12)) < (high - low) / 20]
    thick.append((round(min(v.x for v in ring), 3), round(max(v.x for v in ring), 3), round(min(v.y for v in ring), 3), round(max(v.y for v in ring), 3)))
print("## z", low, high, "middle", mid, "width along it", thick)
me.calc_loop_triangles(); uv = me.uv_layers.active.data; normals = me.corner_normals
seen, out, tris = {}, [], []
for t in me.loop_triangles:
    for k in (0, 2, 1):  # y and z change places, so the winding turns
        v, l = co[t.vertices[k]], t.loops[k]; n = normals[l].vector
        # Along y from 0 to 1, metres across still as they were.
        row = tuple(round(x, 5) for x in (v.x, (v.z - low) / (high - low), v.y, n.x, n.z, n.y, uv[l].uv[0], uv[l].uv[1], 1, 1, 1))
        if row not in seen: seen[row] = len(out); out.append(row)
        tris.append(seen[row])
with open(props + "/Tentacle.bytes", "wb") as f:
    raw = b"Tentacle 0"
    f.write(struct.pack("<i", 1) + struct.pack("<i", len(raw)) + raw + struct.pack("<ii", len(out), len(tris)))
    for row in out: f.write(struct.pack("<11f", *row))
    f.write(struct.pack(f"<{len(tris)}i", *tris))
im = bpy.data.images.load(picture); im.scale(1024, 1024); im.filepath_raw = props + "/Tentacle.png"; im.file_format = "PNG"; im.save()
print("## points", len(out), "triangles", len(tris) // 3)
