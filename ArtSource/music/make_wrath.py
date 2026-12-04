"""Generates wrath_example.mmp: the angel's phase 2 (A Phrygian, 144 BPM, 16 bars).
Goal: terrifying AND it makes you want to keep hitting. Same family as industrial (phase 1), but faster, a full backbeat
instead of half-time, a gothic choir and a church organ.
Bars 1-8: distorted kick, rolling bass, 16th hats, a low choir drone; from bar 5 the backbeat hit, a frantic saw
ostinato and the organ pedal. Bars 9-16: choir chords Am - Bb - Am(+Bb) - Eb (the tritone pulls back to the loop
start), choir shouts, organ, dissonant stabs, tom fills and snare rolls into bars 9 and 1.
The choir and the organ are rendered here in Python (sfx/wrath_*.wav, LMMS has no choir) with the synth helpers of
ArtSource/sfx/make_game_sfx.py. Needs numpy + scipy. Then render it like the other tracks (see README.md)."""
import pathlib, sys, wave
import numpy as np
from lmms_kit import BAR, BEAT, env, osc, track, sample_track, project, k, name

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'sfx'))
import make_game_sfx as g   # choir(), formant(), osc(), sweep(), verb()...

BPM = 144
SIXT, EIGHTH = BEAT // 4, BEAT // 2
H = 'A4'                          # samples play at their original pitch on A4
SR = g.SR
SEC_BAR = 4 * 60 / BPM            # 1.667 s per bar
SFX = HERE / 'sfx'

# Harmony, 2 bars per chord in bars 9-16 (Hz). A Phrygian: i - bII - i(+b2) - the tritone
A1, Bb1, Eb1 = 55.0, 58.27, 38.89
CHORDS = [
    ([110.0, 220.0, 261.63, 329.63], A1),           # bars 9-10  A minor
    ([116.54, 233.08, 293.66, 349.23], Bb1),        # bars 11-12 Bb major (the Phrygian b2)
    ([110.0, 220.0, 261.63, 329.63, 466.16], A1),   # bars 13-14 A minor + a high Bb rubbing against it
    ([155.56, 196.0, 233.08, 311.13], Eb1),         # bars 15-16 Eb: the tritone of A, the most unstable chord
]

# ---------------- Python layers: choir and organ ----------------

