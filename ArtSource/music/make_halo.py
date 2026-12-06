"""Generates music_epic ("The Halo Breaks"), Act IV: the colossal seraph wakes and the player climbs it.
Same toolchain as make_wrath.py: MIDI played by FluidSynth with the GeneralUser GS SoundFont (real sampled
instruments), then sub booms and a cathedral tail. A minor, 16 bars, loops seamlessly; it hands over to
music_wrath at checkpoint 4, so it stays in A minor but avoids Wrath's lament bass and taiko pattern.
Three variants; the game uses ascend (the user's pick, 2026-12-06):
  toll    120 BPM  funeral bells, low monks' chant, a shimmering A-Bb piano, Phrygian Bb in bars 9-16
  colossus 96 BPM  giant footsteps (timpani + taiko on 1 and 3), organ, piano triplets, choir pushes up in 9-16
  ascend  132 BPM  the climb: choir rises step by step over an A pedal, rising piano arpeggios, bells at the top
Usage: python3 make_halo.py [VARIANT=ascend] [SoundFont.sf2] -> halo_VARIANT.mid + halo_VARIANT_render.wav,
then make_loop.py halo_VARIANT_render.wav loop.wav BPM (see README.md)."""
import pathlib, subprocess, sys, wave
import numpy as np
from scipy.signal import fftconvolve, butter, sosfilt

