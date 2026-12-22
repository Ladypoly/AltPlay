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

def great_wave():                                                            # comes for 27 s, is there for 8, and runs off
    sec = 46; t = times(sec)
    near = np.exp((np.minimum(t, 28) - 28) / 6.5)
    after = np.where(t > 34, np.exp(-(t - 34) / 4.5), 1.0)
    deep = noise(sec, 24, 170, 5) * wobble(sec, 0.6, 6, 0.3)
    roar = noise(sec, 150, 2400, 4) * wobble(sec, 1.5, 12, 0.35) * near ** 1.5
    crash = noise(sec, 300, 7000, 3) * np.exp(-np.clip(t - 28.5, 0, None) / 3.0) * (t > 27) * np.clip((t - 27) / 1.5, 0, 1)
    return (1.3 * deep * (0.12 + 0.88 * near) + 1.1 * roar + 0.9 * crash) * after * np.clip(t / 2, 0, 1) * np.clip((sec - t) / 1.5, 0, 1)

def horn():                                                                  # three blasts from the hut, before it is seen
    sec = 9; t = times(sec); out = np.zeros(len(t))
    for a in (0.1, 3.0, 5.9):
        on = np.clip((t - a) / 0.25, 0, 1) * np.clip((a + 2.3 - t) / 0.5, 0, 1); f = 176 * (1 + 0.03 * np.clip((t - a) / 0.4, 0, 1))
        ph = 2 * np.pi * np.cumsum(f) / R
        out += on * sum(np.sin(k * ph) / k ** 0.8 for k in range(1, 9)) * (1 + 0.1 * wobble(sec, 4, 9))
    return out

def cork():                                                                  # a pull, a pop, and paper
    x = np.zeros(int(1.1 * R)); put(x, burst(0.2, noise(0.2, 700, 2600, 3) * wobble(0.2, 40, 120), 0.15, 0.03), 0.0, 0.25)
    t = times(0.18); put(x, np.sin(2 * np.pi * np.cumsum(420 + 900 * np.exp(-t / 0.02)) / R) * np.exp(-t / 0.03), 0.2, 1.6)
    put(x, burst(0.7, noise(0.7, 1500, 9000, 2) * wobble(0.7, 12, 60) ** 2, 0.1, 0.25), 0.38, 0.35)
    return x

def treasure():                                                              # hinges, coins, and a small fanfare
    x = np.zeros(int(5.2 * R)); sec = 1.3; t = times(sec)
    put(x, burst(1.0, noise(1.0, 200, 3000, 4), 0.15, 0.35), 0.0, 0.9)
    f = 95 + 60 * t + 25 * np.sin(9 * t); ph = np.cumsum(f) / R
    put(x, (2 * (ph % 1) - 1) ** 3 * (0.4 + wobble(sec, 6, 25)) * np.clip(t / 0.1, 0, 1) * np.clip((sec - t) / 0.2, 0, 1), 0.7, 0.3)
    rng = np.random.default_rng(5)
    for k in range(46):
        a = rng.uniform(2300, 5200); put(x, hit(0.3, ((a, 0.05, 1.0), (a * 1.51, 0.04, 0.7), (a * 2.2, 0.02, 0.4)), 0.1), 1.2 + 1.9 * rng.random() ** 1.6, 0.05 + 0.16 * rng.random())
    for at, f, long in ((1.7, 392, 0.16), (1.88, 523.25, 0.16), (2.06, 659.25, 0.16), (2.24, 783.99, 0.42), (2.7, 659.25, 0.16), (2.88, 783.99, 1.5)):
        n = times(long + 0.25)
        for g in (f, f / 2):
            put(x, sum(np.sin(2 * np.pi * g * k * n) / k ** 1.3 * np.exp(-n * k * 0.5) for k in range(1, 8)) * np.clip(n / 0.02, 0, 1) * np.clip((long + 0.25 - n) / 0.25, 0, 1), at, 0.3)
    return x

