"""Cuts a seamless game loop out of a full song (for example a Suno take).
It finds the tempo and the bars, then picks the N-bar stretch inside the loud part (the chorus) whose end flows best
back into its start. It crossfades the seam and normalizes peaks to about -1 dBFS.
Usage: python3 song_to_loop.py song.mp3 out.wav [--bars 16] [--bpm 140] [--min-loudness 0.8]
  --bpm is a hint (the real tempo is measured around it); --start SECONDS forces where the loop starts.
Needs numpy + scipy and ffmpeg. Encode for Unity: ffmpeg -i out.wav -c:a libvorbis -q:a 6 music_x.ogg"""
import argparse, subprocess, wave
import numpy as np
from scipy.signal import stft

SR = 48000
HOP = 256

def load(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '2', '-ar', str(SR), '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2).astype(np.float64)

def onset_envelope(mono, fmax=None):
    """Spectral flux: how much new energy appears in each frame (drum hits, sung syllables).
    fmax: only below that frequency (the kick and the low drums, which sit on the beat)."""
    f, _, z = stft(mono, SR, nperseg=2048, noverlap=2048 - HOP)
    if fmax: z = z[f < fmax]
    mag = np.log1p(10 * np.abs(z))
    flux = np.maximum(0.0, np.diff(mag, axis=1)).sum(0)
    flux -= np.convolve(flux, np.ones(32) / 32, 'same')
    return np.maximum(flux, 0.0), SR / HOP

def grid_score(env, fps, bpm, offset):
    """Mean onset strength on a beat grid (interpolated)."""
    period = 60.0 * fps / bpm
    pos = offset + period * np.arange(int((len(env) - 1 - offset) / period))
    return np.interp(pos, np.arange(len(env)), env).mean()

def find_tempo(env, fps, hint=None):
    # coarse: autocorrelation (FFT) in a plausible range
    n = len(env); spec = np.fft.rfft(env - env.mean(), 2 * n)
    ac = np.fft.irfft(spec * np.conj(spec))[:n]
    lags = np.arange(1, n); bpm = 60.0 * fps / lags
    lo, hi = (hint - 15, hint + 15) if hint else (80, 180)
    ok = (bpm >= lo) & (bpm <= hi)
    coarse = bpm[ok][np.argmax(ac[1:][ok])]
    # fine: the tempo whose beat grid lines up with the most onsets over the whole song
    best = (-1, coarse)
    for b in np.arange(coarse - 1.5, coarse + 1.5, 0.01):
        period = 60.0 * fps / b
        s = max(grid_score(env, fps, b, off) for off in np.linspace(0, period, 48, endpoint=False))
        if s > best[0]: best = (s, b)
    return best[1]

def find_phase(env_low, fps, bpm):
    """Where the beats fall: the grid offset with the most low-end hits on it."""
    period = 60.0 * fps / bpm
    offs = np.linspace(0, period, 96, endpoint=False)
    return offs[int(np.argmax([grid_score(env_low, fps, bpm, o) for o in offs]))]

def downbeat(env, fps, bpm, offset):
    """Which of the 4 beats starts the bar: the one with the strongest hits on average."""
    period = 60.0 * fps / bpm
    scores = [grid_score(env, fps, bpm / 4, offset + k * period) for k in range(4)]
    return offset + int(np.argmax(scores)) * period

def band_spectrum(x):
    _, _, z = stft(x, SR, nperseg=4096, noverlap=2048)
    m = np.abs(z).mean(1)
    edges = np.geomspace(4, len(m) - 1, 40).astype(int)       # ~log-spaced bands
    return np.log1p(np.array([m[a:b].mean() if b > a else m[a] for a, b in zip(edges[:-1], edges[1:])]))

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('song'); ap.add_argument('out')
    ap.add_argument('--bars', type=int, default=16)
    ap.add_argument('--bpm', type=float, default=None)
    ap.add_argument('--start', type=float, default=None)
    ap.add_argument('--min-loudness', type=float, default=0.8, help='only loops in the loudest part (quantile of bar loudness)')
    ap.add_argument('--crossfade', type=float, default=0.25)
    a = ap.parse_args()

    audio = load(a.song); mono = audio.mean(1)
    env, fps = onset_envelope(mono)
    env_low, _ = onset_envelope(mono, 150)
    bpm = find_tempo(env, fps, a.bpm)
    off = find_phase(env_low, fps, bpm)
    first = downbeat(env_low, fps, bpm, off) / fps              # first downbeat, seconds
    bar_s = 4 * 60.0 / bpm
    starts = first + bar_s * np.arange(int((len(mono) / SR - first) / bar_s))
    print(f'tempo {bpm:.2f} BPM, bar {bar_s:.3f} s, first downbeat {first:.2f} s, {len(starts)} bars')

    L = int(round(a.bars * bar_s * SR)); X = int(a.crossfade * SR); W = int(min(bar_s, 1.0) * SR)
    loud = np.array([np.sqrt(np.mean(mono[int(s * SR):int(s * SR) + int(bar_s * SR)] ** 2)) for s in starts])
    candidates = []
    for i, s in enumerate(starts):
        if a.start is not None and abs(s - a.start) > bar_s / 2: continue
        if i + a.bars >= len(starts): break
        s0 = int(s * SR); e0 = s0 + L
        if e0 + W > len(mono): break
        if s0 < W: continue                      # needs a little audio before the start to compare levels
        seg_loud = loud[i:i + a.bars]
        if a.start is None and seg_loud.min() < np.quantile(loud, a.min_loudness) * 0.7: continue
        # seam: what follows the end should sound like what follows the start (same place in the phrase)
        seam = np.abs(band_spectrum(mono[e0:e0 + W]) - band_spectrum(mono[s0:s0 + W])).mean()
        level = abs(np.log(np.sqrt(np.mean(mono[e0 - W:e0] ** 2)) / (np.sqrt(np.mean(mono[s0 - W:s0] ** 2)) + 1e-9) + 1e-9))
        candidates.append((seam + 0.5 * level - 0.3 * seg_loud.mean() / loud.max(), s, seam, seg_loud.mean()))
    if not candidates: raise SystemExit('no stretch of that length fits: try fewer --bars or a lower --min-loudness')
    candidates.sort()
    for c in candidates[:3]:
        print(f'  candidate start {c[1]:.2f} s: seam {c[2]:.3f}, loudness {c[3]:.3f}')
    score, s, seam, lv = candidates[0]
    s0 = int(s * SR); e0 = s0 + L
    print(f'loop: {s:.2f}-{s + a.bars * bar_s:.2f} s ({a.bars} bars), seam difference {seam:.3f}, {len(candidates)} candidates')

    loop = audio[s0:e0].copy()
    t = np.linspace(0, np.pi / 2, X)[:, None]
    loop[:X] = loop[:X] * np.sin(t) + audio[e0:e0 + X] * np.cos(t)   # equal-power: the end flows into the start
    loop *= 10 ** (-1.2 / 20) / np.abs(loop).max()
    with wave.open(a.out, 'wb') as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(loop, -1, 1) * 32767).astype(np.int16).tobytes())
    print(a.out, f'{len(loop) / SR:.3f} s')

if __name__ == '__main__':
    main()
