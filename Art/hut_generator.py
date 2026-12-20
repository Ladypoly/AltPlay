# Builds the "Tropical Hut" geometry nodes generator, its texture and its materials in the open Blender file.
# Front is -Y, the way in is at +Y. Units are metres. One outline (round or with corners, stretched by Length) carries
# every part: a place on the hut is (u: 0 to 1 around it from the way in, r: distance, z: height).
import bpy, math
import numpy as np

# ------------------------------------------------------------------ texture

def make_texture(name="Hut atlas", w=1024, h=2048):
    rng = np.random.default_rng(7)
    def noise(sx, sy, width=w, height=h):
        f = np.fft.rfft2(rng.standard_normal((height, width)))
        fy, fx = np.fft.fftfreq(height)[:, None], np.fft.rfftfreq(width)[None]
        n = np.fft.irfft2(f * np.exp(-2 * np.pi ** 2 * ((fx * sx) ** 2 + (fy * sy) ** 2)), (height, width))
        return (n - n.mean()) / n.std()
    def step(a, b, x):
        t = np.clip((x - a) / (b - a), 0, 1)
        return t * t * (3 - 2 * t)
    c = lambda *rgb: np.array(rgb, float) / 255
    img = np.zeros((h, w, 3))

    # Wood, grain upwards: pale paint worn off in flakes, bare honey-coloured wood below.
    W = 512
    n = lambda sx, sy: noise(sx, sy, W, h)
    bare = c(190, 138, 84) * (1 + 0.09 * n(1.5, 80)[..., None] + 0.05 * n(14, 160)[..., None])
    paint = c(208, 174, 138) * (1 + 0.035 * n(1.2, 50)[..., None])
    worn = 0.62 * n(6, 46) + 0.42 * n(2.2, 14) + 0.5 * n(34, 170) + 0.18 * n(1, 5)
    edge = np.exp(-((worn - 0.12) / 0.14) ** 2)
    m = step(0.05, 0.2, worn)[..., None]
    wood = paint * (1 - m) + bare * m
    wood *= 1 - 0.2 * edge[..., None]
    crack = step(2.05, 2.7, n(1.1, 120))[..., None]
    img[:, :W] = wood * (1 - 0.55 * crack)

    # Four thatch leaves side by side, tip at the top.
    v = (np.arange(h) / h)[:, None]
    for k in range(4):
        a, b = int((0.52 + 0.06 * k) * w), int((0.58 + 0.06 * k) * w)
        x = (np.arange(a, b) - (a + b) / 2)[None] / ((b - a) / 2)
        leaf = c(226, 164, 88) * (0.5 + 0.52 * step(0.1, 0.75, v))[..., None] * np.ones((h, b - a, 3))
        leaf *= (1 + 0.15 * np.cos(x * 22 + k) + 0.10 * noise(1.3, 130, b - a, h) + 0.05 * noise(8, 90, b - a, h))[..., None]
        leaf *= (1 - 0.45 * np.exp(-(x / 0.10) ** 2) + 0.16 * np.exp(-((x - 0.2) / 0.1) ** 2) - 0.2 * step(0.75, 1, np.abs(x)))[..., None]
        img[:, a:b] = leaf
    # Four turns of rope, running upwards.
    a, b = int(0.78 * w), int(0.86 * w)
    x = np.arange(b - a)[None] / (b - a) * 4
    f = np.abs((x % 1) * 2 - 1)
    twist = np.cos(2 * np.pi * (v * 24 + (x % 1) * 0.9))
    rope = c(214, 158, 92) * ((1 - 0.62 * f ** 3) * (0.86 + 0.17 * twist))[..., None]
    img[:, a:b] = rope
    img[:, int(0.89 * w):] = c(92, 72, 60)                    # bolts
    img[:, int(0.962 * w):] = 1.0                             # plain, for whatever only has a tint
    img[:, b:int(0.89 * w)] = img[:, b - 1:b]
    img[:, int(0.76 * w):a] = img[:, a:a + 1]

    im = bpy.data.images.get(name) or bpy.data.images.new(name, w, h)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = np.clip(img, 0, 1)
    im.pixels.foreach_set(px.ravel())
    im.update()
    im.pack()
    return im

def make_material(name, image, rough=0.8):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = name != "Hut thatch"
    t = m.node_tree
    t.nodes.clear()
    out, bsdf = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeBsdfPrincipled")
    tint = t.nodes.new("ShaderNodeAttribute"); tint.attribute_name = "tint"
    t.links.new(bsdf.outputs[0], out.inputs[0])
    bsdf.inputs["Roughness"].default_value = rough
    if image:
        tex, mul = t.nodes.new("ShaderNodeTexImage"), t.nodes.new("ShaderNodeVectorMath")
        uv = t.nodes.new("ShaderNodeAttribute"); uv.attribute_name = "UVMap"
        t.links.new(uv.outputs["Vector"], tex.inputs["Vector"])
        tex.image = image
        mul.operation = "MULTIPLY"
        t.links.new(tex.outputs[0], mul.inputs[0]); t.links.new(tint.outputs["Vector"], mul.inputs[1]); t.links.new(mul.outputs[0], bsdf.inputs["Base Color"])
    else:
        t.links.new(tint.outputs["Color"], bsdf.inputs["Base Color"])
    for i, n in enumerate(t.nodes): n.location = (i * 220 - 600, 0)
    return m

