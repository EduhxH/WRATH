"""Synthesizes every WRATH sound effect from scratch (no samples) into Assets/_Wrath/Resources/Audio/.
Run with a Python that has numpy + scipy:  python3 make_game_sfx.py   (optional: names to build, e.g. shotgun)
Rules from the README: .wav 48 kHz 16-bit, mono in the world, stereo for UI; loops as .ogg (needs ffmpeg);
no silence at the start; peaks at about -1 dBFS. Also writes preview.wav here: every sound in a row."""
import numpy as np, wave, pathlib, re, subprocess, sys
from scipy.signal import butter, sosfilt, fftconvolve, resample_poly

SR = 48000
ROOT = pathlib.Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Wrath/Resources/Audio'
PEAK = 10 ** (-1 / 20)
rng = np.random.default_rng(666)

# ---------- building blocks ----------
def T(d): return np.arange(int(d * SR)) / SR
def noise(d): return rng.standard_normal(int(d * SR))
def brown(d):
    b = np.cumsum(rng.standard_normal(int(d * SR))); b = hp(b, 20); return b / (np.abs(b).max() + 1e-9)
def _f(x, hz, kind, order):
    return sosfilt(butter(order, hz, kind, fs=SR, output='sos'), x)
def lp(x, hz, o=2): return _f(x, min(hz, SR / 2 - 100), 'low', o)
def hp(x, hz, o=2): return _f(x, hz, 'high', o)
def bp(x, lo, hi, o=2): return _f(x, [lo, min(hi, SR / 2 - 100)], 'band', o)
def lp_sweep(x, a, b):
    """Low-pass that opens from a Hz to b Hz over the sound (crossfade of two filters)."""
    k = np.linspace(0, 1, len(x)); return lp(x, a) * (1 - k) + lp(x, b) * k
def norm(x, p=1.0): return x / (np.abs(x).max() + 1e-12) * p
def dec(d, tau, attack=0.002):
    t = T(d); return np.minimum(t / attack, 1) * np.exp(-t / tau)
def env(d, pts):
    """Piecewise-linear envelope: pts = [(time, level), ...]."""
    t = T(d); a = np.array(pts); return np.interp(t, a[:, 0], a[:, 1])
def osc(freq, d, shape='sine'):
    """freq: number or array (sweeps). Phase-accumulated, so sweeps stay clean."""
    n = int(d * SR); f = np.broadcast_to(np.asarray(freq, float), (n,))
    ph = 2 * np.pi * np.cumsum(f) / SR
    if shape == 'sine': return np.sin(ph)
    if shape == 'saw': return 2 * ((ph / (2 * np.pi)) % 1) - 1
    if shape == 'square': return np.sign(np.sin(ph))
    if shape == 'tri': return 2 * np.abs(2 * ((ph / (2 * np.pi)) % 1) - 1) - 1
def sweep(a, b, d, curve=3.0):
    """Exponential-ish glide a -> b over d seconds."""
    k = np.linspace(0, 1, int(d * SR)) ** (1 / curve) if curve < 1 else 1 - (1 - np.linspace(0, 1, int(d * SR))) ** curve
    return a * (b / a) ** k
def fit(x, n):
    return np.pad(x, (0, max(0, n - len(x))))[:n]
def mix(*parts):
    """mix((signal, gain, offset_s), ...)"""
    n = max(int(o * SR) + len(s) for s, g, o in parts)
    out = np.zeros(n)
    for s, g, o in parts:
        i = int(o * SR); out[i:i + len(s)] += g * s
    return out
