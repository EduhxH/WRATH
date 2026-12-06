"""Shared helpers for the SoundFont tracks (make_act2.py, make_credits.py): MIDI parts, SATB voicing,
MIDI writing and the FluidSynth render with sub booms and a cathedral tail.
Needs fluidsynth, the GeneralUser GS SoundFont (README.md), numpy + scipy."""
import itertools, pathlib, subprocess, wave
import numpy as np
from scipy.signal import fftconvolve, butter, sosfilt

HERE = pathlib.Path(__file__).resolve().parent
SF2 = pathlib.Path('~/.local/share/soundfonts/GeneralUser-GS.sf2').expanduser()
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
        self.ev.append((int(t), 2, bytes([0x90 | self.ch, key, max(1, min(127, int(vel)))])))
        self.ev.append((int(t + dur), 1, bytes([0x80 | self.ch, key, 0])))
    def cc(self, t, num, val):
        self.ev.append((int(t), 0, bytes([0xB0 | self.ch, num, max(0, min(127, int(val)))])))
    def swell(self, t0, length, lo, hi, steps=16):
        for i in range(steps + 1):
            self.cc(t0 + length * i // steps, 11, lo + (hi - lo) * i / steps)

PC = {'Am': (9, 0, 4), 'A': (9, 1, 4), 'F': (5, 9, 0), 'Dm': (2, 5, 9), 'E': (4, 8, 11), 'Bb': (10, 2, 5),
      'C': (0, 4, 7), 'G': (7, 11, 2), 'Fm': (5, 8, 0), 'Em': (4, 7, 11)}

def voice(chords, bass_lo=40):
    """SATB: the three upper voices sing all three chord notes, moving as little as possible."""
    prev, out = [76, 72, 64], []
    for name in chords:
        pcs = PC[name]
        b = bass_lo + (pcs[0] - bass_lo) % 12
        ranges = [[k for k in range(lo, hi + 1) if k % 12 in pcs] for lo, hi in ((67, 81), (60, 74), (52, 67))]
        best = min((c for c in itertools.product(*ranges) if c[0] > c[1] > c[2] and c[0] - c[2] <= 19),
                   key=lambda c: (3 - len({k % 12 for k in c})) * 100 + sum(abs(x - p) for x, p in zip(c, prev)))
        prev = list(best); out.append((*best, b))
    return out

def _vlq(n):
    out = [n & 0x7F]; n >>= 7
    while n: out.append(0x80 | (n & 0x7F)); n >>= 7
    return bytes(reversed(out))

def _chunk(events):
    data, last = b'', 0
    for t, _, msg in sorted(events, key=lambda e: (e[0], e[1])):
        data += _vlq(t - last) + msg; last = t
    data += b'\x00\xff\x2f\x00'
    return b'MTrk' + len(data).to_bytes(4, 'big') + data

def render(name, parts, bpm, booms=(), boom_gain=0.35, tail=0.18, sf2=SF2):
    """Writes NAME.mid and NAME_render.wav next to this file. booms: bar indices that get a sub boom."""
    tempo = [(0, 0, b'\xff\x51\x03' + int(60e6 / bpm).to_bytes(3, 'big')), (0, 0, b'\xff\x58\x04\x04\x02\x18\x08')]
    mid = HERE / f'{name}.mid'
    mid.write_bytes(b'MThd' + (6).to_bytes(4, 'big') + (1).to_bytes(2, 'big') + (len(parts) + 1).to_bytes(2, 'big')
                    + TPQ.to_bytes(2, 'big') + _chunk(tempo) + b''.join(_chunk(p.ev) for p in parts))
    raw = HERE / f'{name}_fluid.wav'
    subprocess.run(['fluidsynth', '-ni', '-q', '-F', str(raw), '-r', str(SR), '-g', '0.5', '-R', '1', '-C', '0',
                    '-o', 'synth.reverb.room-size=0.92', '-o', 'synth.reverb.damp=0.35',
                    '-o', 'synth.reverb.width=1.0', '-o', 'synth.reverb.level=0.7', str(sf2), str(mid)],
                   check=True, stderr=subprocess.DEVNULL)
    w = wave.open(str(raw)); x = np.frombuffer(w.readframes(w.getnframes()), np.int16).reshape(-1, 2).astype(float) / 32768
    raw.unlink()
    end = int((max(e[0] for p in parts for e in p.ev) / TPQ * 60 / bpm + 3.0) * SR)   # FluidSynth renders the
    if len(x) > end:                                                                # reverb down to silence:
        x = x[:end].copy(); x[-SR // 2:] *= np.linspace(1, 0, SR // 2)[:, None]     # keep 3 s after the last event
    bar_s = 4 * 60 / bpm
    t = np.arange(int(1.8 * SR)) / SR
    boom = np.sin(2 * np.pi * np.cumsum(45 * (32 / 45) ** (t / 1.8)) / SR) * np.exp(-t / 0.55) * np.minimum(t / 0.004, 1)
    sub = np.zeros(len(x))
    for b in booms:
        a = int(b * bar_s * SR)
        if a < len(sub): sub[a:a + len(boom)] += boom[:len(sub) - a]
    x = x + boom_gain * np.abs(x).max() * sub[:, None]
    ir = np.random.default_rng(9).standard_normal(int(3.0 * SR)) * np.exp(-np.arange(int(3.0 * SR)) / (0.55 * SR))
    ir = sosfilt(butter(2, 4500, 'low', fs=SR, output='sos'), ir); ir /= np.sqrt((ir ** 2).sum())
    wet = np.stack([fftconvolve(x[:, c], ir)[:len(x)] for c in range(2)], 1)
    x = x + tail * wet
    x *= 0.9 / np.abs(x).max()
    out = HERE / f'{name}_render.wav'
    with wave.open(str(out), 'wb') as o:
        o.setnchannels(2); o.setsampwidth(2); o.setframerate(SR)
        o.writeframes((x * 32767).astype(np.int16).tobytes())
    print(out, f'{len(x) / SR:.1f} s')
    return out
