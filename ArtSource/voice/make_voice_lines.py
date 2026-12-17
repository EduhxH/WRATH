"""Voice lines for the guide (Act 1-2) and the fallen angel (Acts 3-4), from the ElevenLabs takes in takes/.

Each take holds several lines (generated in one go so the voice stays the same); LINES below says where every line
starts in its take (from the whisper word timings in takes/*.words.json). Every line is cut, given its voice and written
to Assets/_Wrath/Resources/Audio/voice/<key>.ogg; the subtitle text lives in Scripts/Core/VoiceLines.cs.

Voices:
  guide  - the wisp: the take as it is, warm, a faint shimmer an octave up, a soft chorus and a cathedral echo.
  angel  - the angel when it grieves: fuller, in a huge stone hall.
  demon  - the titan: layers an octave and a fifth below driven into saturation, detuned "throats", a rasp,
           a ghost of the angel an octave up, a 6.5 s dark hall and long stereo echoes.
  turn   - angel until `turn` seconds, then demon, with a reverse-reverb swell rising into the first demonic word.
The demon part sounds like the approved demo (~/Music/angel_run_pilgrim_demo.mp3, the old make_angel_voice.py
with --demo-sounds): thunder on its first word, two sub drops and the abyss rumble (beds/abyss_rumble.wav) under it.

python3 make_voice_lines.py [key ...]        (no keys = every line)
python3 make_voice_lines.py --demo out.mp3   (all lines in a row, for listening)
Needs numpy, scipy and ffmpeg with the rubberband filter.
"""
import json, pathlib, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 48000
HERE = pathlib.Path(__file__).resolve().parent
TAKES = HERE / 'takes'
BEDS = HERE / 'beds'
AUDIO = HERE.parents[1] / 'Assets/_Wrath/Resources/Audio'
OUT = HERE.parents[1] / 'Assets/_Wrath/Resources/Audio/voice'

# key: (take, start s, voice, turn s or None) - the line ends where the next one in the same take starts
LINES = {
    'guide_wake':        ('guide_lines', 0.0, 'guide', None),
    'guide_stay_close':  ('guide_lines', 6.2, 'guide', None),
    'guide_this_way':    ('guide_lines', 10.3, 'guide', None),
    'guide_relics':      ('guide_lines', 12.7, 'guide', None),
    'guide_blade':       ('guide_lines', 18.7, 'guide', None),
    'guide_well':        ('guide_lines', 24.4, 'guide', None),
    'guide_breathe':     ('guide_lines', 30.6, 'guide', None),
    'guide_fallen':      ('guide_lines', 33.9, 'guide', None),
    # Ato 2, durante a luta (outra voz do Voice Design, o "WRATH Guide" original sumiu da conta; mesmo efeito)
    'guide_servants':    ('guide_combat', 0.0, 'guide', None),
    'guide_seal':        ('guide_combat', 4.7, 'guide', None),
    'guide_thurifer':    ('guide_combat', 8.24, 'guide', None),
    'guide_golem':       ('guide_combat', 14.1, 'guide', None),
    'guide_chain':       ('guide_combat', 18.34, 'guide', None),
    'guide_unbound':     ('guide_combat', 22.4, 'guide', None),
    'guide_heal':        ('guide_combat', 25.1, 'guide', None),
    'angel_run_pilgrim': ('angel_run_pilgrim', 0.0, 'turn', 7.9),
    'angel_hear_heart':  ('angel_lines', 0.0, 'demon', None),
    'angel_every_road':  ('angel_lines', 4.1, 'demon', None),
    'angel_closer':      ('angel_lines', 8.8, 'demon', None),
    'angel_kneel':       ('angel_lines', 12.7, 'demon', None),
    'angel_up_is_down':  ('angel_lines', 14.2, 'demon', None),
    'angel_rest':        ('angel_lines', 21.2, 'angel', None),
    'angel_go_then':     ('angel_lines', 25.0, 'demon', None),
    'angel_look_at_me':  ('angel_lines', 31.1, 'demon', None),
    'angel_sky_now':     ('angel_lines', 35.7, 'demon', None),
    'angel_off_me':      ('angel_lines', 41.8, 'demon', None),
    'angel_cling':       ('angel_lines', 43.7, 'demon', None),
    'angel_laughing':    ('angel_lines', 50.4, 'demon', None),
    'angel_blind':       ('angel_lines', 57.3, 'demon', None),
    'angel_nine':        ('angel_lines', 60.2, 'angel', None),
    # Act 2: the tongue of angels (an invented language; the subtitles are Greek letters)
    'tongue_calm_01':    ('angel_tongue', 0.0, 'angel', None),     # Aeshar-im... vel toh-aar nesh-ael. Ombrah... sel-aun.
    'tongue_calm_02':    ('angel_tongue', 7.2, 'angel', None),     # Ommanei... tharesh val-ae... dohr-im ash-aal.
    'tongue_rage_01':    ('angel_tongue', 12.0, 'demon', None),    # Nah-esh! Varr-ak tohm... ESH-KALAR!
    'tongue_rage_02':    ('angel_tongue', 16.45, 'demon', None),   # Ul-maresh vaek... dohr... KHA-ZAEL!
    'tongue_judgement':  ('angel_tongue', 20.65, 'demon', None),   # Sar-avim... lu-teth oruun... DAAL-ESH!
    'tongue_summon':     ('angel_tongue', 25.4, 'demon', None),    # Khol-umah, vesh kerat... ahn-ruul!
}
# starts of lines that were cut from the game: they still end the line before them in the take
BOUNDS = {'guide_lines': [6.2, 10.3, 12.7, 18.7, 24.4, 30.6], 'angel_lines': [47.1]}
TAIL = {'guide': 1.6, 'angel': 3.0, 'demon': 4.0, 'turn': 4.0}   # room for the echo after the last word