def drive(x, k): return np.tanh(k * x) / np.tanh(k)
def crush(x, rate=16000, bits=8):
    """PS1-ish grit: sample-and-hold to a lower rate + fewer bits."""
    step = SR / rate; idx = (np.arange(len(x)) // step * step).astype(int)
    y = x[np.minimum(idx, len(x) - 1)]; q = 2 ** (bits - 1); return np.round(y * q) / q
def verb(x, size=1.2, wet=0.3, damp=4000, pre=0.0):
    """Convolution with a decaying noise tail (a dark stone room)."""
    ir = lp(noise(size), damp) * np.exp(-T(size) / (size / 5))
    ir = np.concatenate([np.zeros(int(pre * SR)), norm(ir)])
    w = fftconvolve(x, ir)[: len(x) + len(ir)]
    return fit(x, len(w)) * (1 - wet) + norm(w, np.abs(x).max()) * wet
def formant(src, vowel, q=8.0):
    F = {'a': (800, 1150, 2900), 'o': (450, 800, 2830), 'u': (325, 700, 2530),
         'e': (400, 1700, 2600), 'i': (300, 2200, 3000), 'ae': (650, 1700, 2500)}[vowel]
    out = 0
    for i, f in enumerate(F):
        out = out + bp(src, f * (1 - 0.5 / q), f * (1 + 0.5 / q)) * (1.0, 0.5, 0.25)[i]
    return out
def bell(f, d, tau=1.2, bright=1.0):
    """Inharmonic church-bell partials."""
    parts = [(0.5, 1.0), (1, 0.9), (1.19, 0.6), (1.5, 0.45), (2, 0.5), (2.5, 0.25), (2.97, 0.2), (4.1, 0.12)]
    out = 0
    for r, a in parts:
        out = out + a * bright ** (r > 2) * osc(f * r, d) * dec(d, tau / (0.6 + r * 0.5), 0.001)
    return out
def choir(f, d, vowel='a', voices=6, vib=5.0):
    """Detuned saws through a vowel: angelic / unholy voices."""
    out = 0
    for i in range(voices):
        det = 1 + rng.uniform(-0.012, 0.012)
        fv = f * det * (1 + 0.006 * np.sin(2 * np.pi * (vib + rng.uniform(-1, 1)) * T(d) + rng.uniform(0, 6)))
        out = out + osc(fv, d, 'saw')
    return formant(out / voices, vowel)
def fade(x, a=0.002, b=0.02):
    n = len(x); e = np.ones(n)
    na, nb = int(a * SR), int(b * SR)
    if na: e[:na] = np.linspace(0, 1, na)
    if nb: e[-nb:] *= np.linspace(1, 0, nb)
    return x * e
def loopify(x, xf=0.5):
    """Seamless loop: crossfade the tail into the head (equal power)."""
    n = int(xf * SR); a = np.linspace(0, np.pi / 2, n)
    body = x[: len(x) - n].copy()
    body[:n] = body[:n] * np.sin(a) + x[len(x) - n:] * np.cos(a)
    return body

# ---------- writing ----------
built = []
def finish(x, loop=False):
    if x.ndim == 1:
        x = x - np.mean(x) if loop else x
        nz = np.flatnonzero(np.abs(x) > 1e-3)
        if not loop and len(nz): x = x[nz[0]:]          # no silence at the start
    if not loop:
        x = fade(x, 0.0005, 0.015) if x.ndim == 1 else np.stack([fade(c, 0.0005, 0.015) for c in x.T], 1)
    return x / (np.abs(x).max() + 1e-12) * PEAK

def save(cat, name, x, stereo=False, loop=False):
    if stereo and x.ndim == 1:      # gentle width: slightly delayed, darker right side
        x = np.stack([x, np.roll(lp(x, 9000), int(0.0007 * SR))], 1)
    x = finish(x, loop)
    d = AUDIO / cat; d.mkdir(parents=True, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    path = d / f'{name}.wav'
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(2 if x.ndim == 2 else 1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    if loop:      # loops ship as .ogg (README rule)
        ogg = path.with_suffix('.ogg')
        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', str(path), '-c:a', 'libvorbis', '-q:a', '6', str(ogg)], check=True)
        path.unlink(); path = ogg
    built.append((f'{cat}/{path.name}', x if x.ndim == 1 else x.mean(1)))
    print(f'{cat}/{path.name}  {len(x) / SR:.2f}s')

# ---------- player / movement ----------
def footstep(i):
    d = 0.22; t = T(d)
    heel = lp(noise(d), 1800 + 400 * i, 4) * dec(d, 0.012)
    body = osc(sweep(110 + 8 * i, 60, d), d) * dec(d, 0.035)
    grit = bp(noise(d), 2500, 6000) * dec(d, 0.006) * 0.4      # stone grit
    toe = mix((lp(noise(0.1), 2500) * dec(0.1, 0.008), 1, 0))
    return verb(mix((heel, 1, 0), (body, 0.8, 0), (grit, 1, 0), (toe, 0.35, 0.045 + 0.01 * i)), 0.4, 0.12)

def jump():
    d = 0.3
    whoosh = bp(noise(d), 300, 1500) * env(d, [(0, 0), (0.05, 1), (0.3, 0)])
    push = lp(noise(0.08), 900) * dec(0.08, 0.015)
    cloth = bp(noise(d), 1500, 4000) * env(d, [(0, 0), (0.03, 0.3), (0.2, 0)])
    return mix((push, 1, 0), (whoosh, 0.6, 0.01), (cloth, 0.5, 0.0))

def land():
    d = 0.4
    thud = osc(sweep(90, 40, d), d) * dec(d, 0.07)
    slap = lp(noise(d), 1400, 4) * dec(d, 0.02)
    debris = bp(noise(d), 2000, 7000) * dec(d, 0.05) * (rng.random(int(d * SR)) < 0.02)
    return verb(mix((thud, 1, 0), (slap, 0.8, 0), (lp(debris, 6000), 2, 0.01)), 0.6, 0.15)

def wall_jump():
    d = 0.35
    kick = mix((osc(sweep(140, 70, 0.15), 0.15) * dec(0.15, 0.03), 1, 0), (lp(noise(0.1), 2200) * dec(0.1, 0.01), 0.8, 0))
    scrape = bp(noise(0.18), 1200, 4500) * env(0.18, [(0, 0.8), (0.18, 0)]) * (1 + 0.6 * np.sin(2 * np.pi * 60 * T(0.18)))
    whoosh = bp(noise(d), 400, 2000) * env(d, [(0, 0), (0.08, 0.7), (d, 0)])
    return mix((kick, 1, 0), (scrape, 0.35, 0.005), (whoosh, 0.5, 0.05))

def dash():
    d = 0.42; t = T(d)
    # fast air rip with a rising band + a thin "phase" shimmer (invulnerable)
    air = bp(noise(d), 400, 5000) * env(d, [(0, 0), (0.03, 1), (0.15, 0.7), (d, 0)])
    zip_ = osc(sweep(300, 1400, 0.2), 0.2, 'saw') * dec(0.2, 0.06) * 0.25
    shimmer = (osc(2093 * (1 + 0.01 * np.sin(2 * np.pi * 30 * t)), d) + osc(3136, d)) * env(d, [(0, 0), (0.05, 0.15), (d, 0)])
    return mix((hp(air, 600), 1, 0), (lp(zip_, 4000), 1, 0), (shimmer, 0.5, 0))

def slide_loop():
    d = 3.0; t = T(d)
    grind = bp(noise(d), 700, 3500) * (0.75 + 0.25 * lp(np.abs(noise(d)), 25) * 4)
    rumble = lp(brown(d), 180) * 1.2
    grit = hp(noise(d) * (rng.random(int(d * SR)) < 0.01), 3000)
    return loopify(mix((grind, 0.6, 0), (rumble, 1, 0), (grit, 0.4, 0)), 0.4)

def slam_impact():
    d = 1.6
    boom = drive(osc(sweep(70, 28, d), d) * dec(d, 0.35), 3)
    crack = lp(noise(d), 3000, 2) * dec(d, 0.05)
    debris = lp(hp(noise(d) * (rng.random(int(d * SR)) < 0.004 * np.exp(-T(d) / 0.5)), 800), 6000)
    sub = lp(brown(d), 90) * dec(d, 0.5)
    return verb(mix((boom, 1, 0), (crack, 0.9, 0), (debris, 2.5, 0.03), (sub, 0.8, 0)), 1.4, 0.25)

def grunt(f0, d, vowel, rough=0.3, fall=0.75):
    """Short pained voice: glottal saw + noise through a vowel, pitch falls."""
    t = T(d); f = sweep(f0, f0 * fall, d) * (1 + 0.02 * noise(d))
    src = osc(f, d, 'saw') * (1 + rough * lp(noise(d), 80) * 3) + 0.15 * noise(d)
    v = formant(src, vowel, 6) * env(d, [(0, 0), (0.015, 1), (d * 0.5, 0.7), (d, 0)])
    return drive(norm(v), 1.6)

def hurt(i):
    hit = mix((lp(noise(0.15), 1500) * dec(0.15, 0.02), 1, 0), (osc(sweep(120, 55, 0.2), 0.2) * dec(0.2, 0.04), 1, 0))
    voice = grunt([135, 120, 150][i], [0.22, 0.28, 0.2][i], ['u', 'a', 'o'][i], 0.4)
    return mix((hit, 0.8, 0), (voice, 0.7, 0.012))

def heal():
    d = 0.9; out = 0
    for k, f in enumerate([440, 523.25, 659.25, 880]):        # A minor rising, soft and holy
        out = out + fit(np.concatenate([np.zeros(int(k * 0.06 * SR)), bell(f * 2, d - k * 0.06, 0.5) ]), int(d * SR)) * 0.4
    sparkle = hp(noise(d), 6000) * env(d, [(0, 0), (0.1, 0.25), (d, 0)])
    return verb(mix((out, 1, 0), (sparkle, 1, 0)), 1.0, 0.3, 7000)

def death():
    d = 2.6
    voice = grunt(115, 0.9, 'a', 0.6, 0.55)
    thud = mix((land(), 1, 0.75))
    toll = bell(110, 2.0, 1.8) * 0.5
    drone = lp(osc(55, d, 'saw') + osc(55.4, d, 'saw'), 300) * env(d, [(0, 0), (0.6, 0.4), (d, 0)])
    return verb(mix((voice, 0.9, 0), (thud, 0.8, 0), (toll, 1, 0.8), (drone, 0.5, 0.2)), 2.0, 0.35, 3000)

# ---------- parry ----------
def parry_deflect():
    d = 1.2
    clang = bell(1320, d, 0.5, 1.3) + 0.6 * bell(1760, d, 0.35)
    tick = hp(noise(0.03), 3000) * dec(0.03, 0.004)
    ping = osc(sweep(2600, 3200, d), d) * dec(d, 0.25) * 0.3
    return verb(mix((tick, 1.2, 0), (clang, 1, 0), (ping, 1, 0)), 1.2, 0.3, 9000)

def parry_punch():
    d = 0.45
    body = drive(osc(sweep(160, 45, d), d) * dec(d, 0.06), 4)
    smack = bp(noise(d), 800, 5000) * dec(d, 0.012)
    crunch = crush(lp(noise(0.08), 4000) * dec(0.08, 0.015), 8000, 6)
    return mix((body, 1, 0), (smack, 0.9, 0), (crunch, 0.6, 0.004))

def parry_stun():
    d = 1.0; t = T(d)
    ring = osc(1800 * (1 + 0.03 * np.sin(2 * np.pi * 9 * t)), d) * env(d, [(0, 0), (0.02, 1), (d, 0)])
    ring2 = osc(2400 * (1 + 0.03 * np.sin(2 * np.pi * 7 * t + 1)), d) * env(d, [(0, 0), (0.05, 0.6), (d, 0)])
    birds = osc(sweep(900, 600, d) * (1 + 0.1 * np.sign(np.sin(2 * np.pi * 12 * t))), d, 'tri') * env(d, [(0, 0), (0.05, 0.3), (d, 0)])
    return verb(mix((ring, 0.5, 0), (ring2, 0.4, 0), (birds, 0.6, 0)), 0.8, 0.3)

# ---------- sword ----------
def swing(i):
    d = 0.32 + 0.04 * i
    src = noise(d)
    # band sweeps up then down = blade passing the ear
    fc = np.concatenate([sweep(500, 2400 + 300 * i, d * 0.45), sweep(2400 + 300 * i, 700, d - int(d * 0.45 * SR) / SR)])
    out = np.zeros_like(src)
    for k in range(0, len(src), 256):
        f = fc[min(k, len(fc) - 1)]
        out[k:k + 256] = bp(src[max(0, k - 2048):k + 256], f * 0.6, f * 1.5)[-len(src[k:k + 256]):]
    shape = env(d, [(0, 0), (d * 0.4, 1), (d, 0)])
    edge = osc(sweep(3800, 2800, d), d) * shape * 0.08            # faint metallic edge
    return mix((out * shape, 1, 0), (edge, 1, 0))

def hit_flesh(i):
    d = 0.5
    chop = drive(osc(sweep(130 - 10 * i, 50, d), d) * dec(d, 0.05), 3)
    wet = lp(noise(d) * (1 + np.sign(np.sin(2 * np.pi * (35 + 10 * i) * T(d)))), 2200) * dec(d, 0.07)   # squelch
    crack = hp(noise(0.05), 1500) * dec(0.05, 0.006)
    splat = lp(noise(d) * (rng.random(int(d * SR)) < 0.03), 3500) * dec(d, 0.12)
    return mix((chop, 1, 0), (wet, 0.8, 0.005), (crack, 0.7, 0), (splat, 1.5, 0.03))

def cut_projectile():
    d = 0.6
    slice_ = hp(noise(0.12), 2500) * env(0.12, [(0, 0), (0.01, 1), (0.12, 0)])
    shatter = sum(osc(f, d) * dec(d, 0.08 + 0.05 * rng.random()) * (T(d) > o) for f, o in
                  [(3100, 0), (4200, 0.01), (5300, 0.02), (2600, 0.035), (6100, 0.05)])
    fizz = hp(noise(d), 5000) * dec(d, 0.12) * 0.4
    return verb(mix((slice_, 1, 0), (shatter, 0.3, 0.01), (fizz, 1, 0.01)), 0.6, 0.2, 9000)

def thrust_charge():
    # 0.35 s rise (= SwordOfEden.thrustChargeTime), a bright "ready" ping, then a holy hum held with the button
    d = 2.6; t = T(d); rise_t = 0.35
    f = np.where(t < rise_t, 110 * 4 ** (t / rise_t), 440.0)
    hum = lp_sweep(osc(f * (1 + 0.004 * np.sin(2 * np.pi * 6 * t)), d, 'saw'), 700, 3000)
    level = np.interp(t, [0, 0.05, rise_t, d - 0.6, d], [0, 0.45, 1.0, 0.8, 0])
    trem = 1 + 0.12 * np.sin(2 * np.pi * 11 * t) * (t > rise_t)
    choirs = choir(220, d, 'a', 5) * np.interp(t, [0, rise_t, d - 0.6, d], [0, 0.7, 0.6, 0])
    ping = fit(np.concatenate([np.zeros(int(rise_t * SR)), bell(1760, d - rise_t, 0.35)]), int(d * SR))
    crackle = hp(noise(d) * (rng.random(int(d * SR)) < 0.004), 2000) * level
    return mix((hum * level * trem, 0.6, 0), (choirs, 1.1, 0), (ping, 0.45, 0), (crackle, 0.4, 0))

def thrust_release():
    d = 0.9
    stab = drive(osc(sweep(900, 80, 0.25), 0.25, 'saw') * dec(0.25, 0.08), 3)
    air = hp(noise(d), 1500) * env(d, [(0, 1), (0.05, 0.6), (0.4, 0)])
    boom = osc(sweep(80, 35, d), d) * dec(d, 0.2)
    return verb(mix((lp(stab, 5000), 0.8, 0), (air, 0.7, 0), (boom, 1, 0)), 0.9, 0.25)

def radiant_wave():
    d = 1.6
    whoom = bp(noise(d), 200, 3000) * env(d, [(0, 0), (0.05, 1), (d, 0)])
    holy = choir(440, d, 'a', 6) + choir(659.25, d, 'a', 4) * 0.6
    holy = holy * env(d, [(0, 0), (0.04, 1), (d, 0)])
    shine = bell(1760, d, 0.8) * 0.4
    return verb(mix((whoom, 0.7, 0), (holy, 1.3, 0), (shine, 1, 0)), 1.5, 0.35, 8000)

# ---------- guns ----------
def shotgun():
    d = 1.3
    blast = drive(lp(noise(d), 4500) * dec(d, 0.05), 4)
    thump = drive(osc(sweep(120, 38, d), d) * dec(d, 0.12), 3)
    crack = hp(noise(0.02), 2000) * dec(0.02, 0.003)
    tail = lp(brown(d), 600) * dec(d, 0.35)
    shell = bell(4200, 0.25, 0.05) * 0.2                       # mechanical click
    s = mix((crack, 1, 0), (blast, 1, 0), (thump, 1.1, 0), (tail, 0.6, 0.02), (shell, 1, 0.45))
    return verb(crush(s, 22050, 12), 1.0, 0.2)

def nailgun(i):
    d = 0.18
    zap = osc(sweep(1700 + 120 * i, 420, d), d, 'square') * dec(d, 0.03)
    click = hp(noise(0.015), 2500) * dec(0.015, 0.002)
    thk = osc(sweep(200, 80, 0.06), 0.06) * dec(0.06, 0.015)
    return crush(mix((lp(zap, 5000), 0.35, 0), (click, 1, 0), (thk, 0.8, 0)), 16000, 9)

def rocket_fire():
    d = 1.1
    pop = drive(osc(sweep(160, 50, 0.4), 0.4) * dec(0.4, 0.08), 3)
    hiss = bp(noise(d), 800, 6000) * env(d, [(0, 1), (0.06, 0.8), (d, 0)])
    roar = lp(brown(d), 500) * env(d, [(0, 0), (0.04, 1), (d, 0)])
    return verb(mix((pop, 1, 0), (hiss, 0.6, 0), (roar, 0.9, 0)), 0.8, 0.2)

def rocket_flight_loop():
    d = 2.0; t = T(d)
    roar = lp(brown(d), 700) * (1 + 0.15 * np.sin(2 * np.pi * 13 * t))
    hiss = bp(noise(d), 1500, 7000) * 0.35
    whine = osc(310 * (1 + 0.01 * np.sin(2 * np.pi * 5 * t)), d, 'saw')
    return loopify(mix((roar, 1, 0), (hiss, 1, 0), (lp(whine, 1200), 0.12, 0)), 0.3)

def explosion(i):
    d = 2.4
    boom = drive(osc(sweep(65 - 8 * i, 25, d), d) * dec(d, 0.4), 4)
    body = drive(lp(noise(d), 1200 + 600 * i, 4) * dec(d, 0.25), 3)
    crack = hp(noise(0.04), 1500) * dec(0.04, 0.008)
    crackle = lp(hp(noise(d) * (rng.random(int(d * SR)) < 0.006 * np.exp(-T(d) / 0.8)), 1200), 7000)
    rumble = lp(brown(d), 120) * dec(d, 0.9)
    return verb(crush(mix((crack, 1, 0), (boom, 1, 0), (body, 0.9, 0), (crackle, 2, 0.05), (rumble, 0.8, 0)), 22050, 11), 1.8, 0.3, 3500)

# ---------- husk (the grunt enemy) ----------
def growl(d, f0, vowel='o', rough=0.9, fall=0.85):
    t = T(d)
    f = sweep(f0, f0 * fall, d) * (1 + 0.04 * lp(noise(d), 20) * 8)
    src = osc(f, d, 'saw') * (1 + rough * np.sin(2 * np.pi * f0 / 2.03 * t))    # subharmonic rasp
    src = src + 0.4 * noise(d) * (0.5 + 0.5 * np.sin(2 * np.pi * 23 * t))
    return drive(norm(formant(src, vowel, 5)), 2.5)

def husk_growl(i):
    d = [1.1, 0.9][i]
    g = growl(d, [72, 85][i], ['o', 'u'][i]) * env(d, [(0, 0), (0.1, 1), (d * 0.7, 0.8), (d, 0)])
    return verb(g, 0.7, 0.15)

def husk_windup():
    # The parry tell: a rising wet inhale + a bright scrape that the player learns to react to
    d = 0.7; t = T(d)
    inhale = bp(noise(d), 600, 3500) * env(d, [(0, 0), (d, 1)])
    rise = growl(d, 70, 'a', 0.7, 2.2) * env(d, [(0, 0), (d, 1)])
    tell = osc(sweep(900, 1900, d), d, 'saw')
    tell = bp(tell, 800, 4000) * env(d, [(0, 0), (0.5, 0.4), (d, 1)])
    return mix((inhale, 0.5, 0), (rise, 0.7, 0), (tell, 0.45, 0))

def husk_lunge():
    d = 0.55
    shriek = growl(d, 160, 'a', 1.0, 0.7) * env(d, [(0, 0), (0.03, 1), (d, 0)])
    whoosh = bp(noise(d), 300, 2200) * env(d, [(0, 0), (0.1, 1), (d, 0)])
    return mix((shriek, 0.9, 0), (whoosh, 0.6, 0))

def husk_death(i):
    d = 1.4
    cry = growl(0.7, [110, 95][i], ['a', 'o'][i], 1.0, 0.45) * env(0.7, [(0, 0), (0.02, 1), (0.7, 0)])
    gurgle = lp(noise(d) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * (14 + 4 * i) * T(d)))), 900) * env(d, [(0, 0), (0.4, 0.6), (d, 0)])
    fall = land()
    return verb(mix((cry, 1, 0), (gurgle, 0.5, 0.3), (fall, 0.9, 0.75 + 0.1 * i)), 0.9, 0.2)

