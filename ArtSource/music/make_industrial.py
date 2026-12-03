"""Generates industrial_example.mmp — dark industrial techno for WRATH (A minor, 128 BPM, 16 bars).
Bars 1-4: distorted kick + rolling bass + tape noise. Bars 5-8: + hats, heavy half-time hit, metal clanks (reversed crash swells into bars 5 and 9).
Bars 9-16: + eerie synth stabs and a dissonant high pad. Thunder from sfx/ (run make_sfx.py first)."""
import pathlib
from lmms_kit import BAR, BEAT, env, osc, track, sample_track, project

SIXT, EIGHTH = BEAT // 4, BEAT // 2
H = 'A4'  # samples play at original pitch on A4

# Drums -----------------------------------------------------------------------------------------
kick = [(H, b*BAR + bt*BEAT, BEAT, 100) for b in range(16) for bt in range(4)]
hats = [(H, b*BAR + bt*BEAT + EIGHTH, EIGHTH, 80) for b in range(4, 16) for bt in range(4)]
hats += [(H, b*BAR + bt*BEAT + 3*SIXT, SIXT, 45) for b in range(8, 16) for bt in range(4)]  # ghost 16ths
# Heavy hit instead of claps: muffled snare an octave down, only on beat 3 (half-time = slow, oppressive)
hit = [('A3', b*BAR + 2*BEAT, BEAT*2, 95) for b in range(4, 16)]
# Metal clanks an octave down — chains, not percussion
metal = [('A3', b*BAR + t, SIXT*4, 70) for b in range(4, 16, 2) for t in (3*SIXT, 2*BEAT + 3*SIXT)]
# Reversed crash: a rising "inhale" that ends right on bars 5 and 9
CRASH_LEN = 134  # crash01.ogg is 1.31 s = 134 ticks at 128 BPM, so the reversed peak lands on the downbeat
swell = [(H, b*BAR - CRASH_LEN, CRASH_LEN, 90) for b in (4, 8)]

# Rolling bass: the 3 sixteenths after every kick (classic techno "rumble" pattern), on A
bass = [('A1', b*BAR + bt*BEAT + s*SIXT, SIXT - 3, 70 + s*8) for b in range(16) for bt in range(4) for s in (1, 2, 3)]

# Stabs: short sinister riff, minor second (E-F) and tritone (B-F) on white keys
RIFF = [(0, 'A2'), (3, 'A2'), (6, 'C3'), (10, 'A2'), (12, 'F2'), (14, 'E2')]  # positions in 16ths
stabs = [(n, b*BAR + s*SIXT, SIXT*2 - 4, 90) for b in range(8, 16) for s, n in RIFF]

# Eerie pad: E5 + F5 rubbing against each other (minor second) — sounds "wrong" on purpose
pad = [(n, 8*BAR, 8*BAR, 60) for n in ('E5', 'F5', 'B4')]

# Thunder (synthesized by make_sfx.py): distant roll on bar 1 and 13, close strike on bar 9 (climax)
SFX = pathlib.Path(__file__).resolve().parent / 'sfx'
thunder_far = [(H, b*BAR, 4*BAR, 100) for b in (0, 12)]
thunder_near = [(H, 8*BAR, 4*BAR, 100)]

# Pain voice (bars 9-16): waiting for the user's own recording -> voice/ folder

# Tape noise: filtered white noise over the whole loop
noise = [('A4', 0, 16*BAR, 100)]

tracks = [
    sample_track('Kick', 50, 'drums/kick_distorted01.ogg', kick, tail=0.3, mix=0.05),
    track('Rumble', 55,
        osc((2, 60, 0, 0, 0), (3, 30, 0, -8, 8), (0, 60, -12, 0, 0)),
        (300, 0.7, 1), (env(1, att=0, dec=0.15, sus=0.4, rel=0.05), env(0)),
        bass, tail=0.6, mix=0.2),
    sample_track('Hats', 35, 'drums/hihat_closed02.ogg', hats, tail=0.5, mix=0.15),
    sample_track('Hit', 55, 'drums/snare_muffled01.ogg', hit, tail=0.95, mix=0.5),
    sample_track('Swell', 40, 'drums/crash01.ogg', swell, tail=0.9, mix=0.4, reversed=True),
    sample_track('Metal', 40, 'drums/nasty_rim01.ogg', metal, tail=0.9, mix=0.5),
    track('Stabs', 50,
        osc((3, 50, 0, 0, 0), (2, 40, 0, -15, 15), (3, 20, 12, 0, 0)),
        (1400, 0.7, 1), (env(1, att=0, dec=0.2, sus=0.3, rel=0.15), env(0)),
        stabs, tail=0.85, mix=0.4),
    track('Pad', 10,
        osc((0, 60, 0, 0, 0), (1, 30, 0, 7, -7), (0, 20, 12, 0, 0)),
        (5000, 0.3, 1), (env(1, att=1.5, dec=0.5, sus=1, rel=1.5), env(0)),
        pad, tail=0.9, mix=0.5),
    sample_track('ThunderFar', 46, str(SFX / 'thunder_far.wav'), thunder_far, tail=0.9, mix=0.3),
    sample_track('ThunderNear', 48, str(SFX / 'thunder_near.wav'), thunder_near, tail=0.9, mix=0.25),
    track('Noise', 12,
        osc((6, 100, 0, 0, 0), (0, 0, 0, 0, 0), (0, 0, 0, 0, 0)),
        (2500, 0.3, 1), (env(1, att=0.5, dec=0.5, sus=1, rel=0.5), env(0)),
        noise, tail=0.3, mix=0.0),
]

out = pathlib.Path(__file__).with_name('industrial_example.mmp')
out.write_text(project(128, 16, tracks))
print(out)