def ice():                                                                   # water that freezes under the feet: hiss, and it crackles
    sec = 4; n = int(sec * R); x = noise(sec, 2500, 11000, 2) * wobble(sec, 3, 18, 0.55) * 0.55 + noise(sec, 250, 1300, 4) * wobble(sec, 2, 9, 0.4) * 0.4
    rng = np.random.default_rng(8)
    for k in range(260):
        a = rng.uniform(1400, 6500); c = hit(0.08, ((a, 0.006, 1.0), (a * 1.63, 0.004, 0.6)), 0.3); at = rng.integers(0, n)
        x[(at + np.arange(len(c))) % n] += c * 0.9 * rng.random() ** 2.5
    return x
def frost():                                                                 # and as it begins: a chime of glass, and a creak
    x = np.zeros(int(2.2 * R)); rng = np.random.default_rng(3)
    for k, f in enumerate((1046.5, 1318.5, 1568, 2093, 2637, 3136, 4186)):
        put(x, hit(1.5, ((f, 0.35, 1.0), (f * 2.76, 0.16, 0.45), (f * 5.4, 0.07, 0.25)), 0.02), 0.045 * k + 0.02 * rng.random(), 0.4 - 0.03 * k)
    put(x, burst(0.7, noise(0.7, 900, 9000, 2) * wobble(0.7, 20, 140) ** 2, 0.03, 0.16), 0.0, 1.1)
    return x

