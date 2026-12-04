"""Generates music_wrath, the angel's phase 2: terrifying, a choir praying as if a god descends, a fast low piano that
keeps you attacking, rare deep booms on the downbeat, timpani and taiko, church organ.
Written here as MIDI and played by FluidSynth with the free GeneralUser GS SoundFont (real sampled instruments).
A minor, 140 BPM, 16 bars (27.4 s), loops seamlessly.
Bars 1-8, the prayer: the choir hums "ooh" over a lament bass that walks down A-G-F-E (the god descends).
Bars 9-16, the god is here: the full choir on "aah", sopranos up to A5-Bb5, Am - Bb - Dm - E (E pulls back to bar 1).
Needs fluidsynth, the SoundFont (README.md says where to get it), numpy + scipy.
Usage: python3 make_wrath.py [SoundFont.sf2] -> wrath.mid + wrath_render.wav, then make_loop.py (see README.md)."""
import pathlib, subprocess, sys, wave
import numpy as np
from scipy.signal import fftconvolve, butter, sosfilt

HERE = pathlib.Path(__file__).resolve().parent
SF2 = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else '~/.local/share/soundfonts/GeneralUser-GS.sf2').expanduser()
BPM, TPQ = 140, 480
BAR, SIX = 4 * TPQ, TPQ // 4
SR = 48000

# ---------------- music ----------------
# MIDI keys: C4 = 60. Voices per bar (16 bars).
S = [76, 76, 76, 74, 72, 72, 71, 71,   81, 81, 82, 81, 81, 77, 80, 80]   # E5 E5 E5 D5 C5 C5 B4 B4 | A5 A5 Bb5 A5 A5 F5 G#5 G#5
A = [72, 72, 71, 71, 69, 69, 68, 68,   76, 76, 77, 77, 77, 74, 76, 76]
T = [64, 64, 64, 64, 60, 60, 59, 59,   60, 60, 62, 62, 62, 62, 59, 59]
B = [45, 45, 43, 43, 41, 41, 40, 40,   45, 45, 46, 46, 50, 50, 40, 40]   # A2 A2 G2 G2 F2 F2 E2 E2 | A2 A2 Bb2 Bb2 D3 D3 E2 E2
# piano ostinato cells per bar: low root, fifth, octave, third
CELL = {45: [45, 52, 57, 60], 43: [43, 52, 57, 60], 41: [41, 48, 57, 60], 40: [40, 47, 52, 56],
        46: [46, 53, 58, 62], 50: [50, 57, 62, 65]}
OSTINATO = [0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 1, 3, 2]
BOOM_BARS = [0, 2, 4, 6] + list(range(8, 16))       # rare in the prayer, every bar once the god is here