# ---------- the fallen angel (boss) ----------
def angel_voice(i):
    """Unintelligible: a vowel stream sung by a low and a high voice, then played backwards and forwards."""
    vowels = [['a', 'o', 'e', 'u', 'a'], ['i', 'a', 'o', 'a'], ['u', 'e', 'a', 'i', 'o', 'a']][i]
    seg = 0.28; out = []
    for k, v in enumerate(vowels):
        f = 110 * [1, 1.12, 0.94, 1.06, 1][k % 5] * (1 + 0.02 * i)
        s = choir(f, seg + 0.06, v, 4, 6) + 0.6 * choir(f * 2.0, seg + 0.06, v, 3, 7)
        out.append(fade(s, 0.03, 0.05))
    o = np.zeros(int(len(vowels) * seg * SR + 0.1 * SR))
    for k, s in enumerate(out):
        a = int(k * seg * SR); o[a:a + len(s)] += s
    rev = verb(o[::-1], 1.5, 0.4, 4000)[::-1]          # reverse reverb swell: the voice "comes from nowhere"
    sub = osc(55, len(rev) / SR) * 0.15
    return verb(mix((rev, 1, 0), (sub, 1, 0)), 2.2, 0.3, 3500)

def feather_volley():
    d = 1.0; out = np.zeros(int(d * SR))
    for k in range(9):
        s = hp(noise(0.12), 2500) * env(0.12, [(0, 0), (0.01, 1), (0.12, 0)])
        tone = osc(sweep(2200 + 150 * k, 1500, 0.12), 0.12) * dec(0.12, 0.04) * 0.2
        a = int((0.04 + 0.06 * k + rng.uniform(0, 0.02)) * SR); out[a:a + len(s)] += s + tone
    flap = lp(noise(d), 600) * env(d, [(0, 0), (0.03, 1), (0.15, 0)]) * 1.5
    return verb(mix((out, 0.6, 0), (flap, 1, 0)), 1.0, 0.25, 8000)