# ------------------------------------------------------------------ writing nodes as formulas

class Tree:
    def __init__(self, name):
        old = bpy.data.node_groups.get(name)
        if old:
            old.nodes.clear(); old.interface.clear(); self.t = old
        else:
            self.t = bpy.data.node_groups.new(name, "GeometryNodeTree")
        self.frame = None
        self.t.is_modifier = True
    def part(self, label):
        self.frame = self.t.nodes.new("NodeFrame"); self.frame.label = label
    def node(self, kind, *args, **props):
        n = self.t.nodes.new(kind)
        n.hide = True
        n.parent = self.frame
        for k, v in props.items(): setattr(n, k, v)
        live = [s for s in n.inputs if s.enabled]
        for s, a in zip(live, args): self.put(s, a)
        return n
    def put(self, socket, a):
        if a is None: return
        if isinstance(a, S): self.t.links.new(a.s, socket)
        elif isinstance(a, (list, tuple)) and any(isinstance(x, S) for x in a): self.t.links.new(vec(*a).s, socket)
        else: socket.default_value = a

G = None
class S:
    def __init__(self, s): self.s = s
    def vector(self): return self.s.type == "VECTOR"
    def _op(self, op, a, b):
        if any(isinstance(x, S) and x.vector() or isinstance(x, tuple) for x in (a, b)):
            if op == "MULTIPLY":
                for p, q in ((a, b), (b, a)):
                    if isinstance(q, (int, float)) or isinstance(q, S) and not q.vector():
                        n = G.node("ShaderNodeVectorMath", operation="SCALE")
                        G.put(n.inputs[0], p); G.put(n.inputs["Scale"], q)
                        return S(n.outputs[0])
            return S(G.node("ShaderNodeVectorMath", a, b, operation=op).outputs[0])
        return S(G.node("ShaderNodeMath", a, b, operation=op).outputs[0])
    def __add__(s, o): return s._op("ADD", s, o)
    def __radd__(s, o): return s._op("ADD", o, s)
    def __sub__(s, o): return s._op("SUBTRACT", s, o)
    def __rsub__(s, o): return s._op("SUBTRACT", o, s)
    def __mul__(s, o): return s._op("MULTIPLY", s, o)
    def __rmul__(s, o): return s._op("MULTIPLY", s, o)
    def __truediv__(s, o): return s._op("DIVIDE", s, o)
    def __rtruediv__(s, o): return s._op("DIVIDE", o, s)
    def __pow__(s, o): return s._op("POWER", s, o)
    def __mod__(s, o): return s._op("MODULO", s, o)
    @property
    def xyz(self): return [S(o) for o in G.node("ShaderNodeSeparateXYZ", self).outputs]

def fn(op): return lambda *a: S(G.node("ShaderNodeMath", *a, operation=op).outputs[0])
mini, maxi, floor, rnd, sin, cos, absolute, ceil = map(fn, ("MINIMUM", "MAXIMUM", "FLOOR", "ROUND", "SINE", "COSINE", "ABSOLUTE", "CEIL"))
def vec(x=0, y=0, z=0): return S(G.node("ShaderNodeCombineXYZ", x, y, z).outputs[0])
def vfn(op, *a):
    n = G.node("ShaderNodeVectorMath", *a, operation=op)
    return S(next(o for o in n.outputs if o.enabled))
def unit(a): return vfn("NORMALIZE", a)
def less(a, b): return S(G.node("FunctionNodeCompare", a, b, operation="LESS_THAN", data_type="FLOAT").outputs[0])
def more(a, b): return less(b, a)
def pick(test, no, yes, kind="FLOAT"): return S(G.node("GeometryNodeSwitch", test, no, yes, input_type=kind).outputs[0])
def both(a, b): return S(G.node("FunctionNodeBooleanMath", a, b, operation="AND").outputs[0])
def index(): return S(G.node("GeometryNodeInputIndex").outputs[0])
def position(): return S(G.node("GeometryNodeInputPosition").outputs[0])
def dice(a, b, seed, kind="FLOAT"):
    n = G.node("FunctionNodeRandomValue", a, b, data_type=kind)
    G.put(n.inputs["Seed"], seed)
    return S(n.outputs[0])
def store(geo, name, value, domain="POINT", kind="FLOAT_VECTOR"):
    n = G.node("GeometryNodeStoreNamedAttribute", geo, data_type=kind, domain=domain)
    G.put(n.inputs["Name"], name); G.put(n.inputs["Value"], value)
    return S(n.outputs[0])
def named(name, kind="FLOAT_VECTOR"): return S(G.node("GeometryNodeInputNamedAttribute", name, data_type=kind).outputs[0])
def join(*parts):
    n = G.node("GeometryNodeJoinGeometry")
    for p in parts: G.t.links.new(p.s, n.inputs[0])
    return S(n.outputs[0])
def place(geo, at): return S(G.node("GeometryNodeSetPosition", geo, None, at).outputs[0])
def smooth(geo, on): return S(G.node("GeometryNodeSetShadeSmooth", geo, None, on, domain="FACE").outputs[0])
def only(geo, on):
    """Nothing at all unless switched on."""
    n = G.node("GeometryNodeSwitch", on, input_type="GEOMETRY")
    G.put(n.inputs[2], geo)
    return S(n.outputs[0])
