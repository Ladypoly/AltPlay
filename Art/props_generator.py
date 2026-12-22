# Geometry nodes generators for everything that stands or lies about on the beach: board on posts, buttons, bench, hammock,
# tools. They use the hut generator's texture, materials and node helpers. Metres; front is -Y, up is Z.
exec(compile(open(r"R:\UNITY\Altspace\AltPlay\Art\hut_generator.py", encoding="utf-8").read(), "hut_generator", "exec"), globals())

WHITE = lambda i=0, j=0: vec(0.985, 0.5, 0)  # plain patch of the texture: the tint alone gives the colour

def start(name, spec):
    """A new generator with its inputs: (name, kind, value, lowest, highest)."""
    global G
    G = globals()["G"] = Tree(name)
    G.t.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    gin = G.t.nodes.new("NodeGroupInput")
    for e in spec + [("Seed", "Int", 1, 0, 999), ("Simple", "Bool", False)]:
        s = G.t.interface.new_socket(e[0], in_out="INPUT", socket_type="NodeSocket" + e[1])
        s.default_value = e[2]
        if len(e) > 3: s.min_value, s.max_value = e[3], e[4]
    P = {o.name: S(o) for o in gin.outputs if o.name}
    P["full"] = S(G.node("FunctionNodeBooleanMath", P["Simple"], operation="NOT").outputs[0])
    return P

def finish(solid, sheets=(), stones=()):
    """solid: seen from outside. sheets: cloth and leaves, seen from both sides. stones: with a texture of their own."""
    wood, thatch = bpy.data.materials["Hut wood"], bpy.data.materials["Hut thatch"]
    whole = material(join(*solid), wood)
    if sheets: whole = join(whole, material(join(*sheets), thatch))
    if stones: whole = join(whole, material(join(*stones), bpy.data.materials.get("Hut stone") or make_material("Hut stone", make_stone(), 0.9)))
    sx, sy, _ = named("shift").xyz
    ux, uy, _ = named("UVMap").xyz
    whole = store(whole, "UVMap", vec(ux + sx, uy + sy, 0), "CORNER", "FLOAT2")
    for a in ("shift", "t", "way", "k", "ki", "long"):
        whole = S(G.node("GeometryNodeRemoveAttribute", whole, None, a).outputs[0])
    G.t.links.new(whole.s, G.t.nodes.new("NodeGroupOutput").inputs[0])
    layout(G.t)
    return G.t

def make_stone(size=512):
    """Weathered granite, 60 cm of it, without an edge: mottled, speckled, with pits and a few fine cracks."""
    rng = np.random.default_rng(11)
    f = np.fft.fftfreq(size)
    far = f[:, None] ** 2 + f[None] ** 2
    def soft(s):
        n = np.fft.ifft2(np.fft.fft2(rng.standard_normal((size, size))) * np.exp(-2 * np.pi ** 2 * far * s * s)).real
        return (n - n.mean()) / n.std()
    step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
    high = 0.55 * soft(38) + 0.4 * soft(14) + 0.28 * soft(6) + 0.16 * soft(2.5)
    crack = np.clip(1 - np.abs(soft(30) + 0.22 * soft(7)) / 0.045, 0, 1) * step(0.1, 0.9, soft(52))
    pits = step(1.35, 2.1, soft(3.2))
    blur = lambda x, s: np.fft.ifft2(np.fft.fft2(x) * np.exp(-2 * np.pi ** 2 * far * s * s)).real
    deep = high - 1.1 * crack - 0.8 * pits
    open_ = np.clip(1 + 0.42 * (deep - blur(deep, 5)) + 0.16 * (deep - blur(deep, 22)), 0.3, 1.45)
    warm = step(-1, 1, soft(45))[..., None]
    col = np.array([0.66, 0.655, 0.65]) * (1 - warm) + np.array([0.70, 0.635, 0.56]) * warm
    col = col * (1 + 0.07 * soft(1.1) + 0.05 * soft(0.6))[..., None]
    col = col * (1 - 0.45 * step(1.5, 2.3, soft(1.6)))[..., None] + 0.16 * step(1.7, 2.4, soft(1.5))[..., None]
    col = np.clip(col * open_[..., None], 0, 1)
    im = bpy.data.images.get("Fire stone") or bpy.data.images.new("Fire stone", size, size)
    px = np.ones((size, size, 4), np.float32); px[..., :3] = col
    im.pixels.foreach_set(px.ravel()); im.update(); im.pack()
    return im

def euler(x=0.0, y=0.0, z=0.0): return S(G.node("FunctionNodeEulerToRotation", vec(x, y, z)).outputs[0])
def one(thing, at=(0, 0, 0), rotation=None, scale=None, tint=(1, 1, 1), shift=(0, 0, 0)):
    return instances(points(1, at if isinstance(at, S) else vec(*at)), thing, rotation, scale, tint, shift)
def between(a, b, thick, tint=(1, 1, 1), sides=6, uv=None, shift=(0, 0, 0)):
    """A rod from a to b."""
    a, b = (x if isinstance(x, S) else vec(*x) for x in (a, b))
    way = b - a
    rod = pole(1.0, 1.0, sides, uv or (lambda i, j: vec(0.01 + i / sides * 0.12, j * 0.25, 0)))
    return one(rod, a, axes(x=(0.02, 1, 0.01), z=unit(way)), vec(thick, thick, vfn("LENGTH", way)), tint, shift)
def lathe(profile, sides, uv=WHITE, tint=None, is_smooth=True, squash=1.0):
    """A round body from (height, radius) pairs, upwards on the outside."""
    def at(j, col):
        x = profile[0][col]
        for q in range(1, len(profile)): x = pick(more(j, q - 0.5), x, profile[q][col])
        return x
    g = grid(sides + 1, len(profile), lambda i, j: vec(cos(i / sides * 2 * math.pi) * at(j, 1), sin(i / sides * 2 * math.pi) * at(j, 1) * squash, at(j, 0)), uv, is_smooth)
    return store(g, "tint", tint) if tint is not None else g
def coil(radius, tall, turns, sides):
    """Rope wound round a post: upright bands that bulge."""
    n = turns * 2 + 1
    return grid(sides + 1, n, lambda i, j: vec(cos(i / sides * 2 * math.pi) * (radius + 0.013 * (j % 2)), sin(i / sides * 2 * math.pi) * (radius + 0.013 * (j % 2)), j / (n - 1) * tall),
                lambda i, j: vec(0.782 + j / (n - 1) * 0.0186 * turns, i / sides * radius * 6.3, 0))
def lash(radius, tall, turns, sides, thick=0.0):
    """Rope wound tight round a post, each turn round, climbing from one turn to the next; its ends go into the post."""
    n, thick = turns * 4 + 1, thick or tall / turns * 0.45
    def at(i, j):
        bulge = pick(less(j % 2, 0.5), 0.74, pick(less(j % 4, 1.0), 1.0, -0.15)) * thick
        a = i / sides * 2 * math.pi
        return vec(cos(a) * (radius + bulge), sin(a) * (radius + bulge), (j / (n - 1) * (turns - 1) / turns + i / sides / turns) * tall)
    return grid(sides + 1, n, at, lambda i, j: vec(0.783 + (j % 4) / 4 * 0.018, (i / sides + floor(j / 4)) * radius * 9, 0))
def bow(x, reach, deep, z, r, tint, side=1, bend=0.034, sides=10):
    """A handle bent from one bar: out of the wall at x, round two corners, back in. Collars where it meets the wall."""
    rows = [((x, -deep), (1, 0), r * 1.65), ((x + 0.026, -deep), (1, 0), r * 1.65), ((x + 0.030, -deep), (1, 0), r * 1.45), ((x + 0.0302, -deep), (1, 0), r)]
    for cx, cy, start in ((reach - bend, -deep + bend, -90), (reach - bend, deep - bend, 0)):
        for k in range(6):
            a = math.radians(start + 18 * k)
            rows.append(((cx + bend * math.cos(a), cy + bend * math.sin(a)), (-math.sin(a), math.cos(a)), r))
    rows += [((x + 0.0302, deep), (-1, 0), r), ((x + 0.030, deep), (-1, 0), r * 1.45), ((x + 0.026, deep), (-1, 0), r * 1.65), ((x, deep), (-1, 0), r * 1.65)]
    if side < 0: rows = [((-px, py), (-tx, ty), q) for (px, py), (tx, ty), q in rows]
    def at(j, f):
        v = f(rows[0])
        for n in range(1, len(rows)): v = pick(more(j, n - 0.5), v, f(rows[n]))
        return v
    def skin(i, j):
        a = i / sides * 2 * math.pi
        q = at(j, lambda w: w[2])
        return vec(at(j, lambda w: w[0][0]) - at(j, lambda w: w[1][1]) * cos(a) * q, at(j, lambda w: w[0][1]) + at(j, lambda w: w[1][0]) * cos(a) * q, z + sin(a) * q)
    return store(grid(sides + 1, len(rows), skin, WHITE), "tint", tint)
ROPE = lambda i, j: vec(0.783 + i / 6 * 0.018, j * 1.5, 0)

# ------------------------------------------------------------------ board on two posts

def build_board():
    P = start("Beach Board", [("Width", "Float", 1.7, 0.4, 5), ("Low", "Float", 0.75, 0, 3), ("High", "Float", 1.95, 0.5, 4), ("Planks", "Int", 6, 1, 14), ("Post Radius", "Float", 0.06, 0.02, 0.2),
                              ("Thatch", "Bool", True), ("Shelf", "Float", 0.0, 0, 1), ("Shelf Height", "Float", 0.745, 0, 2), ("Pegs", "Int", 0, 0, 3), ("Peg Height", "Float", 1.3, 0, 3), ("Peg Rows", "Float", 0.2, 0.05, 1), ("Panel", "Int", 0, 0, 2), ("Paint", "Vector", (0.86, 0.80, 0.66)), ("Sink", "Float", 0.5, 0, 2)])
    W, low, high, rp, seed, simple, full = P["Width"], P["Low"], P["High"], P["Post Radius"], P["Seed"], P["Simple"], P["full"]
    front = 0.005
    solid, sheets = [], []
    G.part("Planks")
    n = P["Planks"]
    each = (high - low) / n
    g = points(n, vec(dice(-0.012, 0.012, seed + 3), front + 0.015, low + (index() + 0.5) * each))
    solid.append(instances(g, block(vec(1.0, 0.03, 1.0), (W, 1, each)), euler(0.0, dice(-0.004, 0.004, seed + 4), 0.0), vec(W + dice(-0.02, 0.03, seed + 5), 1, each - 0.007), shade(seed + 6, 0.8, 1.06), wood_shift(0.5, seed + 7)))
    for side in (-1, 1):  # behind them, so that nothing shows through the gaps
        solid.append(one(upright(0.1, 0.02, 1.0), (W * 0.32 * side, front + 0.04, low + 0.03), None, vec(1, 1, high - low - 0.06), (0.8, 0.8, 0.8)))
    solid.append(one(block(vec(1.0, 0.004, 1.0), (0.2, 1, 0.2)), (0, front + 0.0305, (low + high) * 0.5), None, vec(W - 0.04, 1, high - low - 0.04), (0.3, 0.28, 0.26)))
    G.part("Posts")
    sides = pick(simple, 9, 5, "INT")
    for side in (-1, 1):
        x = (W * 0.5 + rp * 0.7) * side
        top = high + 0.17 - 0.03 * side
        solid.append(one(pole(rp, 1.0, 9, lambda i, j: WOOD(i / 9 * 0.38, j * 2.4), 0.9), (x, front + 0.02, P["Sink"] * -1), None, vec(1, 1, top + P["Sink"]), shade(seed + 11 + side), (0.1 + 0.05 * side, 0.3, 0)))
        solid.append(one(grid(10, 2, lambda i, j: vec(cos(i / 9 * 2 * math.pi) * rp * 0.9 * (1 - j), sin(i / 9 * 2 * math.pi) * rp * 0.9 * (1 - j), 0), lambda i, j: WOOD(i / 9 * 0.2, j * 0.05), False), (x, front + 0.02, top), None, None, (0.95, 0.85, 0.72)))
        for z in (low + 0.03, high - 0.13):
            solid.append(only(one(coil(rp * 0.99, 0.1, 3, 9), (x, front + 0.02, z)), full))
            solid.append(only(between((x - side * rp * 1.15, front - 0.012, z + 0.05), (x - side * (rp * 1.6 + 0.05), front - 0.004, z + 0.05), 0.014, (1, 1, 1), 6, ROPE), full))
    G.part("Thatch on top")
    for row in range(2):
        count = maxi(rnd((W + 0.3) / 0.085), 3)
        g = points(count, vec((index() + 0.5 + 0.5 * row) / count * (W + 0.34) - (W + 0.34) * 0.5 + dice(-0.02, 0.02, seed + 21 + row), front + 0.012 - 0.02 * row, high + 0.085 + 0.035 * row + dice(0.0, 0.015, seed + 23 + row)))
        def leaf(i, j):
            f = j / 2
            half = pick(more(f, 0.9), pick(less(f, 0.2), 0.5, 0.36), 0.02)
            return vec((i - 1) * half * 0.15, f * 0.24, f * f * -0.05 + absolute(i - 1) * -0.02)
        blade = grid(3, 3, leaf, lambda i, j: vec(0.523 + i / 2 * 0.054, j / 2 * 0.98, 0))
        lean = euler(dice(-0.95, -0.7, seed + 25 + row), dice(-0.15, 0.15, seed + 27 + row), math.pi + dice(-0.2, 0.2, seed + 29 + row))
        size = dice(0.85, 1.15, seed + 31 + row)
        brown = less(dice(0.0, 1.0, seed + 33 + row), 0.27)
        colour = S(G.node("GeometryNodeSwitch", brown, vec(1.06, 1.0, 0.92), vec(0.66, 0.57, 0.55), input_type="VECTOR").outputs[0]) * dice(0.84, 1.1, seed + 35 + row)
        sheets.append(only(instances(g, blade, lean, vec(size, size, size), colour, vec(floor(dice(0.0, 3.99, seed + 37 + row)) * 0.06, 0, 0)), P["Thatch"]))
    solid.append(only(one(block(vec(1.0, 0.06, 0.035), (W, 1, 1)), (0, front + 0.02, high + 0.1), None, vec(W + 0.36, 1, 1), (0.8, 0.75, 0.7)), P["Thatch"]))
    G.part("Painted panels for writing")
    def panel(k, x, z, wide, tall):
        b = one(block(vec(1.0, 0.016, 1.0)), (x, front - 0.005, z), None, (wide, 1, tall), P["Paint"])
        solid.append(only(store(b, "UVMap", WHITE(), "CORNER", "FLOAT2"), S(G.node("FunctionNodeCompare", P["Panel"], k, operation="EQUAL", data_type="INT").outputs[0])))
    panel(1, 0.0, 1.395, 1.6, 1.22)
    G.part("Shelf")
    d = P["Shelf"]
    has = more(d, 0.02)
    g = points(3, vec(0, front - d * (index() + 0.5) / 3, P["Shelf Height"] - 0.0175))
    solid.append(only(instances(g, block(vec(1.0, 1.0, 0.035), (W, d / 3, 1)), None, vec(W + 0.05, d / 3 - 0.006, 1), shade(seed + 41), wood_shift(0.4, seed + 42)), has))
    for side in (-1, 1):
        x = (W * 0.5 - 0.12) * side
        solid.append(only(between(vec(x, front + 0.01, P["Shelf Height"] - 0.3), vec(x, front - d * 0.8, P["Shelf Height"] - 0.035), 0.022, (0.9, 0.85, 0.8)), has))
    G.part("Pegs")
    for row in range(3):
        for x in (-0.36, -0.10):
            on = more(P["Pegs"], row + 0.5)
            z = P["Peg Height"] - P["Peg Rows"] * row
            solid.append(only(between(vec(W * x, front, z - 0.014), vec(W * x, front - 0.115, z - 0.014), 0.013, (0.72, 0.6, 0.5)), on))
            solid.append(only(between(vec(W * x, front - 0.108, z - 0.022), vec(W * x, front - 0.125, z + 0.04), 0.013, (0.72, 0.6, 0.5)), on))
            solid.append(only(one(grid(7, 2, lambda i, j: vec(cos(i / 6 * 2 * math.pi) * 0.013 * (1 - j), sin(i / 6 * 2 * math.pi) * 0.013 * (1 - j), 0), lambda i, j: WOOD(0.1, 0.1), False), vec(W * x, front - 0.125, z + 0.04), None, None, (0.85, 0.7, 0.6)), on))
    return finish(solid, sheets)

# ------------------------------------------------------------------ button

def build_button():
    """A painted wooden pad with a rounded rim; a plus or a minus stands out of it. Its middle is the origin, its back at +0.015."""
    P = start("Beach Button", [("Width", "Float", 0.13, 0.03, 1), ("Height", "Float", 0.13, 0.03, 1), ("Depth", "Float", 0.032, 0.005, 0.1), ("Corner", "Float", 0.045, 0.005, 0.2), ("Sign", "Int", 0, 0, 2), ("Colour", "Vector", (0.1, 0.5, 0.45)), ("Rim", "Vector", (0.95, 0.85, 0.7)), ("Plain", "Bool", False)])
    w, h, c, d = P["Width"] * 0.5, P["Height"] * 0.5, P["Corner"], P["Depth"]
    n = 20
    solid = []
    def outline(i, shrink):
        a = (i + 0.5) / n * 2 * math.pi
        r = maxi(c - shrink, 0.002)
        sx, sy = pick(more(cos(a), 0.0), -1.0, 1.0), pick(more(sin(a), 0.0), -1.0, 1.0)
        return sx * (w - c) + cos(a) * r, sy * (h - c) + sin(a) * r
    def skin(steps, uv, flip=False):
        """steps: (how far in, how far to the front)"""
        def at(i, j):
            x0, y0 = outline(i % n, pick(more(j, 0.5), steps[0][0], steps[1][0]) if len(steps) == 2 else chain(j, [s[0] for s in steps]))
            f = chain(j, [s[1] for s in steps])
            return vec(x0, 0.015 - f, y0)
        return grid(n + 1, len(steps), at, uv, False, flip)
    def chain(j, values):
        x = values[0]
        for q in range(1, len(values)): x = pick(more(j, q - 0.5), x, values[q])
        return x
    edge = lambda i, j: WOOD(j * 0.03, i / n * 0.5)
    rim = skin([(0.0, 0.0), (0.0, d * 0.62), (0.006, d * 0.85), (0.013, d * 0.85), (0.016, d * 0.6)], edge)
    solid.append(store(rim, "tint", S(G.node("GeometryNodeSwitch", P["Plain"], P["Rim"], P["Colour"], input_type="VECTOR").outputs[0])))
    pad = skin([(0.015, d * 0.5), (0.018, d * 0.88), (0.026, d), (0.04, d * 1.03)], WHITE)
    solid.append(store(pad, "tint", P["Colour"]))
    def cap(i, j):
        x0, y0 = outline(i % n, 0.04)
        return vec(x0 * (1 - j), 0.015 - d * 1.03, y0 * (1 - j))
    solid.append(store(grid(n + 1, 2, cap, WHITE, False), "tint", P["Colour"]))
    white = (0.95, 0.93, 0.88)
    bar = block(vec(0.062, 0.008, 0.017))
    for k, turn in ((0.5, 0.0), (1.5, math.pi / 2)):
        g = one(bar, vec(0, 0.015 - d * 1.03 - 0.002, 0), (0.0, turn, 0.0), None, white)
        solid.append(only(store(g, "UVMap", WHITE(), "CORNER", "FLOAT2"), more(P["Sign"], k)))
    return finish(solid)

# ------------------------------------------------------------------ bench

