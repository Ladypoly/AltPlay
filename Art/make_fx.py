"""One small sheet of pictures for effects: Assets/QuestWater/Textures/Fx.png, 512 x 256, eight cells of 128.
Upper row: three puffs of smoke, a wisp of mist. Lower row: a fireball, two splashes, a broken coconut shell.
RGB is light on it (white where it is brightest), A how much it covers. Lit from above, so turn them only a little.
Usage: python make_fx.py <out.png>"""
import sys
import numpy as np
from PIL import Image
CELL, FINE = 128, 4
N = CELL * FINE
yy, xx = np.mgrid[0:N, 0:N]
X, Y = (xx + 0.5) / N * 2 - 1, 1 - (yy + 0.5) / N * 2                         # -1 to 1, up is up
step = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
f = np.fft.fftfreq(N); FAR = f[:, None] ** 2 + f[None] ** 2
blur = lambda v, s: np.fft.ifft2(np.fft.fft2(v) * np.exp(-2 * np.pi ** 2 * FAR * s * s)).real

def cloud(rng, power=1.7, low=2.0):
    """Noise of all sizes, 0 to 1 in the main."""
    r = np.sqrt(FAR) * N
    n = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) / np.maximum(r, low) ** power).real
    return np.clip((n - n.mean()) / n.std() * 0.22 + 0.5, 0, 1)

def puff(seed, balls=46, wide=0.50, big=(0.16, 0.34)):
    """A heap of balls, each lit from above, with ragged edges."""
    rng = np.random.default_rng(seed); high = np.full((N, N), -1.0); nx, ny = np.zeros((N, N)), np.zeros((N, N))
    wx, wy = (cloud(rng) - 0.5) * 0.30, (cloud(rng) - 0.5) * 0.30
    for _ in range(balls):
        a, d, r = rng.uniform(0, 2 * np.pi), wide * rng.random() ** 0.55, rng.uniform(*big)
        cx, cy, cz = np.cos(a) * d, np.sin(a) * d, 0.35 * (1 - d / wide) + 0.25 * rng.random()
        px, py = X + wx - cx, Y + wy - cy; z2 = r * r - px * px - py * py; z = cz + np.sqrt(np.maximum(z2, 0)); on = (z2 > 0) & (z > high)
        high[on] = z[on]; nx[on] = px[on] / r; ny[on] = py[on] / r
    inside = (high > -0.9).astype(float)
    nz = np.sqrt(np.clip(1 - nx ** 2 - ny ** 2, 0, 1)); light = np.clip(0.55 * ny + 0.25 * nx + 0.55 * nz, 0, 1)
    light = blur(light * inside, 5) / np.maximum(blur(inside, 5), 1e-3)
    dents = np.clip(1 + 1.7 * (blur(high * inside, 6) - blur(high * inside, 34)), 0.5, 1.3)
    light = np.clip((0.40 + 0.72 * light) * dents * (0.88 + 0.24 * cloud(rng)), 0, 1)
    round_ = 1 - step(0.62, 0.97, np.hypot(X, Y))
    solid = blur(inside, 26)                                                    # thick in the middle, ragged at the edge
    cover = np.clip(blur(inside, 9) * (0.30 + 0.75 * cloud(rng)) + 0.75 * step(0.55, 1.0, solid), 0, 1) * round_
    return np.dstack([light] * 3 + [cover])

def mist(seed):
    rng = np.random.default_rng(seed); r = np.hypot(X, Y * 1.25)
    c = np.clip((cloud(rng, 1.9) - 0.30) * 2.1, 0, 1) * (1 - step(0.25, 0.95, r))
    return np.dstack([0.80 + 0.20 * step(-0.6, 0.6, Y)] * 3 + [np.clip(c, 0, 1)])

def fire(seed):
    p = puff(seed, 60, 0.46, (0.12, 0.30)); rng = np.random.default_rng(seed + 1)
    hot = np.clip(1.25 - 1.25 * np.hypot(X, Y) + 0.9 * (p[..., 0] - 0.6) + 0.8 * (cloud(rng) - 0.5), 0, 1)
    ramp = np.array([[0.10, 0.05, 0.04], [0.55, 0.10, 0.02], [1.0, 0.36, 0.04], [1.0, 0.74, 0.20], [1.0, 0.97, 0.80]])
    rgb = np.dstack([np.interp(hot, np.linspace(0, 1, 5), ramp[:, c]) for c in range(3)])
    return np.dstack([rgb, p[..., 3]])