HERE = pathlib.Path(__file__).resolve().parent
VARIANT = sys.argv[1] if len(sys.argv) > 1 else 'ascend'
SF2 = pathlib.Path(sys.argv[2] if len(sys.argv) > 2 else '~/.local/share/soundfonts/GeneralUser-GS.sf2').expanduser()
BPM = {'toll': 120, 'colossus': 96, 'ascend': 132}[VARIANT]
TPQ = 480
BAR, SIX = 4 * TPQ, TPQ // 4
SR = 48000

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
    def swell(self, t0, length, lo, hi, steps=16):
        for i in range(steps + 1):
            self.cc(t0 + length * i // steps, 11, lo + (hi - lo) * i / steps)

PC = {'Am': (9, 0, 4), 'F': (5, 9, 0), 'Dm': (2, 5, 9), 'E': (4, 8, 11), 'Bb': (10, 2, 5), 'C': (0, 4, 7),
      'G': (7, 11, 2), 'Fm': (5, 8, 0), 'Bbm': (10, 1, 5)}
def voice(chords, bass_lo=40):
    """SATB voicing: the three upper voices sing all three chord notes (full minor/major colour), moving as
    little as possible from the previous chord. Returns a list of (S, A, T, B) per chord."""
    import itertools
    prev, out = [76, 72, 64], []
    for name in chords:
        pcs = PC[name]
        b = bass_lo + (pcs[0] - bass_lo) % 12
        ranges = [[k for k in range(lo, hi + 1) if k % 12 in pcs] for lo, hi in ((67, 81), (60, 74), (52, 67))]
        best = min((c for c in itertools.product(*ranges) if c[0] > c[1] > c[2] and c[0] - c[2] <= 19),
                   key=lambda c: (3 - len({k % 12 for k in c})) * 100 + sum(abs(x - p) for x, p in zip(c, prev)))
        prev = list(best); out.append((*best, b))
    return out

women = Part(0, 52, 112, 100, 72)     # Choir Aahs
men = Part(1, 52, 110, 100, 56)       # Choir Aahs (low)
oohs = Part(2, 53, 90, 115)           # Voice Oohs
piano = Part(3, 0, 86, 55)            # Acoustic Grand
low = Part(4, 0, 104, 70)             # piano, deep downbeat hits
organ = Part(5, 19, 60, 115)          # Church Organ
timp = Part(6, 47, 104, 75)           # Timpani
perc = Part(7, 116, 100, 60)          # Taiko
bells = Part(8, 14, 84, 110)          # Tubular Bells
kit = Part(9, 0, 90, 80)              # GM drums (crash, tam-tam-ish cymbal)
BOOMS = []

def deep(t, root_pc, vel=124):
    root = 21 + (root_pc - 9) % 12
    low.note(t, BAR, root, vel); low.note(t, BAR, root + 12, vel - 14)

if VARIANT == 'toll':
    # monks hold one chord per bar; Phrygian Bb makes the second half wrong-sounding (the halo cracks)
    CH = ['Am', 'Am', 'F', 'F', 'Dm', 'Dm', 'E', 'E',   'Am', 'Bb', 'Am', 'Bb', 'Dm', 'Bb', 'E', 'E']
    V = voice(CH)
    BOOMS = [0, 4, 8, 10, 12, 14]
    for b, (s, a, tn, bs) in enumerate(V):
        t, god = b * BAR, b >= 8
        if b % 2 == 0:
            men.swell(t, 2 * BAR, 60 if not god else 90, 110 if not god else 127)
            if god: women.swell(t, 2 * BAR, 70, 127)
        men.note(t, BAR, bs + 12, 104); men.note(t, BAR, bs + 19, 92)              # open fifth chant
        oohs.note(t, BAR, tn, 80); oohs.note(t, BAR, a, 76)
        if god: women.note(t, BAR, s, 116); women.note(t, BAR, a + 12 if a + 12 <= 84 else a, 96)
        # piano: 16ths circling A-Bb-A-E (a cold shimmer), follows the bass
        r = bs + 24
        cell = [r, r + 1, r, r + 7, r + 12, r + 7, r + 1, r + 7] if CH[b] != 'E' else [r, r + 1, r + 4, r + 7, r + 12, r + 7, r + 4, r + 1]
        for i in range(16):
            piano.note(t + i * SIX, SIX - 10, cell[i % 8], (98 if i % 4 == 0 else 70) + (10 if god else 0))
            if god and i % 2 == 0: piano.note(t + i * SIX, SIX - 10, cell[i % 8] + 12, 52)
        # funeral bell on 1 (and 3 in the second half)
        bells.note(t, BAR, 69 if CH[b] != 'E' else 68, 100)
        if god: bells.note(t + 2 * TPQ, BAR // 2, 64, 78)
        organ.note(t, BAR, bs - 12 if bs - 12 >= 24 else bs, 84)
        timp.note(t, BAR // 2, bs + 12 if bs < 40 else bs, 118 if b in BOOMS else 90)
        if b in BOOMS: deep(t, CH[b] == 'E' and 4 or PC[CH[b]][0])
        if b in (7, 15):
            for i in range(16): timp.note(t + 2 * TPQ + i * TPQ // 8, TPQ // 8, 40, 60 + i * 4)

elif VARIANT == 'colossus':
    # the giant walks: huge steps on 1 and 3, organ and choir, piano triplets pushing underneath
    CH = ['Am', 'Am', 'Dm', 'Am', 'Bb', 'Bb', 'E', 'E',   'Am', 'Fm', 'Am', 'Fm', 'Dm', 'Bb', 'E', 'E']
    V = voice(CH)
    BOOMS = [0, 4, 8, 12]
    TRIP = TPQ // 3
    for b, (s, a, tn, bs) in enumerate(V):
        t, god = b * BAR, b >= 8
        if b % 2 == 0:
            oohs.swell(t, 2 * BAR, 70, 115 if not god else 90)
            men.swell(t, 2 * BAR, 55 if not god else 90, 100 if not god else 127)
            if god: women.swell(t, 2 * BAR, 80, 127)
        for k in (s - 12, a, tn): oohs.note(t, BAR, k, 84 if not god else 66)
        men.note(t, BAR, tn, 96 if god else 72); men.note(t, BAR, bs + 12, 100 if god else 78)
        if god: women.note(t, BAR, s, 118); women.note(t, BAR, a, 104)
        # piano: low triplet arpeggio, root-fifth-octave-third
        pcs = PC[CH[b]]
        r = 36 + (pcs[0] - 36) % 12
        third = r + (pcs[1] - pcs[0]) % 12
        cell = [r, r + 7, r + 12, third + 12, r + 12, r + 7]
        for i in range(12):
            piano.note(t + i * TRIP, TRIP - 8, cell[i % 6], (100 if i % 3 == 0 else 72) + (8 if god else 0))
            if god: piano.note(t + i * TRIP, TRIP - 8, cell[i % 6] + 24, 58 if i % 3 == 0 else 40)
        organ.note(t, BAR, bs - 12 if bs - 12 >= 24 else bs, 82 if not god else 96)
        if god:
            for k in (tn - 12, a - 12): organ.note(t, BAR, k, 80)
        # footsteps: timpani + taiko together on 1 and 3, a ghost step before 3 in the second half
        for beat, v in ((0, 124), (2, 112)):
            timp.note(t + beat * TPQ, TPQ, 45 if bs != 40 else 40, v); perc.note(t + beat * TPQ, TPQ, 48, v)
        if god: perc.note(t + 2 * TPQ - TRIP, TRIP, 48, 80)
        if b in BOOMS: deep(t, pcs[0])
        if b in (7, 15):
            for i in range(12): timp.note(t + 2 * TPQ + i * TRIP // 2, TRIP // 2, 40, 60 + i * 5)

else:  # ascend
    # bars 1-8: an A pedal, the choir climbs one step every bar (A minor scale), tension grows;
    # bars 9-16: at the top, high choir holds while the bass falls back to E (pulls into bar 1)
    CLIMB = [69, 71, 72, 74, 76, 77, 79, 80]                       # A4 B4 C5 D5 E5 F5 G5 G#5
    CH2 = ['Am', 'F', 'Dm', 'Bb', 'Am', 'F', 'E', 'E']
    V2 = voice(CH2)
    BOOMS = [0, 4, 8, 10, 12, 14]
    for b in range(16):
        t, god = b * BAR, b >= 8
        if b % 2 == 0:
            oohs.swell(t, 2 * BAR, 70, 118 if not god else 90)
            women.swell(t, 2 * BAR, 60 if not god else 90, 105 if not god else 127)
            men.swell(t, 2 * BAR, 60 if not god else 90, 100 if not god else 127)
        if not god:
            top = CLIMB[b]
            women.note(t, BAR, top, 70 + b * 5)
            oohs.note(t, BAR, top - 12, 86); oohs.note(t, BAR, 64, 76)
            men.note(t, BAR, 57, 86); men.note(t, BAR, 45, 92)                 # A pedal
            bass, root_pc = 45, 9
            arp = [45, 52, 57, top - 12, top, top - 12, 57, 52]
        else:
            s, a, tn, bs = V2[b - 8]
            women.note(t, BAR, s + 12 if s + 12 <= 84 else s, 120); women.note(t, BAR, a + 12 if a + 12 <= 81 else a, 104)
            men.note(t, BAR, tn, 100); men.note(t, BAR, bs + 12, 104)
            oohs.note(t, BAR, a, 70)
            bass, root_pc = bs, PC[CH2[b - 8]][0]
            arp = [bs + 12, bs + 19, tn, a, s, a, tn, bs + 19]
            bells.note(t, BAR, s if s >= 64 else s + 12, 96)
        # piano: rising 16th arpeggios, the octave doubles as the climb goes on
        for i in range(16):
            k = arp[i % 8]
            piano.note(t + i * SIX, SIX - 10, k, (98 if i % 4 == 0 else 68) + (10 if god else b))
            if god or b >= 4: piano.note(t + i * SIX, SIX - 10, k + 12, 50 if i % 4 else 64)
        organ.note(t, BAR, bass - 12 if bass - 12 >= 24 else bass, 80 if not god else 96)
        timp.note(t, BAR // 2, bass + 12 if bass < 40 else bass, 120 if b in BOOMS else 92)
        if god: timp.note(t + 2 * TPQ, BAR // 4, bass + 12 if bass < 40 else bass, 100)
        if b in BOOMS: deep(t, root_pc)
        if b in (7, 15):
            for i in range(16): timp.note(t + 2 * TPQ + i * TPQ // 8, TPQ // 8, 40, 60 + i * 4)

for bar in (0, 8):
    kit.note(bar * BAR, 2 * BAR, 49, 110)        # crash on bars 1 and 9
kit.note(18 * BAR, 10, 42, 1)                    # silent note: renders 2 more bars of reverb tail

def vlq(n):
    out = [n & 0x7F]; n >>= 7
    while n: out.append(0x80 | (n & 0x7F)); n >>= 7
    return bytes(reversed(out))

def chunk(events):
    data, last = b'', 0
    for t, _, msg in sorted(events, key=lambda e: (e[0], e[1])):
        data += vlq(t - last) + msg; last = t
    data += b'\x00\xff\x2f\x00'
    return b'MTrk' + len(data).to_bytes(4, 'big') + data

tempo = [(0, 0, b'\xff\x51\x03' + int(60e6 / BPM).to_bytes(3, 'big')), (0, 0, b'\xff\x58\x04\x04\x02\x18\x08')]
parts = [women, men, oohs, piano, low, organ, timp, perc, bells, kit]
mid = HERE / f'halo_{VARIANT}.mid'
mid.write_bytes(b'MThd' + (6).to_bytes(4, 'big') + (1).to_bytes(2, 'big') + (len(parts) + 1).to_bytes(2, 'big')
                + TPQ.to_bytes(2, 'big') + chunk(tempo) + b''.join(chunk(p.ev) for p in parts))
print(mid)

raw = HERE / f'halo_{VARIANT}_fluid.wav'
subprocess.run(['fluidsynth', '-ni', '-q', '-F', str(raw), '-r', str(SR), '-g', '0.5', '-R', '1', '-C', '0',
                '-o', 'synth.reverb.room-size=0.92', '-o', 'synth.reverb.damp=0.35',
                '-o', 'synth.reverb.width=1.0', '-o', 'synth.reverb.level=0.7', str(SF2), str(mid)], check=True)
w = wave.open(str(raw)); x = np.frombuffer(w.readframes(w.getnframes()), np.int16).reshape(-1, 2).astype(float) / 32768
raw.unlink()

bar_s = 4 * 60 / BPM
t = np.arange(int(1.8 * SR)) / SR
boom = np.sin(2 * np.pi * np.cumsum(45 * (32 / 45) ** (t / 1.8)) / SR) * np.exp(-t / 0.55) * np.minimum(t / 0.004, 1)
sub = np.zeros(len(x))
for b in BOOMS:
    a = int(b * bar_s * SR); sub[a:a + len(boom)] += boom[:len(sub) - a]
x = x + 0.35 * np.abs(x).max() * sub[:, None]
ir = np.random.default_rng(9).standard_normal(int(3.0 * SR)) * np.exp(-np.arange(int(3.0 * SR)) / (0.55 * SR))
ir = sosfilt(butter(2, 4500, 'low', fs=SR, output='sos'), ir); ir /= np.sqrt((ir ** 2).sum())
wet = np.stack([fftconvolve(x[:, c], ir)[:len(x)] for c in range(2)], 1)
x = x + 0.18 * wet
x *= 0.9 / np.abs(x).max()
out = HERE / f'halo_{VARIANT}_render.wav'
with wave.open(str(out), 'wb') as o:
    o.setnchannels(2); o.setsampwidth(2); o.setframerate(SR)
    o.writeframes((x * 32767).astype(np.int16).tobytes())
print(out, f'{len(x) / SR:.1f} s')