def build_bench():
    P = start("Beach Bench", [("Length", "Float", 1.95, 0.5, 5), ("Seat Height", "Float", 0.45, 0.2, 1), ("Depth", "Float", 0.44, 0.2, 1), ("Slats", "Int", 4, 1, 8), ("Back", "Bool", True), ("Back Height", "Float", 0.46, 0.1, 1), ("Sink", "Float", 0.35, 0, 1)])
    L, h, d, seed, full, sink = P["Length"], P["Seat Height"], P["Depth"], P["Seed"], P["full"], P["Sink"]
    solid = []
    G.part("Seat")
    n = P["Slats"]
    g = points(n, vec(dice(-0.01, 0.01, seed + 1), (index() + 0.5) / n * d - d * 0.5, h - 0.02))
    solid.append(instances(g, block(vec(1.0, 1.0, 0.04), (L, d / n, 1)), euler(dice(-0.012, 0.012, seed + 2), 0.0, 0.0), vec(L + dice(-0.03, 0.03, seed + 3), d / n - 0.012, 1), shade(seed + 4, 0.86, 1.08), wood_shift(0.4, seed + 5)))
    G.part("Back")
    lean = 0.2
    back = []
    for k in range(3):
        z = P["Back Height"] * (0.42 + 0.29 * k)
        back.append(one(block(vec(1.0, 0.028, 1.0), (L, 1, P["Back Height"] * 0.25)), vec(0, d * 0.5 + 0.012 + z * lean, h + z), euler(-lean, 0.0, 0.0), vec(L - 0.04, 1, P["Back Height"] * 0.25), (0.95 - 0.06 * k, 0.95 - 0.06 * k, 0.95 - 0.06 * k), (0.02 + 0.11 * k, 0.23 * k, 0)))
    solid.append(only(join(*back), P["Back"]))
    G.part("Legs")
    uv = lambda i, j: WOOD(i / 8 * 0.3, j * 0.5)
    legs = []
    for side in (-1, 1):
        x = (L * 0.5 - 0.17) * side
        legs.append(between(vec(x, d * -0.5 + 0.05, sink * -1), vec(x, d * -0.5 + 0.07, h - 0.04), 0.05, (0.86, 0.82, 0.78), 8, uv, (0.05, 0.1, 0)))
        rear = vec(x, d * 0.5 + 0.045, h - 0.04)
        legs.append(between(vec(x, d * 0.5 + 0.0, sink * -1), rear, 0.05, (0.9, 0.86, 0.82), 8, uv, (0.15, 0.4, 0)))
        legs.append(only(between(rear, vec(x, d * 0.5 + 0.06 + (P["Back Height"] + 0.06) * lean, h + P["Back Height"] + 0.06), 0.042, (0.9, 0.86, 0.82), 8, uv, (0.2, 0.7, 0)), P["Back"]))
        legs.append(only(one(grid(9, 2, lambda i, j: vec(cos(i / 8 * 2 * math.pi) * 0.042 * (1 - j), sin(i / 8 * 2 * math.pi) * 0.042 * (1 - j), 0), lambda i, j: WOOD(0.1, 0.1), False), vec(x, d * 0.5 + 0.06 + (P["Back Height"] + 0.06) * lean, h + P["Back Height"] + 0.06), None, None, (1, 0.9, 0.76)), P["Back"]))
        legs.append(between(vec(x, d * -0.5 - 0.01, h - 0.075), vec(x, d * 0.5 + 0.08, h - 0.075), 0.034, (0.84, 0.8, 0.76), 8, uv, (0.1, 0.2, 0)))
        for y in (d * -0.5 + 0.068, d * 0.5 + 0.04):
            legs.append(only(one(coil(0.05, 0.075, 2, 8), vec(x, y, h - 0.17)), full))
        legs.append(only(only(one(coil(0.046, 0.075, 2, 8), vec(x, d * 0.5 + 0.06 + P["Back Height"] * 0.12 * lean, h + P["Back Height"] * 0.08), euler(-lean, 0.0, 0.0)), P["Back"]), full))
    solid.append(join(*legs))
    return finish(solid)

# ------------------------------------------------------------------ hammock

def start_mid(side, C, low, sag): return vec(side * (C + 0.015), 0, low + sag + 0.01)
def build_hammock():
    """Along X, between two leaning posts; the cloth hangs lowest at the origin."""
    P = start("Beach Hammock", [("Span", "Float", 3.7, 2, 8), ("Cloth", "Float", 2.1, 1, 5), ("Width", "Float", 0.9, 0.3, 2), ("Lowest", "Float", 0.5, 0.2, 2), ("Sag", "Float", 0.42, 0.05, 1.5), ("Post Height", "Float", 1.5, 0.8, 3), ("Cords", "Int", 7, 2, 16),
                                ("Stripe A", "Vector", (0.12, 0.52, 0.55)), ("Stripe B", "Vector", (1.25, 1.2, 1.1)), ("Stripe C", "Vector", (0.95, 0.35, 0.22)), ("Sink", "Float", 0.6, 0, 2)])
    half, C, W, low, sag, seed, simple, full, top = P["Span"] * 0.5, P["Cloth"] * 0.5, P["Width"], P["Lowest"], P["Sag"], P["Seed"], P["Simple"], P["full"], P["Post Height"]
    solid, sheets = [], []
    G.part("Cloth")
    across = 12  # stripes
    long_ = pick(simple, 14, 6, "INT")
    def hang(s, y):  # s -1 to 1 along, y -1 to 1 across
        return vec(s * C, y * W * 0.5 * (0.86 + 0.14 * s * s), low + sag * s * s + y * y * (0.15 * (1 - s * s)))
    cloth = grid(across + 1, long_ + 1, lambda i, j: hang(j / long_ * 2 - 1, i / across * 2 - 1), lambda i, j: vec(0.7815 + i / across * 0.077, j / long_ * P["Cloth"] * 1.2, 0))
    # One colour for each stripe: faces keep to themselves.
    stripe = S(G.node("GeometryNodeFieldOnDomain", named("ki", "FLOAT"), domain="FACE", data_type="FLOAT").outputs[0])
    nth = floor(stripe) % 6
    colour = S(G.node("GeometryNodeSwitch", less(absolute(nth - 2.5), 1.0), P["Stripe A"], P["Stripe B"], input_type="VECTOR").outputs[0])
    colour = S(G.node("GeometryNodeSwitch", less(nth, 0.5), colour, P["Stripe C"], input_type="VECTOR").outputs[0])
    sheets.append(store(cloth, "tint", colour, "FACE"))
    G.part("Bars, cords, posts")
    for side in (-1, 1):
        ring = vec(side * (half - 0.17), 0, top - 0.06)
        solid.append(between(vec(side * (C + 0.01), W * -0.54, low + sag + 0.01), vec(side * (C + 0.01), W * 0.54, low + sag + 0.01), 0.021, (0.85, 0.78, 0.7), 7))
        n = P["Cords"]
        start_ = vec(side * (C + 0.015), ((index() + 0.5) / n - 0.5) * W, low + sag + 0.01)
        g = store(points(n, start_), "way", ring - start_)
        cord = pole(1.0, 1.0, 3, lambda i, j: vec(0.783 + i / 3 * 0.018, j * 1.8, 0))
        solid.append(instances(g, cord, axes(x=(0.02, 1, 0.01), z=unit(named("way"))), vec(0.0065, 0.0065, vfn("LENGTH", named("way"))), (1.0, 0.95, 0.85)))
        foot, head = vec(side * (half - 0.28), 0, P["Sink"] * -1), vec(side * (half + 0.02), 0, top + 0.12)
        solid.append(between(foot, head, 0.075, (0.9, 0.86, 0.8), 9, lambda i, j: WOOD(i / 9 * 0.45, j * 2.2), (0.02 + 0.02 * side, 0.3, 0)))
        solid.append(one(grid(10, 2, lambda i, j: vec(cos(i / 9 * 2 * math.pi) * 0.075 * (1 - j), sin(i / 9 * 2 * math.pi) * 0.075 * (1 - j), 0), lambda i, j: WOOD(0.1, 0.1), False), head, euler(0.0, 0.14 * side, 0.0), None, (1, 0.9, 0.76)))
        # Where the post is at a height, and how it leans: the ropes sit on it, not beside it.
        lean = (head.xyz[0] - foot.xyz[0]) / (head.xyz[2] - foot.xyz[2])
        def on(z): return vec(foot.xyz[0] + (z + P["Sink"]) * lean, 0, z)
        tilt = euler(0.0, 0.134 * side, 0.0)
        light = (1.0, 0.93, 0.80)
        solid.append(one(lash(0.074, 0.135, 4, 14), on(top - 0.125), tilt, None, light))
        # A ring that takes all the cords, held by two strands from the post.
        eye = vec(side * (half - 0.185), 0, top - 0.062)
        solid.append(only(one(torus(0.030, 0.0085, 14, 7, ROPE), eye, euler(math.pi / 2, 0.0, 0.0), None, light), full))
        for s in (-1, 1): solid.append(between(eye + vec(side * 0.026, 0.004 * s, 0), on(top - 0.058) + vec(side * -0.06, 0.045 * s, 0), 0.011, light, 6, ROPE))
        solid.append(only(one(lash(0.015, 0.045, 3, 9), vec(side * (half - 0.262), 0, top - 0.115), axes(x=(0.02, 1, 0.01), z=unit(start_mid(side, C, low, sag) - ring)), None, light), full))
        # Each cord is tied round the bar.
        ties = points(n, vec(side * (C + 0.01), ((index() + 0.5) / n - 0.5) * W, low + sag + 0.01))
        solid.append(only(instances(ties, torus(0.0225, 0.0065, 9, 5, ROPE), euler(math.pi / 2, 0.0, 0.0), None, light), full))
        # Two struts lean on the post, lashed to it with a few turns round all three.
        knee = on(top * 0.62)
        for s in (-1, 1): solid.append(only(between(vec(side * (half - 0.16), 0.5 * s, P["Sink"] * -0.5), knee + vec(0, 0.072 * s, 0.07), 0.042, (0.84, 0.8, 0.74), 8), full))
        solid.append(only(one(lash(0.082, 0.125, 4, 16), on(top * 0.62 - 0.085), tilt, vec(1.0, 1.52, 1), light), full))
    return finish(solid, sheets)

# ------------------------------------------------------------------ jetty with a springy plank to leap from

def build_jetty():
    """A crooked driftwood jetty that climbs out over the sea along a curve (A to D: seen from above, x and y). The origin lies at the level
    of the calm sea. WorldJetty.cs has the same curve and heights for its colliders."""
    P = start("Beach Jetty", [("A", "Vector", (-0.25, 5.6, 0)), ("B", "Vector", (-1.1, 2.1, 0)), ("C", "Vector", (-1.0, -1.6, 0)), ("D", "Vector", (1.1, -4.9, 0)), ("Length", "Float", 11.2, 4, 30),
                              ("Start Height", "Float", 0.42, 0, 3), ("End Height", "Float", 1.15, 0.5, 5), ("Width", "Float", 1.25, 0.6, 3), ("Posts", "Int", 7, 3, 20), ("Deep", "Float", 2.0, 0.5, 5), ("Plank", "Float", 1.9, 0.5, 4), ("Ladder", "Bool", True)])
    L, low, high, W, seed, simple, full, deep = P["Length"], P["Start Height"], P["End Height"], P["Width"], P["Seed"], P["Simple"], P["full"], P["Deep"]
    solid = []
    (ax, ay, _), (bx, by, _), (cx, cy, _), (dx, dy, _) = (P[k].xyz for k in "ABCD")
    turn_of = fn("ARCTAN2")
    def way(t):  # where the curve is, and the sine and cosine of its turning from straight -Y
        u = 1 - t
        x = ax * u * u * u + bx * 3 * u * u * t + cx * 3 * u * t * t + dx * t * t * t
        y = ay * u * u * u + by * 3 * u * u * t + cy * 3 * u * t * t + dy * t * t * t
        vx = (bx - ax) * u * u + (cx - bx) * 2 * u * t + (dx - cx) * t * t
        vy = (by - ay) * u * u + (cy - by) * 2 * u * t + (dy - cy) * t * t
        long_ = (vx * vx + vy * vy) ** 0.5
        return x, y, vx / long_, vy / long_
    def on(t, side, z, ahead=0.0):
        x, y, vx, vy = way(t)
        return vec(x - vy * side + vx * ahead, y + vx * side + vy * ahead, z)
    def heading(t):
        _, _, vx, vy = way(t)
        return turn_of(vx, vy * -1)
    def deck(t):  # climbs first, then runs level
        s = mini(maxi(t, 0.0) / 0.8, 1.0)
        return low + (high - low) * s * s * (3 - 2 * s)
    def slope(t):
        s = mini(maxi(t, 0.0) / 0.8, 1.0)
        return (high - low) * 6 * s * (1 - s) / (L * 0.8)
    G.part("Deck")
    n = rnd(L / 0.2)
    t = (index() + 0.5) / n
    g = points(n, on(t, dice(-0.03, 0.03, seed + 1), deck(t) - 0.02 + dice(-0.006, 0.006, seed + 2)))
    solid.append(instances(g, block(vec(1.0, 1.0, 0.04), (W, 0.2, 1)), euler(slope(t) * -0.97, dice(-0.012, 0.012, seed + 3), heading(t) + dice(-0.03, 0.03, seed + 4)), vec(W + dice(-0.06, 0.12, seed + 5), L / n - 0.012, 1), shade(seed + 6, 0.78, 1.1), wood_shift(0.2, seed + 7)))
    G.part("Beams below")
    m = 15
    for side in (-1, 1):
        def beam(i, j):
            a, t = i / 6 * -2 * math.pi, j / (m - 1)
            return on(t, W * 0.36 * side + cos(a) * 0.075, deck(t) - 0.12 + sin(a) * 0.075)
        solid.append(store(grid(7, m, beam, lambda i, j: WOOD(0.02 + i / 6 * 0.2, j * 0.4), True, True), "tint", (0.8, 0.76, 0.72)))
        for t, turned in ((0.0, math.pi / -2), (1.0, math.pi / 2)):
            solid.append(one(lathe([(0.0, 0.075), (0.002, 0.001)], 6, lambda i, j: WOOD(0.1, 0.1)), on(t, W * 0.36 * side, deck(t) - 0.12), euler(turned, 0.0, heading(t)), None, (0.95, 0.86, 0.74)))
    G.part("Posts")
    rp = 0.075
    sea = 0.1  # dark and swollen up to here; above it the waves wet the wood, see PropWorld.shader
    k = P["Posts"]
    for side in (-1, 1):
        t = 0.015 + index() / (k - 1) * 0.97
        tall = pick(less(index() % 2, 0.5), 0.16, 0.95) if side > 0 else 0.1
        out = W * 0.5 * side + 0.05 * side + dice(-0.03, 0.03, seed + 11 + side)
        size = dice(0.85, 1.25, seed + 14 + side)
        a, b = dice(-0.04, 0.04, seed + 17 + side), dice(-0.03, 0.03, seed + 20 + side)
        lean, long_ = euler(a, b, 0.0), deck(t) + deep + tall
        foot = on(t, out, deep * -1) + vec(b * long_ * -1, a * long_, 0)  # so that the tops stand where they belong
        g = points(k, foot)
        solid.append(instances(g, pole(rp, 1.0, 9, lambda i, j: WOOD(i / 9 * 0.38, j * 2.6), 0.92), lean, vec(size, size, long_), shade(seed + 26 + side, 0.8, 1.05), wood_shift(0.3, seed + 29 + side)))
        solid.append(instances(g, pole(rp * 1.1, 1.0, 9, lambda i, j: WOOD(i / 9 * 0.38, j * 1.4), 0.97), lean, vec(size, size, mini(deep + sea + dice(-0.1, 0.1, seed + 32 + side), long_ - 0.12)), (0.30, 0.33, 0.24), wood_shift(0.3, seed + 35 + side)))
        top = points(k, on(t, out, deck(t) + tall))
        solid.append(instances(top, grid(10, 2, lambda i, j: vec(cos(i / 9 * 2 * math.pi) * rp * 1.02 * (1 - j), sin(i / 9 * 2 * math.pi) * rp * 1.02 * (1 - j), 0.004), lambda i, j: WOOD(0.1 + i * 0.002, 0.1), False), None, vec(size, size, 1), (0.95, 0.86, 0.72)))
        solid.append(only(instances(points(k, on(t, out, deck(t) - 0.2)), coil(rp * 1.02, 0.13, 4, 9), None, vec(size, size, 1)), full))
    G.part("Rope along one side")
    ropes = 43
    def rope(i, j):
        a, u = i / 5 * -2 * math.pi, j / (ropes - 1)
        t = 0.015 + u * 0.97
        bay = u * (k - 1) * 0.5  # tied at every second post
        f = (bay - floor(bay)) * 2 - 1
        return on(t, W * 0.5 + 0.05 + cos(a) * 0.016, deck(t) + 0.82 - 0.2 * (1 - f * f) + sin(a) * 0.016)
    solid.append(only(grid(6, ropes, rope, lambda i, j: vec(0.783 + i / 5 * 0.018, j * 0.6, 0), True, True), full))
    G.part("Springy plank")  # this and the ladder: made straight, with the jetty's end at the origin, then turned into place
    ending = []
    reach, back = P["Plank"], 1.5
    steps = 9
    wide, thick = 0.23, 0.028
    def board(i, j):
        u = j / (steps - 1)
        x = pick(both(more(i, 0.5), less(i, 2.5)), 1.0, -1.0)
        z = pick(both(more(i, 1.5), less(i, 3.5)), -1.0, 1.0)
        y = back - u * (reach + back)
        far = maxi(u * (reach + back) - back, 0.0)
        return vec(x * wide * (1 - 0.1 * u * u), y, high + 0.15 + z * thick + 0.05 * u - 0.03 * far * far)
    ending.append(store(grid(5, steps, board, lambda i, j: WOOD(0.05 + i * 0.11, j * 0.4), False, True), "tint", (1.12, 1.06, 0.98)))
    end = vec(0, reach * -1, high + 0.2 - 0.03 * reach * reach)
    ending.append(one(block(vec(wide * 1.8, 0.03, thick * 2)), end, None, None, (1.0, 0.9, 0.78)))
    ending.append(one(block(vec(wide * 2, 0.03, thick * 2)), vec(0, back, high + 0.15), None, None, (1.0, 0.9, 0.78)))
    for y, r in ((0.08, 0.062), (back - 0.2, 0.045)):
        log = vec(W * -0.5 - 0.1, y, high + 0.055)
        ending.append(between(log, log + vec(W + 0.2, 0, 0), r, (0.82, 0.76, 0.7), 8, lambda i, j: WOOD(i / 8 * 0.3, j * 0.6)))
        for s in (-1, 1): ending.append(one(lathe([(0.0, r), (0.002, 0.001)], 8, lambda i, j: WOOD(0.1, 0.1)), vec((W * 0.5 + 0.1) * s, y, high + 0.055), euler(0.0, math.pi / 2 * s, 0.0), None, (1, 0.9, 0.76)))
        for s in (-1, 1): ending.append(only(one(coil(0.09, 0.07, 3, 10), vec(s * 0.2, y - 0.035, high + 0.1), euler(math.pi / -2, 0.0, 0.0), (0.55, 1.15, 1.0)), full))
    G.part("Ladder out of the water")
    x, y = W * -0.5 - 0.2, 0.95
    rungs = floor((high + 0.5) / 0.3) + 1  # the last one just below the deck
    ladder = [between(vec(x - 0.1, y + 0.24 * s, -1.15), vec(x, y + 0.24 * s, high + 0.8), 0.036, (0.9, 0.85, 0.78), 7) for s in (-1, 1)]
    ladder += [one(lathe([(0.0, 0.036), (0.002, 0.001)], 7, lambda i, j: WOOD(0.1, 0.1)), vec(x, y + 0.24 * s, high + 0.8), None, None, (1, 0.9, 0.76)) for s in (-1, 1)]
    g = points(rungs, vec(x - 0.1 + (index() * 0.3 + 0.5) * 0.1 / (high + 1.95), y - 0.3, -0.65 + 0.3 * index()))
    ladder.append(instances(g, pole(0.024, 0.6, 7, lambda i, j: WOOD(i / 7 * 0.15, j * 0.3)), euler(math.pi / -2, 0.0, 0.0), None, shade(seed + 51, 0.8, 1.0), wood_shift(0.2, seed + 52)))
    ending.append(only(join(*ladder), P["Ladder"]))
    put = G.node("GeometryNodeTransform", join(*ending))
    ex, ey, _, _ = way(1.0)
    G.put(put.inputs["Translation"], vec(ex, ey, 0)); G.put(put.inputs["Rotation"], euler(0.0, 0.0, heading(1.0)))
    solid.append(S(put.outputs[0]))
    return finish(solid)

# ------------------------------------------------------------------ tools and toys

