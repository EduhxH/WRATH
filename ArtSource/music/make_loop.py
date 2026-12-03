"""Turns an LMMS render into a seamless game loop: cuts it to exactly N bars, wraps the reverb tail
onto the start and normalizes peaks to about -1 dBFS (needs numpy).
Usage: python3 make_loop.py render.wav out.wav BPM [BARS=16]"""
import sys, wave
import numpy as np

src, dst, bpm = sys.argv[1], sys.argv[2], float(sys.argv[3])
bars = int(sys.argv[4]) if len(sys.argv) > 4 else 16
w = wave.open(src); sr = w.getframerate(); ch = w.getnchannels()
a = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).reshape(-1, ch).astype(float) / 32768
n = round(bars * 4 * 60 / bpm * sr)
loop, tail = a[:n].copy(), a[n:]
loop[:len(tail)] += tail
loop *= 10 ** (-1.2 / 20) / np.abs(loop).max()  # a bit under -1 dBFS: Vorbis encoding adds a little
with wave.open(dst, 'wb') as o:
    o.setnchannels(ch); o.setsampwidth(2); o.setframerate(sr)
    o.writeframes((np.clip(loop, -1, 1) * 32767).astype(np.int16).tobytes())
print(dst, f'{n / sr:.3f} s')