def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.9
    SFX.mkdir(exist_ok=True)
    with wave.open(str(SFX / name), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(SFX / name)

def place(buf, x, t):
    a = int(t * SR); b = min(len(buf), a + len(x)); buf[a:b] += x[:b - a]

def shaped(x, att, rel):
    n = len(x); e = np.ones(n)
    na, nr = int(att * SR), int(rel * SR)
    e[:na] = np.linspace(0, 1, na); e[n - nr:] *= np.linspace(1, 0, nr)
    return x * e

def choir_layer():
    total = 16 * SEC_BAR + 4.0        # room for the tail (make_loop wraps it onto the start)
    buf = np.zeros(int(total * SR))
    # bars 1-8: low drone on A and E (vowel "o"), swelling and trembling
    d = 8 * SEC_BAR + 0.3
    drone = g.choir(110.0, d, 'o', 8, 4) + 0.8 * g.choir(164.81, d, 'o', 6, 4)
    t = g.T(d)
    drone *= np.interp(t, [0, 0.4, d - 0.3, d], [0.5, 0.7, 1.0, 0]) * (1 + 0.12 * np.sin(2 * np.pi * 5.5 * t))
    place(buf, drone, 0)
    # bars 9-16: the chords on "a", the low note on "o"
    for i, (notes, _) in enumerate(CHORDS):
        d = 2 * SEC_BAR + 0.25
        c = sum((g.choir(f, d, 'o' if f < 150 else 'a', 6, 5) for f in notes))
        place(buf, shaped(c, 0.12, 0.25), (8 + 2 * i) * SEC_BAR)
    # shouts on the downbeats of bars 9 and 13: short, hard "HA!"
    for b in (8, 12):
        d = 0.4
        s = sum(g.choir(f, d, 'a', 6, 0) for f in (220.0, 329.63, 440.0))
        place(buf, 1.3 * s * g.env(d, [(0, 0), (0.015, 1), (0.12, 0.6), (d, 0)]), b * SEC_BAR)
    # reversed cluster: the choir inhales into bar 9
    d = SEC_BAR
    cl = sum(g.choir(f, d, 'a', 5, 6) for f in (220.0, 233.08, 329.63))
    rev = g.verb(cl * g.env(d, [(0, 0), (0.05, 1), (d, 0.3)]), 1.2, 0.5)[::-1]
    place(buf, 0.9 * rev[-int(d * SR):], 7 * SEC_BAR)
    return buf

def organ_note(f, d):
    t = g.T(d); x = 0
    for h, a in ((1, 1.0), (2, 0.6), (3, 0.4), (4, 0.3), (6, 0.2), (8, 0.15)):
        for det in (-0.0015, 0.0015):     # two ranks slightly apart: the church "chorus"
            x = x + a * np.sin(2 * np.pi * f * h * (1 + det) * t)
    return shaped(x, 0.03, 0.12)

def organ_layer():
    total = 16 * SEC_BAR + 3.0
    buf = np.zeros(int(total * SR))
    place(buf, 0.9 * (organ_note(A1, 4 * SEC_BAR) + organ_note(110.0, 4 * SEC_BAR)), 4 * SEC_BAR)   # bars 5-8 pedal
    for i, (notes, root) in enumerate(CHORDS):
        d = 2 * SEC_BAR
        c = organ_note(root, d) + sum(organ_note(f, d) * 0.7 for f in notes[1:4])
        place(buf, c, (8 + 2 * i) * SEC_BAR)
    return g.lp(buf, 6000)

save('wrath_choir.wav', choir_layer())
save('wrath_organ.wav', organ_layer())

# ---------------- LMMS parts ----------------
ROOT = ['A1'] * 8 + ['A1', 'A1', 'A#1', 'A#1', 'A1', 'A1', 'D#1', 'D#1']    # bass root per bar (D#1 = Eb1)
ROOT2 = [n[:-1] + '2' for n in ROOT]

kick = [(H, b * BAR + bt * BEAT, BEAT, 100) for b in range(16) for bt in range(4)]
kick += [(H, b * BAR + 3 * BEAT + 3 * SIXT, SIXT, 85) for b in (3, 7, 11, 15)]      # pickup kick before bars 5, 9, 13, 1
hats = [(H, b * BAR + s * SIXT, SIXT, 75 if s % 2 else 45) for b in range(16) for s in range(16)]
hit = [('A3', b * BAR + bt * BEAT, BEAT, 95) for b in range(4, 16) for bt in (1, 3)]   # full backbeat on 2 and 4
roll = [('A3', b * BAR + 2 * BEAT + s * SIXT, SIXT, 50 + s * 6) for b in (7, 15) for s in range(8)]   # rolls into 9 and 1
toms = [('A3', b * BAR + 3 * BEAT + s * SIXT, SIXT, 90) for b in (7, 15) for s in range(4)]
metal = [('A3', b * BAR + t, SIXT * 4, 70) for b in range(4, 16, 2) for t in (3 * SIXT, 2 * BEAT + 3 * SIXT)]
CRASH_LEN = 151   # crash01.ogg is 1.31 s = 151 ticks at 144 BPM: the reversed peak lands on the downbeat
swell = [(H, b * BAR - CRASH_LEN, CRASH_LEN, 90) for b in (8, 16)]
crash = [(H, 8 * BAR, 2 * BAR, 80)]

# rolling bass: the 3 sixteenths after every kick, an octave jump on the last one (it gallops)
bass = []
for b in range(16):
    for bt in range(4):
        for s in (1, 2, 3):
            n = ROOT2[b] if s == 3 else ROOT[b]
            bass.append((n, b * BAR + bt * BEAT + s * SIXT, SIXT - 3, 70 + s * 8))

# frantic ostinato from bar 5: root, root, minor third, root, b2, root, fifth, root (in 16ths)
OST = [0, 0, 3, 0, 1, 0, 7, 0, 0, 0, 3, 0, 1, 0, 6, 0]   # semitones above the root; 6 = the tritone
def note_at(root_name, semis, octave):   # the bar's root moved to an octave, plus semitones
    return name(k(root_name[:-1] + str(octave)) + semis)
ostinato = [(note_at(ROOT[b], OST[s], 3), b * BAR + s * SIXT, SIXT - 2, 80 if s % 4 == 0 else 62)
            for b in range(4, 16) for s in range(16)]

# dissonant stabs in bars 9-16: root + b2 + tritone cluster, a brutal dotted rhythm
stabs = [(n, b * BAR + s * SIXT, SIXT * 2, 95) for b in range(8, 16) for s in (0, 3, 6, 10)
         for n in (note_at(ROOT[b], 12, 2), note_at(ROOT[b], 13, 2), note_at(ROOT[b], 18, 2))]

layers = [(H, 0, 16 * BAR, 100)]
noise = [('A4', 0, 16 * BAR, 100)]

tracks = [
    sample_track('Kick', 52, 'drums/kick_distorted01.ogg', kick, tail=0.3, mix=0.05),
    track('Rumble', 50,
          osc((2, 60, 0, 0, 0), (3, 30, 0, -8, 8), (0, 60, -12, 0, 0)),
          (380, 0.75, 1), (env(1, att=0, dec=0.12, sus=0.35, rel=0.04), env(0)),
          bass, tail=0.5, mix=0.15),
    sample_track('Hats', 30, 'drums/hihat_closed02.ogg', hats, tail=0.5, mix=0.15),
    sample_track('Hit', 58, 'drums/snare_muffled01.ogg', hit, tail=0.9, mix=0.45),
    sample_track('Roll', 45, 'drums/snare_muffled02.ogg', roll, tail=0.8, mix=0.35),
    sample_track('Toms', 60, 'drums/tom_low01.ogg', toms, tail=0.8, mix=0.35),
    sample_track('Metal', 38, 'drums/nasty_rim01.ogg', metal, tail=0.9, mix=0.5),
    sample_track('Swell', 40, 'drums/crash01.ogg', swell, tail=0.9, mix=0.4, reversed=True),
    sample_track('Crash', 38, 'drums/crash01.ogg', crash, tail=0.8, mix=0.3),
    track('Ostinato', 30,
          osc((2, 60, 0, 0, 0), (2, 40, 0, -12, 12), (3, 15, 12, 0, 0)),
          (2200, 0.8, 1), (env(1, att=0, dec=0.08, sus=0.2, rel=0.05), env(0)),
          ostinato, tail=0.7, mix=0.25),
    track('Stabs', 34,
          osc((3, 50, 0, 0, 0), (2, 45, 0, -15, 15), (2, 25, -12, 0, 0)),
          (1600, 0.75, 1), (env(1, att=0, dec=0.18, sus=0.25, rel=0.12), env(0)),
          stabs, tail=0.85, mix=0.4),
    sample_track('Choir', 100, str(SFX / 'wrath_choir.wav'), layers, tail=0.9, mix=0.35),
    sample_track('Organ', 85, str(SFX / 'wrath_organ.wav'), layers, tail=0.9, mix=0.45),
    track('Noise', 10,
          osc((6, 100, 0, 0, 0), (0, 0, 0, 0, 0), (0, 0, 0, 0, 0)),
          (2500, 0.3, 1), (env(1, att=0.5, dec=0.5, sus=1, rel=0.5), env(0)),
          noise, tail=0.3, mix=0.0),
]

out = HERE / 'wrath_example.mmp'
out.write_text(project(BPM, 16, tracks))
print(out)
