# Writes huts for Unity: every material's triangles for the full and the simple version, with exact tints.
# In Blender: run this with the huts open. Read by WorldBar.cs.
import bpy, struct, os

PROPS = r"R:\UNITY\Altspace\AltPlay\Assets\QuestWater\Props"

def export(name, file, levels=2):
    o = bpy.data.objects[name]
    mod = o.modifiers[0] if o.modifiers else None  # shaped by hand: no generator, so no simple version
    key = mod and next(s.identifier for s in mod.node_group.interface.items_tree if s.item_type == "SOCKET" and s.name == "Simple")
    def simple(on):
        if not mod: return
        try: mod[key] = on
        except Exception: getattr(mod.properties.inputs, key).value = on
        o.update_tag(); bpy.context.view_layer.update()
    counts, parts = {}, []
    for lod in range(levels):
        simple(bool(lod))
        e = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = e.to_mesh()
        me.calc_loop_triangles()
        uv, tint = me.attributes["UVMap"].data, me.attributes["tint"].data
        normals = me.corner_normals
        groups = {}
        for t in me.loop_triangles:
            m = me.materials[t.material_index]
            a, b, c = (me.vertices[v].co for v in t.vertices)
            if not m or (b - a).cross(c - a).length < 1e-8: continue
            seen, out, tris = groups.setdefault(m.name, ({}, [], []))
            for k in (0, 2, 1):  # y and z change places, so the winding turns
                l, v = t.loops[k], t.vertices[k]
                p, n, q, w = me.vertices[v].co, normals[l].vector, uv[l].vector, tint[v].vector
                row = tuple(round(x, 4) for x in (p.x, p.z, p.y, n.x, n.z, n.y, q[0], q[1], w[0], w[1], w[2]))
                if row not in seen: seen[row] = len(out); out.append(row)
                tris.append(seen[row])
        for m, (_, out, tris) in groups.items():
            parts.append((f"{m} {lod}", out, tris))
            counts[f"{m} {lod}"] = [len(out), len(tris) // 3]
        e.to_mesh_clear()
    simple(False)
    with open(os.path.join(PROPS, file + ".bytes"), "wb") as f:
        f.write(struct.pack("<i", len(parts)))
        for label, out, tris in parts:
            raw = label.encode()
            f.write(struct.pack("<i", len(raw)) + raw + struct.pack("<ii", len(out), len(tris)))
            for row in out: f.write(struct.pack("<11f", *row))
            f.write(struct.pack(f"<{len(tris)}i", *tris))
    return counts

def picture(name, file):
    im = bpy.data.images[name]
    im.filepath_raw = os.path.join(PROPS, file)
    im.file_format = "PNG"
    im.save()
    im.pack()
def atlas():
    picture("Hut atlas", "Hut.png")
    picture("Fire stone", "FireStone.png")

FILES = {"Round beach bar": "RoundBar", "Sea sign": "SeaSign", "Tool board": "ToolBoard", "Bench": "Bench", "Hammock": "Hammock", "Jetty": "Jetty",
         "Net": "Net", "Can stall": "CanStall", "Throwing table": "ThrowingTable", "Ring pegs": "RingPegs", "Driftwood": "Driftwood", "Campfire": "Campfire", "Gun rack": "GunRack", "Great island": "GreatIsland"}
BY_HAND = {"Shovel_new": "Shovel"}  # takes the place of the generator's
SMALL = ["Chest", "Chest lid", "Gold", "Bottle", "Frost grip", "Frost shards", "Ice floe", "Plane", "Plane propeller", "Plane banner", "Button plus", "Button minus", "Button reset", "Button glow", "Button glow wide", "Stick", "Sand pail", "Water pail", "Trowel", "Water wand", "Rake", "Castle mould", "Round mould", "Wall mould", "Gate mould", "Pistol orange", "Pistol green", "Pistol pink", "Soaker orange", "Soaker green", "Soaker pink", "Sling pouch", "Staff", "Shore",
         "Beach ball", "Swim ring", "Swim ring teal", "Surfboard", "Surfboard short", "Surfboard long", "Pearl bowl", "Coconut", "Can", "Can teal", "Throwing ring", "Dune grass", "Dune plant", "Shell", "Starfish", "Far island", "Far island low",
         "Reef staghorn", "Reef table", "Reef brain", "Reef sponge", "Reef fan", "Reef kelp", "Reef grass", "Reef anemone", "Reef clam", "Reef lid", "Reef pearl", "Reef boulder", "Reef boulder two", "Reef arch",
         "Reef butterfly fish", "Reef slim fish", "Reef turtle", "Reef manta", "Reef marker"]
def export_all():
    """Everything the world uses. Level 1 is the simple version for further away; small things have only one."""
    out = {file: export(name, file) for name, file in FILES.items()}
    out.update({name: export(name, name.replace(" ", ""), 1) for name in SMALL})
    out.update({name: export(name, file, 1) for name, file in BY_HAND.items()})
    atlas()
    return out