def build_tool():
    """Kind 0: shovel, 1: stick, 2: pail, 3: trowel, 4: water wand, 5: rake, 6: castle mould, 8: mould for a round tower, 9: for a wall, 10: for a gate, 11: pouch of the big sling, 13: staff of Moses. The same places to hold and to dig with as the world's graphs expect."""
    P = start("Beach Tool", [("Kind", "Int", 0, 0, 13), ("Colour", "Vector", (0.75, 0.1, 0.07)), ("Filling", "Vector", (0.50, 0.33, 0.17))])
    kind, seed = P["Kind"], P["Seed"]
    steel, honey = (0.40, 0.43, 0.46), (1.05, 0.9, 0.68)
    def when(k, *parts): return only(join(*parts), S(G.node("FunctionNodeCompare", kind, k, operation="EQUAL", data_type="INT").outputs[0]))
    def lid(r, at, rotation=None, tint=honey, sides=8, uv=None): return one(grid(sides + 1, 2, lambda i, j: vec(cos(i / sides * 2 * math.pi) * r * (1 - j), sin(i / sides * 2 * math.pi) * r * (1 - j), 0), uv or (lambda i, j: WOOD(0.1, 0.1)), False), at, rotation, None, tint)
    solid = []
    G.part("Shovel")
    def blade(side):
        def at(i, j):
            y, x = j / 6, i / 3 - 1
            wide = 0.108 * (1 - maxi(y - 0.42, 0) ** 2 * 2.6)
            return vec(x * wide, 0.034 * x * x - 0.016 - 0.02 * (1 - y) ** 2 * (1 - x * x) + side * 0.002, -0.42 - 0.28 * y)
        return store(grid(7, 7, at, WHITE, True, side < 0), "tint", steel)
    shaft = lathe([(-0.44, 0.0155), (-0.1, 0.0165), (0.2, 0.0155), (0.43, 0.0165)], 8, lambda i, j: WOOD(0.02 + i / 8 * 0.1, j * 0.3), honey)
    collar = lathe([(-0.52, 0.006), (-0.48, 0.016), (-0.45, 0.0205), (-0.33, 0.0205), (-0.327, 0.0165)], 8, WHITE, steel)
    grip = [between((0.0, 0.0, 0.42), (0.055 * s, 0.0, 0.462), 0.0105, honey, 6) for s in (-1, 1)] + [between((-0.062, 0.0, 0.468), (0.062, 0.0, 0.468), 0.0145, tuple(x * 0.9 for x in honey), 7)]
    grip += [lid(0.0145, (0.062 * s, 0.0, 0.468), (0.0, math.pi / 2 * s, 0.0), honey, 7) for s in (-1, 1)]
    solid.append(when(0, blade(1), blade(-1), shaft, collar, *grip))
    G.part("Stick")
    def wood(i, j):
        a, z = i / 7 * 2 * math.pi, j / 8
        r = 0.0125 * (1 - 0.45 * (1 - z) ** 3) * (1 + 0.12 * sin(j * 2.3 + i % 7))
        bend = 0.010 * sin(z * 5.1) * sin(z * math.pi)
        return vec(cos(a) * r + bend, sin(a) * r + 0.006 * sin(z * 9) * sin(z * math.pi), z - 0.5)
    bark = (0.80, 0.68, 0.55)
    twig = between((0.004, 0.0, 0.22), (0.052, 0.018, 0.31), 0.006, bark, 5)
    solid.append(when(1, store(grid(8, 9, wood, lambda i, j: WOOD(0.05 + i / 7 * 0.08, j / 8)), "tint", bark), twig, lid(0.0125, (0, 0, 0.5), None, honey, 7), lid(0.0115, (0.052, 0.018, 0.31), None, honey, 5)))
    G.part("Pail")
    colour = P["Colour"]
    body = lathe([(0.0, 0.0), (0.0, 0.082), (0.008, 0.086), (0.05, 0.0925), (0.058, 0.0965), (0.07, 0.0965), (0.078, 0.0965), (0.15, 0.1075), (0.195, 0.1145), (0.2, 0.123), (0.218, 0.1255), (0.222, 0.122), (0.22, 0.1165), (0.17, 0.1075)], 20, WHITE)
    body = store(body, "tint", colour * pick(less(absolute(named("k", "FLOAT") % 14 - 5), 1.2), 1.0, 1.35))
    fill = store(grid(21, 3, lambda i, j: vec(cos(i / 20 * 2 * math.pi) * 0.1115 * (1 - j / 2), sin(i / 20 * 2 * math.pi) * 0.1115 * (1 - j / 2), 0.187 + 0.012 * j * (2 - j) + 0.004 * j), WHITE), "tint", P["Filling"])
    def arc(i, j):
        a, b = j / 10 * math.pi, i / 5 * 2 * math.pi
        r = 0.0045 + 0.0055 * pick(less(absolute(j - 5), 1.5), 0.0, 1.0)
        return vec(cos(a) * (0.122 + cos(b) * r), sin(b) * r, 0.207 + sin(a) * (0.125 + cos(b) * r))
    handle = grid(6, 11, arc, WHITE, True, True)
    handle = store(handle, "tint", S(G.node("GeometryNodeSwitch", less(absolute(named("k", "FLOAT") % 11 - 5), 1.5), (0.8, 0.8, 0.78), colour, input_type="VECTOR").outputs[0]))
    pins = [one(lathe([(0.0, 0.011), (0.006, 0.011), (0.009, 0.0005)], 8, WHITE), (0.1195 * s, 0.0, 0.207), (0.0, math.pi / 2 * s, 0.0), None, (0.8, 0.8, 0.78)) for s in (-1, 1)]
    solid.append(when(2, body, fill, handle, *pins))
    G.part("Trowel")
    plate = store(one(block(vec(0.26, 0.12, 0.008)), (0, 0, 0), (0.0, 0.0, math.pi / 2), None, steel), "UVMap", WHITE(), "CORNER", "FLOAT2")
    hold = one(lathe([(-0.08, 0.0005), (-0.079, 0.012), (-0.06, 0.0155), (0.0, 0.0135), (0.06, 0.0155), (0.079, 0.012), (0.08, 0.0005)], 8, lambda i, j: WOOD(0.02 + i / 8 * 0.1, j * 0.03)), (0, 0, 0.07), (math.pi / 2, 0.0, 0.0), None, honey)
    stem = [between((0, 0.03 * s, 0.003), (0, 0.055 * s, 0.07), 0.0065, steel, 5, WHITE) for s in (-1, 1)]
    solid.append(when(3, plate, hold, *stem))
    G.part("Water wand")
    # Driftwood that ends in a claw round a ball of sea glass.
    def staff(i, j):
        a, z = i / 8 * 2 * math.pi, j / 9
        r = 0.0135 + 0.004 * (1 - z) ** 2 + 0.001 * sin(j * 2.1 + i % 8)
        turn = 0.006 * sin(z * math.pi)
        return vec(cos(a) * r + turn * sin(z * 12), sin(a) * r + turn * cos(z * 12), z * 0.84 - 0.39)
    drift = (0.92, 0.84, 0.74)
    claws = []
    for k in range(3):
        a = k * 2 * math.pi / 3
        at = [((0.014 + x) * math.cos(a), (0.014 + x) * math.sin(a), z) for x, z in ((0.0, -0.375), (0.030, -0.425), (0.034, -0.475), (0.018, -0.515))]
        claws += [between(p, q, thick, drift, 5) for p, q, thick in zip(at, at[1:], (0.0075, 0.0065, 0.005))]
    ball = lathe([(-0.515, 0.0005)] + [(-0.47 - 0.045 * math.cos(t * math.pi / 8), 0.045 * math.sin(t * math.pi / 8)) for t in range(1, 8)] + [(-0.425, 0.0005)], 14, WHITE, (0.10, 0.62, 0.66))
    bands = [one(coil(0.0155, 0.05, 2, 8), (0, 0, z)) for z in (-0.36, 0.1)]
    solid.append(when(4, store(grid(9, 10, staff, lambda i, j: WOOD(0.05 + i / 8 * 0.1, j / 9)), "tint", drift), lid(0.0135, (0, 0, 0.45), None, honey, 8), ball, *claws, *bands))
    G.part("Rake")
    paint = (0.02, 0.42, 0.45)
    handle5 = lathe([(-0.5, 0.0125), (-0.2, 0.0145), (0.2, 0.0135), (0.49, 0.0155), (0.5, 0.012)], 8, lambda i, j: WOOD(0.02 + i / 8 * 0.1, j * 0.25), honey)
    tines = [between((0.1 * k, 0.0, -0.49), (0.1 * k, -0.035, -0.6), 0.0075, steel, 6, WHITE) for k in range(-2, 3)]
    bar = store(one(block(vec(0.46, 0.026, 0.03)), (0, 0, -0.495), None, None, paint), "UVMap", WHITE(), "CORNER", "FLOAT2")
    neck = lathe([(-0.515, 0.005), (-0.5, 0.02), (-0.42, 0.019), (-0.415, 0.0135)], 8, WHITE, paint)
    solid.append(when(5, handle5, bar, neck, *tines, lid(0.012, (0, 0, 0.5), None, honey, 8)))
    G.part("Castle mould")
    # Stands on its battlements, the open side up. Turned over and pressed on the sand, it makes a tower.
    q = math.sqrt(2)
    yellow = (0.92, 0.50, 0.03)
    shell = one(lathe([(0.0, 0.0005), (0.0, 0.205 * q), (0.27, 0.245 * q), (0.272, 0.268 * q), (0.3, 0.268 * q), (0.3, 0.238 * q), (0.03, 0.19 * q), (0.03, 0.0005)], 4, WHITE, None, False), (0, 0, 0), (0.0, 0.0, math.pi / 4), None, yellow)
    teeth = [store(one(block(vec(0.09, 0.09, 0.088)), (0.16 * i, 0.16 * j, -0.043), None, None, yellow), "UVMap", WHITE(), "CORNER", "FLOAT2") for i in (-1, 0, 1) for j in (-1, 0, 1) if i or j]
    ears = [bow(0.222, 0.325, 0.07, 0.19, 0.0135, (0.9, 0.9, 0.86), side) for side in (-1, 1)]
    solid.append(when(6, shell, *teeth, *ears))
    def flat(thing): return store(thing, "UVMap", WHITE(), "CORNER", "FLOAT2")
    def handles(x, reach, z, deep=0.065):
        """One at each end, to hold it with both hands."""
        return [bow(x, reach, deep, z, 0.0135, (0.9, 0.9, 0.86), side) for side in (-1, 1)]
    def pan(x, wide, deep, tall, tint):
        """A box without a lid, with a lip round its opening."""
        t = 0.014
        out = [flat(one(block(vec(wide, deep, t)), (x, 0, t / 2), None, None, tint))]
        for s in (-1, 1):
            out += [flat(one(block(vec(wide, t, tall)), (x, (deep - t) / 2 * s, tall / 2), None, None, tint)), flat(one(block(vec(t, deep - 2 * t, tall)), (x + (wide - t) / 2 * s, 0, tall / 2), None, None, tint)),
                    flat(one(block(vec(wide + 0.04, 0.022, 0.028)), (x, (deep + 0.018) / 2 * s, tall - 0.014), None, None, tint)), flat(one(block(vec(0.022, deep, 0.028)), (x + (wide + 0.018) / 2 * s, 0, tall - 0.014), None, None, tint))]
        return out
    G.part("Mould for a round tower")
    red, sea_, green_ = (0.80, 0.12, 0.08), (0.02, 0.36, 0.62), (0.16, 0.52, 0.10)
    cone = lathe([(-0.24, 0.0005), (-0.225, 0.014), (-0.02, 0.2), (0.0, 0.222), (0.36, 0.25), (0.362, 0.274), (0.4, 0.274), (0.4, 0.24), (0.01, 0.205), (-0.2, 0.0005)], 18, WHITE, red)
    solid.append(when(8, cone, *handles(0.215, 0.34, 0.22)))
    G.part("Mould for a wall")
    tooth = lambda x, y, tint: flat(one(block(vec(0.11, 0.075, 0.088)), (x, y, -0.043), None, None, tint))
    solid.append(when(9, *pan(0, 0.9, 0.3, 0.28, sea_), *[tooth(0.25 * k, 0.11 * s, sea_) for k in (-1, 0, 1) for s in (-1, 1)], *handles(0.44, 0.55, 0.17)))
    G.part("Mould for a gate")
    solid.append(when(10, *pan(-0.315, 0.27, 0.3, 0.42, green_), *pan(0.315, 0.27, 0.3, 0.42, green_), *[tooth(x * s, 0.11 * t, green_) for x in (0.25, 0.385) for s in (-1, 1) for t in (-1, 1)],
        *[flat(one(block(vec(0.4, 0.02, 0.05)), (0, 0.1 * s, 0.37), None, None, green_)) for s in (-1, 1)], *handles(0.44, 0.55, 0.25)))
    G.part("Pouch of the sling")
    leather = (0.95, 0.52, 0.30)
    def cradle(side):
        def at(i, j):
            x, z = i / 10 * 2 - 1, j / 4 * 2 - 1
            return vec(x * 0.27, -0.12 * (1 - x * x) + side * 0.004, z * (0.05 + 0.07 * (1 - x * x)))
        return store(grid(11, 5, at, lambda i, j: vec(0.7815 + j / 4 * 0.077, i / 10 * 0.62, 0), True, side < 0), "tint", leather)
    bar_ = [between((-0.2, -0.16, 0), (0.2, -0.16, 0), 0.0175, honey, 9), lid(0.0175, (0.2, -0.16, 0), (0.0, math.pi / 2, 0.0), honey, 9), lid(0.0175, (-0.2, -0.16, 0), (0.0, -math.pi / 2, 0.0), honey, 9)]
    ties = [one(lash(0.0165, 0.05, 3, 10), (0.15 * s - 0.025, -0.16, 0), (0.0, math.pi / 2, 0.0), None, (1, 0.95, 0.85)) for s in (-1, 1)] + [between((0.15 * s, -0.16, 0), (0.15 * s, -0.085, 0), 0.008, (1, 0.95, 0.85), 6, ROPE) for s in (-1, 1)]
    eyes = [one(torus(0.034, 0.010, 14, 7, ROPE), (0.285 * s, 0, 0), (math.pi / 2, 0.0, 0.0), None, (1, 0.95, 0.85)) for s in (-1, 1)] + [one(lash(0.017, 0.05, 3, 10), (0.222 * s - 0.025, 0, 0), (0.0, math.pi / 2, 0.0), (1, 1.6, 1), (1, 0.95, 0.85)) for s in (-1, 1)]
    solid.append(when(11, cradle(1), cradle(-1), *bar_, *ties, *eyes))
    G.part("Staff of Moses")
    old = (0.70, 0.50, 0.34)
    def rod(i, j):
        a, z = i / 9 * 2 * math.pi, j / 14
        r = (0.0155 + 0.006 * z) * (1 + 0.16 * sin(j * 2.4 + i % 9 * 1.3)) * 1.0
        bend = 0.012 * sin(z * math.pi)
        return vec(cos(a) * r + bend * sin(z * 9), sin(a) * r + bend * cos(z * 11), z * 1.62 - 0.9)
    crook = [(0.0, 0, 0.71), (-0.045, 0, 0.78), (-0.05, 0, 0.86), (0.0, 0, 0.915), (0.065, 0, 0.90), (0.085, 0, 0.84), (0.055, 0, 0.795), (0.015, 0, 0.805)]
    hook = [between(p, q, r_, old, 8) for p, q, r_ in zip(crook, crook[1:], (0.022, 0.021, 0.0205, 0.019, 0.0165, 0.013, 0.0095))]
    hook += [one(lathe([(-r_, 0.0005), (-r_ * 0.7, r_ * 0.7), (0, r_), (r_ * 0.7, r_ * 0.7), (r_, 0.0005)], 8, lambda i, j: WOOD(0.05 + i / 8 * 0.1, 0.2)), p, None, None, old) for p, r_ in zip(crook[1:-1], (0.0215, 0.021, 0.02, 0.018, 0.015, 0.0115))]
    stone = one(lathe([(-0.032, 0.0005), (-0.012, 0.024), (0.012, 0.024), (0.032, 0.0005)], 6, WHITE, None, False), (0.012, 0, 0.855), None, None, (1.9, 1.25, 0.22))
    def wrap(low, tall=0.075):
        """Round the rod as it stands there: it bends and leans."""
        def middle(z):
            j = (z + 0.9) / 1.62 * 14
            def ring(j):
                t = j / 14
                bend = 0.012 * math.sin(t * math.pi)
                return bend * math.sin(t * 9), bend * math.cos(t * 11)
            a, b, part = ring(math.floor(j)), ring(math.floor(j) + 1), j % 1
            return tuple(p + (q - p) * part for p, q in zip(a, b))
        a, b, t = middle(low), middle(low + tall), (low + tall / 2 + 0.9) / 1.62
        return one(lash((0.0155 + 0.006 * t) * 1.1, tall, 5, 14), (*a, low), axes(x=(1, 0, 0), z=unit(vec(b[0] - a[0], b[1] - a[1], tall))))
    wraps = [wrap(z) for z in (-0.12, 0.60)]
    solid.append(when(13, store(grid(10, 15, rod, lambda i, j: WOOD(0.05 + i / 9 * 0.12, j / 7)), "tint", old), lid(0.016, (0, 0, -0.9), (math.pi, 0.0, 0.0), honey, 8), *hook, stone, *wraps))
    return finish(solid)

# ------------------------------------------------------------------ toys, games, what grows and lies about

def when_of(kind):
    return lambda k, *parts: only(join(*parts), S(G.node("FunctionNodeCompare", kind, k, operation="EQUAL", data_type="INT").outputs[0]))
def torus(big, small, around, sides, uv=WHITE, tint=None, first=0.0, share=1.0):
    """A ring lying flat, or a piece of one."""
    def at(i, j):
        a, b = (first + i / around * share) * 2 * math.pi, j / sides * 2 * math.pi
        r = big + small * cos(b)
        return vec(cos(a) * r, sin(a) * r, sin(b) * small)
    g = grid(around + 1, sides + 1, at, uv)
    return store(g, "tint", tint) if tint is not None else g