def splash(seed, jets=54, lean=0.62):
    """Jets of water thrown up from the middle of the lower edge, each breaking up into drops."""
    rng = np.random.default_rng(seed); d = np.zeros((N, N))
    def spot(x, y, r, much):
        i0, i1, j0, j1 = (int(v) for v in ((x - 3 * r + 1) * N / 2, (x + 3 * r + 1) * N / 2 + 1, (1 - y - 3 * r) * N / 2, (1 - y + 3 * r) * N / 2 + 1))
        i0, j0, i1, j1 = max(i0, 0), max(j0, 0), min(i1, N), min(j1, N)
        if i0 < i1 and j0 < j1: d[j0:j1, i0:i1] += much * np.exp(-((X[j0:j1, i0:i1] - x) ** 2 + (Y[j0:j1, i0:i1] - y) ** 2) / (r * r))
    for _ in range(jets):
        a = rng.normal(0, lean * 0.42); pace = rng.uniform(1.15, 1.85) * (1 - 0.35 * abs(a)); vx, vy = np.sin(a) * pace, np.cos(a) * pace
        x0, till, r = rng.normal(0, 0.10), rng.uniform(0.45, 1.0), rng.uniform(0.016, 0.050)
        for u in np.linspace(0, till, 90):
            x, y = x0 + vx * u * 0.62, -0.93 + vy * u - 0.62 * u * u
            thin = r * (1.15 - 0.75 * u / till)
            if u > 0.55 * till and rng.random() < 0.55: x, y, thin = x + rng.normal(0, 0.035), y + rng.normal(0, 0.035), thin * rng.uniform(0.35, 0.8)
            spot(x, y, thin, 0.30)
    for _ in range(90):
        a, q = rng.normal(0, 0.62), rng.uniform(0.35, 1.65); spot(np.clip(np.sin(a) * q * 0.72, -0.92, 0.92), min(-0.93 + np.cos(a) * q, 0.90), rng.uniform(0.007, 0.018), 1.6)
    for _ in range(60): spot(rng.normal(0, 0.26), -0.90 + 0.10 * rng.random(), rng.uniform(0.04, 0.10), 0.35)  # the foot foams
    cover = 1 - np.exp(-1.5 * d); body = 1 - np.exp(-0.5 * blur(d, 3))
    light = np.clip(0.86 + 0.55 * (body - np.roll(body, int(0.025 * N), 0)), 0.62, 1)
    cover *= step(-1.0, -0.86, Y) * (1 - step(0.86, 0.97, np.abs(X)))
    return np.dstack([light * 0.95, light * 0.985, light, cover])

def shell(seed):
    """Half a shell seen from the side: husk, a white rim, the hollow."""
    rng = np.random.default_rng(seed); x, y = X * 1.18, Y * 1.18 + 0.08; edge = 0.10 * (cloud(rng, 1.5) - 0.5) + 0.05 * np.sin(x * 23)
    husk = (np.hypot(x, y) < 0.86) & (y < 0.16 + edge * 1.4 - 0.22 * (x * x))
    rim_, hollow = np.hypot(x, (y - 0.02) * 3.1) < 0.84, np.hypot(x, (y - 0.02) * 3.7) < 0.66
    lit = np.clip(0.55 + 0.6 * (y + 0.6) - 0.25 * x + 0.5 * (cloud(np.random.default_rng(seed + 1), 1.0) - 0.5), 0.25, 1)
    rgb = np.array([0.42, 0.25, 0.13]) * lit[..., None]; rgb = np.where(rim_[..., None], np.array([0.98, 0.95, 0.88]), rgb); rgb = np.where(hollow[..., None], np.array([0.80, 0.77, 0.70]) * (0.75 + 0.3 * step(0.2, -0.2, y))[..., None], rgb)
    return np.dstack([rgb, blur((husk | rim_).astype(float), 1.5)])

rows = [[puff(3), puff(8, 38, 0.52), puff(21, 54, 0.46, (0.12, 0.30)), mist(5)], [fire(12), splash(4), splash(9, 44, 0.85), shell(2)]]
def small(c):
    """Down to its size, with the colour of what is covered spread into what is not, so that no dark seam shows."""
    c = np.clip(c, 0, 1); a = c[..., 3:]; box = lambda v: v.reshape(CELL, FINE, CELL, FINE, -1).mean((1, 3))
    wide = np.dstack([blur(c[..., k] * a[..., 0], 24) for k in range(3)]) / np.maximum(blur(a[..., 0], 24), 1e-3)[..., None]
    A = box(a); rgb = np.where(A > 0.02, box(c[..., :3] * a) / np.maximum(A, 1e-3), box(np.clip(wide, 0, 1)))
    m = np.minimum(np.minimum(np.arange(CELL), np.arange(CELL)[::-1]) / 5.0, 1); return np.dstack([rgb, A[..., 0] * m[:, None] * m[None]])
sheet = np.concatenate([np.concatenate([small(c) for c in row], 1) for row in rows], 0)
Image.fromarray((np.clip(sheet, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(sys.argv[1])