def pillar_charge():
    d = 1.5; t = T(d)
    rise = choir(sweep(220, 440, d), d, 'a', 6) * env(d, [(0, 0), (d, 1)])
    hum = osc(sweep(880, 1760, d), d) * env(d, [(0, 0), (d, 0.3)])
    hiss = hp(noise(d), 4000) * env(d, [(0, 0), (d, 0.5)])
    return verb(mix((rise, 1, 0), (hum, 1, 0), (hiss, 0.5, 0)), 1.0, 0.3, 8000)

def pillar_strike():
    d = 2.2
    beam = choir(440, d, 'a', 8) * env(d, [(0, 1), (0.3, 0.7), (d, 0)]) + choir(880, d, 'i', 5) * env(d, [(0, 0.6), (d, 0)])
    boom = drive(osc(sweep(90, 30, d), d) * dec(d, 0.3), 3)
    crack = hp(noise(0.03), 2000) * dec(0.03, 0.005)
    burn = bp(noise(d), 1000, 6000) * env(d, [(0, 0.6), (d, 0)])
    return verb(mix((crack, 1, 0), (boom, 1, 0), (beam, 1.2, 0), (burn, 0.3, 0)), 1.8, 0.35, 7000)

def dash_aim():
    # The aim line: thin rising laser + tick, very distinct
    d = 0.8; t = T(d)
    beam = osc(sweep(1200, 2400, d), d, 'tri') * env(d, [(0, 0), (0.05, 0.6), (d, 1)])
    ticks = (np.sin(2 * np.pi * sweep(6, 22, d) * t) > 0.95).astype(float)
    ticks = hp(ticks, 1500) * 0.6
    return mix((beam, 0.6, 0), (ticks, 1, 0))

