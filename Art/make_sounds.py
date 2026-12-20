"""Every sound of the beach, made from noise and sines: nothing recorded, nothing to license.
Run: python make_sounds.py <folder>   (needs numpy, e.g. the Python that comes with Blender)
Noise is shaped over the whole clip by FFT and envelopes wrap round, so the loops have no seam."""
import sys, wave
import numpy as np
R = 32000
rng = np.random.default_rng(7)

def noise(sec, lo, hi, tilt=0.0):
    """Loopable noise between two frequencies with soft edges, falling by tilt dB an octave; rms 1."""
    n = int(sec * R); f = np.fft.rfftfreq(n, 1 / R); f[0] = 1
    gain = 1 / (1 + (lo / f) ** 4) / (1 + (f / hi) ** 4) * (f / lo) ** (-tilt / 6.02)
    x = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * gain, n)
    return x / np.sqrt((x ** 2).mean())
def times(sec): return np.arange(int(sec * R)) / R
def swell(sec, at, rise, fall):
    """Comes up within rise and dies away within fall, wrapping round the end of the loop."""
    t = (times(sec) - at + rise) % sec
    return np.where(t < rise, np.sin(np.minimum(t / rise, 1) * np.pi / 2) ** 2, np.exp(-(t - rise) / fall) * np.clip((sec - t) / (0.1 * sec), 0, 1))
def wobble(sec, lo, hi, low=0.0):
    w = noise(sec, lo, hi); w = (w - w.min()) / (w.max() - w.min())
    return low + (1 - low) * w
def put(x, piece, at, gain=1.0):
    i = (int(at * R) + np.arange(len(piece))) % len(x)
    np.add.at(x, i, piece * gain)
def drop(f, sec, rise):
    """A bubble: a short sine going up."""
    t = times(sec); return np.sin(2 * np.pi * (f * t + 0.5 * rise * f / sec * t * t)) * np.exp(-t * 5 / sec) * np.minimum(t / 0.002, 1)
def bubbles(sec, count, lo, hi):
    x = np.zeros(int(sec * R))
    for _ in range(count):
        f = np.exp(rng.uniform(np.log(lo), np.log(hi)))
        put(x, drop(f, rng.uniform(8, 22) / f + 0.008, rng.uniform(0.1, 0.5)), rng.uniform(0, sec), rng.uniform(0.2, 1) * (lo / f) ** 0.3)
    return x / np.sqrt((x ** 2).mean())

def surf(sec, waves):
    far = noise(sec, 70, 500, 5) * 0.10 + noise(sec, 400, 2500, 4) * 0.035
    roar, crash, hiss, fizz = noise(sec, 60, 420, 4), noise(sec, 300, 3600, 2), noise(sec, 1500, 8000, 2), bubbles(sec, int(60 * sec), 1200, 5000)
    x = far * wobble(sec, 0.05, 0.3, 0.6)
    for at, big in waves:
        x += big * (roar * swell(sec, at, 2.4, 1.2) * 0.12 + crash * swell(sec, at + 0.5, 1.1, 0.9) * 0.22
                    + hiss * swell(sec, at + 1.8, 1.6, 2.1) * 0.13 + fizz * swell(sec, at + 3.2, 1.8, 2.0) * 0.022)
    return x
def gull(cries, pitch):
    out = np.zeros(int((0.42 * cries + 1.6) * R))
    for c in range(cries):
        sec = 0.36 if c else 0.5
        t = times(sec); u = t / sec
        f = pitch * (0.78 + 0.5 * np.sin(np.pi * np.minimum(u * 1.5, 1)) ** 0.8 - 0.25 * u) * (1 - 0.02 * c)
        ph = 2 * np.pi * np.cumsum(f) / R + 0.5 * np.sin(2 * np.pi * 38 * t)
        y = sum(np.sin(k * ph) * g for k, g in ((1, 0.6), (2, 1.0), (3, 0.55), (4, 0.28), (5, 0.12)))
        y *= np.sin(np.pi * u) ** 0.5 * (1 - 0.06 * c)
        put(out, y, c * 0.42)
    dry = out.copy()
    for d, g in ((0.11, 0.25), (0.23, 0.16), (0.41, 0.09), (0.67, 0.05)): out += np.roll(dry, int(d * R)) * g
    s = np.fft.rfft(out); fr = np.fft.rfftfreq(len(out), 1 / R)
    return np.fft.irfft(s / (1 + (fr / 4200) ** 4), len(out))  # far away: the top is gone
def gulls():
    x = np.zeros(int(71 * R))
    for at, cries, pitch, gain in ((4, 5, 1050, 0.8), (9.5, 2, 1180, 0.4), (27, 3, 960, 0.6), (44, 6, 1120, 1.0), (46.2, 3, 990, 0.45), (61, 1, 1080, 0.5)): put(x, gull(cries, pitch), at, gain)
    return x
def hit(sec, parts, knock=0.0):
    t = times(sec)
    x = sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, d, g in parts)
    return (x + knock * noise(sec, 800, 5000) * np.exp(-t / 0.004)) * np.minimum(t / 0.0006, 1) * np.clip((sec - t) / 0.02, 0, 1)
def burst(sec, x, rise, fall): 
    t = times(sec); return x * np.minimum(t / rise, 1) * np.exp(-np.maximum(t - rise, 0) / fall) * np.clip((sec - t) / 0.03, 0, 1)