# ---------------------------------------------------------------- audio tools
def decode(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64)


def pitched(x, semitones, formant='shifted'):
    """Pitch shift with rubberband (through ffmpeg), same length."""
    f = f'rubberband=pitch={2 ** (semitones / 12):.6f}:formant={formant}:transients=smooth'
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-af', f,
                          '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'],
                         input=x.astype(np.float32).tobytes(), capture_output=True, check=True).stdout
    y = np.frombuffer(raw, np.float32).astype(np.float64)
    return fit(y, len(x))


def filt(x, kind, f, order=2):
    return sosfilt(butter(order, f, kind, fs=SR, output='sos'), x)


def fit(x, n):
    return x[:n] if len(x) >= n else np.pad(x, (0, n - len(x)))


def delay(x, seconds):
    return np.concatenate([np.zeros(int(seconds * SR)), x])[:len(x)]


def drive(x, amount):
    peak = np.abs(x).max() + 1e-9
    return np.tanh(x / peak * amount) / np.tanh(amount) * peak


def ramp(n, at, length):
    t = np.arange(n) / SR
    k = np.clip((t - at) / max(length, 1e-6), 0, 1)
    return 0.5 - 0.5 * np.cos(np.pi * k)


def hall_ir(seconds, darkness, predelay=0.03, seed=0):
    """Stereo impulse response of a huge stone hall: decaying noise that gets darker as it fades."""
    r = np.random.default_rng(seed)
    n = int(seconds * SR)
    t = np.arange(n) / SR
    env = np.exp(-6.9 * t / seconds)
    irs = []
    for ch in range(2):
        noise = r.standard_normal(n) * env
        mix = np.clip(t / seconds * 2.5, 0, 1)
        ir = filt(noise, 'low', 7000) * (1 - mix) + filt(noise, 'low', darkness) * mix
        ir = np.concatenate([np.zeros(int(predelay * SR) + ch * 37), ir])
        irs.append(ir / np.sqrt((ir ** 2).sum()))
    return irs


def reverb(x, ir, wet):
    return [x * (1 - wet) + fftconvolve(x, h)[:len(x)] * wet for h in ir]