def axes(x=None, y=None, z=None):
    main, second = ("Y", y) if y is not None else ("Z", z), ("X", x)
    return S(G.node("FunctionNodeAxesToRotation", main[1], second[1], primary_axis=main[0], secondary_axis="X").outputs[0])
def turned(rotation, euler):
    e = S(G.node("FunctionNodeEulerToRotation", euler).outputs[0])
    return S(G.node("FunctionNodeRotateRotation", rotation, e, rotation_space="LOCAL").outputs[0])
def instances(points, thing, rotation=None, scale=None, tint=(1, 1, 1), shift=(0, 0, 0)):
    thing = S(G.node("GeometryNodeRemoveAttribute", thing, None, "tint").outputs[0])  # each piece has one of its own
    n = G.node("GeometryNodeInstanceOnPoints", points)
    G.put(n.inputs["Instance"], thing); G.put(n.inputs["Rotation"], rotation); G.put(n.inputs["Scale"], scale)
    g = store(S(n.outputs[0]), "tint", tint, "INSTANCE")
    g = store(g, "shift", shift, "INSTANCE")
    r = G.node("GeometryNodeRealizeInstances", g)
    return S(r.outputs[0])
def points(count, at):
    """Points as mesh vertices, so that they have an index and can be moved."""
    return S(G.node("GeometryNodePoints", count, at).outputs[0])
def material(geo, m):
    n = G.node("GeometryNodeSetMaterial", geo); n.inputs["Material"].default_value = m
    return S(n.outputs[0])

def grid(across, along, at, uv, is_smooth=True, flip=False):
    """A sheet whose points are placed by at(i, j); uv(i, j) in texture units. i runs 0 to across - 1, j 0 to along - 1."""
    g = S(G.node("GeometryNodeMeshGrid", 1.0, 1.0, across, along).outputs[0])
    g = store(g, "k", index(), "POINT", "FLOAT")
    k = named("k", "FLOAT")
    g = store(g, "ki", floor((k + 0.01) / along), "POINT", "FLOAT")
    i, j = named("ki", "FLOAT"), k - named("ki", "FLOAT") * along
    g = store(g, "UVMap", uv(i, j), "CORNER", "FLOAT2")
    g = store(g, "tint", (1, 1, 1))
    g = place(g, at(i, j))
    if flip: g = S(G.node("GeometryNodeFlipFaces", g).outputs[0])
    return smooth(g, is_smooth)

WOOD = lambda across, along: vec(0.008 + across * (0.48 / 1.2), along / 4.0, 0)  # metres to texture
def wood_shift(width, seed):
    """Every piece gets its own stretch of wood."""
    return vec(dice(0.0, max(0.0, (1.18 - width) * 0.4), seed), dice(0.0, 1.0, seed + 1), 0)
def shade(seed, low=0.82, high=1.08):
    return vec(1, 1, 1) * dice(low, high, seed)

def block(size, real=None):
    """A box of the size given, grain along its longest side (x of size, then rotated by the caller). real: its size once it is
    stretched, so that the grain is not."""
    n = G.node("GeometryNodeMeshCube", size)
    x, y, z = (position() * vec(*real) if real else position()).xyz
    nx, ny, nz = S(G.node("GeometryNodeInputNormal").outputs["True Normal"]).xyz
    across = pick(more(absolute(nz), 0.5), z, y)
    g = store(S(n.outputs[0]), "UVMap", WOOD(across + 0.15, x), "CORNER", "FLOAT2")
    return smooth(store(g, "tint", (1, 1, 1)), False)
def upright(size_across, size_deep, height):
    """A standing board, its foot at z = 0."""
    n = G.node("GeometryNodeMeshCube", vec(size_across, size_deep, height))
    x, y, z = position().xyz
    nx, ny, nz = S(G.node("GeometryNodeInputNormal").outputs["True Normal"]).xyz
    across = pick(more(absolute(ny), 0.5), y, x)
    g = store(S(n.outputs[0]), "UVMap", WOOD(across + 0.1, z), "CORNER", "FLOAT2")
    g = place(g, position() + vec(0, 0, height * 0.5))
    return smooth(store(g, "tint", (1, 1, 1)), False)
def pole(radius, height, sides, uv=None, taper=1.0):
    """A round pole, its foot at z = 0, open at its ends."""
    turn = 2 * math.pi
    return grid(sides + 1, 2,
        lambda i, j: vec(cos(i / sides * turn) * radius * (1 + (taper - 1) * j), sin(i / sides * turn) * radius * (1 + (taper - 1) * j), height * j),
        uv or (lambda i, j: WOOD(i / sides * mini(turn * radius, 0.9), height * j)))

# ------------------------------------------------------------------ the generator