def step_sand():
    return burst(0.38, noise(0.38, 250, 2600, 3), 0.03, 0.055) + 0.5 * np.roll(burst(0.38, noise(0.38, 900, 6000, 2) * wobble(0.38, 30, 200), 0.04, 0.06), int(0.07 * R))
def step_water():
    return burst(0.75, noise(0.75, 200, 3200, 3), 0.05, 0.13) + burst(0.75, bubbles(0.75, 90, 400, 2600), 0.12, 0.2) * 0.7
def arm():
    sec = 3.35
    up = burst(sec, noise(sec, 80, 4500, 3), 0.1, 0.5) + 0.5 * burst(sec, bubbles(sec, 500, 250, 2500), 0.25, 0.8)
    t = times(sec); rise = np.exp(-((t - 1.75) / 0.28) ** 2)                # the throw is at 1.6 s
    f = np.clip(250 + 1500 * rise, 250, None); low, band, out = 0.0, 0.0, np.zeros(len(t)); n = rng.standard_normal(len(t))
    for i in range(len(t)):                                                  # a band that sweeps up and down again
        k = 2 * np.sin(np.pi * f[i] / R); low += k * band; band += k * (n[i] - low - 0.5 * band); out[i] = band
    return up + 1.5 * out * rise + 0.4 * noise(sec, 40, 130) * np.exp(-((t - 0.6) / 0.5) ** 2)

SOUNDS = {                                                                    # name: samples, peak in dB
    "Surf A": (lambda: surf(26, ((3, 1.0), (10.5, 0.7), (17, 1.1), (22.5, 0.55))), -3),
    "Surf B": (lambda: surf(35, ((2, 0.8), (9, 1.1), (15.5, 0.6), (23, 0.95), (30, 0.7))), -3),
    "Gulls": (gulls, -5),
    "Palm": (lambda: noise(17, 1800, 9000, 2) * wobble(17, 0.08, 0.35, 0.12) ** 1.6 * wobble(17, 4, 25, 0.5) + 0.25 * noise(17, 200, 900, 5) * wobble(17, 0.08, 0.3, 0.2), -6),
    "Scrape": (lambda: noise(3, 500, 6500, 3) * (0.35 + wobble(3, 25, 160) ** 2 * 1.6), -4),
    "Sand falls": (lambda: noise(3, 1600, 9500, 2) * (0.6 + 0.8 * wobble(3, 40, 300) ** 2), -5),
    "Water pours": (lambda: noise(4, 350, 5200, 4) * wobble(4, 2, 12, 0.6) * 0.5 + bubbles(4, 900, 350, 2600) * 0.8, -4),
    "Water stirs": (lambda: noise(4, 200, 3200, 4) * wobble(4, 1.5, 6, 0.3) * 0.6 + bubbles(4, 420, 300, 2000) * 0.7, -4),
    "Step sand": (step_sand, -5), "Step water": (step_water, -4),
    "Click": (lambda: hit(0.16, ((620, 0.022, 1.0), (1480, 0.012, 0.6), (2650, 0.006, 0.35)), 0.15), -4),
    "Arm": (arm, -2),
    "Ball": (lambda: hit(0.3, ((148, 0.05, 1.0), (262, 0.03, 0.5), (510, 0.014, 0.25)), 0.10), -4),
    "Can": (lambda: hit(0.5, ((1180, 0.05, 0.8), (2310, 0.07, 0.7), (3470, 0.05, 0.5), (5230, 0.03, 0.35), (430, 0.02, 0.8)), 0.3), -5),
    "Knock": (lambda: hit(0.2, ((410, 0.02, 1.0), (890, 0.012, 0.6), (1650, 0.006, 0.3)), 0.2), -4),
    "Rain": (lambda: noise(9, 900, 9000, 2) * wobble(9, 0.2, 2, 0.75) + 0.5 * bubbles(9, 1500, 900, 4200), -6),
    "Thunder": (lambda: burst(7, noise(7, 28, 260, 5), 0.05, 1.5) * wobble(7, 0.8, 5, 0.25) + 0.5 * np.roll(burst(7, noise(7, 25, 170, 5), 0.6, 1.4), int(0.9 * R)) * np.clip(times(7) - 0.9, 0, 1) * np.clip((7 - times(7)) / 0.5, 0, 1), -2),
}
LOOPS = {"Surf A", "Surf B", "Gulls", "Palm", "Scrape", "Sand falls", "Water pours", "Water stirs", "Rain"}
for name, (make, peak) in SOUNDS.items():
    x = make(); x = x - x.mean()
    x = np.tanh(x / np.percentile(np.abs(x), 99.9) * 0.9)                    # tames single peaks
    x *= 10 ** (peak / 20) / np.abs(x).max()
    with wave.open(f"{sys.argv[1]}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
    seam = abs(x[0] - x[-1]) / np.abs(np.diff(x)).max()
    s = np.abs(np.fft.rfft(x)) ** 2; mid = np.fft.rfftfreq(len(x), 1 / R)[np.searchsorted(np.cumsum(s), s.sum() / 2)]
    print(f"{name:12s} {len(x)/R:5.1f} s  rms {20*np.log10(np.sqrt((x**2).mean())):6.1f} dB  middle {mid:5.0f} Hz  " + (f"seam {seam:.2f} of the largest step" if name in LOOPS else f"ends at {abs(x[-1]):.4f}"))