def build_toy():
    """Kind 0: beach ball, 1: swim ring, 2: surfboard (nose to +Y), 3: coconut, 4: can, 5: ring of rope to throw, 6: short board with a swallow tail, 7: long board, 8: shell bowl for seven pearls."""
    P = start("Beach Toy", [("Kind", "Int", 0, 0, 8), ("Colour", "Vector", (0.8, 0.12, 0.08)), ("Second", "Vector", (0.95, 0.93, 0.88))])
    when, solid = when_of(P["Kind"]), []
    one_, two = P["Colour"], P["Second"]
    G.part("Ball")
    gores = []
    for k, tint in enumerate((one_, two, (0.95, 0.62, 0.06), two, (0.03, 0.3, 0.62), two)):
        def at(i, j, k=k):
            a, b = (k + i / 4) / 6 * 2 * math.pi, (j / 10 - 0.5) * math.pi
            return vec(cos(a) * cos(b) * 0.2, sin(a) * cos(b) * 0.2, sin(b) * 0.2)
        gores.append(store(grid(5, 11, at, WHITE), "tint", tint))
    solid.append(when(0, *gores, one(lathe([(-0.0008, 0.034), (0.001, 0.0005)], 10, WHITE), (0, 0, 0.2), None, None, two)))
    G.part("Swim ring")
    pieces = [torus(0.37, 0.125, 5, 10, WHITE, one_ if k % 2 else two, k / 8, 1 / 8) for k in range(8)]
    ties = []
    for k in range(4):  # a cord to hold on to, tied at four places
        a = (k + 0.5) / 4 * 2 * math.pi
        ties.append(torus(0.513, 0.008, 7, 4, ROPE, (1, 0.95, 0.85), (k + 0.53) / 4, 0.94 / 4))
        ties.append(one(block(vec(0.05, 0.07, 0.035)), (0.497 * math.cos(a), 0.497 * math.sin(a), 0), (0.0, 0.0, a), None, two))
    solid.append(when(1, *pieces, *ties))
    G.part("Surfboard")
    def hull(i, j):
        a, u = i / 14 * 2 * math.pi, j / 16
        full_ = maxi(sin(u ** 0.86 * math.pi), 0.0)
        tail = pick(less(u, 0.06), 1.0, 0.75)
        wide, thick = 0.285 * full_ ** 0.62 * tail, 0.042 * full_ ** 0.45
        return vec(cos(a) * wide, (u - 0.5) * 2.15, sin(a) * thick + 0.16 * maxi(u - 0.55, 0.0) ** 2 * 2.2)
    board = grid(15, 17, hull, WHITE, True, True)
    ki, kj = named("ki", "FLOAT"), named("k", "FLOAT") % 17
    stripe = less(absolute(position().xyz[0]), 0.05)
    nose = more(kj, 11.5)
    colour = S(G.node("GeometryNodeSwitch", nose, two, one_, input_type="VECTOR").outputs[0])
    solid.append(when(2, store(board, "tint", colour),
        one(block(vec(0.03, 1.15, 0.012)), (0, -0.12, 0.0385), None, None, one_),
        *[one(block(vec(0.012, 0.13, 0.12)), (x, y, -0.07), (0.25, 0.0, 0.0), None, one_) for x, y in ((0, -0.93), (-0.14, -0.78), (0.14, -0.78))]))
    G.part("Coconut")
    nut = lathe([(0.078 * -math.cos(t * math.pi / 9) * (1.12 if t > 4 else 1.0), 0.078 * math.sin(t * math.pi / 9) + 0.0004) for t in range(10)], 14, lambda i, j: WOOD(0.02 + i / 14 * 0.4, j * 0.05), (0.42, 0.30, 0.20))
    eyes = [one(lathe([(-0.002, 0.011), (0.002, 0.001)], 7, WHITE), (0.031 * math.cos(a), 0.031 * math.sin(a), 0.0795), (0.0, 0.42, a), None, (0.05, 0.03, 0.02)) for a in (0.0, 2.09, 4.19)]
    solid.append(when(3, nut, *eyes))
    G.part("Can")
    steel = (0.5, 0.52, 0.54)
    solid.append(when(4, lathe([(0.0, 0.0005), (0.002, 0.046), (0.008, 0.05), (0.018, 0.048)], 16, WHITE, steel), lathe([(0.018, 0.048), (0.05, 0.048)], 16, WHITE, one_), lathe([(0.05, 0.0485), (0.088, 0.0485)], 16, WHITE, two),
        lathe([(0.088, 0.048), (0.122, 0.048)], 16, WHITE, one_), lathe([(0.122, 0.048), (0.132, 0.05), (0.138, 0.047), (0.134, 0.043), (0.134, 0.0005)], 16, WHITE, steel)))
    G.part("Ring to throw")
    binds = [torus(0.13, 0.0165, 2, 7, WHITE, one_, k / 4, 0.06) for k in range(4)]
    solid.append(when(5, torus(0.13, 0.014, 26, 7, lambda i, j: vec(0.783 + j / 7 * 0.018, i * 0.02, 0), (1, 0.95, 0.85)), *binds))
    # Boards of other shapes. The deck is as high as that of the first, where one stands and sits.
    clip = lambda x: maxi(x, 0.0)
    def shaped(long, wide, rows, nose, tail, waist, end, notch, rocker, tint):
        def at(i, j):
            a, u = i / 14 * 2 * math.pi, j / (rows - 1)
            fore, aft = clip(u - 0.5) * 2, clip(u * -1 + 0.5) * 2
            out = clip(fore ** nose[0] * -1 + 1) ** nose[1] * (aft ** tail * -waist + 1) * clip(aft ** 9 * -end + 1) ** 0.5 * wide
            thick = clip((fore + aft) ** 5 * -1 + 1) ** 0.5 * 0.042
            split = (absolute(cos(a)) * -1 + 1) * clip(u * -5 + 1) * notch
            return vec(cos(a) * out, (u - 0.5) * long + split, sin(a) * thick + clip(u - 0.55) ** 2 * rocker)
        return store(grid(15, rows, at, WHITE, True, True), "tint", tint)
    fin = lambda x, y, lean, size, tint: one(block(vec(0.012, size[0], size[1])), (x, y, -0.03 - size[1] / 2), (0.25, lean, 0.0), None, tint)
    side, along_ = absolute(position().xyz[0]), position().xyz[1]
    G.part("Short board")
    band = lambda lo, hi: both(more(along_ + side * 0.9, lo), less(along_ + side * 0.9, hi))
    chevron = pick(band(0.42, 0.56), pick(band(0.20, 0.30), one_, two, "VECTOR"), two, "VECTOR")
    solid.append(when(6, shaped(1.86, 0.31, 23, (2.2, 0.75), 2.0, 0.42, 0.0, 0.24, 0.55, chevron),
        *[fin(x, -0.68, 0.12 * s, (0.2, 0.11), two) for s, x in ((-1, -0.13), (1, 0.13))]))
    G.part("Long board")
    y_ = along_
    ends = pick(more(y_, 0.86), pick(less(y_, -0.98), one_, two, "VECTOR"), two, "VECTOR")
    solid.append(when(7, shaped(2.75, 0.30, 27, (4.2, 0.5), 2.6, 0.42, 0.9, 0.0, 0.42, ends),
        *[one(block(vec(0.016, 1.62, 0.008)), (x, -0.08, 0.0395 if x == 0 else 0.037), None, None, (0.16, 0.05, 0.02) if x == 0 else two) for x in (-0.13, 0, 0.13)],
        fin(0, -1.05, 0.0, (0.22, 0.2), (0.16, 0.05, 0.02))))
    # A scalloped shell on a wooden foot, tilted to whoever stands before it. Where the pearls lie is told again in WorldParty.cs.
    G.part("Pearl bowl")
    def shell(down):
        def at(i, j):
            a, v = i / 60 * 2 * math.pi, j / 6
            lobe = absolute(sin(a * 6.0))
            r = 0.27 * v * ((lobe - 0.6) * (0.14 * v * v) + 1)
            return vec(cos(a) * r, sin(a) * r, 0.11 * v ** 2.2 - (lobe - 0.6) * (0.022 * v * v) - down * (1 - v ** 4))
        return at
    rows = named("k", "FLOAT") % 7
    outer = store(grid(61, 7, shell(0.022), WHITE, True, False), "tint", vec(0.80, 0.42, 0.34) * (0.62 + 0.09 * (rows % 2)))
    inner = store(grid(61, 7, shell(0.0), WHITE, True, True), "tint", vec(0.98, 0.93, 0.86) * (rows / 6) + vec(0.98, 0.72, 0.66) * (rows / -6 + 1))
    spots = [(0.0, 0.0)] + [(0.118 * math.cos(k * math.pi / 3 + math.pi / 6), 0.118 * math.sin(k * math.pi / 3 + math.pi / 6)) for k in range(6)]
    rings = [one(torus(0.044, 0.007, 16, 6, WHITE), (x, y, 0.11 * (math.hypot(x, y) / 0.27) ** 2.2 + 0.008), (0.32 * y / 0.118, -0.32 * x / 0.118, 0.0), None, (0.95, 0.60, 0.12)) for x, y in spots]
    foot = [lathe([(0.0, 0.115), (0.018, 0.12), (0.03, 0.105), (0.05, 0.062), (0.085, 0.045), (0.104, 0.05), (0.108, 0.0005)], 16, lambda i, j: WOOD(0.05 + i / 16 * 0.3, j * 0.05)),
            one(torus(0.062, 0.009, 20, 6, ROPE, (1, 0.95, 0.85)), (0, 0, 0.066))]
    tilted = G.node("GeometryNodeTransform", join(outer, inner, *rings))  # not one(): that would take the tints away
    tilted.inputs["Translation"].default_value, tilted.inputs["Rotation"].default_value = (0, 0, 0.135), (math.radians(24), 0.0, 0.0)
    solid.append(when(8, *foot, S(tilted.outputs[0])))
    return finish(solid)

def build_game():
    """Kind 0: net between two posts (along X), 1: table for the cans with a board to write on, 2: small table for things to throw, 3: five pegs for rings."""
    P = start("Beach Game", [("Kind", "Int", 0, 0, 3), ("Span", "Float", 4.6, 2, 9), ("High", "Float", 2.0, 1, 3), ("Sink", "Float", 0.5, 0, 2)])
    when, seed, full, solid = when_of(P["Kind"]), P["Seed"], P["full"], []
    half, high, sink = P["Span"] * 0.5, P["High"], P["Sink"]
    pole_uv = lambda i, j: WOOD(i / 8 * 0.3, j * 1.4)
    cut = lambda r, at: one(lathe([(0.0, r), (0.002, 0.0005)], 8, lambda i, j: WOOD(0.1, 0.1)), at, None, None, (1, 0.9, 0.76))
    G.part("Net")
    net = []
    low = high - 0.85
    for s in (-1, 1):
        x = (half + 0.12) * s
        net += [between(vec(x, 0, sink * -1), vec(x, 0, high + 0.16), 0.055, (0.88, 0.83, 0.77), 8, pole_uv, (0.1 + 0.05 * s, 0.3, 0)), cut(0.055, vec(x, 0, high + 0.16))]
        for z in (high - 0.03, low + 0.02): net.append(only(one(coil(0.057, 0.07, 3, 8), vec(x, 0, z - 0.035)), full))
        for y in (-1, 1):
            net.append(between(vec(x, 0, high + 0.02), vec(x + 0.75 * s, 0.7 * y, 0.02), 0.009, (1, 0.95, 0.85), 4, ROPE))
            net.append(between(vec(x + 0.75 * s, 0.7 * y, -0.2), vec(x + 0.79 * s, 0.74 * y, 0.1), 0.02, (0.8, 0.74, 0.68), 5))
    for z in (high - 0.03, low + 0.02): net.append(one(block(vec(1.0, 0.012, 0.055)), vec(0, 0, z), None, vec(half * 2 + 0.2, 1, 1), (2.0, 2.2, 2.4)))
    line = lambda a, b, n, at: instances(points(n, at), pole(0.0045, 1.0, 3, WHITE), a, b, (0.8, 0.78, 0.7))
    net.append(line(None, vec(1, 1, 0.8), 30, vec(((index() + 0.5) / 30 * 2 - 1) * half, 0, low + 0.02)))
    net.append(line(euler(0.0, math.pi / 2, 0.0), vec(1, 1, half * 2 + 0.2), 5, vec(half * -1 - 0.1, 0, low + 0.02 + (index() + 1) * 0.8 / 6)))
    solid.append(when(0, *net))
    def table(wide, deep, tall, slats):
        out = [instances(points(slats, vec(0, ((index() + 0.5) / slats - 0.5) * deep, tall - 0.02)), block(vec(1.0, 1.0, 0.04), (wide, deep / slats, 1)), None, vec(wide + dice(-0.03, 0.03, seed + 3), deep / slats - 0.01, 1), shade(seed + 4, 0.85, 1.08), wood_shift(0.4, seed + 5))]
        for sx in (-1, 1):
            for sy in (-1, 1): out.append(between(vec((wide * 0.5 - 0.06) * sx, (deep * 0.5 - 0.02) * sy, sink * -1), vec((wide * 0.5 - 0.1) * sx, (deep * 0.5 - 0.06) * sy, tall - 0.03), 0.035, (0.86, 0.81, 0.76), 7, pole_uv, (0.1, 0.2 + 0.1 * sx, 0)))
            out.append(between(vec((wide * 0.5 - 0.09) * sx, deep * -0.5, tall - 0.07), vec((wide * 0.5 - 0.09) * sx, deep * 0.5, tall - 0.07), 0.026, (0.8, 0.76, 0.72), 6))
        return out
    G.part("Table for the cans")
    stall = table(1.5, 0.42, 0.8, 4)
    stall += [one(block(vec(1.36, 0.03, 0.13)), (0, -0.235, 0.64 - 0.145 * k), (0.0, 0.01 * (k - 0.5), 0.0), None, (0.35, 0.95, 0.95) if k == 0 else (0.4, 1.05, 1.05), (0.02 + 0.2 * k, 0.3 * k, 0)) for k in range(2)]
    solid.append(when(1, *stall))
    G.part("Small table")
    small = table(0.8, 0.34, 0.7, 3)
    small += [one(block(vec(0.8, 0.02, 0.06)), (0, 0.17 * s, 0.72), None, None, (0.95, 0.9, 0.84)) for s in (-1, 1)]
    small += [one(block(vec(0.36, 0.02, 0.06)), (0.4 * s, 0, 0.72), (0.0, 0.0, math.pi / 2), None, (0.9, 0.86, 0.8)) for s in (-1, 1)]
    solid.append(when(2, *small))
    G.part("Pegs")
    pegs = []
    for k, (x, y, tint) in enumerate(((0, 0, (0.95, 0.62, 0.06)), (-0.55, 0.35, (0.8, 0.12, 0.08)), (0.55, 0.35, (0.03, 0.42, 0.45)), (-0.3, -0.5, (0.03, 0.3, 0.62)), (0.3, -0.5, (0.95, 0.93, 0.88)))):
        pegs += [between((x, y, -0.45), (x, y, 0.40), 0.026, (0.95, 0.88, 0.8), 8, pole_uv, (0.06 * k, 0.17 * k, 0)), one(lathe([(0.0, 0.0268), (0.12, 0.0268), (0.135, 0.018), (0.14, 0.0005)], 8, WHITE), (x, y, 0.28), None, None, tint)]
    solid.append(when(3, *pegs))
    return finish(solid)

# ------------------------------------------------------------------ water guns

def build_gun():
    """Kind 0: pistol, 1: soaker with a pump, 2: the back of the tool board, with pegs for three of each. Muzzle to +Y, the grip where the hand closes at (0, -0.075, -0.02)."""
    P = start("Beach Gun", [("Kind", "Int", 0, 0, 2), ("Colour", "Vector", (0.95, 0.2, 0.015)), ("Second", "Vector", (0.02, 0.42, 0.5)), ("Water", "Vector", (0.10, 0.62, 0.85))])
    when, solid = when_of(P["Kind"]), []
    one_, two, water = P["Colour"], P["Second"], P["Water"]
    white, dark = (0.92, 0.92, 0.88), (0.035, 0.04, 0.05)
    ahead = (-math.pi / 2, 0.0, 0.0)  # what was made upwards, forwards
    flat = lambda thing: store(thing, "UVMap", WHITE(), "CORNER", "FLOAT2")
    def loft(rows, sides=14, soft=0.62):
        """A body from slices across it: (how far along, height of its middle, half its width, half its height). soft 1: round, less: boxy."""
        def at(j, q):
            v = rows[0][q]
            for n in range(1, len(rows)): v = pick(more(j, n - 0.5), v, rows[n][q])
            return v
        def skin(i, j):
            a = i / sides * 2 * math.pi
            c, s = cos(a), sin(a)
            round_ = lambda q: S(G.node("ShaderNodeMath", q, operation="SIGN").outputs[0]) * absolute(q) ** soft
            return vec(round_(c) * at(j, 2), round_(s) * at(j, 3) - at(j, 1), at(j, 0))
        return grid(sides + 1, len(rows), skin, WHITE)
    def along(rows, tint, sides=14, soft=0.62, at=(0, 0, 0)): return one(loft(rows, sides, soft), at, ahead, None, tint)
    def tube(rows, z, tint, sides=14, y=0.0, x=0.0): return one(lathe(rows, sides, WHITE), (x, y, z), ahead, None, tint)
    def band(y, r, z, tint, wide=0.012, sides=14, thick=0.006):
        return tube([(y - wide, r), (y - wide * 0.6, r + thick), (y + wide * 0.6, r + thick), (y + wide, r)], z, tint, sides)
    def handle(tint, pads):
        lean = (-0.26, 0.0, 0.0)
        up = lambda rows, tone: one(loft(rows, 12, 0.7), (0, -0.075, -0.02), lean, None, tone)
        out = [up([(-0.072, 0, 0.0005, 0.0005), (-0.071, 0, 0.017, 0.029), (-0.062, 0, 0.0195, 0.0325), (-0.052, 0, 0.0185, 0.030), (-0.03, 0, 0.0165, 0.0245), (0.02, 0, 0.0165, 0.0245), (0.075, 0, 0.019, 0.030)], tint)]
        for z in (-0.036, -0.012, 0.012): out.append(up([(z - 0.009, 0, 0.016, 0.0235), (z - 0.006, 0, 0.0185, 0.0268), (z + 0.006, 0, 0.0185, 0.0268), (z + 0.009, 0, 0.016, 0.0235)], pads))
        out.append(one(torus(0.030, 0.0048, 14, 6, WHITE), (0, -0.021, 0.004), (0.0, math.pi / 2, 0.0), None, tint))  # guard
        for y, z, turn in ((-0.026, 0.014, 0.25), (-0.0235, -0.002, -0.25)): out.append(flat(one(block(vec(0.011, 0.010, 0.02)), (0, y, z), (turn, 0.0, 0.0), None, white)))
        return out
    def muzzle(y, r, z, tint):
        return [tube([(y, r), (y + 0.004, r * 1.65), (y + 0.028, r * 1.65), (y + 0.034, r * 1.4), (y + 0.052, r * 0.95), (y + 0.052, r * 0.5), (y + 0.036, 0.0005)], z, tint)]
    G.part("Pistol")
    solid.append(when(0,
        along([(-0.160, 0.062, 0.0005, 0.0005), (-0.158, 0.062, 0.022, 0.024), (-0.146, 0.062, 0.031, 0.035), (-0.09, 0.061, 0.034, 0.038), (0.02, 0.060, 0.034, 0.037), (0.07, 0.060, 0.030, 0.032), (0.094, 0.060, 0.024, 0.025), (0.096, 0.060, 0.0005, 0.0005)], one_),
        along([(-0.128, 0.052, 0.0005, 0.0005), (-0.126, 0.052, 0.034, 0.011), (-0.11, 0.052, 0.0375, 0.015), (0.01, 0.056, 0.0375, 0.012), (0.066, 0.062, 0.033, 0.005), (0.068, 0.062, 0.0005, 0.0005)], two, 12),
        tube([(-0.118, 0.0005), (-0.116, 0.014), (-0.100, 0.030), (-0.082, 0.0365), (-0.02, 0.0365), (0.0, 0.031), (0.018, 0.016), (0.022, 0.0005)], 0.128, water, 16),
        band(-0.052, 0.036, 0.128, two, 0.010, 16, 0.0035),
        along([(-0.085, 0.098, 0.0005, 0.0005), (-0.084, 0.098, 0.017, 0.018), (-0.015, 0.098, 0.017, 0.018), (-0.014, 0.098, 0.0005, 0.0005)], one_, 10),
        tube([(-0.140, 0.0005), (-0.140, 0.015), (-0.137, 0.018), (-0.118, 0.018), (-0.116, 0.014)], 0.128, white, 10),
        tube([(0.09, 0.0165), (0.205, 0.0150)], 0.06, white),
        *[band(y, 0.0155, 0.06, two, 0.008, 14, 0.0075) for y in (0.116, 0.142, 0.168)], *muzzle(0.195, 0.0155, 0.06, one_),
        flat(one(block(vec(0.007, 0.020, 0.016)), (0, 0.203, 0.088), None, None, two)), *handle(one_, dark)))
    G.part("Soaker")
    rib = [(0.205, 0.034, 0.0005, 0.0005), (0.207, 0.034, 0.024, 0.022)]
    for k in range(5): rib += [(0.213 + 0.024 * k, 0.034, 0.031, 0.029), (0.227 + 0.024 * k, 0.034, 0.031, 0.029), (0.230 + 0.024 * k, 0.034, 0.026, 0.024), (0.234 + 0.024 * k, 0.034, 0.026, 0.024)]
    rib += [(0.336, 0.034, 0.024, 0.022), (0.338, 0.034, 0.0005, 0.0005)]
    solid.append(when(1,
        along([(-0.225, 0.070, 0.0005, 0.0005), (-0.223, 0.070, 0.028, 0.030), (-0.205, 0.070, 0.038, 0.041), (-0.1, 0.070, 0.041, 0.043), (0.08, 0.070, 0.041, 0.043), (0.15, 0.072, 0.037, 0.038), (0.185, 0.075, 0.030, 0.029), (0.187, 0.075, 0.0005, 0.0005)], one_, 16),
        along([(-0.196, 0.054, 0.0005, 0.0005), (-0.194, 0.054, 0.040, 0.010), (-0.17, 0.054, 0.0445, 0.016), (0.02, 0.060, 0.0445, 0.013), (0.12, 0.072, 0.0415, 0.006), (0.14, 0.074, 0.037, 0.004), (0.142, 0.074, 0.0005, 0.0005)], two, 12),
        along([(-0.312, 0.052, 0.0005, 0.0005), (-0.311, 0.052, 0.020, 0.048), (-0.300, 0.053, 0.023, 0.052), (-0.288, 0.055, 0.020, 0.046), (-0.25, 0.063, 0.019, 0.030), (-0.20, 0.070, 0.024, 0.030)], one_, 12),
        along([(-0.320, 0.051, 0.0005, 0.0005), (-0.319, 0.051, 0.021, 0.050), (-0.309, 0.051, 0.0245, 0.054), (-0.304, 0.052, 0.021, 0.050)], dark, 12),
        tube([(-0.178, 0.0005), (-0.176, 0.026), (-0.158, 0.052), (-0.130, 0.066), (-0.095, 0.070), (0.015, 0.070), (0.045, 0.063), (0.072, 0.045), (0.088, 0.022), (0.091, 0.0005)], 0.172, water, 18),
        band(-0.085, 0.0695, 0.172, two, 0.012, 18, 0.0045), band(0.004, 0.0695, 0.172, two, 0.012, 18, 0.0045),
        along([(-0.10, 0.110, 0.0005, 0.0005), (-0.098, 0.110, 0.026, 0.020), (0.018, 0.110, 0.026, 0.020), (0.02, 0.110, 0.0005, 0.0005)], one_, 10),
        tube([(-0.214, 0.0005), (-0.214, 0.026), (-0.210, 0.030), (-0.181, 0.030), (-0.177, 0.024)], 0.172, white, 12),
        tube([(0.18, 0.0235), (0.425, 0.0215)], 0.078, white, 16), tube([(0.18, 0.0125), (0.372, 0.0125), (0.376, 0.009), (0.376, 0.0005)], 0.034, white, 10),
        along(rib, two, 12, 0.7),
        *[band(y, 0.0218, 0.078, one_, 0.010, 16, 0.008) for y in (0.350, 0.380, 0.410)],
        flat(one(block(vec(0.016, 0.022, 0.050)), (0, 0.356, 0.056), None, None, one_)), *muzzle(0.418, 0.0215, 0.078, two),
        flat(one(block(vec(0.008, 0.030, 0.024)), (0, 0.41, 0.115), None, None, two)),
        # the gauge on its side
        one(lathe([(0.0, 0.021), (0.006, 0.021), (0.008, 0.018)], 14, WHITE), (-0.0405, 0.085, 0.085), (0.0, -math.pi / 2, 0.0), None, dark),
        one(lathe([(0.007, 0.018), (0.0075, 0.0005)], 14, WHITE), (-0.0405, 0.085, 0.085), (0.0, -math.pi / 2, 0.0), None, white),
        flat(one(block(vec(0.002, 0.003, 0.016)), (-0.0488, 0.088, 0.089), (-0.7, 0.0, 0.0), None, (0.85, 0.03, 0.02))), *handle(one_, dark)))
    G.part("Rack")
    seed = P["Seed"]
    pole_uv = lambda i, j: WOOD(i / 8 * 0.3, j * 1.4)
    rack = []
    # It covers the back of the tool board, between that one's posts.
    rack.append(instances(points(5, vec(0, 0, 0.92 + index() * 0.175)), block(vec(1.0, 1.0, 0.163), (2.44, 0.03, 1)), None, vec(2.44 + dice(-0.03, 0.02, seed + 3), 0.03, 1), shade(seed + 4, 0.85, 1.08), wood_shift(0.6, seed + 5)))
    rack.append(one(block(vec(2.44, 0.035, 0.17)), (0, 0, 1.80), (0.0, 0.006, 0.0), None, (0.35, 0.95, 0.95), (0.02, 0.3, 0)))
    for k in (-1, 0, 1):
        for high, low, (a, b) in ((1.27, 0.027, (-0.16, 0.125)), (0.97, 0.022, (-0.122, 0.052))):
            for y in (a, b):
                x, z = 0.82 * k - 0.08 + y, high + low - 0.012
                rack += [between((x, 0.01, z), (x, -0.135, z), 0.012, (0.95, 0.88, 0.8), 8, pole_uv), one(lathe([(0.0, 0.012), (0.002, 0.019), (0.018, 0.019), (0.022, 0.014), (0.023, 0.0005)], 10, WHITE), (x, -0.125, z), (math.pi / 2, 0.0, 0.0), None, two)]
    solid.append(when(2, *rack))
    return finish(solid)