def build(mats):
    global G
    G = Tree("Tropical Hut")
    wood, thatch, glass = mats
    ui = G.t.interface
    ui.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    gin = G.t.nodes.new("NodeGroupInput")
    spec = [
        ("Shape", [("Round", "Bool", True), ("Sides", "Int", 8, 3, 16), ("Radius", "Float", 2.0, 0.5, 8), ("Length", "Float", 0.0, 0, 12), ("Extra Posts", "Int", 0, 0, 4), ("Opening", "Float", 0.1, 0, 0.6), ("Floor Height", "Float", 0.0, 0, 4)]),
        ("Walls", [("Counter", "Bool", True), ("Wall Height", "Float", 1.0, 0, 4), ("Bamboo", "Bool", False), ("Plank Width", "Float", 0.17, 0.05, 0.5), ("Shelves", "Int", 1, 0, 2), ("Bottles", "Int", 4, 0, 10)]),
        ("Frame", [("Eave Height", "Float", 2.4, 1, 5), ("Post Radius", "Float", 0.15, 0.03, 0.3), ("Braces", "Bool", True), ("Ropes", "Bool", True), ("Sink", "Float", 0.4, 0, 3)]),
        ("Roof", [("Roof Height", "Float", 1.0, 0.2, 5), ("Overhang", "Float", 0.65, 0, 2), ("Roof Curve", "Float", 1.0, 0.5, 2), ("Thatch Layers", "Int", 5, 1, 14), ("Leaf Length", "Float", 1.0, 0.2, 2), ("Leaf Width", "Float", 0.135, 0.05, 0.6)]),
        ("Making", [("Seed", "Int", 1, 0, 999), ("Simple", "Bool", False)]),
    ]
    P = {}
    for title, entries in spec:
        panel = ui.new_panel(title)
        for e in entries:
            s = ui.new_socket(e[0], in_out="INPUT", socket_type="NodeSocket" + e[1], parent=panel)
            s.default_value = e[2]
            if len(e) > 3: s.min_value, s.max_value = e[3], e[4]
    for o in gin.outputs:
        if o.name: P[o.name] = S(o)
    simple, seed = P["Simple"], P["Seed"]
    full = S(G.node("FunctionNodeBooleanMath", simple, operation="NOT").outputs[0])
    R, L, n, eave, rp, top, sink = P["Radius"], P["Length"], P["Sides"], P["Eave Height"], P["Post Radius"], P["Wall Height"], P["Sink"]
    down = sink + P["Floor Height"]

    # The outline with radius 1: round, or straight from corner to corner with the way in at the middle of a side.
    G.part("Outline")
    steps = pick(P["Round"], n * 2, pick(simple, 48, 24, "INT"), "INT")
    line = S(G.node("GeometryNodeMeshLine", steps + 1).outputs[0])
    k = index()
    a = k / steps * (2 * math.pi) + math.pi / 2
    r = pick(P["Round"], pick(more(k % 2, 0.5), cos(math.pi / n), 1.0), 1.0)
    outline = S(G.node("GeometryNodeMeshToCurve", place(line, vec(cos(a) * r, sin(a) * r, 0))).outputs[0])
    around = S(G.node("GeometryNodeCurveLength", outline).outputs[0])
    wide = S(G.node("GeometryNodeBoundBox", outline).outputs["Max"]).xyz[0]
    stretch = L * 0.5 / wide

    def sample(u):
        q = G.node("GeometryNodeSampleCurve", outline, mode="FACTOR", data_type="FLOAT")
        G.put(next(s for s in q.inputs if s.name == "Factor"), u)
        return S(q.outputs["Position"]), S(q.outputs["Tangent"])
    def on(u, radius, z, tangent=False):
        p, t = sample(u)
        x, y, _ = p.xyz
        at = vec(x * (radius + stretch), y * radius, z)
        if not tangent: return at
        tx, ty, _ = t.xyz
        return at, unit(vec(tx * (radius + stretch), ty * radius, 0))
    def length(radius): return around * radius + 2 * L
    # Equal steps along a stretched outline are not equal steps of u: this finds the u for a share of the way around.
    ku = index() / steps
    paced = store(outline, "pace", ku, "POINT", "FLOAT")
    paced = place(paced, on(ku, R, 0.0))
    real = S(G.node("GeometryNodeCurveLength", paced).outputs[0])
    def even(f):
        q = G.node("GeometryNodeSampleCurve", paced, named("pace", "FLOAT"), mode="FACTOR", data_type="FLOAT")
        G.put(next(x for x in q.inputs if x.name == "Factor"), f)
        return S(q.outputs["Value"])

    share = P["Opening"] * 0.5
    way_in = even(share)
    def ring(r0, r1, z0, z1, opening=True):
        """A ring of boxed section, open where the way in is, with its ends closed."""
        def turn(i):
            u = i / steps
            return mini(maxi(u, way_in), 1 - way_in) if opening else u
        # j: 0 outside low, 1 outside high, 2 inside high, 3 inside low, 4 outside low again
        def rad(j): return pick(both(more(j, 1.5), less(j, 3.5)), r1, r0)
        def hgt(j): return pick(both(more(j, 0.5), less(j, 2.5)), z0, z1)
        dr, dz = r1 - r0, z1 - z0
        def walked(j): return mini(j, 1) * dz + mini(maxi(j - 1, 0), 1) * dr + mini(maxi(j - 2, 0), 1) * dz + mini(maxi(j - 3, 0), 1) * dr
        body = grid(steps + 1, 5, lambda i, j: on(turn(i), rad(j), hgt(j)), lambda i, j: WOOD(walked(j), turn(i) * length(r1)), False)
        if not opening: return body
        ends = [grid(2, 2, lambda i, j, e=e: on(e, r0 + dr * i, z0 + dz * j), lambda i, j: WOOD(dr * i, dz * j), False, f) for e, f in ((way_in, False), (1 - way_in, True))]
        return join(body, *ends)
    def tube(radius, z, thick, sides):
        turn = 2 * math.pi
        return grid(steps + 1, sides + 1, lambda i, j: on(i / steps, radius + cos(j / sides * turn) * thick, z + sin(j / sides * turn) * thick),
                    lambda i, j: WOOD(j / sides * turn * thick, i / steps * length(radius)))

    parts = []

    G.part("Walls")
    u0, u1 = share, 1 - share
    run = real * (1 - P["Opening"])
    has_wall = more(top, 0.05)
    many = maxi(rnd(run / pick(simple, P["Plank Width"], P["Plank Width"] * 2)), 1)
    w = run / many
    at, t = on(even(u0 + (index() + 0.5) / many * (u1 - u0)), R, 0.0, True)
    boards = points(many, vec(0, 0, 0))
    boards = place(boards, at)
    _, t = on(even(u0 + (index() + 0.5) / many * (u1 - u0)), R, 0.0, True)
    foot = vec(0, 0, 1) * (sink * -1)
    tall = top + sink - pick(P["Counter"], 0.0, 0.04)  # ends inside the counter, not level with it
    plank = upright(w - 0.004, 0.045, tall)
    cane = pole(w * 0.5, tall, pick(simple, 7, 5, "INT"))
    board = pick(P["Bamboo"], plank, cane, "GEOMETRY")
    boards = place(boards, position() + foot)
    parts.append(only(instances(boards, board, axes(x=t, z=(0, 0, 1)), None, shade(seed + 11), wood_shift(0.5, seed + 12)), has_wall))

    G.part("Counter")
    bar = both(P["Counter"], has_wall)
    parts.append(only(ring(R - 0.30, R + 0.30, top - 0.075, top), bar))
    parts.append(only(ring(R, R + 0.075, 0.04, 0.2), bar))
    parts.append(only(only(ring(R - 0.48, R - 0.03, top * 0.5, top * 0.5 + 0.035), bar), full))
    bolts = []
    for radius, z in ((R + 0.30, top - 0.038), (R + 0.075, 0.12)):
        c = maxi(rnd(run / 0.55), 2)
        at, t = on(even(u0 + (index() + 0.5) / c * (u1 - u0)), radius, z, True)
        head = grid(7, 2, lambda i, j: vec(cos(i / 6 * 2 * math.pi) * 0.022 * (1 - j * 0.98), j * -0.012, sin(i / 6 * 2 * math.pi) * 0.022 * (1 - j * 0.98)), lambda i, j: vec(0.94, 0.5, 0))
        bolts.append(instances(place(points(c, vec()), at), head, axes(x=t, z=(0, 0, 1))))
    parts.append(only(only(join(*bolts), bar), full))

    G.part("Posts and beams")
    c = n * (P["Extra Posts"] * 2 + 1)
    def posts(radius, z, pull=0.0):
        """One point for each post; those in the way in are left out."""
        u = (index() + 0.5) / c
        at, t = on(u + pull, radius, z, True)
        free = S(G.node("FunctionNodeBooleanMath", less(u, way_in - 0.004), more(u, 1.004 - way_in), operation="OR").outputs[0])
        g = S(G.node("GeometryNodeInstanceOnPoints").outputs[0]) if False else place(points(c, vec()), at)
        return g, t, free
    def keep(g, free): return S(G.node("GeometryNodeDeleteGeometry", g, free, domain="POINT").outputs[0])
    def with_frame(radius, z):
        g, t, free = posts(radius, z)
        g = store(g, "t", t)
        g = store(g, "u", (index() + 0.5) / c, "POINT", "FLOAT")
        return keep(g, free)
    sides = pick(simple, 10, 6, "INT")
    stand = axes(x=named("t"), z=(0, 0, 1))
    parts.append(instances(with_frame(R, down * -1), pole(rp, eave + down, sides, None, 0.92), stand, None, shade(seed + 21), wood_shift(0.95, seed + 22)))
    parts.append(tube(R, eave, rp * 0.72, pick(simple, 8, 5, "INT")))
    rod = pole(1.0, 1.0, pick(simple, 6, 4, "INT"), lambda i, j: vec(0.01 + i / 6 * 0.12, j * 0.2, 0))
    braces = []
    reach = 0.5
    for side in (-1, 1):
        g = with_frame(R, eave - reach - 0.05)
        to = on(named("u", "FLOAT") + side * reach / length(R), R, eave)
        way = to - position()
        braces.append(instances(g, rod, axes(x=(0, 0, 1), z=unit(way)), vec(rp * 0.5, rp * 0.5, vfn("LENGTH", way)), shade(seed + 23), wood_shift(0.5, seed + 24)))
    parts.append(only(join(*braces), P["Braces"]))

    G.part("Ropes")
    tall_coil = 0.12
    def coil(radius):
        # Bulges between its ends, so that it stands proud of the post.
        return grid(9, 4, lambda i, j: vec(cos(i / 8 * 2 * math.pi) * (radius + 0.026 * mini(1, mini(j, 3 - j) * 2)), sin(i / 8 * 2 * math.pi) * (radius + 0.026 * mini(1, mini(j, 3 - j) * 2)), maxi(0, mini(1, (j - 0.5) * 0.5 + 0) ) * tall_coil * 0.86 + j * tall_coil * 0.0466),
                    lambda i, j: vec(0.782 + j / 3 * 0.076, i / 8 * (radius * 2 * math.pi), 0))
    ties = []
    for z, on_it in ((top, bar), (eave - reach - 0.12, None), (eave - 0.16, None)):
        g = instances(with_frame(R, z), coil(rp * 0.97), stand, None, shade(seed + 31, 0.9, 1.06))
        ties.append(g if on_it is None else only(g, on_it))
    for side in (-1, 1):
        g = with_frame(R, eave)
        u = named("u", "FLOAT") + side * (rp + 0.2) / length(R)
        at, t = on(u, R, eave, True)
        ties.append(instances(place(store(g, "t", t), at), coil(rp * 0.72), axes(x=(0, 0, 1), z=named("t")), vec(1, 1, 0.8), shade(seed + 32, 0.9, 1.06)))
    parts.append(only(only(join(*ties), P["Ropes"]), full))

    # ---- roof: v from 0 at the eaves to 1 at the top
    G.part("Roof")
    out, tip = R + P["Overhang"], 0.13
    slope = vfn("LENGTH", vec(out - tip, P["Roof Height"] + P["Overhang"] * 0.5, 0))
    def rad(v): return tip + (out - tip) * (1 - v)
    beam = (P["Overhang"] / (out - tip)) ** P["Roof Curve"]
    H = P["Roof Height"] / (1 - beam)
    def up(v, lift=0.0): return eave + rp * 0.72 + 0.07 + H * (maxi(v, 0) ** P["Roof Curve"] - beam) + lift + mini(v, 0) * H
    def across_face(i):
        mid = S(G.node("GeometryNodeFieldOnDomain", i, domain="FACE", data_type="FLOAT").outputs[0])
        return i - mid + 0.5
    rows = 4
    sheet = lambda lift, flip: grid(steps + 1, rows + 1, lambda i, j: on(i / steps, rad(j / rows * 0.97 + 0.03), up(j / rows * 0.97 + 0.03, lift)), lambda i, j: vec(0.525 + across_face(i) * 0.23, j / rows * 0.97, 0), True, flip)
    parts_thatch = [store(sheet(0.0, False), "tint", (0.5, 0.44, 0.4)), store(sheet(-0.05, True), "tint", (0.78, 0.72, 0.66))]
    spars = n * pick(simple, pick(P["Round"], 4, 2, "INT"), 1, "INT")
    g = points(spars, vec())
    u = (index() + 0.5) / spars
    g = place(g, on(u, R, up((out - R) / (out - tip), -0.09)))
    u = (index() + 0.5) / spars
    way = on(u, 0.1, up(0.97, -0.09)) - position()
    parts.append(only(instances(g, rod, axes(x=(0, 0, 1), z=unit(way)), vec(0.035, 0.035, vfn("LENGTH", way)), shade(seed + 41), wood_shift(0.5, seed + 42)), full))

    G.part("Thatch")
    # Rows of leaves from the eaves up; the higher the row, the fewer leaves fit.
    rough = pick(simple, 1.0, 1.75)
    layers = maxi(rnd(P["Thatch Layers"] / pick(simple, 1.0, 1.5)), 1)
    lw, ll = P["Leaf Width"] * rough, P["Leaf Length"] * pick(simple, 1.0, 1.25)
    g = points(layers, vec())
    v = index() / layers * 0.86 - 0.06
    count = maxi(rnd(length(rad(v)) / (lw * 0.74)), 5)
    g = store(store(g, "v", v, "POINT", "FLOAT"), "count", count, "POINT", "FLOAT")
    g = store(g, "row", index(), "POINT", "FLOAT")
    d = G.node("GeometryNodeDuplicateElements", g, None, count, domain="POINT")
    g, nth = S(d.outputs[0]), S(d.outputs[1])
    g = store(g, "u", even(((nth + 0.5 * (named("row", "FLOAT") % 2) + dice(-0.25, 0.25, seed + 51)) / named("count", "FLOAT") + 1) % 1.0), "POINT", "FLOAT")
    # The leaf hangs from a point further up the slope.
    base = mini(named("v", "FLOAT") + ll / slope + dice(-0.02, 0.025, seed + 52), 0.985)
    g = store(g, "v", base, "POINT", "FLOAT")
    u, v = named("u", "FLOAT"), named("v", "FLOAT")
    here, t = on(u, rad(v), up(v, 0.0), True)
    g = store(store(g, "t", t), "way", unit(on(u, rad(v - 0.05), up(v - 0.05)) - here))
    g = place(g, here + vec(0, 0, 0.012) + vec(0, 0, 1) * dice(0.0, 0.03, seed + 53))
    size = dice(0.86, 1.14, seed + 54)
    leaf_rows = pick(simple, 4, 3, "INT")
    def leaf(i, j):
        f = j / (leaf_rows - 1)
        half = pick(more(f, 0.99), pick(less(f, 0.2), 0.5, 0.3), 0.015)
        bend = f * f * -0.035
        return vec((i - 1) * half * lw, f * ll, bend + absolute(i - 1) * -0.1 * half * lw)
    blade = grid(3, leaf_rows, leaf, lambda i, j: vec(0.523 + i / 2 * 0.054, j / (leaf_rows - 1) * 0.98, 0))
    lean = vec(dice(0.035, 0.12, seed + 55), dice(-0.16, 0.16, seed + 56), dice(-0.16, 0.16, seed + 57))
    brown = less(dice(0.0, 1.0, seed + 58), 0.27)
    colour = S(G.node("GeometryNodeSwitch", brown, vec(1.06, 1.0, 0.92), vec(0.66, 0.57, 0.55), input_type="VECTOR").outputs[0]) * dice(0.84, 1.1, seed + 59)
    leaves = instances(g, blade, turned(axes(x=named("t") * -1.0, y=named("way")), lean), vec(size, size, size), colour, vec(floor(dice(0.0, 3.99, seed + 60)) * 0.06, 0, 0))
    parts_thatch.append(leaves)

    G.part("Top of the roof")
    z = up(0.97)
    def drum(radius, low_, high_, uv):
        return grid(steps + 1, 2, lambda i, j: on(i / steps, radius, low_ + (high_ - low_) * j), uv, True, False)
    peak = 0.19
    parts.append(drum(peak, z - 0.12, z + 0.3, lambda i, j: WOOD(i / steps * 1.1, j * 0.4)))
    parts.append(grid(steps + 1, 2, lambda i, j: on(i / steps, peak * (1 - j), z + 0.3), lambda i, j: WOOD(i / steps * 1.1, j * 0.2), False, False))
    for k in range(3):
        parts.append(only(grid(steps + 1, 4, lambda i, j, k=k: on(i / steps, peak + 0.045 * sin(j / 3 * math.pi) + 0.012, z - 0.03 + 0.055 * k + j / 3 * 0.055), lambda i, j: vec(0.782 + j / 3 * 0.018, i / steps * 1.2, 0)), full if k else P["Ropes"]))

    G.part("Shelves and bottles")
    bottles = []
    for s in range(2):
        u = (1.0 / c) if s == 0 else 1 - 1.0 / c
        a1, a2 = on((0.5 if s == 0 else c - 1.5) / c, R - 0.02, 0.0), on((1.5 if s == 0 else c - 0.5) / c, R - 0.02, 0.0)
        mid, along = (a1 + a2) * 0.5, unit(a2 - a1)
        gap = vfn("DISTANCE", a1, a2)
        high = (top + eave) * 0.5 + 0.02
        turn = axes(x=along, z=(0, 0, 1))
        inward = vfn("CROSS_PRODUCT", (0, 0, 1), along)
        shown = both(more(P["Shelves"], s + 0.5), full)
        plate = instances(points(1, mid + vec(0, 0, high)), block(vec(1.0, 0.26, 0.045)), turn, vec(gap + 0.12, 1, 1))
        arms = [instances(points(1, mid + along * (gap * q) + vec(0, 0, high - 0.11)), block(vec(0.05, 0.2, 0.18)), turn) for q in (-0.38, 0.38)]
        parts.append(only(join(plate, *arms), shown))
        # Straight sides, round shoulder, neck, cork.
        prof = [(0.0, 0.048), (0.55, 0.048), (0.68, 0.04), (0.76, 0.018), (0.93, 0.017), (0.94, 0.013), (1.0, 0.012), (1.001, 0.0005)]
        def curve(j, col):
            x = prof[0][col]
            for q in range(1, len(prof)): x = pick(more(j, q - 0.5), x, prof[q][col])
            return x
        bottle = grid(9, len(prof), lambda i, j: vec(cos(i / 8 * 2 * math.pi) * curve(j, 1), sin(i / 8 * 2 * math.pi) * curve(j, 1), curve(j, 0) * 0.34), lambda i, j: vec(0.94, 0.5, 0))
        bottle = store(bottle, "cork", more(rnd(index() % len(prof)), 4.5), "POINT", "BOOLEAN")
        nb = P["Bottles"]
        i = index()
        g = place(points(nb, vec()), mid + along * ((i - (nb - 1) * 0.5) * mini(0.24, gap * 0.85 / maxi(nb, 1))) + vec(0, 0, high + 0.023))
        kinds = [(0.04, 0.22, 0.08), (0.85, 0.42, 0.03), (0.25, 0.42, 0.52), (0.45, 0.13, 0.02), (0.6, 0.66, 0.6)]
        col = kinds[0]
        for q in range(1, 5): col = S(G.node("GeometryNodeSwitch", more((index() + s * 2) % 5, q - 0.5), col, kinds[q], input_type="VECTOR").outputs[0])
        fat = dice(0.85, 1.25, seed + 71 + s)
        bg = instances(g, bottle, turn, vec(fat, fat, dice(0.7, 1.25, seed + 73 + s)), col)
        bg = store(bg, "tint", S(G.node("GeometryNodeSwitch", named("cork", "BOOLEAN"), named("tint"), (0.55, 0.33, 0.16), input_type="VECTOR").outputs[0]))
        bottles.append(only(bg, shown))

    G.part("Deck")
    raised = more(P["Floor Height"], 0.05)
    deck = [ring(a_ * (R + 0.45), b_ * (R + 0.45) - 0.01, -0.06, 0.0, False) for a_, b_ in ((0.02, 0.35), (0.35, 0.68), (0.68, 1.0))]
    stairs = ceil(P["Floor Height"] / 0.2)
    back = on(0.0, R + 0.45, 0.0)
    g = place(points(stairs, vec()), back + vec(0, 0.13 + index() * 0.26, index() * -0.2 - 0.2))
    tread = block(vec(1.0, 0.27, 0.05))
    deck.append(instances(g, tread, None, vec(maxi(length(R) * P["Opening"], 0.8), 1, 1), shade(seed + 81), wood_shift(0.4, seed + 82)))
    parts.append(only(join(*deck), raised))

    G.part("All together")
    whole = join(material(join(*parts), wood), material(join(*parts_thatch), thatch), material(join(*bottles), glass))
    sx, sy, _ = named("shift").xyz
    ux, uy, _ = S(G.node("GeometryNodeInputNamedAttribute", "UVMap", data_type="FLOAT_VECTOR").outputs[0]).xyz
    whole = store(whole, "UVMap", vec(ux + sx, uy + sy, 0), "CORNER", "FLOAT2")
    whole = S(G.node("GeometryNodeTransform", whole, None, vec(0, 0, P["Floor Height"])).outputs[0])
    for a_ in ("shift", "t", "u", "v", "way", "count", "row", "cork", "k", "ki"):
        whole = S(G.node("GeometryNodeRemoveAttribute", whole, None, a_).outputs[0])
    gout = G.t.nodes.new("NodeGroupOutput")
    G.t.links.new(whole.s, gout.inputs[0])
    layout(G.t)
    return G.t