def dash_charge():
    d = 0.6
    wing = lp(noise(d), 900) * env(d, [(0, 0), (0.08, 1), (0.25, 0.3), (d, 0)])
    rise = osc(sweep(150, 600, d), d, 'saw') * env(d, [(0, 0), (d, 1)])
    return mix((wing, 1, 0), (lp(rise, 2500), 0.5, 0))

def dash_fire():
    d = 1.3
    rip = bp(noise(d), 300, 5000) * env(d, [(0, 1), (0.1, 0.9), (d, 0)])
    fire = lp(noise(d) * (1 + (rng.random(int(d * SR)) < 0.01) * 4), 4000) * env(d, [(0, 0), (0.1, 1), (d, 0)])
    roar = lp(brown(d), 300) * env(d, [(0, 1), (d, 0)])
    return verb(drive(mix((rip, 0.8, 0), (fire, 0.6, 0), (roar, 1, 0)), 2), 0.9, 0.2)

def angel_swing(i):
    s = swing(2 + i)
    s = mix((s, 1, 0), (lp(noise(len(s) / SR), 500) * env(len(s) / SR, [(0, 0), (0.12, 1), (len(s) / SR, 0)]), 0.8, 0))
    ring = bell([660, 587][i], 1.0, 0.4) * 0.25
    return verb(mix((s, 1, 0), (ring, 1, 0.15)), 0.9, 0.25)

def shockwave():
    d = 1.8
    boom = drive(osc(sweep(80, 30, d), d) * dec(d, 0.35), 4)
    wave_ = bp(noise(d), 150, 1500) * env(d, [(0, 0), (0.05, 1), (d, 0)])
    rubble = lp(hp(noise(d) * (rng.random(int(d * SR)) < 0.004 * np.exp(-T(d) / 0.6)), 700), 5000)
    return verb(mix((boom, 1, 0), (wave_, 0.6, 0), (rubble, 2, 0.05)), 1.5, 0.3, 3500)

def halo_nova_charge():
    d = 1.8; t = T(d)
    ring = sum(osc(f * (1 + 0.004 * np.sin(2 * np.pi * (3 + k) * t)), d) for k, f in enumerate([880, 1318.5, 1760]))
    ring = ring * env(d, [(0, 0), (d, 1)]) * (0.6 + 0.4 * np.sin(2 * np.pi * sweep(3, 16, d) * t))   # pulsing faster
    suck = verb(hp(noise(d), 1500) * env(d, [(0, 1), (d, 0)]), 1.0, 0.6)[: int(d * SR)][::-1]       # reverse whoosh
    return mix((ring, 0.5, 0), (suck, 0.5, 0))

def halo_nova():
    d = 2.0
    blast = drive(lp(noise(d), 3000) * dec(d, 0.1), 3)
    ring = bell(880, d, 1.0, 1.3) + bell(1318.5, d, 0.7)
    boom = osc(sweep(70, 30, d), d) * dec(d, 0.3)
    return verb(mix((blast, 0.7, 0), (ring, 0.6, 0), (boom, 1, 0)), 1.8, 0.35, 8000)

def judgement_charge():
    # 11 s: covers the longest charge (7.5 s x 1.4 on PILGRIM). The game skips the start so the file ends exactly
    # when the orb detonates: a choir climbing to a dissonance, ticks speeding up like a clock, pressure building
    d = 11.0; t = T(d); k = t / d; n = len(t)
    low = choir(110, d, 'o', 8) * (0.3 + 0.7 * k)
    high = choir(sweep(220, 466.16, d, 0.5), d, 'a', 6) * np.clip((k - 0.15) / 0.85, 0, 1) ** 1.5
    ph = np.cumsum(1.5 * (14 / 1.5) ** k) / SR                 # 1.5 -> 14 ticks per second
    hits = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
    ticks = fftconvolve(hits, bp(noise(0.03), 1500, 6000) * dec(0.03, 0.005))[:n]
    rumble = lp(brown(d), 100) * k ** 2
    swell = hp(noise(d), 3000) * k ** 4
    x = mix((low, 1, 0), (high, 0.9, 0), (ticks, 0.8, 0), (rumble, 0.9, 0), (swell, 0.25, 0))
    return verb(x, 1.5, 0.3, 5000)[:n]                           # cut the tail: the file ends on the climax

def pillar_mark():
    # A circle of light filling on the ground. The game skips the start so the file ends when the beam falls.
    d = 1.6; t = T(d); k = t / d
    shimmer = sum(osc(f * (1 + 0.003 * np.sin(2 * np.pi * (5 + i) * t)), d) for i, f in enumerate([1318.5, 1760, 2637]))
    rise = lp(osc(sweep(330, 880, d, 0.5), d, 'tri'), 3000)
    return mix((shimmer * k ** 2, 0.35, 0), (rise * k ** 2, 0.5, 0), (hp(noise(d), 5000) * k ** 3, 0.25, 0))

def judgement_shatter():
    d = 1.6; out = 0
    for k in range(14):
        f = rng.uniform(2000, 7500); o = rng.uniform(0, 0.25)
        out = out + fit(np.concatenate([np.zeros(int(o * SR)), osc(f, d - o) * dec(d - o, rng.uniform(0.05, 0.3))]), int(d * SR))
    crash = hp(noise(d), 2500) * dec(d, 0.15)
    return verb(mix((out, 0.15, 0), (crash, 0.8, 0)), 1.2, 0.3, 9000)