def build_nature():
    """Kind 0: dune grass, 1: broad-leaved plant, 2: shell, 3: starfish, 4: driftwood along X, 5: island far away, its radius 1, 6: sand of an island to walk on, 7: a mountain in the sea to climb, metres."""
    P = start("Beach Nature", [("Kind", "Int", 0, 0, 7), ("Colour", "Vector", (0.9, 0.55, 0.42))])
    when, seed, solid, sheets = when_of(P["Kind"]), P["Seed"], [], []
    def leaves(n, blade, spread, lean, size, low, high_, veins=None):
        g = points(n, vec(dice(-spread, spread, seed + 1), dice(-spread, spread, seed + 2), -0.04))
        whole = instances(g, blade, euler(dice(lean, 0.0, seed + 3), 0.0, (index() + dice(0.0, 0.9, seed + 4)) / n * 2 * math.pi), vec(1, 1, 1) * dice(size[0], size[1], seed + 5), shade(seed + 6, 0.75, 1.15))
        _, _, z = position().xyz
        up = mini(maxi(z / 0.6, 0.0), 1.0)
        return store(whole, "tint", named("tint") * (vec(*low) * (1 - up) + vec(*high_) * up) * (veins() if veins else 1.0))
    G.part("Grass")
    sheets.append(when(0, leaves(17, grid(2, 5, lambda i, j: vec((i - 0.5) * 0.024 * (1 - (j / 4) ** 2 * 0.97), 0.42 * (j / 4) ** 2, 0.78 * j / 4 * (1 - 0.28 * j / 4)), WHITE), 0.09, -0.45, (0.55, 1.1), (0.26, 0.23, 0.09), (0.36, 0.42, 0.12))))
    G.part("Plant")
    def broad(i, j):
        v = j / 4
        w = 0.047 * sin(mini(v * 0.88 + 0.12, 1.0) * math.pi) ** 0.62
        side = absolute(i - 2) * (1 - v * v * v) # one point at the tip
        return vec((i - 2) * w, 0.42 * v - 0.012 * side, 0.40 * v * (1.28 - 0.92 * v) + side * (0.017 - 0.010 * side) + 0.007 * side * sin(j * 2.6 + i * 1.7))
    def veins(): # a pale rib along the middle, side veins as bands from light to dark, a yellowish tip
        i = named("ki", "FLOAT"); j = named("k", "FLOAT") - i * 5
        rib, half_, tip = maxi(1 - absolute(i - 2), 0.0), maxi(1 - absolute(absolute(i - 2) - 1), 0.0), maxi(j - 3, 0.0)
        return vec(1, 1, 1) * (0.92 + 0.30 * half_ * sin(j * math.pi + 0.5 * math.pi)) + vec(1.5, 0.8, 1.0) * rib * (1 - 0.6 * tip) + vec(0.45, 0.10, 0.0) * tip
    sheets.append(when(1, leaves(13, grid(5, 5, broad, WHITE), 0.07, -0.25, (0.7, 1.3), (0.035, 0.105, 0.03), (0.15, 0.35, 0.075), veins)))
    G.part("Shell")
    def fan(i, j):
        a, v = (i / 12 - 0.5) * 2.2, j / 4
        r = v * 0.045 * (1 + 0.05 * (i % 2))
        return vec(sin(a) * r, cos(a) * r - 0.02, 0.018 * sin((0.12 + 0.88 * v) * math.pi) * cos(a) + 0.002 * (i % 2) * v)
    shell = grid(13, 5, fan, WHITE, True, True)
    solid.append(when(2, store(shell, "tint", P["Colour"] * (0.8 + 0.3 * (named("k", "FLOAT") % 5 / 4)))))
    G.part("Starfish")
    def star(i, j):
        a, v = i / 20 * 2 * math.pi, 1 - j / 3
        r = 0.085 * v * (0.36 + 0.64 * absolute(cos(a * 2.5)) ** 1.6)
        return vec(cos(a) * r, sin(a) * r, 0.02 * (1 - v * v) - 0.002)
    solid.append(when(3, store(grid(21, 4, star, WHITE), "tint", P["Colour"] * (0.8 + 0.1 * (named("k", "FLOAT") % 4)))))
    G.part("Driftwood")
    def log(i, j):
        a, u = i / 9 * 2 * math.pi, j / 11
        r = 0.15 * (1 - 0.5 * u) * (1 + 0.10 * sin(i % 9 * 2.1 + j * 0.8)) * pick(both(more(j, 0.5), less(j, 10.5)), 0.82, 1.0)
        return vec((u - 0.5) * 2.4, cos(a) * r + 0.16 * sin(u * 4.2), sin(a) * r + 0.09 + 0.10 * u * u)
    grey = (1.0, 0.98, 0.96)
    bark = lambda i, j: WOOD(0.03 + i / 9 * 0.45, j * 0.21)
    log_ = store(grid(10, 12, log, bark), "tint", grey)
    end = lambda at, r, way_: one(lathe([(0.0, r), (0.012, r * 0.6), (0.004, 0.0005)], 9, lambda i, j: WOOD(0.1 + j * 0.05, 0.1)), at, (0.0, math.pi / 2 * way_, 0.0), None, (1.1, 1.0, 0.9))
    branch = [between((0.15, 0.16, 0.16), (0.55, 0.42, 0.55), 0.045, grey, 7), between((0.55, 0.42, 0.55), (0.62, 0.5, 0.85), 0.026, grey, 6), between((-0.62, 0.16, 0.12), (-0.86, 0.40, 0.27), 0.04, grey, 6)]
    def stump(a, b, r): # the broken end of a branch that came from a
        a, b = vec(*a), vec(*b)
        return one(lathe([(-0.002, r), (0.012, r * 0.6), (0.004, 0.0005)], 6, lambda i, j: WOOD(0.1 + j * 0.05, 0.1)), b, axes(x=(0.02, 1, 0.01), z=unit(b - a)), None, (1.1, 1.0, 0.9))
    branch += [stump((0.55, 0.42, 0.55), (0.62, 0.5, 0.85), 0.026), stump((-0.62, 0.16, 0.12), (-0.86, 0.40, 0.27), 0.04)]
    solid.append(when(4, log_, end((-1.2, 0.0, 0.09), 0.125, -1), end((1.2, -0.139, 0.19), 0.064, 1), *branch))
    G.part("Island far away")
    def land(i, j):
        a, v = i / 36 * 2 * math.pi, j / 9
        r = (1 - v) * (1 + 0.16 * sin(a * 2 + seed * 1.7) + 0.08 * sin(a * 5 + seed * 2.3))
        hill = v ** 1.5 * 0.42 + 0.10 * sin(a * 3 + seed) * sin(v * math.pi) + 0.05 * sin(a * 7 + j * 1.9 + seed * 3) * sin(v * math.pi)
        return vec(cos(a) * r, sin(a) * r * 0.6, maxi(hill, 0.02 * v) - 0.012)
    earth = grid(37, 10, land, WHITE)
    _, _, z = position().xyz
    green = vec(0.13, 0.24, 0.07) * (0.8 + 0.35 * sin(named("k", "FLOAT") * 2.7))
    earth = store(earth, "tint", S(G.node("GeometryNodeSwitch", less(z, 0.012), green, (0.75, 0.62, 0.42), input_type="VECTOR").outputs[0]))
    a = dice(0.0, 6.28, seed + 9)
    tree = join(one(pole(0.0035, 0.075, 3, WHITE), (0, 0, 0), None, None, (0.3, 0.22, 0.14)),
        instances(points(7, (0, 0, 0.075)), grid(2, 4, lambda i, j: vec((i - 0.5) * 0.02 * (1 - (j / 3) ** 2), 0.045 * j / 3, 0.012 * j / 3 - 0.03 * (j / 3) ** 2), WHITE), euler(0.0, 0.0, index() / 7 * 2 * math.pi), None, (0.16, 0.28, 0.07)))
    tint_kept = store(tree, "own", named("tint"))
    trees = instances(points(26, vec(cos(a) * dice(0.72, 0.9, seed + 10), sin(a) * 0.6 * dice(0.72, 0.9, seed + 10), 0.005)), tint_kept, euler(dice(-0.3, 0.3, seed + 11), dice(-0.3, 0.3, seed + 12), dice(0, 6, seed + 13)), vec(1, 1, 1) * dice(0.8, 1.5, seed + 14))
    trees = S(G.node("GeometryNodeRemoveAttribute", store(trees, "tint", named("own")), None, "own").outputs[0])
    solid.append(when(5, earth))
    sheets.append(when(5, trees))
    G.part("Island to walk on")
    def shore(i, j):
        a, v = i / 72 * 2 * math.pi, j / 24
        edge = 21 * (1 + 0.10 * sin(a * 2 + seed) + 0.06 * sin(a * 3 + seed * 2.1) + 0.03 * sin(a * 7 + seed * 1.3))
        x = mini(v / 0.75, 1.0)
        high_ = -1.8 + 2.95 * x * x * (3 - 2 * x) + (0.10 * sin(a * 3 + seed + v * 7) + 0.05 * sin(a * 8 + v * 15)) * sin(v * math.pi)
        return vec(cos(a) * edge * (1 - v), sin(a) * edge * (1 - v), high_)
    solid.append(when(6, grid(73, 25, shore, WHITE)))
    G.part("Mountain to climb")
    around, inwards = pick(P["Simple"], 96, 36, "INT"), pick(P["Simple"], 37, 13, "INT")
    def mountain(i, j):
        a, v = i / around * 2 * math.pi, j / (inwards - 1)
        edge = 54 * (1 + 0.09 * sin(a * 2 + 0.6) + 0.05 * sin(a * 3 + 2.1) + 0.02 * sin(a * 7 + 1.3))
        x, u = mini(v / 0.24, 1.0), mini(maxi(v - 0.2, 0.0) / 0.745, 1.0)
        # The way up runs towards the palm island and is even; elsewhere there are ridges.
        off = absolute(S(G.node("ShaderNodeMath", a - math.radians(60.5) + math.pi, 2 * math.pi, operation="FLOORED_MODULO").outputs[0]) - math.pi)
        wild = mini(maxi(off - 0.12, 0.0) / 0.3, 1.0) * sin(mini(v / 0.95, 1.0) * math.pi)
        high_ = -1.8 + 3.0 * x * x * (3 - 2 * x) + 19.5 * u ** 1.22 + wild * (3.8 * sin(a * 3 + 0.4 + v * 2) + 2.3 * sin(a * 7 + v * 9) + 1.0 * sin(a * 13 + v * 23))
        return vec(cos(a) * edge * (1 - v), sin(a) * edge * (1 - v), maxi(high_, -1.8 + 3.0 * x))
    solid.append(when(7, grid(around + 1, inwards, mountain, WHITE)))
    return finish(solid, sheets)

def build_fire():
    """A ring of stones with ash in it (its firewood is Props/Firewood.fbx, from Slipstream), and three logs to sit on round the far side. The front (-Y) stays open to the sea."""
    P = start("Beach Fire", [("Stones", "Int", 10, 5, 20), ("Ring", "Float", 0.46, 0.2, 1.5), ("Seats At", "Float", 1.55, 0.8, 3), ("Seat Radius", "Float", 0.2, 0.1, 0.4)])
    seed, n, solid, rocks = P["Seed"], P["Stones"], [], []
    def rnd_of(which, a, b, k, kind="FLOAT"):
        """The same for all points of one stone."""
        r = G.node("FunctionNodeRandomValue", a, b, data_type=kind)
        G.put(r.inputs["ID"], which); G.put(r.inputs["Seed"], seed + k)
        return S(next(o for o in r.outputs if o.enabled))
    def grain(at, scale):
        t = G.node("ShaderNodeTexNoise", noise_dimensions="3D")
        G.put(t.inputs["Vector"], at); G.put(t.inputs["Scale"], scale); G.put(t.inputs["Detail"], 1.0)
        return S(t.outputs[0]) - 0.5
    def stones(count, at, size, fine, rough, tint, k, planes=9):
        """Boulders: balls that noise bulges and flat planes cut, each one differently. at, size and tint are of one stone (index())."""
        ball = S(G.node("GeometryNodeMeshIcoSphere", 1.0, pick(P["Simple"], fine, rough, "INT")).outputs[0])
        ball = store(store(ball, "way", position()), "UVMap", vec(0, 0, 0), "CORNER", "FLOAT2")
        g = instances(points(count, at), ball, None, None, (1, 1, 1), vec(dice(0.0, 1.0, seed + k), dice(0.0, 1.0, seed + k + 1), index()))
        q, which = named("way"), named("shift").xyz[2]
        middle = position() - q
        far_ = vec(which * 3.7, which * 1.9 + k, 0)
        # Kept after each cut: written as one formula it would take Blender for ever.
        g = store(store(g, "long", middle), "way", q * (1 + 0.5 * grain(q + far_, 1.3)))
        middle, q = named("long"), named("way")
        for c in range(planes):
            way = unit(rnd_of(which, (-1, -1, -0.5), (1, 1, 1), k + 10 + c, "FLOAT_VECTOR"))
            g = store(g, "way", q - way * maxi(vfn("DOT_PRODUCT", q, way) - rnd_of(which, 0.52, 0.86, k + 30 + c), 0.0))
        g = store(g, "way", q * (1 + 0.16 * grain(q + far_, 4.5)))
        x, y, z = q.xyz
        sx, sy, sz = rnd_of(which, size[0], size[1], k + 50, "FLOAT_VECTOR").xyz
        mx, my, _ = middle.xyz
        a = S(G.node("ShaderNodeMath", my, mx, operation="ARCTAN2").outputs[0]) + rnd_of(which, -0.3, 0.3, k + 51)
        x, y = x * sx * 1.25, y * sy * 1.25
        g = place(g, middle + vec(cos(a) * x - sin(a) * y, sin(a) * x + cos(a) * y, z * sz * 1.25))
        # The texture from the side that each face looks to.
        face = G.node("GeometryNodeFieldOnDomain", S(G.node("GeometryNodeInputNormal").outputs[0]), domain="FACE", data_type="FLOAT_VECTOR")
        nx, ny, nz = (absolute(c) for c in S(next(o for o in face.outputs if o.enabled)).xyz)
        px, py, pz = (c * 1.7 for c in position().xyz)
        uv = pick(both(more(nz, nx), more(nz, ny)), pick(more(nx, ny), vec(px, pz, 0), vec(py, pz, 0), "VECTOR"), vec(px, py, 0), "VECTOR")
        g = store(g, "UVMap", uv, "CORNER", "FLOAT2")
        return smooth(store(g, "tint", tint(which)), True)
    def sooty(which, k):
        """Grey or sandy, black where the flames lick."""
        x, y, z = position().xyz
        far_ = vfn("LENGTH", vec(x, y, 0))
        soot = S(G.node("ShaderNodeClamp", (P["Ring"] + 0.05 + grain(position(), 9.0) * 0.18 - far_) / 0.11).outputs[0])
        sandy = rnd_of(which, 0.0, 1.0, k + 60)
        sandy = sandy * sandy
        return vec(0.80 + 0.16 * sandy, 0.79 + 0.02 * sandy, 0.78 - 0.16 * sandy) * rnd_of(which, 0.68, 1.12, k + 61) * (1 - 0.91 * soot)
    G.part("Stones")
    turn = (index() + dice(-0.10, 0.10, seed + 1)) / n * 2 * math.pi
    away = P["Ring"] + dice(-0.015, 0.025, seed + 2)
    rocks.append(stones(n, vec(cos(turn) * away, sin(turn) * away, dice(0.035, 0.065, seed + 3)), ((0.115, 0.14, 0.105), (0.145, 0.17, 0.145)), 3, 2, lambda w: sooty(w, 100), 100))
    G.part("Small stones between them")
    turn = (index() + 0.5 + dice(-0.12, 0.12, seed + 4)) / n * 2 * math.pi
    away = P["Ring"] + dice(0.10, 0.15, seed + 5)
    rocks.append(stones(n, vec(cos(turn) * away, sin(turn) * away, 0.018), ((0.05, 0.05, 0.04), (0.075, 0.085, 0.065)), 2, 1, lambda w: sooty(w, 200), 200, 7))
    G.part("Pebbles")
    turn, away = index() * 2.4 + dice(-0.5, 0.5, seed + 6), P["Ring"] + dice(0.22, 0.5, seed + 7)
    rocks.append(stones(9, vec(cos(turn) * away, sin(turn) * away, 0.008), ((0.02, 0.025, 0.016), (0.042, 0.05, 0.03)), 2, 1, lambda w: sooty(w, 300), 300, 5))
    G.part("Ash and charcoal")
    rocks.append(one(lathe([(-0.02, 0.43), (0.022, 0.33), (0.04, 0.2), (0.052, 0.0005)], 16, lambda i, j: vec(cos(i / 16 * 2 * math.pi) * (3 - j) * 0.2, sin(i / 16 * 2 * math.pi) * (3 - j) * 0.2, 0)), (0, 0, 0), None, None, (0.15, 0.142, 0.135)))
    turn, away = index() * 2.4 + dice(-0.4, 0.4, seed + 8), 0.12 + 0.19 * dice(0.0, 1.0, seed + 9)
    rocks.append(stones(16, vec(cos(turn) * away, sin(turn) * away, 0.045 - away * 0.06), ((0.018, 0.03, 0.014), (0.032, 0.055, 0.024)), 1, 1, lambda w: vec(0.07, 0.066, 0.064) * rnd_of(w, 0.5, 2.2, 460), 400, 6))
    def log(a, b, thick, tint, sides, uv, shift, cut):
        a, b = vec(*a), vec(*b)
        out = [between(a, b, thick, tint, sides, uv, shift)]
        for at, way in ((b, b - a), (a, a - b)):
            out.append(one(lathe([(0.0, 1.0), (0.004, 0.0005)], sides, lambda i, j: WOOD(0.1 + j * 0.05, 0.1)), at, axes(x=(0.02, 1, 0.01), z=unit(way)), vec(thick, thick, 1), cut))
        return out
    G.part("Logs to sit on")
    far, r = P["Seats At"], P["Seat Radius"]
    for k in range(3):
        a = math.radians((k - 1) * 78)
        x, y = math.sin(a), math.cos(a)
        ends = [(far * x + y * 0.68 * s, far * y - x * 0.68 * s, r - 0.01) for s in (-1, 1)]
        solid += log(ends[0], ends[1], r, (0.78, 0.68, 0.58), 12, lambda i, j: WOOD(i / 12 * 0.7, j * 1.1), (0.1 * k, 0.21 * k, 0), (1.15, 1.02, 0.86))
    return finish(solid, (), rocks)