def echoes(x, taps):
    """Discrete stereo echoes thrown back from far walls: taps = [(seconds, gain, pan -1..1)]."""
    L, R = np.zeros(len(x)), np.zeros(len(x))
    for sec, g, pan in taps:
        e = filt(delay(x, sec), 'band', [180, 3500]) * g
        L += e * np.sqrt((1 - pan) / 2) * 1.4
        R += e * np.sqrt((1 + pan) / 2) * 1.4
    return L, R


# ---------------------------------------------------------------- voices
def guide_voice(dry):
    body = filt(dry, 'high', 90)
    body = body + filt(body, 'band', [2500, 6000]) * 0.15                    # a little air
    shimmer = filt(pitched(dry, 12, 'preserved'), 'high', 2500) * 0.07       # light above her
    chorus = (delay(pitched(dry, 0.08), 0.013) + delay(pitched(dry, -0.08), 0.019)) * 0.12
    x = body + shimmer + chorus
    L, R = reverb(x, hall_ir(2.4, 4000, predelay=0.02, seed=5), 0.24)
    eL, eR = echoes(x, [(0.24, 0.07, -0.7), (0.43, 0.05, 0.7)])
    return L + eL, R + eR


def angel_parts(dry):
    return filt(dry, 'high', 70) + filt(dry, 'low', 220) * 0.35


def demon_body(dry):
    low = drive(filt(pitched(dry, -12), 'low', 1800), 3.0) * 0.95 + drive(filt(pitched(dry, -7), 'low', 2200), 2.2) * 0.45
    throats = sum(delay(pitched(dry, c / 100.0), d) for c, d in [(-18, 0.011), (14, 0.017), (-9, 0.023)]) / 3
    grit = drive(filt(dry, 'band', [900, 5000]), 6.0) * 0.25
    ghost = filt(pitched(dry, 12, 'preserved'), 'high', 1500) * 0.10
    return filt(dry * 0.75 + low + throats * 0.35 + grit + ghost, 'high', 35)


def demon_space(x):
    L, R = reverb(x, hall_ir(6.5, 1400, predelay=0.05, seed=2), 0.42)
    eL, eR = echoes(x, [(0.33, 0.30, -0.8), (0.61, 0.24, 0.8), (1.05, 0.17, -0.5), (1.6, 0.11, 0.6), (2.3, 0.07, 0)])
    return L + eL, R + eR


def angel_voice(dry):
    return reverb(angel_parts(dry), hall_ir(3.2, 2500, seed=1), 0.3)


def turn_voice(dry, turn):
    n = len(dry)
    k = ramp(n, turn - 0.12, 0.15)
    aL, aR = reverb(angel_parts(dry) * (1 - k), hall_ir(3.2, 2500, seed=1), 0.28)
    body = demon_body(dry)
    d = body * k
    w0, w1 = int((turn - 0.05) * SR), int((turn + 0.9) * SR)
    word = np.zeros(n); word[w0:w1] = body[w0:w1]
    rev = fftconvolve(word[::-1], hall_ir(2.5, 3000, seed=3)[0])[:n][::-1]
    swell = rev * ramp(n, turn - 1.8, 1.6) * (1 - ramp(n, turn, 0.05))
    swell = swell / (np.abs(swell).max() + 1e-9) * np.abs(d).max() * 0.55
    dL, dR = demon_space(d)
    return aL + dL + swell, aR + dR + swell


def sound(path, n, at, gain, rate=1.0):
    """A sound file mixed in at `at` seconds; rate < 1 plays it slower and deeper."""
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-af', f'asetrate={SR * rate:.0f},aresample={SR}',
                          '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'], capture_output=True, check=True).stdout
    s = np.frombuffer(raw, np.float32).astype(np.float64) * gain
    out = np.zeros(n)
    i = int(at * SR)
    if 0 <= i < n: out[i:i + len(s)] += s[:n - i]
    return out


