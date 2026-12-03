"""Generates sad_example.mmp — a small LMMS example track for WRATH (A minor, 90 BPM, 16 bars)."""
import pathlib
from lmms_kit import BAR, BEAT, env, osc, track, project

# 1) Drone: two detuned saws + low sine, dark low-pass filter slowly "breathing" (LFO on cutoff)
drone = track('Drone', 30,
    osc((2, 35, 0, 0, 0), (2, 35, 0, -9, 9), (0, 60, -12, 0, 0)),
    (500, 0.6, 1), (env(1, att=1.6, dec=0.5, sus=1, rel=1.5), env(0, lamt=0.25, lspd=0.03)),
    [('A1', 0, 16*BAR, 100), ('A2', 0, 16*BAR, 70)], tail=0.6, mix=0.25)

# 2) Organ: chords Am - F - Dm - Em, 2 bars each, played twice (white keys only)
CH = [('A3','C4','E4'), ('A3','C4','F4'), ('A3','D4','F4'), ('G3','B3','E4')]
org = []
for rep in range(2):
    for i, ch in enumerate(CH):
        pos = (rep*8 + i*2) * BAR
        org += [(n, pos, 2*BAR - 6, 80) for n in ch]
organ = track('Organ', 18,
    osc((0, 60, 0, 0, 0), (0, 35, 12, 0, 0), (1, 25, -12, 4, -4)),
    (2200, 0.3, 1), (env(1, att=0.35, dec=0.5, sus=1, rel=0.6), env(0)),
    org, tail=0.85, mix=0.45)

# 3) Bell: sparse melody in the second half (bars 9-16)
MEL = [('E5', 8, 0), ('C5', 8, 2), ('B4', 9, 0),
       ('A4', 10, 0), ('C5', 10, 2), ('A4', 11, 0),
       ('D5', 12, 0), ('F5', 12, 2), ('E5', 13, 0),
       ('B4', 14, 0), ('G4', 14, 2), ('E4', 15, 0)]
bell = track('Bell', 28,
    osc((0, 70, 0, 0, 0), (0, 30, 12, 0, 0), (1, 15, 24, 3, -3)),
    (14000, 0.5, 0), (env(1, att=0, dec=0.7, sus=0, rel=0.8), env(0)),
    [(n, b*BAR + bt*BEAT, BEAT*2, 70) for n, b, bt in MEL], tail=0.9, mix=0.5)

out = pathlib.Path(__file__).with_name('sad_example.mmp')
out.write_text(project(90, 16, [drone, organ, bell]))
print(out)