def build_treasure():
    """Kind 0: chest without its lid, 1: the lid, hinged at its origin, 2: what lies in it, 3: bottle with a letter. Front is +Y."""
    P = start("Beach Treasure", [("Kind", "Int", 0, 0, 3)])
    when, solid = when_of(P["Kind"]), []
    gold, dark, iron = (1.0, 0.62, 0.08), (0.03, 0.03, 0.035), (0.16, 0.15, 0.15)
    flat = lambda thing: store(thing, "UVMap", WHITE(), "CORNER", "FLOAT2")
    wide, deep, high = 0.62, 0.40, 0.27
    G.part("Chest")
    box = []
    for side in (-1, 1):
        for k in range(3):
            z = (k + 0.5) * high / 3
            box.append(one(block(vec(wide, 0.03, high / 3 - 0.004)), (0, side * (deep / 2 - 0.015), z), None, None, shade(P["Seed"] + 7 * k + side, 0.42, 0.56), wood_shift(0.1, P["Seed"] + 5 * k + side + 40)))
            box.append(one(block(vec(deep - 0.03, 0.03, high / 3 - 0.004)), (side * (wide / 2 - 0.015), 0, z), (0.0, 0.0, math.pi / 2), None, shade(P["Seed"] + 9 * k + side + 20, 0.42, 0.56), wood_shift(0.1, P["Seed"] + 6 * k + side + 80)))
        for x in (-0.2, 0.2): box.append(one(flat(block(vec(0.045, 0.008, high))), (x, side * (deep / 2 + 0.003), high / 2), None, None, iron))
        for y in (-1, 1): box.append(one(flat(block(vec(0.05, 0.05, high + 0.004))), (side * (wide / 2 - 0.02), y * (deep / 2 - 0.02), high / 2), None, None, iron))
        box.append(one(torus(0.05, 0.008, 10, 6, WHITE), (side * (wide / 2 + 0.012), 0, 0.15), (0.0, math.pi / 2, 0.0), None, gold))
    box.append(one(block(vec(wide - 0.03, deep - 0.03, 0.02)), (0, 0, 0.012), None, None, (0.4, 0.4, 0.4)))
    box.append(one(flat(block(vec(0.1, 0.016, 0.1))), (0, deep / 2 + 0.008, high - 0.06), None, None, gold))
    box.append(one(lathe([(0.0, 0.013), (0.002, 0.0005)], 8, WHITE), (0, deep / 2 + 0.0165, high - 0.055), (-math.pi / 2, 0.0, 0.0), None, dark))
    box.append(one(block(vec(0.01, 0.002, 0.03)), (0, deep / 2 + 0.0165, high - 0.072), None, None, dark))
    solid.append(when(0, *box))
    G.part("Lid")
    r, mid = deep / 2, deep / 2  # hinge at the back edge, the vault goes forward from there
    bow_ = lambda i, n, q: (mid - cos(i / n * math.pi) * r * q, sin(i / n * math.pi) * r * 0.72 * q)
    def vault(q, x0, x1, n=9, flip=False, uv=None):
        return grid(n + 1, 2, lambda i, j: vec(x0 + (x1 - x0) * j, *bow_(i, n, q)), uv or (lambda i, j: WOOD(i * 0.063, (x1 - x0) * j)), False, flip)
    def end(x, flip): return grid(10, 2, lambda i, j: vec(x, mid - cos(i / 9 * math.pi) * r * (1 - j * 0.98), sin(i / 9 * math.pi) * r * 0.72 * (1 - j * 0.98)), lambda i, j: WOOD(j * 0.15, i * 0.05), False, flip)
    lid = [store(vault(1.0, -wide / 2, wide / 2, 9, True), "tint", (0.5, 0.5, 0.5)), store(vault(0.93, -wide / 2, wide / 2), "tint", (0.36, 0.36, 0.36)),
           store(end(wide / 2, True), "tint", (0.45, 0.45, 0.45)), store(end(-wide / 2, False), "tint", (0.45, 0.45, 0.45)),
           store(end(wide / 2 - 0.02, False), "tint", (0.3, 0.3, 0.3)), store(end(-wide / 2 + 0.02, True), "tint", (0.3, 0.3, 0.3))]
    for x in (-0.2, 0.2, -wide / 2 + 0.012, wide / 2 - 0.012): lid.append(store(vault(1.035, x - 0.0225, x + 0.0225, 9, True, WHITE), "tint", iron))
    lid.append(one(flat(block(vec(0.07, 0.014, 0.08))), (0, deep + 0.012, -0.012), None, None, gold))
    solid.append(when(1, *lid))
    G.part("Gold")
    heap = lathe([(0.10, 0.27), (0.16, 0.20), (0.205, 0.11), (0.225, 0.0005)], 14, WHITE, None, False, 0.62)
    n = 46
    turn, away = index() * 2.39996, ((index() + 0.5) / n) ** 0.5 * 0.265
    lie = vec(cos(turn) * away, sin(turn) * away * 0.62, 0.232 - away * away * 1.55 + dice(-0.004, 0.012, P["Seed"] + 3))
    coins = instances(points(n, lie), lathe([(-0.003, 0.0005), (-0.003, 0.026), (0.003, 0.026), (0.003, 0.0005)], 9, WHITE, None, False), vec(dice(-0.6, 0.6, P["Seed"] + 4), dice(-0.6, 0.6, P["Seed"] + 5), 0), None, vec(*gold) * dice(0.75, 1.25, P["Seed"] + 6))
    gem = lathe([(-0.026, 0.0005), (0.004, 0.024), (0.014, 0.016), (0.0145, 0.0005)], 6, WHITE, None, False)
    gems = [one(gem, at, (0.5, 0.3 * k, k), None, tint) for k, (at, tint) in enumerate((((0.13, 0.05, 0.215), (0.85, 0.02, 0.06)), ((-0.15, 0.06, 0.205), (0.03, 0.55, 0.16)), ((0.02, 0.10, 0.215), (0.03, 0.16, 0.85)), ((-0.05, -0.08, 0.23), (0.7, 0.05, 0.6)), ((0.2, -0.04, 0.18), (0.03, 0.5, 0.7))))]
    cup = one(lathe([(0.0, 0.035), (0.006, 0.033), (0.012, 0.008), (0.05, 0.007), (0.06, 0.02), (0.085, 0.04), (0.125, 0.043), (0.12, 0.037), (0.075, 0.0005)], 12, WHITE), (-0.13, -0.05, 0.19), (0.5, -0.45, 0.0), None, gold)
    solid.append(when(2, store(heap, "tint", (0.62, 0.36, 0.04)), coins, *gems, cup))
    G.part("Bottle")
    glass, paper = (0.10, 0.34, 0.20), (0.60, 0.62, 0.38)
    solid.append(when(3, lathe([(-0.13, 0.0005), (-0.13, 0.034), (-0.122, 0.042), (-0.075, 0.0425)], 14, WHITE, glass), lathe([(-0.075, 0.0425), (0.03, 0.0425)], 14, WHITE, paper), lathe([(0.03, 0.0425), (0.055, 0.036), (0.075, 0.019), (0.13, 0.0155), (0.131, 0.02), (0.145, 0.02), (0.146, 0.013)], 14, WHITE, glass),
        lathe([(0.14, 0.013), (0.168, 0.0145), (0.17, 0.0005)], 10, WHITE, (0.62, 0.40, 0.20)), torus(0.0435, 0.0035, 14, 4, ROPE, (0.9, 0.12, 0.1))))
    return finish(solid)