def shatter():                                                               # the crystal's end: a crack, a boom, splinters, and a shimmer that rises
    sec = 7; x = np.zeros(int(sec * R)); rng = np.random.default_rng(21); t = times(2.4)
    put(x, burst(0.5, noise(0.5, 900, 12000, 1), 0.002, 0.05), 0.0, 1.6)
    put(x, np.sin(2 * np.pi * np.cumsum(38 + 90 * np.exp(-t / 0.09)) / R) * np.exp(-t / 0.55) * np.clip((2.4 - t) / 0.3, 0, 1), 0.01, 1.3)
    for k in range(120):
        a = rng.uniform(1800, 8200); put(x, hit(0.5, ((a, 0.07, 1.0), (a * 1.47, 0.05, 0.6), (a * 2.09, 0.03, 0.4)), 0.12), 0.01 + 1.7 * rng.random() ** 2.2, 0.10 + 0.25 * rng.random() ** 2)
    for k in range(34):
        f = 523.25 * 2 ** ((0, 2, 4, 7, 9)[k % 5] / 12 + k // 5 * 0.5); f = f if f < 7000 else f / 2
        put(x, hit(1.6, ((f, 0.4, 1.0), (f * 2.76, 0.12, 0.3)), 0.0), 0.35 + 0.105 * k, 0.16)
    put(x, burst(5.5, noise(5.5, 3000, 11000, 2) * wobble(5.5, 5, 30, 0.3), 1.2, 1.5) * np.clip((5.5 - times(5.5)) / 0.8, 0, 1), 0.2, 0.22)
    return x

def below():                                                                 # under water: a deep hum that comes and goes, the reef's crackle, bubbles far off
    sec = 19; x = noise(sec, 45, 260, 6) * wobble(sec, 0.06, 0.3, 0.45) + 0.16 * noise(sec, 250, 900, 6) * wobble(sec, 0.1, 0.5, 0.2)
    for _ in range(260): put(x, burst(0.03, noise(0.03, 2200, 7000), 0.0008, 0.004), rng.uniform(0, sec), 0.05 * rng.random() ** 2)
    for a in (2.4, 6.9, 11.5, 15.8):
        for k in range(9): put(x, drop(rng.uniform(230, 620), rng.uniform(0.05, 0.11), 0.35), a + 0.09 * k + rng.uniform(0, 0.05), rng.uniform(0.10, 0.34))
    return x
def pearl():                                                                 # a pearl is taken: bubbles, and three soft bells upwards
    x = np.zeros(int(2.6 * R))
    for k in range(10): put(x, drop(rng.uniform(420, 1100), 0.07, 0.4), 0.02 * k + rng.uniform(0, 0.03), 0.25)
    for k, f in enumerate((587.33, 880.0, 1174.66, 1760.0)): put(x, hit(1.9, ((f, 0.5, 1.0), (f * 2.01, 0.25, 0.35), (f * 2.76, 0.10, 0.2)), 0.0), 0.08 + 0.10 * k, 0.5)
    return x

def plink():                                                                 # a pearl lands in the bowl
    x = np.zeros(int(1.6 * R)); put(x, hit(0.12, ((1900, 0.012, 1.0), (3300, 0.008, 0.6)), 0.15), 0.0, 0.5)
    put(x, hit(1.5, ((523.25, 0.40, 1.0), (1046.5, 0.30, 0.55), (1570, 0.16, 0.25), (2890, 0.05, 0.2)), 0.0), 0.002, 1.0)
    return x
def firework():                                                              # far off over the sea: a soft thump, then it crackles
    own = np.random.default_rng(31); sec = 3.0; x = np.zeros(int(sec * R)); t = times(1.4)
    put(x, np.sin(2 * np.pi * np.cumsum(48 + 70 * np.exp(-t / 0.06)) / R) * np.exp(-t / 0.22) * np.minimum(t / 0.004, 1), 0.0, 1.0)
    n = own.standard_normal(int(1.2 * R)); n = np.convolve(n, np.ones(24) / 24, "same"); put(x, n / np.abs(n).max() * np.exp(-times(1.2) / 0.16), 0.0, 0.8)
    for k in range(110): put(x, hit(0.05, ((own.uniform(1500, 5200), 0.004, 1.0),), 0.5), 0.35 + 1.9 * own.random() ** 1.3, 0.13 * own.random() ** 1.5)
    return x * np.minimum(1, (sec - times(sec)) / 0.4)
def party():                                                                 # eight bars for steel pan, bass, shaker and hand drum; our own tune, and it goes round
    own = np.random.default_rng(12); beat = 60 / 116; sec = 32 * beat; x = np.zeros(int(sec * R))
    f = lambda n: 440 * 2 ** ((n - 69) / 12)
    def pan(n, long): return hit(long, ((f(n), 0.32, 1.0), (f(n) * 2.003, 0.22, 0.55), (f(n) * 3.01, 0.09, 0.22), (f(n) * 4.02, 0.05, 0.10)), 0.01)
    def low(n):
        t = times(0.5); return (np.sin(2 * np.pi * f(n) * t) + 0.25 * np.sin(4 * np.pi * f(n) * t)) * np.exp(-t / 0.2) * np.minimum(t / 0.006, 1) * np.minimum((0.5 - t) / 0.05, 1)
    chords = ((48, 64, 67, 72), (53, 65, 69, 72), (55, 62, 67, 71), (48, 64, 67, 72), (45, 64, 69, 72), (53, 65, 69, 72), (55, 62, 65, 71), (48, 64, 67, 72))
    tune = ("0:79 .75:76 1.5:79 2:81 2.5:79 3:76", "0:77 .75:81 1.5:84 2.5:81 3:77", "0:79 .75:83 1.5:86 2:83 2.5:79 3:74", "0:76 .75:79 1.5:84 3:79",
            "0:84 .75:84 1.5:81 2:84 3:88", "0:86 .75:84 1.5:81 2.5:77 3:81", "0:83 .75:79 1.5:77 2:79 2.5:83 3:86", "0:84 .75:79 1.5:76 2:72")
    for bar in range(8):
        root, *three = chords[bar]; at = 4 * bar * beat
        for b in (0, 1.5, 3): put(x, low(root if b < 3 else root + 7 if root < 53 else root - 5), at + b * beat, 0.85)
        for b in (0.5, 1.5, 2.5, 3.5):
            for n in three: put(x, pan(n, 0.5), at + b * beat, 0.13)
        for one in tune[bar].split():
            b, n = one.split(":"); put(x, pan(int(n), 1.1), at + float(b) * beat, 0.55)
        for k in range(16):
            n = own.standard_normal(int(0.07 * R)); n = np.diff(n, prepend=0); put(x, n * np.exp(-times(0.07) / (0.022 if k % 4 == 2 else 0.010)), at + k * beat / 4, 0.055 if k % 4 == 2 else 0.03)
        for b, tone in ((0, 190), (0.75, 260), (1.5, 260), (2, 190), (2.75, 260), (3.25, 320), (3.5, 260)):
            t = times(0.25); put(x, np.sin(2 * np.pi * np.cumsum(tone * (1 + 0.5 * np.exp(-t / 0.012))) / R) * np.exp(-t / 0.06) * np.minimum(t / 0.002, 1), at + b * beat, 0.3)
    return x

# The ukulele: plucked strings after Karplus and Strong. One strum of a player is one beat of "Aloha 'Oe" (Liliuokalani, 1878; the
# chorus, in G), so an even hand plays it right. Beats without a note of the tune get a soft strum of the chord.
NOTE = {"D4": 293.66, "E4": 329.63, "F#4": 369.99, "G4": 392.0, "A4": 440.0, "B4": 493.88, "C5": 523.25, "C4": 261.63, "C#4": 277.18}
CHORD = {"C": ("G4", "C4", "E4", "C5"), "G": ("G4", "D4", "G4", "B4"), "D7": ("A4", "C4", "F#4", "A4"), "A7": ("G4", "C#4", "E4", "A4")}
TUNE = [("", "D4")]                                                          # chord, notes; "/" puts a note on the second half of the beat
for bar in ("C:E4 . G4 .", "C:C5 . . E4", "G:D4 . G4 .", "G:B4 . . G4/G4", "D7:F#4 ./E4 F#4 G4", "D7:F#4 A4 B4 C5", "G:B4 . . .", "G:G4 . . D4",
            "C:E4 . G4 .", "C:C5 . . E4", "G:D4 . G4 .", "G:B4 . . G4", "D7:F#4 . . G4", "D7:B4 A4 . F#4", "G:G4 . . ."):
    c, notes = bar.split(":"); TUNE += [(c + ("" if i % 2 == 0 else "'"), n) for i, n in enumerate(notes.split())]
TUNE += [("A7", "A4"), ("A7'", "."), ("D7", "A4"), ("D7'", "."), ("G", "B4"), ("G'", "."), ("G", "G4")]   # the island's own way to end a song
_strings = {}
def string(f, sec=1.9, soft=0.18, ring=1.5):
    """One nylon string, plucked a fifth of its length from the bridge."""
    if f not in _strings:
        n, d = int(sec * R), R / f - soft; i = int(d); part = d - i; g = 10 ** (-3 / (f * ring))
        t = np.arange(i + 2) / d; pluck = sum(np.sin(0.22 * np.pi * k) / k ** 1.15 * np.sin(2 * np.pi * k * t) for k in range(1, 24))
        pluck += 0.10 * np.convolve(np.random.default_rng(int(f)).uniform(-1, 1, i + 2), (0.25, 0.5, 0.25), "same"); pluck -= pluck.mean()   # the finger's own noise
        y = [0.0] * n; y[:i + 2] = pluck.tolist(); last = 0.0
        for k in range(i + 2, n):
            r = (1 - part) * y[k - i] + part * y[k - i - 1]; y[k] = g * ((1 - soft) * r + soft * last); last = r
        y = np.array(y); _strings[f] = y / np.abs(y).max()
    return _strings[f]
def strum(chord, notes):
    up = chord.endswith("'"); chord = chord.rstrip("'"); x = np.zeros(int(2.3 * R)); first, _, second = notes.partition("/")
    strings = list(CHORD.get(chord, ()))
    if first in NOTE: strings = [s for s in strings[:-1] if NOTE[s] < NOTE[first] or s == strings[0]]      # the tune stays on top
    for k, s in enumerate(reversed(strings) if up else strings): put(x, string(NOTE[s]), 0.004 + 0.017 * k, 0.42 if first in NOTE else 0.5 - 0.06 * k)
    if first in NOTE: put(x, string(NOTE[first]), 0.004 + 0.017 * len(strings), 1.0)
    if second: put(x, string(NOTE[second]), 0.004 + 0.33, 0.9)
    s = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / R)                    # the small body: rings low, no bass below it, little on top
    s *= (0.35 + 1.5 / (1 + ((f - 330) / 160) ** 2) + 0.3 / (1 + ((f - 1100) / 300) ** 2)) / (1 + (150 / np.maximum(f, 1)) ** 4) / (1 + (f / 4200) ** 4)
    return np.fft.irfft(s, len(x)) * np.minimum(1, (len(x) - np.arange(len(x))) / (0.35 * R))