class Part:
    def __init__(self, ch, program, volume, reverb, pan=64):
        self.ch = ch
        self.ev = [(0, 0, bytes([0xC0 | ch, program])), (0, 0, bytes([0xB0 | ch, 7, volume])),
                   (0, 0, bytes([0xB0 | ch, 10, pan])), (0, 0, bytes([0xB0 | ch, 91, reverb])),
                   (0, 0, bytes([0xB0 | ch, 93, 0])), (0, 0, bytes([0xB0 | ch, 11, 127]))]
    def note(self, t, dur, key, vel):
        self.ev.append((t, 2, bytes([0x90 | self.ch, key, max(1, min(127, int(vel)))])))
        self.ev.append((t + dur, 1, bytes([0x80 | self.ch, key, 0])))
    def cc(self, t, num, val):
        self.ev.append((t, 0, bytes([0xB0 | self.ch, num, max(0, min(127, int(val)))])))
    def swell(self, t0, length, lo, hi, steps=16):   # expression ramp: the choir breathes in
        for i in range(steps + 1):
            self.cc(t0 + length * i // steps, 11, lo + (hi - lo) * i / steps)

women = Part(0, 52, 112, 100, 70)     # Choir Aahs
men = Part(1, 52, 108, 100, 58)       # Choir Aahs
oohs = Part(2, 53, 92, 115)           # Voice Oohs: the hummed prayer
piano = Part(3, 0, 88, 55)            # Acoustic Grand: the ostinato
low = Part(4, 0, 104, 70)             # the same piano, rare low octaves on the downbeat
organ = Part(5, 19, 62, 115)          # Church Organ
timp = Part(6, 47, 100, 75)           # Timpani
taiko = Part(7, 116, 96, 60)          # Taiko Drum
kit = Part(9, 0, 90, 80)              # GM drums (crash)

for b in range(16):
    t = b * BAR
    god = b >= 8
    # choir: long notes, one per bar, each pair of bars swells
    if b % 2 == 0:
        for p, lo, hi in ((oohs, 70, 118 if not god else 95), (men, 55 if not god else 85, 100 if not god else 127)):
            p.swell(t, 2 * BAR, lo, hi)
        if god: women.swell(t, 2 * BAR, 85, 127)
    for key in (S[b], A[b], T[b], B[b]):
        oohs.note(t, BAR, key - (12 if key > 70 else 0), 92 if not god else 70)
    men.note(t, BAR, T[b], 96 if god else 70); men.note(t, BAR, B[b], 100 if god else 76)
    if god:
        women.note(t, BAR, S[b], 118); women.note(t, BAR, A[b], 108)
    # piano: relentless sixteenths; an octave above joins once the god is here
    cell = CELL[B[b]]
    for s, idx in enumerate(OSTINATO):
        acc = s % 4 == 0
        piano.note(t + s * SIX, SIX - 10, cell[idx], (100 if acc else 74) + (8 if god else 0))
        if god: piano.note(t + s * SIX, SIX - 10, cell[idx] + 12, 62 if acc else 44)
    # rare deep hits on the downbeat (the sub boom is added after the render, on the same bars)
    if b in BOOM_BARS:
        root = 21 + (B[b] % 12 - 9) % 12                       # the root in the piano's lowest octave (A0 = 21)
        low.note(t, BAR, root, 124); low.note(t, BAR, root + 12, 110)
    # timpani on every downbeat, a roll into bar 9 and back into bar 1
    timp.note(t, BAR // 2, B[b] if B[b] >= 40 else B[b] + 12, 118 if god or b in BOOM_BARS else 92)
    if b in (7, 15):
        for i in range(16):
            timp.note(t + 2 * TPQ + i * TPQ // 8, TPQ // 8, 40, 60 + i * 4)
    # taiko: 3+3+2 war drums, denser once the god is here
    for s in ([0, 6, 8, 14] if not god else [0, 3, 6, 8, 11, 14]):
        taiko.note(t + s * SIX, SIX * 2, 48, 120 if s in (0, 8) else 96)
    # organ: a pedal that walks down with the bass, full chords for the god
    organ.note(t, BAR, B[b] - 12, 80 if not god else 96)
    if god:
        for key in (T[b] - 12, A[b] - 12, S[b] - 24):
            organ.note(t, BAR, key, 84)
for bar in (0, 8):
    kit.note(bar * BAR, 2 * BAR, 49, 110)        # crash on bars 1 and 9
kit.note(18 * BAR, 10, 42, 1)                    # silent note: renders 2 more bars of reverb tail

def vlq(n):
    out = [n & 0x7F]; n >>= 7
    while n: out.append(0x80 | (n & 0x7F)); n >>= 7
    return bytes(reversed(out))

def chunk(events):
    data, last = b'', 0
    for t, _, msg in sorted(events, key=lambda e: (e[0], e[1])):   # at the same tick: controllers, note-offs, note-ons
        data += vlq(t - last) + msg; last = t
    data += b'\x00\xff\x2f\x00'
    return b'MTrk' + len(data).to_bytes(4, 'big') + data

tempo = [(0, 0, b'\xff\x51\x03' + int(60e6 / BPM).to_bytes(3, 'big')), (0, 0, b'\xff\x58\x04\x04\x02\x18\x08')]
parts = [women, men, oohs, piano, low, organ, timp, taiko, kit]
mid = HERE / 'wrath.mid'
mid.write_bytes(b'MThd' + (6).to_bytes(4, 'big') + (1).to_bytes(2, 'big') + (len(parts) + 1).to_bytes(2, 'big')
                + TPQ.to_bytes(2, 'big') + chunk(tempo) + b''.join(chunk(p.ev) for p in parts))
print(mid)

# ---------------- render with FluidSynth ----------------
raw = HERE / 'wrath_fluid.wav'
subprocess.run(['fluidsynth', '-ni', '-q', '-F', str(raw), '-r', str(SR), '-g', '0.5', '-R', '1', '-C', '0',
                '-o', 'synth.reverb.room-size=0.92', '-o', 'synth.reverb.damp=0.35',
                '-o', 'synth.reverb.width=1.0', '-o', 'synth.reverb.level=0.7', str(SF2), str(mid)], check=True)
w = wave.open(str(raw)); x = np.frombuffer(w.readframes(w.getnframes()), np.int16).reshape(-1, 2).astype(float) / 32768
raw.unlink()

# ---------------- sub booms + a cathedral tail ----------------
bar_s = 4 * 60 / BPM
t = np.arange(int(1.8 * SR)) / SR
boom = np.sin(2 * np.pi * np.cumsum(45 * (32 / 45) ** (t / 1.8)) / SR) * np.exp(-t / 0.55) * np.minimum(t / 0.004, 1)
sub = np.zeros(len(x))
for b in BOOM_BARS:
    a = int(b * bar_s * SR); sub[a:a + len(boom)] += boom[:len(sub) - a]
x = x + 0.35 * np.abs(x).max() * sub[:, None]
ir = np.random.default_rng(9).standard_normal(int(3.0 * SR)) * np.exp(-np.arange(int(3.0 * SR)) / (0.55 * SR))
ir = sosfilt(butter(2, 4500, 'low', fs=SR, output='sos'), ir); ir /= np.sqrt((ir ** 2).sum())
wet = np.stack([fftconvolve(x[:, c], ir)[:len(x)] for c in range(2)], 1)
x = x + 0.18 * wet
x *= 0.9 / np.abs(x).max()
out = HERE / 'wrath_render.wav'
with wave.open(str(out), 'wb') as o:
    o.setnchannels(2); o.setsampwidth(2); o.setframerate(SR)
    o.writeframes((x * 32767).astype(np.int16).tobytes())
print(out, f'{len(x) / SR:.1f} s')