def judgement_blast():
    d = 3.0
    e = explosion(0); e = fit(e, int(d * SR))
    holy = (choir(220, d, 'a', 8) + choir(329.63, d, 'a', 6) + choir(440, d, 'a', 6)) * env(d, [(0, 1), (0.5, 0.6), (d, 0)])
    return verb(mix((e, 1, 0), (holy, 1.0, 0)), 2.5, 0.3, 6000)

def summon():
    d = 2.2
    rift = verb(bp(noise(d), 100, 900) * env(d, [(0, 0), (0.6, 1), (d, 0)]), 1.2, 0.5)
    voices = growl(d, 60, 'o', 0.8, 1.1) * env(d, [(0, 0), (0.8, 0.8), (d, 0)])
    toll = bell(73.42, d, 2.0) * 0.7
    return verb(mix((rift, 0.8, 0), (voices, 0.6, 0.2), (toll, 1, 0)), 1.6, 0.3, 3000)

def teleport():
    d = 0.8
    out = verb(hp(noise(0.3), 1200) * env(0.3, [(0, 0), (0.3, 1)]), 0.5, 0.5)[: int(0.3 * SR)]
    pop = osc(sweep(400, 1600, 0.12), 0.12) * dec(0.12, 0.04)
    shimmer = bell(1760, 0.5, 0.25) * 0.4
    return verb(mix((out, 0.7, 0), (pop, 0.8, 0.28), (shimmer, 1, 0.3)), 0.8, 0.3, 9000)

def halo_cracks():
    # Phase change: a huge glassy crack + falling choir + boom. Must feel like the fight just turned.
    d = 4.0
    crack = hp(noise(0.05), 1500) * dec(0.05, 0.008)
    splits = judgement_shatter()
    fallchoir = choir(sweep(440, 220, 2.5, 0.6), 2.5, 'a', 8) * env(2.5, [(0, 1), (2.5, 0)])
    boom = drive(osc(sweep(60, 25, d), d) * dec(d, 0.7), 4)
    toll = bell(110, d, 2.5)
    return verb(mix((crack, 1, 0), (splits, 0.9, 0), (boom, 1, 0.05), (fallchoir, 0.9, 0.1), (toll, 0.6, 0.1)), 3.0, 0.35, 5000)

def angel_death():
    d = 5.0
    scream = angel_voice(0)
    scream = fit(resample_poly(scream, 3, 2), int(2.5 * SR)) * env(2.5, [(0, 1), (2.5, 0)])   # slowed, lower
    choirs = (choir(220, d, 'a', 8) + choir(277.18, d, 'a', 6)) * env(d, [(0, 0), (1.0, 0.8), (d, 0)])   # A major: released
    bells = bell(220, d, 3.0) * 0.6
    burn = hp(noise(d), 3000) * env(d, [(0, 0.4), (d, 0)])
    return verb(mix((scream, 1, 0), (choirs, 0.8, 0.5), (bells, 1, 0.6), (burn, 0.3, 0)), 3.5, 0.4, 5000)

# ---------- gore ----------
def blood_spray(i):
    d = 0.7
    jet = bp(noise(d), 700, 3500 + 500 * i) * env(d, [(0, 0), (0.02, 1), (d, 0)])
    drops = lp(noise(d) * (rng.random(int(d * SR)) < 0.02), 3000) * env(d, [(0, 0), (0.15, 1), (d, 0)])
    sq = lp(noise(0.2) * (1 + np.sign(np.sin(2 * np.pi * 40 * T(0.2)))), 1500) * dec(0.2, 0.05)
    return mix((jet, 0.6, 0), (drops, 1.4, 0.05), (sq, 0.8, 0))

def gib_burst():
    d = 1.0
    pop = drive(osc(sweep(140, 40, 0.4), 0.4) * dec(0.4, 0.06), 4)
    tear = crush(lp(noise(0.3), 2500) * dec(0.3, 0.04), 11025, 7)
    splat = blood_spray(0)
    return mix((pop, 1, 0), (tear, 0.8, 0), (splat, 0.8, 0.01))

def gib_bounce(i):
    d = 0.25
    slap = lp(noise(d), 1200 + 300 * i) * dec(d, 0.02)
    th = osc(sweep(180 + 30 * i, 80, d), d) * dec(d, 0.03)
    wet = lp(noise(0.1) * (1 + np.sign(np.sin(2 * np.pi * 50 * T(0.1)))), 2500) * dec(0.1, 0.025)
    return mix((slap, 0.8, 0), (th, 0.8, 0), (wet, 0.5, 0.008))

# ---------- UI (stereo) ----------
def hitmarker():
    d = 0.08
    return mix((osc(2400, d) * dec(d, 0.015), 0.7, 0), (hp(noise(0.01), 4000) * dec(0.01, 0.002), 0.5, 0))

def kill():
    d = 0.4
    return mix((osc(sweep(220, 110, d), d, 'square') * dec(d, 0.05), 0.3, 0), (bell(1760, d, 0.2), 0.4, 0),
               (hitmarker(), 1, 0), (osc(sweep(120, 50, 0.2), 0.2) * dec(0.2, 0.05), 0.8, 0))

def rank_up():
    d = 0.7; notes = [440, 523.25, 659.25, 880]
    out = sum(fit(np.concatenate([np.zeros(int(k * 0.05 * SR)), crush(osc(f, 0.25, 'square'), 22050, 6) * dec(0.25, 0.08)]), int(d * SR)) * 0.4
              for k, f in enumerate(notes))
    return verb(mix((out, 1, 0), (bell(1760, d, 0.4), 0.3, 0.15)), 0.6, 0.25)

def adapted():
    # ADAPTED: a heavy distorted stab, an A minor chord, the game's catchphrase
    d = 1.6
    chord = sum(osc(f * (1 + rng.uniform(-0.004, 0.004)), d, 'saw') for f in [110, 220, 261.63, 329.63, 440])
    chord = drive(lp(chord, 2500), 3) * env(d, [(0, 1), (0.15, 0.6), (d, 0)])
    hit = drive(osc(sweep(100, 35, d), d) * dec(d, 0.2), 4)
    return verb(mix((chord, 0.6, 0), (hit, 1, 0), (choir(440, d, 'a', 5) * env(d, [(0, 0), (0.1, 1), (d, 0)]), 0.8, 0)), 1.5, 0.3)

def title_card():
    d = 3.0
    boom = drive(osc(sweep(55, 27, d), d) * dec(d, 0.8), 3)
    swell = choir(220, d, 'o', 8) * env(d, [(0, 0), (0.3, 0.9), (d, 0)])
    toll = bell(110, d, 2.5)
    return verb(mix((boom, 1, 0), (swell, 0.7, 0), (toll, 0.6, 0)), 2.5, 0.35, 4000)

def pause():
    d = 0.35
    return verb(mix((lp(noise(d), 1200) * env(d, [(0, 0), (0.05, 1), (d, 0)]), 0.5, 0),
                    (osc(sweep(660, 330, d), d) * dec(d, 0.1), 0.4, 0)), 0.5, 0.3)