def build_reef(K):
    """What lives under water. K 0: staghorn coral, 1: table coral, 2: brain coral, 3: tube sponges, 4: sea fan, 5: kelp, 6: sea grass, 7: anemone, 8: giant clam, 9: its lid, 10: pearl,
    11: boulder, 12: arch, 13: butterfly fish, 14: slim fish, 15: turtle, 16: manta. Animals look along +Y. UVMap here is no picture: x how much a point sways or flaps (0 to 1), y how rough it is; the
    shader has the rest."""
    P = start(f"Beach Reef {K}", [("Colour", "Vector", (0.9, 0.35, 0.3)), ("Second", "Vector", (1.0, 0.8, 0.6))])
    seed, solid, C, D = P["Seed"], [], P["Colour"], P["Second"]
    def when(k, *parts): return join(*parts)
    STIFF = lambda rough=0.5: (lambda i=0, j=0: vec(0.0, rough, 0))
    def blend(a, b, t): return a * (1 - t) + b * t
    def chain(j, values):
        x = values[0]
        for q in range(1, len(values)): x = pick(more(j, q - 0.5), x, values[q])
        return x
    def clouds(at, scale, detail=2.0):  # soft noise around 0
        n = G.node("ShaderNodeTexNoise")
        G.put(n.inputs["Vector"], at); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
        return S(n.outputs[0]) - 0.5
    def weld(g): return S(G.node("GeometryNodeMergeByDistance", g).outputs[0])  # closes the seam, so that it does not tear
    def body(profile, sides, wob=None, uv=None, tint=None, flat=1.0, is_smooth=True):
        """As lathe(), but each point may lie further out: wob(i, j)."""
        def at(i, j):
            a, r = i / sides * 2 * math.pi, chain(j, [p[1] for p in profile])
            if wob: r = r * wob(i % sides, j)
            return vec(cos(a) * r, sin(a) * r * flat, chain(j, [p[0] for p in profile]))
        g = grid(sides + 1, len(profile), at, uv or STIFF(), is_smooth)
        return store(g, "tint", tint(named("ki", "FLOAT"), named("k", "FLOAT") - named("ki", "FLOAT") * len(profile)) if callable(tint) else tint) if tint is not None else g

    def fish(rows, sides, flat, tint, tail, fins):
        """rows: (along, how thick, height of the middle), nose first; its x of the UVMap is how far back a point is."""
        def at(i, j):
            a, r = i / sides * 2 * math.pi, chain(j, [q[1] for q in rows])
            return vec(cos(a) * r * flat, chain(j, [q[0] for q in rows]), sin(a) * r + chain(j, [q[2] for q in rows]))
        trunk = store(grid(sides + 1, len(rows), at, STIFF(0.0), True, True), "tint", tint(named("ki", "FLOAT"), named("k", "FLOAT") - named("ki", "FLOAT") * len(rows)))
        def sheet(points_, colour):  # a flat fin between two lines of three points
            low, high_ = points_
            return store(grid(3, 2, lambda i, j: vec(0, pick(more(j, 0.5), chain(i, [q[0] for q in low]), chain(i, [q[0] for q in high_])), pick(more(j, 0.5), chain(i, [q[1] for q in low]), chain(i, [q[1] for q in high_]))), STIFF(0.0)), "tint", colour)
        whole = join(trunk, sheet(tail, D), *[sheet(f, c) for f, c in fins])
        x, y, z = position().xyz
        return store(whole, "UVMap", vec(mini(maxi(0.5 - y, 0.0), 1.0), 0.0, 0), "CORNER", "FLOAT2")
    if K == 0:
        G.part("Staghorn")
        rng = np.random.default_rng(5)
        twigs = []
        rods = [pole(1.0, 1.0, 5, STIFF(0.8), q) for q in (0.72, 0.35)]
        def grow(a, way, long_, thick, level):
            b = a + way * long_
            t = 0.45 + 0.55 * (level / 3)
            twigs.append(one(rods[level == 3], vec(*map(float, a)), axes(x=(0.02, 1, 0.01), z=unit(vec(*map(float, way)))), (thick, thick, long_), blend(C, D, t * t)))
            if level == 3: return
            for k in range(3 if level < 2 else 2):
                turn = way + rng.normal(0, 0.62, 3) + np.array([0, 0, 0.35])
                turn /= np.linalg.norm(turn)
                if turn[2] < 0.1: turn[2] = 0.25; turn /= np.linalg.norm(turn)
                grow(a + way * long_ * rng.uniform(0.55, 0.98), turn, long_ * rng.uniform(0.62, 0.85), thick * 0.7, level + 1)
        for k in range(3):
            a = k * 2.1 + 0.4
            w = np.array([0.6 * math.cos(a), 0.6 * math.sin(a), 0.75]); grow(np.array([0.05 * math.cos(a), 0.05 * math.sin(a), -0.06]), w / np.linalg.norm(w), 0.36, 0.036, 1)
        solid.append(when(0, *twigs))

    if K == 1:
        G.part("Table")
        turn = 2 * math.pi / 28
        ripple = lambda i, j: 1 + pick(more(j, 2.5), 0.0, 1.0) * (0.09 * sin(i * turn * 2 + 0.6) + 0.07 * sin(i * turn * 5 + 2.0) + 0.03 * sin(i * turn * 9))
        plate = [(-0.05, 0.16), (0.22, 0.09), (0.36, 0.16), (0.50, 0.62), (0.545, 0.88), (0.565, 0.90), (0.545, 0.70), (0.50, 0.32), (0.485, 0.0005)]
        solid.append(when(1, body(plate, 28, ripple, STIFF(1.0), lambda i, j: blend(C, D, pick(both(more(j, 3.5), less(j, 5.5)), 0.12, 1.0))),
            *[one(body([(-0.06, 0.12), (0.05, 0.14), (0.12, 0.42), (0.15, 0.60), (0.165, 0.61), (0.15, 0.45), (0.115, 0.0005)], 18, lambda i, j: 1 + pick(more(j, 1.5), 0.0, 0.11) * sin(i * 2 * math.pi / 18 * 3 + 1.0), STIFF(1.0)), at, tilt, vec(q, q, 1), blend(C, D, 0.45)) for at, tilt, q in (((0.16, 0.10, 0.52), (0.05, -0.04, 0.0), 1.0), ((-0.05, 0.02, 0.66), (-0.06, 0.05, 1.0), 0.6))]))

    if K == 2:
        G.part("Brain")
        dome = [(0.44 * math.sin(math.radians(q)) - 0.05, 0.55 * math.cos(math.radians(q)) + (0.0 if q else -0.03)) for q in (-14, 4, 18, 32, 46, 60, 74, 86)] + [(0.392, 0.0005)]
        brain = weld(body(dome, 24, None, STIFF(2.0)))
        x, y, z = position().xyz
        g = clouds(position(), 3.4, 1.0)
        n = S(G.node("GeometryNodeInputNormal").outputs[0])
        brain = S(G.node("GeometryNodeSetPosition", brain, None, None, n * clouds(position(), 1.6) * 0.30).outputs[0])
        solid.append(when(2, store(brain, "tint", blend(C, D, mini(maxi(0.5 + g * 1.6, 0.0), 1.0)))))

    if K == 3:
        G.part("Sponges")
        tubes = []
        for k, (px, py, tall, r) in enumerate(((0, 0, 0.92, 0.105), (0.19, 0.06, 0.66, 0.09), (-0.15, 0.13, 0.74, 0.095), (0.05, -0.19, 0.50, 0.085), (-0.17, -0.10, 0.42, 0.08), (0.20, -0.16, 0.34, 0.07))):
            rows = [(-0.05, 0.55), (0.12, 0.62), (0.45, 0.85), (0.72, 0.95), (0.93, 1.12), (1.0, 1.10), (1.0, 0.86), (0.85, 0.70), (0.55, 0.55), (0.5, 0.001)]
            t = lambda i, j: C * chain(j, [0.7, 0.75, 0.9, 1.0, 1.1, 1.25, 1.2, 0.55, 0.22, 0.16])
            tubes.append(one(store(body(rows, 9, lambda i, j, k=k: 1 + 0.06 * sin(i * 2.1 + j * 1.3 + k), STIFF(1.4)), "shade_", t(0, named("k", "FLOAT") - named("ki", "FLOAT") * len(rows))), (px, py, 0), (py * -0.7, px * 0.7, k * 1.0), (r, r, tall)))
        tubes = store(join(*tubes), "tint", named("shade_"))
        solid.append(when(3, S(G.node("GeometryNodeRemoveAttribute", tubes, None, "shade_").outputs[0])))

    if K == 4:
        G.part("Fan")
        ribs = []
        strip = grid(2, 2, lambda i, j: vec((i * 2 - 1) * (1 - 0.3 * j), 0, j), STIFF(0.3))
        rng = np.random.default_rng(8)
        def rib(a, ang, long_, wide, level):  # flat branches in one plane
            b = a + np.array([math.sin(ang), math.cos(ang)]) * long_
            ribs.append(one(strip, (float(a[0]), 0, float(a[1])), (0.0, float(ang), 0.0), (wide, 1, long_ * 1.02)))
            if level == 4: return
            for d in ((-0.42, 0.40) if level else (-0.95, -0.48, 0.0, 0.46, 0.92)):
                turn = max(min(ang + d * rng.uniform(0.75, 1.2), 1.75), -1.75)
                rib(b, turn, long_ * rng.uniform(0.72, 0.9), wide * 0.72, level + 1)
        rib(np.array([0.0, -0.05]), 0.0, 0.24, 0.022, 0)
        fan = store(join(*ribs), "tint", C)
        x, y, z = position().xyz
        fan = place(fan, vec(x, 0.10 * x * x + 0.03 * sin(x * 9.0) + 0.02 * sin(z * 7.0), z))
        fan = store(fan, "UVMap", vec(maxi(z, 0.0) * 0.22, 0.3, 0), "CORNER", "FLOAT2")
        solid.append(when(4, store(fan, "tint", blend(C, D, mini(maxi(z, 0.0) / 1.1, 1.0)))))

    if K == 5:
        G.part("Kelp")
        def leaf(i, j):
            t = j / 9
            w = 0.075 * sin(mini(t * 0.92 + 0.08, 1.0) * math.pi) ** 0.6 * (1 + 0.25 * sin(j * 2.4))
            a = t * 2.6
            return vec((i - 1) * w * cos(a), (i - 1) * w * sin(a) + 0.20 * t * t + absolute(i - 1) * 0.02, t * 2.4)
        g = points(6, vec(dice(-0.22, 0.22, seed + 1), dice(-0.22, 0.22, seed + 2), -0.05))
        tall = dice(0.6, 1.15, seed + 5)
        kelp = instances(g, grid(3, 10, leaf, STIFF()), euler(0.0, 0.0, dice(0.0, 6.28, seed + 4)), vec(1, 1, tall), (1, 1, 1))
        x, y, z = position().xyz
        kelp = store(kelp, "UVMap", vec(mini(maxi(z / 2.6, 0.0), 1.0) ** 1.4, 0.25, 0), "CORNER", "FLOAT2")
        solid.append(when(5, store(kelp, "tint", blend(C, D, mini(maxi(z / 2.4, 0.0), 1.0)))))

    if K == 6:
        G.part("Sea grass")
        g = points(20, vec(dice(-0.26, 0.26, seed + 1), dice(-0.26, 0.26, seed + 2), -0.03))
        blade = grid(2, 4, lambda i, j: vec((i - 0.5) * 0.024 * (1 - (j / 3) ** 2 * 0.9), 0.13 * (j / 3) ** 2, 0.62 * j / 3), STIFF())
        grass = instances(g, blade, euler(0.0, 0.0, dice(0.0, 6.28, seed + 4)), vec(1, 1, 1) * dice(0.55, 1.2, seed + 5), (1, 1, 1))
        x, y, z = position().xyz
        grass = store(grass, "UVMap", vec(0.35 * mini(maxi(z / 0.7, 0.0), 1.0) ** 1.4, 0.2, 0), "CORNER", "FLOAT2")
        solid.append(when(6, store(grass, "tint", blend(C, D, mini(maxi(z / 0.6, 0.0), 1.0)))))

    if K == 7:
        G.part("Anemone")
        n = 40
        r = 0.205 * ((index() + 0.5) / n) ** 0.5
        a = index() * 2.39996
        g = points(n, vec(cos(a) * r, sin(a) * r, 0.165))
        arm = grid(4, 5, lambda i, j: vec(cos(i / 3 * 2 * math.pi) * chain(j, [0.020, 0.017, 0.015, 0.021, 0.0005]), sin(i / 3 * 2 * math.pi) * chain(j, [0.020, 0.017, 0.015, 0.021, 0.0005]) + 0.05 * chain(j, [0.0, 0.2, 0.7, 1.05, 1.2]), chain(j, [0.0, 0.10, 0.20, 0.255, 0.285])), STIFF(0.0))
        arms = instances(g, arm, euler(r * -4.6, 0.0, a - math.pi / 2), vec(1, 1, 1) * dice(0.8, 1.2, seed + 3), (1, 1, 1))
        x, y, z = position().xyz
        arms = store(arms, "UVMap", vec(0.20 * mini(maxi((z - 0.12) / 0.3, 0.0), 1.0), 0.0, 0), "CORNER", "FLOAT2")
        arms = store(arms, "tint", blend(C, D, mini(maxi((z - 0.14) / 0.24, 0.0), 1.0) ** 2.0))
        solid.append(when(7, arms, body([(-0.05, 0.22), (0.05, 0.17), (0.12, 0.21), (0.16, 0.25), (0.175, 0.17), (0.18, 0.0005)], 12, None, STIFF(0.6), C * 0.55)))

    if K in (8, 9):
        G.part("Clam")
        # A bowl with folds along its front; its hinge is at y = 0 and it opens towards -Y. The lid has the same rim, so that both fit.
        def shell(i, v, deep, side=-1.0, inner=0.0):
            a = (i / 40 * 2 - 1) * math.pi
            front = (0.5 + 0.5 * cos(a)) ** 0.7
            fold = cos(a * 7.0) * front
            r = 1 + 0.06 * fold * v * v
            return vec(sin(a) * 0.62 * v * r, cos(a) * -0.36 * v * r - 0.30, 0.085 * fold * v ** 2.5 + side * (deep - inner) * (1 - v ** 2.4) * (1 + 0.10 * fold * v))
        def clam(deep, side):
            outer = store(grid(41, 8, lambda i, j: shell(i, j / 7, deep, side), STIFF(1.2), True, side > 0), "tint", vec(0.60, 0.54, 0.45) * (0.55 + 0.5 * (named("k", "FLOAT") % 8 / 7)))
            inside = store(grid(41, 6, lambda i, j: shell(i, 0.99 * j / 5, deep, side, 0.03), STIFF(0.1), True, side < 0), "tint", (0.92, 0.84, 0.80))
            return outer, inside
        def mantle(i, j):  # its soft lips, along the inside of the rim
            p = shell(i, 0.72 + 0.26 * j / 3, 0.27)
            px, py, pz = p.xyz
            return vec(px, py, pz + 0.075 * sin((0.12 + 0.80 * j / 3) * math.pi) + 0.014 * sin(i / 40 * 2 * math.pi * 13))
        lips = store(grid(41, 4, mantle, lambda i, j: vec(0.02 * j, 0.0, 0), True, True), "tint", blend(C, D, absolute(sin(named("k", "FLOAT") * 1.9)) ** 3.0))
        if K == 8: solid.append(when(8, *clam(0.27, -1.0), lips, one(body([(-0.03, 0.06), (0.03, 0.17), (0.07, 0.165), (0.085, 0.09), (0.07, 0.0005)], 12, None, STIFF(0.0)), (0, -0.30, -0.25), None, None, blend(C, D, 0.5) * 0.9)))
        if K == 9: solid.append(when(9, *clam(0.20, 1.0)))
    if K == 10:
        G.part("Pearl")
        ball = [(-0.06 * math.cos(math.pi * q / 8), max(0.06 * math.sin(math.pi * q / 8), 0.0004)) for q in range(9)]
        solid.append(when(10, body(ball, 14, None, STIFF(0.0), (1.0, 0.97, 0.95))))

    if K == 11:
        G.part("Boulder")
        round_ = [(-0.35, 0.80), (-0.1, 0.98), (0.15, 1.0), (0.38, 0.92), (0.58, 0.74), (0.72, 0.48), (0.80, 0.22), (0.82, 0.0005)]
        rock = weld(body(round_, 20, None, STIFF(1.6)))
        p = position()
        n = S(G.node("GeometryNodeInputNormal").outputs[0])
        lump = clouds(p + vec(0, 0, 1) * (seed * 3.7), 1.15, 1.0) * 0.95 + clouds(p + vec(0, 0, 1) * (seed * 3.7), 3.6, 1.0) * 0.28
        rock = S(G.node("GeometryNodeSetPosition", rock, None, None, vec(1, 1, 0.8) * lump * vfn("NORMALIZE", vec(1, 1, 1) * n)).outputs[0]) if False else S(G.node("GeometryNodeSetPosition", rock, None, None, n * lump).outputs[0])
        solid.append(when(11, store(rock, "tint", blend(C, D, mini(maxi(lump * 2.2 + 0.5, 0.0), 1.0)))))
    if K == 12:
        G.part("Arch")
        def arch(i, j):
            t, a = j / 20, i / 14 * 2 * math.pi
            m = (t * 1.16 - 0.08) * math.pi
            thick = 0.62 + 0.55 * absolute(cos(m)) ** 2.0
            out = cos(a) * thick
            return vec(cos(m) * -1 * (2.35 + out), sin(a) * thick * 0.95, sin(m) * (2.5 + out) - 0.1)
        bow_ = weld(grid(15, 21, arch, STIFF(1.6), True, True))
        p = position()
        n = S(G.node("GeometryNodeInputNormal").outputs[0])
        lump = clouds(p, 0.75, 1.0) * 1.0 + clouds(p, 2.4, 1.0) * 0.30
        solid.append(when(12, store(S(G.node("GeometryNodeSetPosition", bow_, None, None, n * lump).outputs[0]), "tint", blend(C, D, mini(maxi(lump * 1.6 + 0.5, 0.0), 1.0)))))

    if K == 13:
        G.part("Butterfly fish")
        rows = [(0.50, 0.015, 0.0), (0.42, 0.055, 0.0), (0.27, 0.20, 0.01), (0.06, 0.33, 0.02), (-0.14, 0.30, 0.02), (-0.29, 0.12, 0.01), (-0.35, 0.05, 0.01)]
        stripe = lambda i, j: S(G.node("GeometryNodeSwitch", more(chain(j, [0, 0, 1, 0, 0, 1, 0]), 0.5), C, vec(0.02, 0.02, 0.03), input_type="VECTOR").outputs[0])
        solid.append(when(13, fish(rows, 8, 0.30, stripe, (((-0.33, -0.045), (-0.36, 0.01), (-0.33, 0.065)), ((-0.53, -0.15), (-0.47, 0.01), (-0.53, 0.17))),
            [((((0.20, 0.20), (0.0, 0.33), (-0.24, 0.16)), ((0.06, 0.40), (-0.16, 0.50), (-0.36, 0.30))), D), ((((0.10, -0.27), (-0.08, -0.29), (-0.26, -0.10)), ((-0.02, -0.42), (-0.20, -0.44), (-0.34, -0.22))), D)])))
    if K == 14:
        G.part("Slim fish")
        rows = [(0.50, 0.012, 0.0), (0.40, 0.055, 0.0), (0.20, 0.105, 0.0), (-0.05, 0.110, 0.0), (-0.25, 0.060, 0.0), (-0.37, 0.022, 0.0)]
        back = lambda i, j: S(G.node("GeometryNodeSwitch", both(more(i, 0.5), less(i, 2.5)), D * 1.0, C, input_type="VECTOR").outputs[0])
        solid.append(when(14, fish(rows, 6, 0.52, back, (((-0.35, -0.02), (-0.38, 0.0), (-0.35, 0.02)), ((-0.55, -0.13), (-0.42, 0.0), (-0.55, 0.13))),
            [((((0.12, 0.10), (0.0, 0.11), (-0.12, 0.09)), ((0.02, 0.175), (-0.08, 0.15), (-0.17, 0.10))), C)])))

    if K == 15:
        G.part("Turtle")
        top = [(0.0, 1.0), (0.10, 0.96), (0.22, 0.78), (0.31, 0.50), (0.345, 0.22), (0.35, 0.0005)]
        shield = body(top, 18, None, STIFF(1.3))
        plates = 0.35 + 0.4 * absolute(sin(named("k", "FLOAT") * 2.4))
        shield = store(shield, "tint", blend(C, D, plates))
        belly = store(body([(0.0, 1.0), (-0.09, 0.85), (-0.12, 0.45), (-0.12, 0.0005)], 18, None, STIFF(0.2), None), "tint", (0.80, 0.72, 0.50))
        skin = (0.30, 0.36, 0.20)
        neck = body([(0.0, 0.10), (0.16, 0.095), (0.26, 0.115), (0.36, 0.105), (0.43, 0.055), (0.44, 0.0005)], 10, None, STIFF(0.4), None, 0.85)
        def fin(long_, wide, back_):  # out along X
            return lambda i, j: vec(long_ * j / 4, -back_ * (j / 4) ** 1.5 + (i - 1) * wide * sin(mini(j / 4 * 0.8 + 0.2, 1.0) * math.pi) ** 0.8, pick(less(absolute(i - 1), 0.5), 0.0, 0.022 * (1 - j / 4)))
        fins = []
        for s_ in (1, -1):
            fins.append(one(grid(3, 5, fin(0.78, 0.13, 0.42), lambda i, j: vec(1.0 * j / 4, 0.0, 0)), (0.36 * s_, 0.42, 0.02), (0.0, 0.0, 0.15 * s_), (s_, 1, 1), skin))
            fins.append(one(grid(3, 5, fin(0.36, 0.085, 0.22), lambda i, j: vec(0.32 * j / 4, 0.0, 0)), (0.32 * s_, -0.50, 0.0), (0.0, 0.0, -0.75 * s_), (s_, 1, 1), skin))
        solid.append(when(15, one(shield, (0, 0, 0), None, (0.52, 0.66, 0.85), None) if False else store(place(shield, position() * vec(0.52, 0.66, 0.85)), "tint", named("tint")), place(belly, position() * vec(0.50, 0.64, 1.0)),
            one(neck, (0, 0.56, 0.03), (-math.pi / 2 + 0.12, 0.0, 0.0), None, skin), *fins))
    if K == 16:
        G.part("Manta")
        def wing(side):
            def at(i, j):  # i across from tip to tip, j front to back
                u = i / 16 * 2 - 1
                s_ = absolute(u)
                front, rear = 0.62 - 0.72 * s_ ** 1.5, -0.52 + 0.30 * s_ ** 0.8 - 0.05 * s_
                y = front + (rear - front) * j / 6
                t = sin((0.06 + 0.88 * j / 6) * math.pi)
                return vec(u * 1.55, pick(more(s_, 0.985), y, -0.20 + 0.03 * j / 6), side * 0.17 * (1 - s_) ** 1.6 * t + 0.0)
            return grid(17, 7, at, lambda i, j: vec(absolute(i / 16 * 2 - 1) ** 1.4, 0.0, 0), True, side > 0)
        x, y, z = position().xyz
        back_ = store(wing(1), "tint", blend(vec(0.045, 0.06, 0.09), vec(0.42, 0.46, 0.50), mini(maxi(1 - absolute((absolute(x) - 0.42) * 6) - absolute((y - 0.20) * 5), 0.0), 1.0)))
        under = store(wing(-1), "tint", (0.82, 0.86, 0.88))
        horns = [one(body([(0.0, 0.05), (0.14, 0.045), (0.27, 0.018), (0.29, 0.0005)], 6, None, STIFF(0.0), None, 0.45), (0.19 * s_, 0.56, -0.01), (-math.pi / 2 - 0.15, 0.0, 0.0), None, (0.06, 0.08, 0.11)) for s_ in (1, -1)]
        tail = one(body([(0.0, 0.022), (0.6, 0.010), (1.25, 0.002)], 4, None, STIFF(0.0)), (0, -0.48, 0.0), (math.pi / 2, 0.0, 0.0), None, (0.05, 0.06, 0.09))
        solid.append(when(16, back_, under, *horns, tail))
    if K == 17:
        G.part("Marker")
        # What shows from the beach where the reef is: a crooked pole with fishing floats and a pennant. No sign.
        net_ = lambda t: vec(0.62, 0.50, 0.34) * t
        for k, (z, r, tint) in enumerate(((1.02, 0.17, (0.95, 0.30, 0.10)), (1.36, 0.14, (0.10, 0.55, 0.60)), (1.63, 0.11, (0.92, 0.90, 0.82)))):
            a = 0.6 + k * 2.2
            solid.append(one(lathe([(-math.cos(math.pi * q / 8), max(math.sin(math.pi * q / 8), 0.001)) for q in range(9)], 12), (math.cos(a) * (r + 0.05), math.sin(a) * (r + 0.05), z), None, (r, r, r), tint))
            solid.append(one(torus(1.0, 0.07, 14, 5, ROPE), (math.cos(a) * (r + 0.05), math.sin(a) * (r + 0.05), z), (math.pi / 2, 0.0, a), (r * 1.02, r * 1.02, r * 1.02), net_(0.9)))
        solid.append(between((0, 0, -1.6), (0.05, 0.02, 1.2), 0.062, (0.62, 0.50, 0.38), 8, WOOD))
        solid.append(between((0.05, 0.02, 1.15), (0.0, -0.02, 2.75), 0.050, (0.70, 0.58, 0.45), 8, WOOD))
        for z in (0.95, 1.2, 1.78, 2.2, 2.62): solid.append(one(torus(1.0, 0.24, 10, 5, ROPE), (0.04, 0.0, z), None, (0.066, 0.066, 0.09), net_(1.0)))
        cloth = lambda side: grid(8, 3, lambda i, j: vec(0.05 + 0.62 * i / 7, 0.07 * sin(i * 0.95) * (i / 7), 2.40 + (j - 1) * 0.19 * (1 - i / 7 * 0.92) - 0.05 * (i / 7) ** 2), lambda i, j: vec(0.985, 0.5, 0), True, side)
        solid.append(one(join(cloth(False), cloth(True)), (0, 0, 0), None, None, (0.90, 0.26, 0.20)))
    return finish(solid)

def build_frost():
    """Kind 0: grip of the frost crystal, 1: its shards, 2: a floe to stand on, its top at z = 0. Front is +Y; the hand holds it at z = -0.03."""
    P = start("Beach Frost", [("Kind", "Int", 0, 0, 2)])
    when, solid = when_of(P["Kind"]), []
    drift, steel, dark, cord = (0.92, 0.84, 0.74), (0.36, 0.45, 0.54), (0.16, 0.24, 0.32), (0.13, 0.50, 1.0)
    G.part("Grip")
    # Its middle line goes up through the hand and then bends forwards, a quarter round, into the head. s: metres along it from the pommel.
    foot, straight, R = -0.118, 0.128, 0.045
    whole = straight + R * math.pi / 2
    def on_line(s, a, r):  # a point of its skin
        turn = more(s, straight) * (s - straight) / R
        y = R * (1 - cos(turn)) - 0.0 + sin(turn) * 0.0
        z = foot + pick(more(s, straight), s, straight) + R * sin(turn)
        out = sin(a) * r
        return vec(cos(a) * r, y + cos(turn) * out, z - sin(turn) * out)
    def along(rows, sides, uv, tint, smooth=True):  # (metres along, radius)
        def at(j, c):
            x = rows[0][c]
            for q in range(1, len(rows)): x = pick(more(j, q - 0.5), x, rows[q][c])
            return x
        return store(grid(sides + 1, len(rows), lambda i, j: on_line(at(j, 0), i / sides * 2 * math.pi, at(j, 1)), uv, smooth), "tint", tint)
    # Driftwood, seen where it bends.
    wood = along([(0.112 + 0.0118 * k, 0.0152 + 0.0016 * math.sin(k * 2.3)) for k in range(8)], 10, lambda i, j: WOOD(0.05 + i / 10 * 0.12, 0.2 + j * 0.05), drift)
    # Cord round the hand, turn by turn, thicker in the palm.
    turns = 11
    cords = []
    for k in range(turns * 3 + 1):
        s_ = 0.014 + 0.096 * k / (turns * 3)
        belly = 0.0166 + 0.0032 * math.sin(math.pi * (s_ - 0.014) / 0.096)
        cords.append((s_, belly + (0.0 if k % 3 == 0 else 0.0026)))
    wrap = along(cords, 12, lambda i, j: vec(0.783 + (j % 3) / 3 * 0.018, (i / 12 + floor(j / 3) * 0.37) * 0.16, 0), cord)
    def collar(s, r, wide, tint=steel):  # a turned ring round the middle line
        return along([(s - wide, r - 0.004), (s - wide, r), (s - wide * 0.6, r + 0.0022), (s - wide * 0.25, r + 0.0008), (s + wide * 0.25, r + 0.0008), (s + wide * 0.6, r + 0.0022), (s + wide, r), (s + wide, r - 0.004)], 14, WHITE, tint)
    collars = [collar(0.012, 0.0182, 0.0045), collar(0.111, 0.0182, 0.0055), collar(0.150, 0.0168, 0.0030, dark)]
    pommel = along([(-0.013, 0.0005), (-0.0125, 0.0075), (-0.009, 0.0135), (-0.003, 0.0178), (0.004, 0.0190), (0.009, 0.0175)], 14, WHITE, steel)
    # The head: a cup on the end of the line, looking forwards, and five talons that close round the ice.
    head = (0, 0.0, foot + straight + R)
    cup = one(lathe([(0.040, 0.0005), (0.040, 0.0165), (0.043, 0.0215), (0.049, 0.0235), (0.053, 0.0215), (0.057, 0.0225), (0.066, 0.0285), (0.070, 0.0290), (0.071, 0.0265), (0.064, 0.0190), (0.060, 0.0005)], 15, WHITE), head, (-math.pi / 2, 0.0, 0.0), None, steel)
    def talon():
        rows = [(0.044, 0.0150, 0.0050, 40), (0.058, 0.0235, 0.0062, 38), (0.072, 0.0320, 0.0066, 33), (0.086, 0.0385, 0.0060, 20), (0.102, 0.0425, 0.0053, 2), (0.118, 0.0410, 0.0045, -18), (0.133, 0.0345, 0.0034, -34), (0.144, 0.0255, 0.0020, -46), (0.151, 0.0180, 0.0004, -46)]
        def at(j, c):
            x = rows[0][c] if c < 3 else 0
            for q in range(1, len(rows)): x = pick(more(j, q - 0.5), x, rows[q][c])
            return x
        ways = [(math.cos(math.radians(r[3])), math.sin(math.radians(r[3]))) for r in rows]
        def way(j, c):
            x = ways[0][c]
            for q in range(1, len(rows)): x = pick(more(j, q - 0.5), x, ways[q][c])
            return x
        def skin(i, j):
            a = i / 7 * 2 * math.pi
            side, out = cos(a) * at(j, 2) * 0.8, sin(a) * at(j, 2) * (1.0 + 0.25 * sin(a))  # a ridge along its back
            return vec(side, at(j, 0) - way(j, 1) * out, at(j, 1) + way(j, 0) * out)
        return grid(8, len(rows), skin, WHITE)
    talons = [one(talon(), head, (0.0, k * 2 * math.pi / 5, 0.0), None, steel) for k in range(5)]
    solid.append(when(0, wood, wrap, *collars, pommel, cup, *talons))
    G.part("Shards")
    shard = lathe([(0.0, 0.62), (0.10, 0.96), (0.58, 1.0), (0.84, 0.60), (1.0, 0.0005)], 6, WHITE, None, False)
    def stands(at, to, thick, tint=(1, 1, 1)):
        a, b = vec(*at), vec(*to)
        return one(shard, a, axes(x=(0.02, 1, 0.01), z=unit(b - a)), vec(thick, thick, vfn("LENGTH", b - a)), tint)
    middle = (0, 0.056, 0.055)
    def leans(a, wide, far, thick, tint): return stands((0.010 * math.cos(a), middle[1], 0.055 + 0.010 * math.sin(a)), (wide * math.cos(a), far, 0.055 + wide * math.sin(a)), thick, tint)
    turn = math.pi / 2 + math.pi / 5  # between the talons
    ring_ = [leans(turn + k * 2 * math.pi / 5, w, y, t, c) for k, (w, y, t, c) in enumerate(((0.055, 0.165, 0.0125, (0.80, 0.94, 1.0)), (0.066, 0.140, 0.0110, (0.92, 1.0, 1.06)), (0.050, 0.178, 0.0120, (0.78, 0.92, 1.0)), (0.064, 0.146, 0.0115, (0.90, 1.0, 1.05)), (0.058, 0.158, 0.0105, (0.84, 0.96, 1.02))))]
    small = [leans(1.1 + k * 2.39996, 0.024 + 0.006 * math.sin(k * 3.1), 0.15 + 0.03 * math.sin(k * 5.3), 0.0075, (0.95, 1.05, 1.1)) for k in range(4)]
    # Frost that creeps back over the cup.
    creep = [stands((0.018 * math.cos(a), 0.054, 0.055 + 0.018 * math.sin(a)), (0.037 * math.cos(a), 0.040 + 0.008 * math.sin(3 * a), 0.055 + 0.037 * math.sin(a)), 0.0042, (1.05, 1.1, 1.15)) for a in (0.35, 1.7, 2.75, 4.0, 5.2)]
    solid.append(when(1, stands(middle, (0, 0.285, 0.055), 0.0215), *ring_, *small, *creep))
    G.part("Floe")
    n = 26
    reach = lambda i: 1.62 + 0.13 * sin(i * 2.4) + 0.09 * sin(i * 5.3 + 1.0)
    rows = ((0.0, 0.0, 0.0), (0.0, 0.62, 0.0), (0.012, 0.94, 0.0), (-0.05, 1.0, 0.0), (-0.16, 0.93, 0.5), (-0.36, 0.55, 1.0), (-0.5, 0.0, 0.0))
    def body(i, j):
        k = i % n
        def at(c):
            x = rows[0][c]
            for q in range(1, len(rows)): x = pick(more(j, q - 0.5), x, rows[q][c])
            return x
        a = i / n * 2 * math.pi
        r = reach(k) * at(1)
        return vec(cos(a) * r, sin(a) * r, at(0) + at(2) * 0.09 * sin(k * 3.7))
    around = []
    for k in range(9):
        a = k * 2.39996; r = 1.42 + 0.12 * math.sin(k * 5.1); high = 0.16 + 0.2 * (0.5 + 0.5 * math.sin(k * 3.3))
        around.append(stands((math.cos(a) * r, math.sin(a) * r, -0.08), (math.cos(a) * (r + 0.3 * high + 0.05), math.sin(a) * (r + 0.3 * high + 0.05), high), 0.05 + 0.03 * math.sin(k * 7.7)))
    solid.append(when(2, store(grid(n + 1, len(rows), lambda i, j: body(n - i, j), WHITE, False), "tint", (1, 1, 1)), *around))
    return finish(solid)

