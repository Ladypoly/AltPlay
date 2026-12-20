# The poster's centrepiece, one triangle: a tentacle in a swim ring holds up a cocktail, big letters below, a gag on a plank as the base.
# blender -b --factory-startup -Y -P poster_emblem.py -- <out.png> [width in pixels]
import bpy, struct, sys, math, os
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index("--") + 1:]
OUT, WIDE = args[0], int(args[1]) if len(args) > 1 else 1200
ROOT = r"R:\UNITY\Altspace\AltPlay"
PROPS = ROOT + r"\Assets\QuestWater\Props"
TITLE, GAG = "BEACH", "WE THROW YOU BACK!"
FONT = next(p for p in (r"C:\Windows\Fonts\COOPBL.TTF", r"C:\Windows\Fonts\SHOWG.TTF", r"C:\Windows\Fonts\ariblk.ttf") if os.path.exists(p))
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
scene = bpy.context.scene

def paint(name, color, rough=0.35, picture=None, coat=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Coat Weight"].default_value = coat
    if picture:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(picture)
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    return m

def put(name, points, faces, uv=None, *materials):
    me = bpy.data.meshes.new(name); me.from_pydata(points, [], faces)
    if uv:
        layer = me.uv_layers.new()
        for l in me.loops: layer.data[l.index].uv = uv[l.vertex_index]
    for m in materials: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o

# ---------------------------------------------------------------- the tentacle's middle line: up behind the letters, then round the glass
GLASS = Vector((0.0, 0.9, 5.55))   # foot of the cocktail
def bezier(p, t):
    p = list(p)
    while len(p) > 1: p = [a.lerp(b, t) for a, b in zip(p, p[1:])]
    return p[0]
RING, TURNS = 0.98, 1.05
start = GLASS + Vector((RING, 0, 0.55))
line = [bezier([Vector((-0.5, 1.2, 0.2)), Vector((-2.6, 1.2, 2.4)), Vector((0.6, 1.2, 3.4)), Vector((1.9, 1.0, 4.4)), Vector((1.15, 0.7, 5.9)), start + Vector((0.12, -0.5, -0.12)), start], i / 160) for i in range(160)]
for i in range(121):
    a = i / 120 * TURNS * 2 * math.pi
    line.append(GLASS + Vector((math.cos(a) * RING, math.sin(a) * RING, 0.55 - 0.25 * i / 120)))
far = [0.0]
for a, b in zip(line, line[1:]): far.append(far[-1] + (b - a).length)
def at(f):
    want = f * far[-1]; k = next((i for i, d in enumerate(far) if d >= want), len(far) - 1)
    k = max(k, 1); g = (want - far[k - 1]) / max(far[k] - far[k - 1], 1e-6)
    return line[k - 1].lerp(line[k], g)
# Frames carried along the line, so that the suckers do not spin.
N = 240; frames = []; side = None
for i in range(N + 1):
    p = at(i / N); along = (at(min(i / N + 0.004, 1)) - at(max(i / N - 0.004, 0))).normalized()
    side = (side if side else Vector((0.75, -0.65, 0))); side = (side - along * side.dot(along)).normalized()
    frames.append((p, side.copy(), along.cross(side)))
f = open(PROPS + r"\Tentacle.bytes", "rb"); f.read(4); f.read(struct.unpack("<i", f.read(4))[0]); n, c = struct.unpack("<ii", f.read(8))
rows = [struct.unpack("<11f", f.read(44)) for _ in range(n)]; tri = struct.unpack(f"<{c}i", f.read(4 * c))
points = []
for r in rows:
    y = min(max(r[1], 0), 1); k = min(int(y * N), N - 1); g = y * N - k
    (p0, a0, b0), (p1, a1, b1) = frames[k], frames[k + 1]
    thick = 1.35 * (1 - y) ** 0.7 + 0.42
    points.append(p0.lerp(p1, g) + a0.lerp(a1, g) * r[0] * thick + b0.lerp(b1, g) * r[2] * thick)
put("Tentacle", points, [(tri[i], tri[i + 1], tri[i + 2]) for i in range(0, c, 3)], [(r[6], r[7]) for r in rows], paint("Tentacle", (1, 1, 1), 0.28, PROPS + r"\Tentacle.png", 0.5))

# ---------------------------------------------------------------- swim ring
p, a, b = frames[int(N * 0.40)]; up = a.cross(b)
red, white = paint("Red", (0.85, 0.03, 0.03), 0.25, None, 1.0), paint("White", (0.95, 0.93, 0.88), 0.25, None, 1.0)
R, r, nu, nv = 1.22, 0.44, 96, 32
pts = [p + (a * math.cos(u) + b * math.sin(u)) * (R + r * math.cos(v)) + up * r * math.sin(v) for u in (i / nu * 2 * math.pi for i in range(nu)) for v in (j / nv * 2 * math.pi for j in range(nv))]
ring = put("Swim ring", pts, [(i * nv + j, (i + 1) % nu * nv + j, (i + 1) % nu * nv + (j + 1) % nv, i * nv + (j + 1) % nv) for i in range(nu) for j in range(nv)], None, red, white)
for q in ring.data.polygons: q.material_index = (q.index // nv) * 8 // nu % 2

# ---------------------------------------------------------------- coconut drink with straw and paper umbrella
def turned(name, profile, n, *materials):  # a round body from pairs of radius and height
    k = len(profile)
    return put(name, [Vector((math.cos(i / n * 2 * math.pi) * q, math.sin(i / n * 2 * math.pi) * q, z)) for i in range(n) for q, z in profile],
               [(i * k + j, (i + 1) % n * k + j, (i + 1) % n * k + j + 1, i * k + j + 1) for i in range(n) for j in range(k - 1)], None, *materials)
shell = paint("Shell", (0.20, 0.075, 0.025), 0.6); grain = shell.node_tree
noise = grain.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 9; ramp = grain.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].color = (0.10, 0.035, 0.012, 1); ramp.color_ramp.elements[1].color = (0.42, 0.19, 0.07, 1)
grain.links.new(noise.outputs[0], ramp.inputs[0]); grain.links.new(ramp.outputs[0], next(n for n in grain.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"])
B = 0.82
parts = [turned("Coconut", [(max(B * math.sin(math.pi * j / 24), 0.001), 0.85 - B * math.cos(math.pi * j / 24)) for j in range(0, 18)], 48, shell)]
top = 0.85 - B * math.cos(math.pi * 17 / 24); rim = B * math.sin(math.pi * 17 / 24)
parts.append(turned("Flesh", [(rim, top), (rim, top + 0.07), (rim - 0.16, top + 0.07), (rim - 0.20, top - 0.06)], 48, white))
parts.append(turned("Milk", [(rim - 0.19, top - 0.03), (0.001, top - 0.03)], 48, paint("Milk", (0.98, 0.90, 0.72), 0.15)))
def stick(name, a, b, thick, *materials):
    o = turned(name, [(thick, (b - a).length * j / 12) for j in range(13)], 14, *materials)
    o.matrix_world = Matrix.Translation(a) @ (b - a).to_track_quat("Z", "Y").to_matrix().to_4x4()
    for q in o.data.polygons: q.material_index = (q.index % 12) % 2 if len(materials) > 1 else 0
    return o
parts.append(stick("Straw", Vector((-0.1, -0.15, top - 0.1)), Vector((-0.72, -0.35, top + 1.2)), 0.075, red, white))
foot, tip = Vector((0.16, 0, top - 0.1)), Vector((0.30, 0, top + 1.72))
parts.append(stick("Umbrella stick", foot, tip, 0.035, paint("Stick", (0.75, 0.5, 0.2), 0.6)))
pink, yellow = paint("Pink", (0.95, 0.07, 0.30), 0.5), paint("Yellow", (1.0, 0.66, 0.03), 0.5)
n, k = 64, 8
pts = [Vector((math.cos(i / n * 2 * math.pi) * j / k * 0.92, math.sin(i / n * 2 * math.pi) * j / k * 0.92, -0.66 * (j / k) ** 1.15 - 0.05 * (j / k) * abs(math.sin(i / n * 8 * math.pi)))) for i in range(n) for j in range(k + 1)]
shade = put("Umbrella", pts, [(i * (k + 1) + j, (i + 1) % n * (k + 1) + j, (i + 1) % n * (k + 1) + j + 1, i * (k + 1) + j + 1) for i in range(n) for j in range(k)], None, pink, yellow)
for q in shade.data.polygons: q.material_index = (q.index // k) * 8 // n % 2
shade.matrix_world = Matrix.Translation(foot.lerp(tip, 0.95)) @ (tip - foot).to_track_quat("Z", "Y").to_matrix().to_4x4()
parts.append(shade)
# Sunglasses: two dark lenses in white frames, a bridge between them.
dark = paint("Lens", (0.01, 0.012, 0.02), 0.08, None, 1.0)
for x in (-0.36, 0.36):
    for name, q, deep, m in (("Frame", 0.36, 0.10, red), ("Lens", 0.285, 0.14, dark)):
        o = turned(name, [(0.001, deep), (q * 0.9, deep), (q, deep * 0.6), (q, 0)], 40, m)
        o.matrix_world = Matrix.Translation((x, -0.76, 1.13)) @ Matrix.Rotation(x * 0.9, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X"); parts.append(o)
parts.append(stick("Bridge", Vector((-0.12, -0.85, 1.2)), Vector((0.12, -0.85, 1.2)), 0.05, red))
for o in parts: o.matrix_world = Matrix.Translation(GLASS) @ Matrix.Rotation(-0.06, 4, "Y") @ o.matrix_world

# ---------------------------------------------------------------- letters and plank
def text(word, wide, tall, depth, bevel, centre, *materials):
    c = bpy.data.curves.new(word, "FONT"); c.body = word; c.font = bpy.data.fonts.load(FONT); c.align_x = "CENTER"; c.align_y = "CENTER"
    c.extrude = depth; c.bevel_depth = bevel; c.bevel_resolution = 5; c.resolution_u = 12
    for m in materials: c.materials.append(m)
    o = bpy.data.objects.new(word, c); scene.collection.objects.link(o); bpy.context.view_layer.update()
    s = wide / o.dimensions.x
    o.rotation_euler = (math.pi / 2, 0, 0); o.scale = (s, s * tall, s); o.location = centre
    bpy.context.view_layer.update(); print("##", word, "size", tuple(round(d * 1, 2) for d in o.dimensions)); return o
# The letters step up to the middle, so that the whole piece fits into one triangle.
TALL, FOOT = (1.62, 2.15, 2.75, 2.15, 1.62), 0.22
front, behind = paint("Letters", (0.93, 0.86, 0.70), 0.22, None, 1.0), paint("Letters behind", (0.90, 0.09, 0.05), 0.3, None, 1.0)
def letter(sign, tall, x, depth, bevel, y, m):  # its left edge at x; gives back its width
    c = bpy.data.curves.new(sign, "FONT"); c.body = sign; c.font = bpy.data.fonts.load(FONT, check_existing=True)
    c.extrude = depth; c.bevel_depth = bevel; c.bevel_resolution = 5; c.resolution_u = 12; c.materials.append(m)
    o = bpy.data.objects.new(sign, c); scene.collection.objects.link(o); bpy.context.view_layer.update()
    low = Vector([min(q[k] for q in o.bound_box) for k in range(3)]); high = Vector([max(q[k] for q in o.bound_box) for k in range(3)])
    sx, sy = 2.30, (tall + 2 * (bevel - 0.028) * 2.3) / (high.y - low.y)
    o.rotation_euler = (math.pi / 2, 0, 0); o.scale = (sx, sy, 2.3)
    if x is None: wide = (high.x - low.x) * sx; bpy.data.objects.remove(o); return wide
    grow = (bevel - 0.028) * 2.3
    o.location = (x - grow - low.x * sx, y, FOOT - grow - low.y * sy); return (high.x - low.x) * sx
GAP = 0.04; wide = [letter(k, t, None, 0.09, 0.028, 0, front) for k, t in zip(TITLE, TALL)]; x = -(sum(wide) + GAP * (len(wide) - 1)) / 2
print("## title width", -2 * x)
for k, t, w_ in zip(TITLE, TALL, wide):
    letter(k, t, x, 0.09, 0.028, -0.35, front); letter(k, t, x, 0.05, 0.075, 0.05, behind); x += w_ + GAP
wood = paint("Plank", (0.98, 0.60, 0.07), 0.5)
bpy.ops.mesh.primitive_cube_add(); plank = bpy.context.object; plank.name = "Plank"; plank.scale = (5.45, 0.16, 0.64); plank.location = (0, 0.0, -0.45); plank.data.materials.append(wood)
bpy.ops.object.transform_apply(scale=True, location=False); m = plank.modifiers.new("round", "BEVEL"); m.width = 0.15; m.segments = 5
text(GAG, 9.9, 1.25, 0.02, 0.004, (0, -0.2, -0.45), paint("Dark", (0.006, 0.02, 0.045), 0.5))

# ---------------------------------------------------------------- light and picture
def lamp(kind, at_, to, energy, size, color):
    l = bpy.data.lights.new(kind, kind); l.energy = energy; l.color = color
    if kind == "AREA": l.size = size
    else: l.angle = size
    o = bpy.data.objects.new(kind, l); o.location = at_; o.rotation_euler = (Vector(to) - Vector(at_)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o)
lamp("SUN", (6, -9, 7), (0, 0, 2), 2.5, 0.08, (1.0, 0.90, 0.76))
lamp("AREA", (-9, -5, 6), (0, 0, 4), 500, 6, (0.72, 0.86, 1.0))
lamp("AREA", (3, 8, 9), (0, 0, 5), 900, 5, (1.0, 0.85, 0.7))
w = bpy.data.worlds.new("Sky"); scene.world = w; w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.62, 0.72, 0.88, 1); bg.inputs[1].default_value = 0.55
cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera")); scene.collection.objects.link(cam); scene.camera = cam
cam.data.lens = 85; cam.location = (0, -33, 4.4); cam.rotation_euler = (Vector((0, 0, 3.75)) - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.render.engine = "CYCLES"; scene.cycles.samples = 96; scene.cycles.use_denoising = True
scene.render.film_transparent = True; scene.view_settings.view_transform = "Standard"
scene.render.resolution_x = WIDE; scene.render.resolution_y = int(WIDE * 0.8)
scene.render.image_settings.file_format = "PNG"; scene.render.image_settings.color_mode = "RGBA"; scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