def death_screen():
    d = 5.0
    tolls = mix((bell(55, 3.5, 3.0), 1, 0), (bell(55, 3.5, 3.0), 0.5, 1.6))
    drone = lp(osc(55, d, 'saw') + osc(55.3, d, 'saw') + osc(82.4, d, 'saw') * 0.5, 400) * env(d, [(0, 0), (1.0, 0.5), (d, 0)])
    voices = choir(110, d, 'u', 6) * env(d, [(0, 0), (1.5, 0.6), (d, 0)])
    return verb(mix((tolls, 1, 0), (drone, 0.6, 0), (voices, 0.7, 0)), 3.0, 0.4, 2500)

# ---------- ambience loops (.ogg) ----------
def limbo_ambience():
    d = 24.0; t = T(d)
    wind = bp(noise(d), 150, 900) * (0.5 + 0.5 * lp(np.abs(noise(d)), 0.3) * 40).clip(0.2, 1.5)
    drone = lp(osc(55, d, 'saw') + osc(55.2, d, 'saw') + 0.5 * osc(82.41, d, 'saw'), 220) * (0.7 + 0.3 * np.sin(2 * np.pi * t / d * 2))
    choirs = choir(220, d, 'u', 6, 3) * (0.5 + 0.5 * np.sin(2 * np.pi * t / d * 3 - 1.5)) ** 2
    dist = np.zeros(int(d * SR))
    for k in range(5):                                   # faraway groans and chains
        g = verb(growl(1.5, rng.uniform(50, 80), 'o', 0.6), 2.0, 0.8, 1200)
        a = int(rng.uniform(1, d - 5) * SR); dist[a:a + len(g)] += lp(g, 1000) * 0.4
    x = mix((wind, 0.5, 0), (drone, 0.5, 0), (choirs, 0.5, 0), (dist, 0.6, 0))
    return loopify(verb(x, 2.5, 0.3, 2500)[: int(d * SR)], 2.0)

def fire_crackle():
    d = 8.0
    roar = lp(brown(d), 400) * (0.8 + 0.2 * np.sin(2 * np.pi * 0.7 * T(d)))
    hiss = bp(noise(d), 1500, 6000) * 0.15
    pops = np.zeros(int(d * SR))
    for k in range(int(d * 14)):
        a = int(rng.uniform(0, d - 0.05) * SR); L = int(rng.uniform(0.002, 0.02) * SR)
        pops[a:a + L] += hp(rng.standard_normal(L), 1500) * np.exp(-np.arange(L) / (L / 4)) * rng.uniform(0.3, 1.5)
    return loopify(mix((roar, 0.8, 0), (hiss, 1, 0), (pops, 0.9, 0)), 0.5)

# ---------- impacts (bullets, nails, feathers) ----------
def impact_stone(i):
    # chip of stone: sharp click + gritty debris; odd variations add a ricochet whine
    d = 0.4
    click = hp(noise(0.02), 2500) * dec(0.02, 0.002)
    chip = bp(noise(d), 1500 + 400 * i, 7000) * dec(d, 0.02)
    grit = lp(hp(noise(d) * (rng.random(int(d * SR)) < 0.03), 2000), 8000) * dec(d, 0.06)
    out = mix((click, 1, 0), (chip, 0.8, 0), (grit, 1.2, 0.005))
    if i % 2 == 1:
        whine = osc(sweep(3200 + 300 * i, 1700, 0.32), 0.32) * env(0.32, [(0, 0), (0.01, 1), (0.32, 0)])
        out = mix((out, 1, 0), (whine, 0.22, 0.012))
    return out

def impact_flesh(i):
    # bullet into flesh: short wet thud, lighter than the sword's chop
    d = 0.3
    thud = drive(osc(sweep(150 - 15 * i, 60, d), d) * dec(d, 0.03), 3)
    slap = bp(noise(d), 600, 3500) * dec(d, 0.012)
    wet = lp(noise(d) * (1 + np.sign(np.sin(2 * np.pi * (45 + 12 * i) * T(d)))), 2500) * dec(d, 0.04)
    return mix((thud, 1, 0), (slap, 0.7, 0), (wet, 0.6, 0.004))

# ---------- weapon switch (weapons/<weaponId>_draw) ----------
def clack(f, d=0.12):
    # a small metal part locking into place
    return mix((hp(noise(0.02), 2000) * dec(0.02, 0.003), 1, 0), (bell(f, d, 0.05), 0.4, 0), (lp(noise(d), 1500) * dec(d, 0.015), 0.6, 0))

def sword_draw():
    # the blade leaves the sheath: a rising metal scrape, then a holy ring
    d = 1.0; ts = 0.35
    scrape = bp(noise(ts), 2500, 8000) * env(ts, [(0, 0), (0.05, 0.5), (0.3, 1), (ts, 0)]) * (1 + 0.5 * np.sin(2 * np.pi * 90 * T(ts)))
    return verb(mix((scrape, 0.6, 0), (bell(1568, d, 0.6, 1.2), 0.5, 0.3)), 0.8, 0.2, 9000)

def shotgun_draw():
    # pump: back, then forward
    slide = bp(noise(0.12), 800, 3000) * env(0.12, [(0, 0), (0.06, 0.5), (0.12, 0)])
    return mix((clack(2600), 1, 0), (slide, 0.6, 0.03), (clack(2200), 1.1, 0.18))

def nailgun_draw():
    # latch, then the barrels spin up
    d = 0.6
    whir = bp(osc(sweep(80, 420, d, 0.6), d, 'saw'), 200, 3000) * env(d, [(0, 0), (0.1, 0.6), (0.45, 1), (d, 0)])
    return mix((clack(3000, 0.1), 0.8, 0), (whir, 0.5, 0.02))

def rocket_draw():
    # the heavy tube goes onto the shoulder, then the latch
    clunk = mix((osc(sweep(160, 70, 0.2), 0.2) * dec(0.2, 0.05), 1, 0), (lp(noise(0.2), 1200) * dec(0.2, 0.03), 0.8, 0))
    hiss = hp(noise(0.3), 3000) * env(0.3, [(0, 0), (0.1, 0.3), (0.3, 0)])
    return mix((clunk, 1, 0), (clack(1800, 0.15), 0.7, 0.15), (hiss, 0.5, 0.2))

# ---------- low health ----------
def heartbeat_loop():
    # 4 beats at 80 BPM (lub-dub), exactly 3 s: every tail ends before the loop point, so it loops seamlessly.
    # The game raises volume and pitch (= faster beat) as health drops.
    d = 3.0; out = np.zeros(int(d * SR))
    for k in range(4):
        for off, f, g in [(0.0, 55, 1.0), (0.2, 68, 0.6)]:
            b = drive(osc(sweep(f * 1.6, f, 0.16), 0.16) * dec(0.16, 0.045, 0.004), 2) * g
            a = int((k * 0.75 + off) * SR); out[a:a + len(b)] += b
    return lp(out, 300)