STRUMS = sorted(set(TUNE))

def plane():                                                                 # an old engine: it goes round, so every wave of it fits in whole
    sec = 4; t = times(sec); f = 31.0; ph = 2 * np.pi * f * t; x = np.zeros(len(t))
    for k, a in enumerate((0.5, 0.9, 1.0, 0.75, 0.8, 0.5, 0.42, 0.3, 0.26, 0.18, 0.14, 0.1), 1): x += a * np.sin(k * ph + 1.7 * k * k)
    x *= 1 + 0.16 * np.sin(2 * np.pi * 7.75 * t) + 0.10 * np.sin(2 * np.pi * 1.25 * t)
    return x / np.abs(x).max() + 0.10 * noise(sec, 300, 2400, 3) * (0.6 + 0.4 * np.sin(ph))
def plane_falls():                                                           # knock, bang, an engine that coughs, and the whistle of the fall: 3.4 s, as PlaneFalls
    own = np.random.default_rng(17); sec = 3.7; x = np.zeros(int(sec * R)); t = times(sec)
    put(x, hit(0.3, ((410, 0.03, 1.0), (890, 0.02, 0.6), (1650, 0.01, 0.3)), 0.3), 0.0, 1.0)
    put(x, burst(1.0, noise(1.0, 60, 2600, 3), 0.004, 0.16), 0.03, 1.3)
    at = 0.35
    while at < 2.6: put(x, burst(0.22, noise(0.22, 70, 900, 3), 0.004, 0.035), at, own.uniform(0.35, 0.8)); at += own.uniform(0.05, 0.14) * (1 + 0.5 * at)
    f = 1150 - 215 * t; w = np.sin(2 * np.pi * np.cumsum(f * (1 + 0.012 * np.sin(2 * np.pi * 6 * t))) / R)
    return x + 0.34 * (w + 0.25 * w ** 3) * np.clip((t - 0.3) / 1.2, 0, 1) * np.clip((3.45 - t) / 0.08, 0, 1)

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
    "Tsunami": (lambda: great_wave(), -1), "Horn": (lambda: horn(), -4),
    "Cork": (lambda: cork(), -4), "Treasure": (lambda: treasure(), -3),
    "Ice": (lambda: ice(), -5), "Frost": (lambda: frost(), -4), "Shatter": (lambda: shatter(), -1),
    "Below": (lambda: below(), -6), "Pearl": (lambda: pearl(), -5),
    "Plink": (lambda: plink(), -5), "Firework": (lambda: firework(), -3), "Party": (lambda: party(), -4),
    "Plane": (lambda: plane(), -5), "Plane falls": (lambda: plane_falls(), -3),
}
for number, (chord, notes) in enumerate(STRUMS):
    SOUNDS[f"Uke {number:02d}"] = (lambda chord=chord, notes=notes: strum(chord, notes), -3 if notes != "." else -11)
