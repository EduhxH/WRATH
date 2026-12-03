"""Generates epic_example.mmp — epic/battle LMMS example for WRATH (A minor, 120 BPM, 16 bars).
Bars 1-4: build-up (pad, bass, big kick). Bars 5-16: full drums. Bars 9-16: brass lead melody."""
import pathlib
from lmms_kit import BAR, BEAT, env, osc, track, sample_track, project

EIGHTH, SIXT = BEAT // 2, BEAT // 4
# Epic minor progression on white keys: Am - F - C - G, 2 bars each, played twice
ROOTS = ['A', 'F', 'C', 'G']
CH = [('A3','C4','E4'), ('A3','C4','F4'), ('G3','C4','E4'), ('G3','B3','D4')]
def chord_at(bar):
    return (bar // 2) % 4

# 1) Strings pad: 3 detuned saws, wide and bright-ish
pad = []
for b in range(0, 16, 2):
    i = chord_at(b)
    low = ROOTS[i] + '2'
    pad += [(n, b*BAR, 2*BAR - 6, 75) for n in CH[i] + (low,)]
strings = track('Strings', 22,
    osc((2, 33, 0, 0, 0), (2, 33, 0, -12, 12), (2, 33, 12, 6, -6)),
    (3000, 0.3, 1), (env(1, att=0.25, dec=0.5, sus=1, rel=0.5), env(0)),
    pad, tail=0.8, mix=0.35)

# 2) Bass ostinato: driving 8th notes on the root, accent on every beat
bass_notes = []
for b in range(16):
    r = ROOTS[chord_at(b)]
    for e in range(8):
        oct_ = '1' if e % 4 == 0 else '2'
        bass_notes.append((r + oct_, b*BAR + e*EIGHTH, EIGHTH - 4, 100 if e % 2 == 0 else 75))
bass = track('Bass', 30,
    osc((2, 50, 0, 0, 0), (3, 30, 0, 0, 0), (0, 60, -12, 0, 0)),
    (900, 0.4, 1), (env(1, att=0, dec=0.3, sus=0.8, rel=0.05), env(0)),
    bass_notes, tail=0.3, mix=0.05)

# 3) Brass lead (bars 9-16): (bar, beat, length in beats, note)
MEL = [(8, 0, 2, 'E5'), (8, 2, 1, 'D5'), (8, 3, 1, 'C5'), (9, 0, 4, 'E5'),
       (10, 0, 2, 'F5'), (10, 2, 1, 'E5'), (10, 3, 1, 'C5'), (11, 0, 4, 'A4'),
       (12, 0, 2, 'G4'), (12, 2, 2, 'C5'), (13, 0, 2, 'E5'), (13, 2, 2, 'G5'),
       (14, 0, 3, 'D5'), (14, 3, 1, 'B4'), (15, 0, 4, 'B4')]
lead = track('Brass', 26,
    osc((2, 45, 0, 0, 0), (2, 45, 0, -6, 6), (3, 15, -12, 0, 0)),
    (1800, 0.5, 1), (env(1, att=0.08, dec=0.5, sus=0.9, rel=0.4), env(0, lamt=0.1, lspd=0.3)),
    [(n, b*BAR + bt*BEAT, l*BEAT - 6, 90) for b, bt, l, n in MEL], tail=0.85, mix=0.4)

# 4) Drums (samples bundled with LMMS). All played on A4 = original pitch.
H = 'A4'
# "boom boom boom": kick on beats 1 & 3 in the build-up, then on EVERY beat from bar 5
kick_beats = [(b, bt) for b in range(16) for bt in ((0, 2) if b < 4 else (0, 1, 2, 3))]
kick = [(H, b*BAR + bt*BEAT, BEAT, 100 if bt in (0, 2) else 85) for b, bt in kick_beats]
toms = []  # taiko-like groove from bar 5: "and of 2", 4, "and of 4"
for b in range(4, 16):
    for t in (BEAT + EIGHTH, 3*BEAT, 3*BEAT + EIGHTH):
        toms.append((H, b*BAR + t, BEAT, 90))
for s in range(8):  # tom roll at the end of bar 8 (into the melody)
    toms.append((H, 7*BAR + 2*BEAT + s*SIXT, SIXT, 70 + s*4))
snare = [(H, b*BAR + 2*BEAT, BEAT*2, 95) for b in range(4, 16)]  # half-time backbeat
crash = [(H, b*BAR, BAR*2, 90) for b in (0, 4, 8, 12)]

# Sub "boom" under every kick: short low sine tuned to the chord root, makes the kick fat
boom = track('Boom', 24,
    osc((0, 100, 0, 0, 0), (1, 20, 0, 0, 0), (0, 0, 0, 0, 0)),
    (14000, 0.5, 0), (env(1, att=0, dec=0.25, sus=0, rel=0.1), env(0)),
    [(ROOTS[chord_at(b)] + '1', b*BAR + bt*BEAT, BEAT - 4, v) for (_, p_, _, v), (b, bt) in zip(kick, kick_beats)],
    tail=0.3, mix=0.0)

drums = [
    boom,
    sample_track('Kick', 23, 'drums/kick_long01.ogg', kick, mix=0.15),
    sample_track('Toms', 60, 'drums/tom_low01.ogg', toms, tail=0.8, mix=0.35),
    sample_track('Snare', 55, 'drums/snare_acoustic01.ogg', snare, tail=0.85, mix=0.4),
    sample_track('Crash', 40, 'drums/crash01.ogg', crash, tail=0.8, mix=0.3),
]

out = pathlib.Path(__file__).with_name('epic_example.mmp')
out.write_text(project(120, 16, [strings, bass, lead] + drums))
print(out)