# ------------------------------------------------------------------ the plane with the banner

def build_plane():
    """Kind 0: a small biplane on floats, 1: its propeller, 2: the banner behind it. Nose to +Y.
    What flies where is told in WorldPlane.cs."""
    P = start("Beach Plane", [("Kind", "Int", 0, 0, 2), ("Colour", "Vector", (0.85, 0.10, 0.05)), ("Second", "Vector", (0.96, 0.90, 0.76))])
    when, solid = when_of(P["Kind"]), []
    one_, two = P["Colour"], P["Second"]
    dark, steel = (0.05, 0.05, 0.06), (0.45, 0.47, 0.50)
    ahead = (-math.pi / 2, 0.0, 0.0)  # what was made upwards, forwards
    flat = lambda thing: store(thing, "UVMap", WHITE(), "CORNER", "FLOAT2")
    box = lambda size, at, tint, turn=None: flat(one(block(vec(*size)), at, turn, None, tint))
    body = lambda rows, sides, at, tint, squash=1.0: one(lathe(rows, sides, WHITE, None, True, squash), at, ahead, None, tint)
    def wing(span, chord, thick, z, y, tint, rise=0.0, tips=0.0):
        """Round at its ends; rise: how much higher they are."""
        n = 11
        def at(i, j):
            a, u = i / 8 * 2 * math.pi, j / (n - 1) * 2 - 1
            wide = maxi(absolute(u) ** 6.0 * -1 + 1, 0.02) ** 0.5
            return vec(u * span * 0.5, cos(a) * chord * 0.5 * wide + y, sin(a) * thick * 0.5 * wide + z + absolute(u) * rise)
        g = grid(9, n, at, WHITE)
        edge = more(absolute(position().xyz[0]), span * 0.5 - tips)
        return store(g, "tint", pick(edge, vec(*tint) if isinstance(tint, tuple) else tint, two, "VECTOR"))
    G.part("Plane")
    hull = body([(-3.6, 0.0005), (-3.58, 0.09), (-2.6, 0.24), (-1.2, 0.44), (0.3, 0.56), (1.6, 0.56), (2.1, 0.50)], 12, (0, 0, 0), one_, 1.12)
    nose = body([(2.1, 0.50), (2.12, 0.58), (2.7, 0.56), (2.86, 0.44), (2.86, 0.0005)], 12, (0, 0, 0), steel)
    parts = [hull, nose, body([(-2.35, 0.292), (-2.1, 0.332), ], 12, (0, 0, 0), two, 1.12),
             wing(8.6, 1.35, 0.16, 1.22, 0.75, one_, 0.16, 0.85), wing(7.6, 1.25, 0.15, -0.36, 0.45, one_, 0.26, 0.75),
             wing(2.9, 0.85, 0.09, 0.10, -3.15, one_, 0.0, 0.35)]
    fin = grid(9, 5, lambda i, j: vec(sin(i / 8 * 2 * math.pi) * 0.05, cos(i / 8 * 2 * math.pi) * (0.52 - 0.075 * j) - 3.2 - 0.07 * j, j / 4 * 1.05 + 0.05), WHITE, True, True)
    parts += [store(fin, "tint", two), box((0.06, 0.62, 0.06), (0, -3.5, 1.1), one_)]
    for s in (-1, 1):
        for x, rise in ((2.9, 0.12), (0.55, 0.02)):
            for y in (0.95, 0.25): parts.append(flat(between((x * s, y - 0.1, -0.34 + 0.07 * x), (x * s, y + 0.2, 1.2 + rise * 0.8), 0.035, two, 5)))
        parts.append(flat(between((2.9 * s, 0.2, -0.1), (0.55 * s, 0.4, 1.2), 0.012, dark, 3)))
        parts.append(flat(between((2.9 * s, 0.4, 1.28), (0.55 * s, 0.2, -0.3), 0.012, dark, 3)))
        parts.append(body([(-2.3, 0.0005), (-2.25, 0.10), (-1.0, 0.27), (0.6, 0.31), (1.7, 0.24), (2.25, 0.06), (2.27, 0.0005)], 9, (0.95 * s, 0.35, -1.45), two))
        for y in (1.2, -0.4): parts.append(flat(between((0.95 * s, y, -1.25), (0.35 * s, y - 0.15, -0.35), 0.045, steel, 5)))
        parts.append(box((0.05, 0.8, 0.08), (0.52 * s, 1.55, 0.30), dark))
    # the hole it sits in, and a pane against the wind
    parts += [body([(-0.95, 0.0005), (-0.94, 0.30), (-0.2, 0.33), (-0.19, 0.0005)], 10, (0, 0, 0.42), dark, 0.75), box((0.62, 0.04, 0.32), (0, -0.02, 0.86), (0.55, 0.78, 0.85), (0.45, 0.0, 0.0))]
    solid.append(when(0, *parts))
    G.part("Propeller")
    solid.append(when(1, body([(0.0, 0.17), (0.16, 0.13), (0.27, 0.0005)], 10, (0, 0, 0), two),
        *[flat(one(block(vec(0.17, 0.05, 1.05)), (0, 0.08, 0.58 * s), (0.0, 0.0, 0.42 * s), None, (0.40, 0.22, 0.10))) for s in (-1, 1)],
        *[box((0.18, 0.055, 0.18), (0, 0.08, 1.16 * s), (0.95, 0.62, 0.06), (0.0, 0.0, 0.42 * s)) for s in (-1, 1)]))
    G.part("Banner")
    long_, tall, hang = 15.0, 1.9, 0.05
    wave = lambda y: sin(y * 0.85) * 0.22
    cloth = lambda flip: grid(31, 2, lambda i, j: vec(wave(i / 30 * -long_), i / 30 * -long_, (j - 0.5) * tall), WHITE, True, flip)
    fabric = [store(cloth(f), "tint", (0.98, 0.95, 0.88)) for f in (False, True)]
    for s in (-1, 1):
        n = G.node("GeometryNodeStringToCurves")
        for what, value in (("String", "NO COCONUTS, PLEASE!"), ("Size", 1.2), ("Align X", "Center"), ("Align Y", "Middle")): n.inputs[what].default_value = value
        lines = S(G.node("GeometryNodeRealizeInstances", S(n.outputs[0])).outputs[0])
        lines = S(G.node("GeometryNodeSetSplineResolution", lines, None, 2).outputs[0])
        f = G.node("GeometryNodeFillCurve", lines)
        text = S(f.outputs[0])
        px, py, _ = position().xyz
        y = px * s - long_ / 2 - 0.1
        text = place(text, vec(wave(y) + 0.05 * s, y, py))
        text = store(store(text, "UVMap", WHITE(), "CORNER", "FLOAT2"), "tint", vec(*(0.85, 0.10, 0.05)) if not isinstance(one_, S) else one_)
        fabric.append(smooth(text, False))
        fabric += [flat(between((0, 0.02, tall / 2 * s), (0, 3.4, 0.05 * s), 0.018, dark, 3))]
    fabric.append(flat(between((0, 0, -tall / 2 - 0.1), (0, 0, tall / 2 + 0.1), 0.045, (0.6, 0.45, 0.3), 5)))
    solid.append(when(2, *fabric))
    return finish(solid)

PROPS = {
    "Plane": ("Beach Plane", {"Kind": 0}),
    "Plane propeller": ("Beach Plane", {"Kind": 1}),
    "Plane banner": ("Beach Plane", {"Kind": 2}),
    "Chest": ("Beach Treasure", {"Kind": 0}),
    "Chest lid": ("Beach Treasure", {"Kind": 1}),
    "Gold": ("Beach Treasure", {"Kind": 2}),
    "Bottle": ("Beach Treasure", {"Kind": 3}),
    "Frost grip": ("Beach Frost", {"Kind": 0}),
    "Frost shards": ("Beach Frost", {"Kind": 1}),
    "Ice floe": ("Beach Frost", {"Kind": 2}),
    "Sea sign": ("Beach Board", {"High": 2.1, "Panel": 1}),
    "Tool board": ("Beach Board", {"Width": 2.5, "Low": 0.8, "High": 1.92, "Planks": 5, "Shelf": 0.34, "Pegs": 3, "Peg Height": 1.37, "Peg Rows": 0.22, "Seed": 5}),
    "Button plus": ("Beach Button", {"Sign": 2, "Colour": (0.05, 0.42, 0.38)}),
    "Button minus": ("Beach Button", {"Sign": 1, "Colour": (0.80, 0.22, 0.12)}),
    "Button reset": ("Beach Button", {"Width": 0.3, "Colour": (0.88, 0.50, 0.08)}),
    "Button glow": ("Beach Button", {"Width": 0.152, "Height": 0.152, "Corner": 0.055, "Depth": 0.02, "Plain": True, "Colour": (0.5, 1.6, 1.7)}),
    "Button glow wide": ("Beach Button", {"Width": 0.322, "Height": 0.152, "Corner": 0.055, "Depth": 0.02, "Plain": True, "Colour": (0.5, 1.6, 1.7)}),
    "Bench": ("Beach Bench", {}),
    "Jetty": ("Beach Jetty", {"Seed": 3}),
    "Hammock": ("Beach Hammock", {}),
    "Shovel": ("Beach Tool", {"Kind": 0}),
    "Stick": ("Beach Tool", {"Kind": 1}),
    "Sand pail": ("Beach Tool", {"Kind": 2}),
    "Water pail": ("Beach Tool", {"Kind": 2, "Colour": (0.02, 0.17, 0.62), "Filling": (0.03, 0.28, 0.33)}),
    "Trowel": ("Beach Tool", {"Kind": 3}),
    "Water wand": ("Beach Tool", {"Kind": 4}),
    "Rake": ("Beach Tool", {"Kind": 5}),
    "Castle mould": ("Beach Tool", {"Kind": 6}),
    "Round mould": ("Beach Tool", {"Kind": 8}),
    "Wall mould": ("Beach Tool", {"Kind": 9}),
    "Gate mould": ("Beach Tool", {"Kind": 10}),
    "Sling pouch": ("Beach Tool", {"Kind": 11}),
    "Staff": ("Beach Tool", {"Kind": 13}),
    "Pistol orange": ("Beach Gun", {"Kind": 0}),
    "Pistol green": ("Beach Gun", {"Kind": 0, "Colour": (0.22, 0.62, 0.04), "Second": (0.30, 0.06, 0.50)}),
    "Pistol pink": ("Beach Gun", {"Kind": 0, "Colour": (0.90, 0.06, 0.26), "Second": (0.98, 0.62, 0.03)}),
    "Soaker orange": ("Beach Gun", {"Kind": 1}),
    "Soaker green": ("Beach Gun", {"Kind": 1, "Colour": (0.22, 0.62, 0.04), "Second": (0.30, 0.06, 0.50)}),
    "Soaker pink": ("Beach Gun", {"Kind": 1, "Colour": (0.90, 0.06, 0.26), "Second": (0.98, 0.62, 0.03)}),
    "Gun rack": ("Beach Gun", {"Kind": 2, "Seed": 6}),
    "Beach ball": ("Beach Toy", {"Kind": 0}),
    "Swim ring": ("Beach Toy", {"Kind": 1}),
    "Swim ring teal": ("Beach Toy", {"Kind": 1, "Colour": (0.02, 0.45, 0.48)}),
    "Surfboard": ("Beach Toy", {"Kind": 2, "Colour": (0.02, 0.42, 0.50)}),
    "Surfboard short": ("Beach Toy", {"Kind": 6, "Colour": (0.92, 0.16, 0.07), "Second": (1.0, 0.78, 0.36)}),
    "Surfboard long": ("Beach Toy", {"Kind": 7, "Colour": (0.98, 0.62, 0.05), "Second": (0.96, 0.92, 0.82)}),
    "Pearl bowl": ("Beach Toy", {"Kind": 8}),
    "Coconut": ("Beach Toy", {"Kind": 3}),
    "Can": ("Beach Toy", {"Kind": 4}),
    "Can teal": ("Beach Toy", {"Kind": 4, "Colour": (0.02, 0.42, 0.42)}),
    "Throwing ring": ("Beach Toy", {"Kind": 5}),
    "Net": ("Beach Game", {"Kind": 0}),
    "Can stall": ("Beach Game", {"Kind": 1}),
    "Throwing table": ("Beach Game", {"Kind": 2, "Seed": 4}),
    "Ring pegs": ("Beach Game", {"Kind": 3}),
    "Dune grass": ("Beach Nature", {"Kind": 0, "Seed": 3}),
    "Dune plant": ("Beach Nature", {"Kind": 1, "Seed": 5}),
    "Shell": ("Beach Nature", {"Kind": 2}),
    "Starfish": ("Beach Nature", {"Kind": 3, "Colour": (0.75, 0.22, 0.07)}),
    "Driftwood": ("Beach Nature", {"Kind": 4}),
    "Campfire": ("Beach Fire", {"Seed": 4}),
    "Shore": ("Beach Nature", {"Kind": 6, "Seed": 4}),
    "Great island": ("Beach Nature", {"Kind": 7, "Seed": 1}),
    "Far island": ("Beach Nature", {"Kind": 5, "Seed": 2}),
    "Far island low": ("Beach Nature", {"Kind": 5, "Seed": 6}),
    "Reef staghorn": ("Beach Reef 0", {"Colour": (0.62, 0.30, 0.10), "Second": (1.0, 0.86, 0.55)}),
    "Reef table": ("Beach Reef 1", {"Colour": (0.30, 0.36, 0.20), "Second": (0.80, 0.85, 0.55)}),
    "Reef brain": ("Beach Reef 2", {"Colour": (0.22, 0.26, 0.10), "Second": (0.72, 0.70, 0.30)}),
    "Reef sponge": ("Beach Reef 3", {"Colour": (0.85, 0.42, 0.05)}),
    "Reef fan": ("Beach Reef 4", {"Colour": (0.36, 0.04, 0.20), "Second": (0.86, 0.16, 0.42)}),
    "Reef kelp": ("Beach Reef 5", {"Seed": 3, "Colour": (0.10, 0.13, 0.03), "Second": (0.42, 0.40, 0.08)}),
    "Reef grass": ("Beach Reef 6", {"Seed": 4, "Colour": (0.05, 0.12, 0.04), "Second": (0.20, 0.42, 0.10)}),
    "Reef anemone": ("Beach Reef 7", {"Colour": (0.42, 0.16, 0.36), "Second": (0.98, 0.80, 0.90)}),
    "Reef clam": ("Beach Reef 8", {"Colour": (0.03, 0.16, 0.42), "Second": (0.10, 0.80, 0.75)}),
    "Reef lid": ("Beach Reef 9", {}),
    "Reef pearl": ("Beach Reef 10", {}),
    "Reef boulder": ("Beach Reef 11", {"Seed": 2, "Colour": (0.20, 0.17, 0.16), "Second": (0.52, 0.38, 0.36)}),
    "Reef boulder two": ("Beach Reef 11", {"Seed": 7, "Colour": (0.18, 0.17, 0.18), "Second": (0.48, 0.42, 0.33)}),
    "Reef arch": ("Beach Reef 12", {"Colour": (0.18, 0.16, 0.17), "Second": (0.55, 0.36, 0.38)}),
    "Reef butterfly fish": ("Beach Reef 13", {"Colour": (1.0, 0.72, 0.05), "Second": (1.0, 0.95, 0.80)}),
    "Reef slim fish": ("Beach Reef 14", {"Colour": (0.05, 0.22, 0.55), "Second": (0.72, 0.85, 0.92)}),
    "Reef turtle": ("Beach Reef 15", {"Colour": (0.12, 0.08, 0.03), "Second": (0.52, 0.38, 0.14)}),
    "Reef manta": ("Beach Reef 16", {}),
    "Reef marker": ("Beach Reef 17", {}),
}

def make_props(kinds=None):
    """kinds: only these generators and what is made with them; without it everything, the huts too."""
    if not kinds: make_all()
    builders = {"Beach Board": build_board, "Beach Button": build_button, "Beach Bench": build_bench, "Beach Hammock": build_hammock, "Beach Jetty": build_jetty, "Beach Tool": build_tool, "Beach Toy": build_toy, "Beach Game": build_game, "Beach Nature": build_nature, "Beach Fire": build_fire, "Beach Treasure": build_treasure, **{f"Beach Reef {k}": (lambda k=k: build_reef(k)) for k in range(18)}, "Beach Frost": build_frost, "Beach Plane": build_plane, "Beach Gun": build_gun}
    trees = {name: build() for name, build in builders.items() if not kinds or name in kinds}
    home = bpy.data.collections.get("Beach props") or bpy.data.collections.new("Beach props")
    if home.name not in bpy.context.scene.collection.children: bpy.context.scene.collection.children.link(home)
    made, x = {}, 0.0
    for name, (kind, values) in PROPS.items():
        o = bpy.data.objects.get(name)
        if not o:
            o = bpy.data.objects.new(name, bpy.data.meshes.new(name)); home.objects.link(o)
        wide = {"Beach Board": 3.2, "Beach Bench": 2.8, "Beach Hammock": 4.6, "Beach Jetty": 3.0, "Beach Game": 5.6, "Beach Nature": 2.6, "Beach Fire": 4.2, "Beach Toy": 1.2, "Beach Gun": 3.0, "Beach Treasure": 1.1, "Beach Plane": 16.0, **{f"Beach Reef {k}": 3.4 for k in range(18)}}.get(kind, 0.5)
        o.location = (x + wide / 2, -9, 0 if wide > 1 else 1.0)
        x += wide
        if kind not in trees: continue
        o.modifiers.clear()
        m = o.modifiers.new(kind, "NODES"); m.node_group = trees[kind]
        set_inputs(m, values)
        made[name] = o
    bpy.context.view_layer.update()
    return made
