"""Synthesizes thunder sound effects into sfx/ (run with a Python that has numpy + scipy).
thunder_near.wav: sharp crack + long rolling rumble. thunder_far.wav: distant, dull rumble only."""
import numpy as np, wave, pathlib
from scipy.signal import butter, sosfilt

SR = 44100
OUT = pathlib.Path(__file__).with_name('sfx')

def lp(x, hz, order=2): return sosfilt(butter(order, hz, 'low', fs=SR, output='sos'), x)
def hp(x, hz, order=2): return sosfilt(butter(order, hz, 'high', fs=SR, output='sos'), x)

def bumps(rng, n, count, start, spread, decay):
    """Random rolling envelope: a sum of decaying bumps (the 'rolls' of thunder)."""
    t = np.arange(n) / SR
    e = np.zeros(n)
    for _ in range(count):
        t0 = start + rng.exponential(spread)
        a = rng.uniform(0.3, 1.0) * np.exp(-t0 / (spread * 3))
        rise = np.clip((t - t0) / 0.15, 0, 1)
        e += a * rise * np.exp(-np.clip(t - t0, 0, None) / decay)
    return e

def thunder(seed, dur, crack, bright_hz, rumble_hz):
    rng = np.random.default_rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    white = rng.standard_normal(n)
    brown = np.cumsum(rng.standard_normal(n)); brown = hp(brown, 20); brown /= np.abs(brown).max()

    # Rumble: low brown noise shaped by random rolls, slow overall fade
    src = hp(brown, 45) / (np.abs(hp(brown, 45)).max() + 1e-9) + 0.08 * white  # brown = weight, white = audible mids
    rumble = lp(src, rumble_hz, 4) * bumps(rng, n, 9, 0.05, 0.8, 1.2) * np.exp(-t / (dur / 2.5))
    rumble /= np.abs(rumble).max() + 1e-9

    out = rumble
    if crack:
        # Crack: a few very short bright noise bursts in the first ~0.4 s (the discharge "tearing" the air)
        c = np.zeros(n)
        for i in range(6):
            t0 = 0.02 + rng.uniform(0, 0.35) * (i > 0)
            c += rng.uniform(0.4, 1.0) * np.exp(-np.clip(t - t0, 0, None) / rng.uniform(0.01, 0.05)) * (t >= t0)
        crack_sig = hp(white, 800) * c
        crack_sig = lp(crack_sig, bright_hz)
        crack_sig /= np.abs(crack_sig).max() + 1e-9
        # Low "body" of the strike
        body = lp(white, 120, 4) * np.exp(-t / 0.6) * np.clip(t / 0.01, 0, 1)
        body /= np.abs(body).max() + 1e-9
        # Crackles: sparse bright clicks fading over ~2 s, the "tearing" inside the rumble
        clicks = (rng.random(n) < 0.0015) * rng.standard_normal(n) * np.exp(-t / 0.8)
        crackle = lp(hp(clicks, 300), 2500)
        crackle /= np.abs(crackle).max() + 1e-9
        out = 0.55 * crack_sig + 0.45 * body + 0.9 * rumble + 0.35 * crackle

    out *= np.clip((dur - t) / 0.5, 0, 1)           # fade-out tail
    out = np.tanh(1.5 * out)                         # soft saturation = heavier, louder
    out /= np.abs(out).max() / 0.9
    # Stereo: slightly different filtering per side for width
    st = np.stack([out, np.roll(lp(out, 6000), 120)], 1)
    return st

def save(name, st):
    OUT.mkdir(exist_ok=True)
    pcm = (np.clip(st, -1, 1) * 32767).astype(np.int16)
    with wave.open(str(OUT / name), 'wb') as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print(OUT / name)

save('thunder_near.wav', thunder(7, 6.0, True, 7000, 450))
save('thunder_far.wav', thunder(11, 7.0, False, 0, 260))