def layout(tree):
    """Columns by distance from the inputs, one band for each frame."""
    depth = {}
    incoming = {}
    for l in tree.links: incoming.setdefault(l.to_node.name, []).append(l.from_node.name)
    for x in tree.nodes: depth[x.name] = 0
    order = [x for x in tree.nodes if x.type != "FRAME"]
    for _ in range(60):
        moved = False
        for x in order:
            d = max((depth[f] + 1 for f in incoming.get(x.name, [])), default=0)
            if d > depth[x.name]: depth[x.name] = d; moved = True
        if not moved: break
    y = 0
    for f in [None] + [x for x in tree.nodes if x.type == "FRAME"]:
        own = [x for x in order if x.parent == f]
        if not own: continue
        start, rows = min(depth[x.name] for x in own), {}
        for x in own:
            c = depth[x.name] - start
            rows[c] = rows.get(c, 0) + 1
            x.location = (c * 180, y - rows[c] * 42)
        y -= max(rows.values()) * 42 + 160

# ------------------------------------------------------------------ ready-made huts

PRESETS = {
    "Round beach bar": {},
    "Square tiki bar": {"Round": False, "Sides": 4, "Radius": 2.1, "Opening": 0.13, "Roof Height": 1.4, "Roof Curve": 1.25, "Seed": 4, "Shelves": 2, "Bottles": 5, "Overhang": 0.75},
    "Long bar": {"Round": False, "Sides": 4, "Radius": 1.9, "Length": 3.2, "Extra Posts": 1, "Opening": 0.1, "Roof Height": 1.15, "Seed": 9, "Shelves": 2, "Bottles": 6, "Bamboo": True},
    "Stilt hut": {"Round": False, "Sides": 6, "Radius": 2.3, "Floor Height": 1.4, "Counter": False, "Wall Height": 2.15, "Bamboo": True, "Opening": 0.12, "Roof Height": 2.2, "Roof Curve": 1.3, "Shelves": 0, "Seed": 15, "Plank Width": 0.14, "Thatch Layers": 8},
    "Sun shelter": {"Sides": 5, "Radius": 1.4, "Counter": False, "Wall Height": 0.0, "Shelves": 0, "Opening": 0.0, "Roof Height": 0.95, "Overhang": 0.8, "Seed": 21, "Post Radius": 0.08, "Thatch Layers": 5},
}