with open(f"{sys.argv[1]}/Ukulele.txt", "w", newline="\n") as f: f.write(" ".join(str(STRUMS.index(t)) for t in TUNE) + "\n")   # which strum each beat is
LOOPS = {"Surf A", "Surf B", "Gulls", "Palm", "Scrape", "Sand falls", "Water pours", "Water stirs", "Rain", "Ice", "Below", "Party", "Plane"}
for name, (make, peak) in SOUNDS.items():
    x = make(); x = x - x.mean()
    x = np.tanh(x / np.percentile(np.abs(x), 99.9) * 0.9)                    # tames single peaks
    x *= 10 ** (peak / 20) / np.abs(x).max()
    with wave.open(f"{sys.argv[1]}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
    seam = abs(x[0] - x[-1]) / np.abs(np.diff(x)).max()
    s = np.abs(np.fft.rfft(x)) ** 2; mid = np.fft.rfftfreq(len(x), 1 / R)[np.searchsorted(np.cumsum(s), s.sum() / 2)]
    print(f"{name:12s} {len(x)/R:5.1f} s  rms {20*np.log10(np.sqrt((x**2).mean())):6.1f} dB  middle {mid:5.0f} Hz  " + (f"seam {seam:.2f} of the largest step" if name in LOOPS else f"ends at {abs(x[-1]):.4f}"))