def demo_bed(n, turn, speech_end, seed):
    """What the demo lays under the titan: thunder on the first demonic word, sub drops, the abyss rumble."""
    rate = np.random.default_rng(seed).uniform(0.85, 1.05)                  # every line gets its own thunder
    thunder = sound(next(AUDIO.glob('ambience/thunder_near_01.ogg')), n, turn - 0.05, 0.55, rate)
    loop = decode(BEDS / 'abyss_rumble.wav')
    rumble = np.tile(loop, n // len(loop) + 1)[:n] * ramp(n, turn - 0.3, 1.2)
    rumble = filt(rumble, 'low', 300) * (1 - ramp(n, n / SR - 2.5, 2.5))
    t = np.arange(int(2.5 * SR)) / SR
    drop = np.sin(2 * np.pi * (55 * t - 12 * t ** 2 / 2)) * np.exp(-t * 1.6) * 0.7
    boom = np.zeros(n)
    for at in [turn] + ([turn + 1.6] if speech_end > turn + 1.8 else []):   # the second drop only under a long line
        i = int(at * SR); boom[i:i + len(drop)] += drop[:n - i]
    return thunder + rumble * 0.6 + boom


# ---------------------------------------------------------------- lines
def cut(key):
    take, start, voice, turn = LINES[key]
    words = json.loads((TAKES / f'{take}.words.json').read_text())
    starts = sorted([s for t, s, v, u in LINES.values() if t == take] + BOUNDS.get(take, []))
    nxt = next((s for s in starts if s > start + 0.01), None)
    x = decode(TAKES / f'{take}.mp3')
    last = max((e for s, e, w in words if s >= start - 0.05 and (nxt is None or s < nxt - 0.05)), default=len(x) / SR)
    a = max(0.0, start - 0.12)
    b = min(last + 0.35, (nxt - 0.08) if nxt else len(x) / SR)
    y = x[int(a * SR):int(b * SR)].copy()
    f = int(0.01 * SR); y[:f] *= np.linspace(0, 1, f)
    f = int(0.06 * SR); y[-f:] *= np.linspace(1, 0, f)
    return y, voice, (turn - a if turn is not None else None)


def render(key):
    dry, voice, turn = cut(key)
    speech_end = len(dry) / SR - 0.35
    dry = fit(dry, len(dry) + int(TAIL[voice] * SR))
    if voice == 'guide': L, R = guide_voice(dry)
    elif voice == 'angel': L, R = angel_voice(dry)
    elif voice == 'demon': L, R = demon_space(demon_body(dry))
    else: L, R = turn_voice(dry, turn)
    if voice in ('demon', 'turn'):
        bed = demo_bed(len(dry), turn if voice == 'turn' else 0.12, speech_end, seed=sum(map(ord, key)))
        L, R = L + bed, R + bed
    out = np.stack([L, R], 1)
    out = filt(out.T, 'high', 25).T
    # trim the silent end of the tail, then level: -1 dBFS peak
    e = np.abs(out).max(1)
    end = len(e) - np.argmax(e[::-1] > e.max() * 10 ** (-60 / 20))
    out = out[:min(len(out), end + int(0.05 * SR))]
    out *= 10 ** (-1 / 20) / np.abs(out).max()
    return out


def write(path, out):
    pcm = (np.clip(out, -1, 1) * 32767).astype(np.int16)
    args = ['-c:a', 'libvorbis', '-q:a', '6'] if path.suffix == '.ogg' else ['-b:a', '192k']
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', str(SR), '-ac', '2', '-i', '-', *args, str(path)],
                   input=pcm.tobytes(), check=True)


def main():
    args = sys.argv[1:]
    if args[:1] == ['--demo']:
        gap = np.zeros((int(0.8 * SR), 2))
        out = np.concatenate([np.concatenate([render(k), gap]) for k in LINES])
        write(pathlib.Path(args[1]), out)
        print(args[1], f'{len(out) / SR:.0f} s')
        return
    OUT.mkdir(exist_ok=True)
    for key in (args or LINES):
        out = render(key)
        write(OUT / f'{key}.ogg', out)
        print(f'voice/{key}.ogg  {len(out) / SR:5.1f} s')


if __name__ == '__main__':
    main()
