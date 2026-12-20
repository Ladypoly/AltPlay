"""Clouds for the sky, tileable: r how thick, g how much light gets there, b stars. Run: python make_clouds.py <file.png>  (needs numpy)"""
import sys, zlib, struct
import numpy as np
n = 512; rng = np.random.default_rng(11)
f = np.fft.fftfreq(n)[:, None], np.fft.rfftfreq(n)[None]
k = np.hypot(*f) * n; k[0, 0] = 1
def field(lo, tilt):
    x = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((n, n))) * k ** -tilt * (k >= lo), (n, n)); return x / x.std()
soft = lambda x, s: np.fft.irfft2(np.fft.rfft2(x) * np.exp(-2 * (np.pi * s * np.hypot(*f)) ** 2), (n, n))
puffs = -np.abs(field(5, 1.7)); puffs = (puffs - puffs.mean()) / puffs.std()      # rounded heaps
x = 0.75 * field(2, 1.9) + 0.45 * puffs + 0.12 * field(20, 1.2)
rank = np.empty(n * n); rank[np.argsort(x.ravel())] = np.linspace(0, 1, n * n); thick = rank.reshape(n, n)  # evenly spread: a limit is a share of the sky
# The sun stands towards (0.6, -0.8): less light where there is more cloud on that side.
shade = sum(np.roll(thick, (round(0.8 * d), round(-0.6 * d)), (0, 1)) for d in (4, 9, 16, 26)) / 4
light = np.clip(0.62 + 1.3 * (soft(thick, 2) - soft(shade, 3)) - 0.35 * np.clip(thick - 0.7, 0, 1), 0, 1)
stars = np.zeros((n, n))
for _ in range(420): stars[tuple(rng.integers(0, n, 2))] = rng.uniform(0.25, 1) ** 2
stars = np.clip(soft(stars, 0.55) * 2.2, 0, 1)
px = (np.dstack([thick, light, stars]) * 255 + 0.5).astype(np.uint8)
raw = b"".join(b"\0" + r.tobytes() for r in px)
part = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
open(sys.argv[1], "wb").write(b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", n, n, 8, 2, 0, 0, 0)) + part(b"IDAT", zlib.compress(raw, 9)) + part(b"IEND", b""))