# ---------- the list ----------
SOUNDS = [
    ('player', 'footstep_01', lambda: footstep(0)), ('player', 'footstep_02', lambda: footstep(1)),
    ('player', 'footstep_03', lambda: footstep(2)), ('player', 'footstep_04', lambda: footstep(3)),
    ('player', 'jump_01', jump), ('player', 'land_01', land), ('player', 'wall_jump_01', wall_jump),
    ('player', 'dash_01', dash), ('player', 'slide_loop', slide_loop), ('player', 'slam_impact_01', slam_impact),
    ('player', 'hurt_01', lambda: hurt(0)), ('player', 'hurt_02', lambda: hurt(1)), ('player', 'hurt_03', lambda: hurt(2)),
    ('player', 'heal_01', heal), ('player', 'death_01', death),
    ('player', 'heartbeat_loop', heartbeat_loop),
    ('player', 'parry_deflect_01', parry_deflect), ('player', 'parry_punch_01', parry_punch), ('player', 'parry_stun_01', parry_stun),
    ('weapons', 'sword_swing_01', lambda: swing(0)), ('weapons', 'sword_swing_02', lambda: swing(1)), ('weapons', 'sword_swing_03', lambda: swing(2)),
    ('weapons', 'sword_hit_flesh_01', lambda: hit_flesh(0)), ('weapons', 'sword_hit_flesh_02', lambda: hit_flesh(1)), ('weapons', 'sword_hit_flesh_03', lambda: hit_flesh(2)),
    ('weapons', 'sword_cut_projectile_01', cut_projectile), ('weapons', 'sword_thrust_charge_01', thrust_charge),
    ('weapons', 'sword_thrust_release_01', thrust_release), ('weapons', 'sword_radiant_wave_01', radiant_wave),
    ('weapons', 'shotgun_fire_01', shotgun),
    ('weapons', 'nailgun_fire_01', lambda: nailgun(0)), ('weapons', 'nailgun_fire_02', lambda: nailgun(1)), ('weapons', 'nailgun_fire_03', lambda: nailgun(2)),
    ('weapons', 'rocket_fire_01', rocket_fire), ('weapons', 'rocket_flight_loop', rocket_flight_loop),
    ('weapons', 'explosion_01', lambda: explosion(0)), ('weapons', 'explosion_02', lambda: explosion(1)),
    ('weapons', 'impact_stone_01', lambda: impact_stone(0)), ('weapons', 'impact_stone_02', lambda: impact_stone(1)),
    ('weapons', 'impact_stone_03', lambda: impact_stone(2)), ('weapons', 'impact_stone_04', lambda: impact_stone(3)),
    ('weapons', 'impact_flesh_01', lambda: impact_flesh(0)), ('weapons', 'impact_flesh_02', lambda: impact_flesh(1)), ('weapons', 'impact_flesh_03', lambda: impact_flesh(2)),
    ('weapons', 'sword_draw_01', sword_draw), ('weapons', 'shotgun_draw_01', shotgun_draw),
    ('weapons', 'nailgun_draw_01', nailgun_draw), ('weapons', 'rocket_draw_01', rocket_draw),
    ('enemies', 'husk_growl_01', lambda: husk_growl(0)), ('enemies', 'husk_growl_02', lambda: husk_growl(1)),
    ('enemies', 'husk_windup_01', husk_windup), ('enemies', 'husk_lunge_01', husk_lunge),
    ('enemies', 'husk_death_01', lambda: husk_death(0)), ('enemies', 'husk_death_02', lambda: husk_death(1)),
    ('boss', 'angel_voice_01', lambda: angel_voice(0)), ('boss', 'angel_voice_02', lambda: angel_voice(1)), ('boss', 'angel_voice_03', lambda: angel_voice(2)),
    ('boss', 'angel_feather_volley_01', feather_volley),
    ('boss', 'angel_pillar_charge_01', pillar_charge), ('boss', 'angel_pillar_mark_01', pillar_mark),
    ('boss', 'angel_pillar_strike_01', pillar_strike),
    ('boss', 'angel_dash_aim_01', dash_aim), ('boss', 'angel_dash_charge_01', dash_charge), ('boss', 'angel_dash_fire_01', dash_fire),
    ('boss', 'angel_sword_swing_01', lambda: angel_swing(0)), ('boss', 'angel_sword_swing_02', lambda: angel_swing(1)),
    ('boss', 'angel_shockwave_01', shockwave),
    ('boss', 'angel_halo_nova_charge_01', halo_nova_charge), ('boss', 'angel_halo_nova_01', halo_nova),
    ('boss', 'angel_judgement_charge_01', judgement_charge), ('boss', 'angel_judgement_shatter_01', judgement_shatter),
    ('boss', 'angel_judgement_blast_01', judgement_blast),
    ('boss', 'angel_summon_01', summon), ('boss', 'angel_teleport_01', teleport),
    ('boss', 'angel_halo_cracks_01', halo_cracks), ('boss', 'angel_death_01', angel_death),
    ('gore', 'blood_spray_01', lambda: blood_spray(0)), ('gore', 'blood_spray_02', lambda: blood_spray(1)),
    ('gore', 'gib_burst_01', gib_burst),
    ('gore', 'gib_bounce_01', lambda: gib_bounce(0)), ('gore', 'gib_bounce_02', lambda: gib_bounce(1)), ('gore', 'gib_bounce_03', lambda: gib_bounce(2)),
    ('ui', 'ui_hitmarker_01', hitmarker), ('ui', 'ui_kill_01', kill), ('ui', 'ui_rank_up_01', rank_up),
    ('ui', 'ui_adapted_01', adapted), ('ui', 'ui_title_card_01', title_card), ('ui', 'ui_pause_01', pause),
    ('ui', 'ui_death_screen_01', death_screen),
    ('ambience', 'limbo_ambience', limbo_ambience), ('ambience', 'fire_crackle', fire_crackle),
]
LOOPS = {'slide_loop', 'rocket_flight_loop', 'limbo_ambience', 'fire_crackle', 'heartbeat_loop'}

if __name__ == '__main__':
    # The core sounds are now real recordings (import_recorded.py): skip them unless --synth-all is given
    from import_recorded import SOURCES
    recorded = {t.split('/')[1] for t, *_ in SOURCES}
    synth_all = '--synth-all' in sys.argv
    only = [a for a in sys.argv[1:] if not a.startswith('--')]
    for cat, name, fn in SOUNDS:
        if only and not any(o in name for o in only): continue
        if not synth_all and re.sub(r'_\d+$', '', name) in recorded: continue
        save(cat, name, fn(), stereo=(cat == 'ui' or cat == 'ambience'), loop=name in LOOPS)
    if only: sys.exit()
    # preview.wav: every sound in a row with a short gap, to audition outside Unity
    gap = np.zeros(int(0.5 * SR))
    prev = np.concatenate([np.concatenate([s[: 6 * SR] * 0.8, gap]) for _, s in built])
    with wave.open(str(pathlib.Path(__file__).with_name('preview.wav')), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((prev * 32767).astype(np.int16).tobytes())
    print(f'{len(built)} sounds, preview.wav {len(prev) / SR:.0f}s')