def set_inputs(mod, values):
    names = {s.name: s.identifier for s in mod.node_group.interface.items_tree if s.item_type == "SOCKET" and s.in_out == "INPUT"}
    for k, v in values.items(): put_input(mod, names[k], v)
def put_input(mod, key, v):
    try: mod[key] = v
    except Exception: getattr(mod.properties.inputs, key).value = v

def make_all():
    mats = [make_material("Hut wood", make_texture()), None, None]
    mats[1] = make_material("Hut thatch", bpy.data.images["Hut atlas"])
    mats[2] = make_material("Hut glass", None, 0.08)
    tree = build(mats)
    home = bpy.data.collections.get("Tropical huts") or bpy.data.collections.new("Tropical huts")
    if home.name not in bpy.context.scene.collection.children: bpy.context.scene.collection.children.link(home)
    made = {}
    for i, (name, values) in enumerate(PRESETS.items()):
        o = bpy.data.objects.get(name)
        if not o:
            o = bpy.data.objects.new(name, bpy.data.meshes.new(name)); home.objects.link(o)
        o.location = (i * 8.5, 0, 0)
        o.modifiers.clear()
        m = o.modifiers.new("Tropical Hut", "NODES"); m.node_group = tree
        set_inputs(m, values)
        made[name] = o
    bpy.context.view_layer.update()
    return made
