"""Replaces the core synthesized sounds with real CC0 recordings from Freesound (the synth ones did not hit hard).
For every sound below: downloads the Freesound HQ preview (cached in recorded_cache/), trims the silence, keeps the
first hit where a file holds several, cuts it to length, matches the loudness of the file it replaces (so the Mix
table in Sfx.cs keeps its balance), peaks at -1 dBFS at most, and writes Assets/_Wrath/Resources/Audio/<target>_NN.wav.
Also writes CREDITS.md. The other sounds stay synthesized (make_game_sfx.py skips the names made here).
The act3/, act4/ and epilogue/ files replace sounds that ChaseSynth/AbyssSynth synthesize in code (Core/RecordedClips.cs
picks them up): they match the loudness stored in synth_loudness.json (measured from the synthesized clips), and the
*_loop ones are cut from a long recording with a crossfade so they loop without a seam.
Run with a Python that has numpy + scipy, and ffmpeg: python3 import_recorded.py [dash footstep ...]
(names filter the targets; with none, every sound is rebuilt)
Every source is CC0 (public domain): no attribution needed, but CREDITS.md lists them anyway."""
import json, pathlib, subprocess, sys, urllib.request, wave
import numpy as np
from scipy.ndimage import minimum_filter1d
from scipy.signal import butter, sosfilt

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / 'Assets/_Wrath/Resources/Audio'
CACHE = HERE / 'recorded_cache'
SR = 48000

# (target, Freesound id, author, title, preview path), in order: _01, _02...
SOURCES = [
    ('player/dash', 60013, 'qubodup', 'Whoosh', '60/60013_71257-hq.mp3'),
    ('player/jump', 389590, 'Jofae', 'Swing Woosh', '389/389590_6512973-hq.mp3'),
    ('player/land', 172960, 'qubodup', "Jump Landing [remix MentalSanityOff's jumping 148796]", '172/172960_71257-hq.mp3'),
    ('player/footstep', 166509, 'Yoyodaman234', 'concrete footstep 1', '166/166509_2792951-hq.mp3'),
    ('player/footstep', 521590, 'Fission9', 'Hiking Boot Footsteps on Stone', '521/521590_9395330-hq.mp3'),
    ('player/wall_jump', 572459, 'nhill2003', 'jump_land.wav', '572/572459_7139862-hq.mp3'),
    ('player/slam_impact', 504626, 'leonelmail', 'BODY FALL - V HVY - DIRT', '504/504626_4437257-hq.mp3'),
    ('player/hurt', 547209, 'MrFossy', 'Voice_AdultMale_PainGrunts_09.wav', '547/547209_129727-hq.mp3'),
    ('player/hurt', 719053, 'unfa', 'Oof (original)', '719/719053_1038806-hq.mp3'),
    ('player/hurt', 413186, 'micahlg', 'male_hurt9.ogg', '413/413186_8090574-hq.mp3'),
    ('player/death', 345456, 'Artmasterrich', 'Male_Death_04', '345/345456_4038846-hq.mp3'),
    ('player/parry_deflect', 275159, 'Bird_man', 'Sword Clash.wav', '275/275159_4745081-hq.mp3'),
    ('player/parry_punch', 244513, 'JewTwinz', 'Realistic Punch', '244/244513_2756077-hq.mp3'),
    ('weapons/sword_swing', 60024, 'qubodup', 'swosh swinging sword 37.flac', '60/60024_71257-hq.mp3'),
    ('weapons/sword_swing', 60004, 'qubodup', 'Fast Sword Swing Sound', '60/60004_71257-hq.mp3'),
    ('weapons/sword_swing', 367182, 'GaussTheWizard', 'swing.mp3', '367/367182_5065048-hq.mp3'),
    ('weapons/sword_hit_flesh', 385966, 'minituffy', 'Large Swede Stab with Whoosh.wav', '385/385966_4705955-hq.mp3'),
    ('weapons/sword_hit_flesh', 344404, 'jawbutch', 'Knife Stab Melon.wav', '344/344404_4986214-hq.mp3'),
    ('weapons/sword_hit_flesh', 323526, 'Kreastricon62', 'Bloody Blade 2.wav', '323/323526_4336114-hq.mp3'),
    ('weapons/sword_cut_projectile', 406562, 'Anthousai', 'hit - metallic 01.wav', '406/406562_5923045-hq.mp3'),
    ('weapons/sword_thrust_release', 524215, 'magnuswaker', 'Schwing 1', '524/524215_11537497-hq.mp3'),
    ('weapons/shotgun_fire', 427595, 'michorvath', '20 gauge shotgun gunshot', '427/427595_3094998-hq.mp3'),
    ('weapons/nailgun_fire', 362329, 'tec_studio', 'Nail_Gun.wav', '362/362329_1431924-hq.mp3'),
    ('weapons/nailgun_fire', 131304, 'reg7783', 'air_nailer_single_shot_1.wav', '131/131304_2394357-hq.mp3'),
    ('weapons/nailgun_fire', 233634, 'abstraktgeneriert', 'Nail #1.wav', '233/233634_3610778-hq.mp3'),
    ('weapons/rocket_fire', 521377, 'Jarusca', 'Rocket Launch', '521/521377_10847299-hq.mp3'),
    ('weapons/explosion', 482993, 'V-ktor', 'large explosion 1', '482/482993_8836484-hq.mp3'),
    ('weapons/explosion', 136765, 'mitchelk', 'Explode001', '136/136765_2482480-hq.mp3'),
    ('weapons/impact_flesh', 138481, 'JustInvoke', 'Bullet Blood 4', '138/138481_758593-hq.mp3'),
    ('weapons/impact_flesh', 779805, 'modusmogulus', 'Meaty Damage Impact', '779/779805_15956618-hq.mp3'),
    ('weapons/impact_flesh', 511194, 'Pablobd', 'Headshot.wav', '511/511194_5701403-hq.mp3'),
    ('weapons/impact_stone', 392975, 'morganpurkis', 'Ricochet 2.wav', '392/392975_5937039-hq.mp3'),
    ('weapons/impact_stone', 634884, 'harrisonlace', 'fx_ricochet.wav', '634/634884_9839964-hq.mp3'),
    ('weapons/impact_stone', 148840, 'cedarstudios', 'ricochet.mp3', '148/148840_2676248-hq.mp3'),
    ('weapons/impact_stone', 319229, 'worthahep88', 'Single Rock hit dirt 2.wav', '319/319229_3443504-hq.mp3'),
    ('weapons/sword_draw', 107589, 'Qat', 'unsheath_sword.wav', '107/107589_1855536-hq.mp3'),
    ('weapons/shotgun_draw', 449614, 'dasBUTCHER84', 'SXP_SHOTGUN_RACK_01', '449/449614_9348290-hq.mp3'),
    ('weapons/nailgun_draw', 405538, 'nebulasnails', 'Pistol Cock.wav', '405/405538_2723982-hq.mp3'),
    ('weapons/rocket_draw', 442847, 'krucifix', 'Gun Cock.wav', '442/442847_2237208-hq.mp3'),
    ('enemies/husk_growl', 133974, 'MrPokephile', 'Horrific Zombie Growl', '133/133974_2449149-hq.mp3'),
    ('enemies/husk_growl', 163446, 'Under7dude', 'Zombie 3', '163/163446_2943714-hq.mp3'),
    ('enemies/husk_lunge', 179345, 'lolamadeus', 'Monster Zombie Scream.wav', '179/179345_544580-hq.mp3'),
    ('enemies/husk_death', 555412, 'tonsil5', 'Zombie Death 1.wav', '555/555412_8247784-hq.mp3'),
    ('enemies/husk_death', 534602, 'JollyGreenZ', 'ZombieDeath.wav', '534/534602_7178828-hq.mp3'),
    ('gore/blood_spray', 55234, 'SlykMrByches', 'Splattt.mp3', '55/55234_664701-hq.mp3'),
    ('gore/blood_spray', 453769, 'kyles', 'blood squirt gob splash sponge.flac', '453/453769_612689-hq.mp3'),
    ('gore/gib_burst', 641046, 'magnuswaker', 'Gore Impact - "LOT OF HEART"', '641/641046_11537497-hq.mp3'),
    ('gore/gib_bounce', 445109, 'Breviceps', 'Mud Splat', '445/445109_9159316-hq.mp3'),
    ('gore/gib_bounce', 360942, 'gprosser', 'splat.ogg', '360/360942_5406151-hq.mp3'),
    ('gore/gib_bounce', 495118, 'nebulasnails', 'Wet Splat 1.mp3', '495/495118_2723982-hq.mp3'),
    ('ui/ui_hitmarker', 570335, 'User391915396', 'Hitmarker Sound Effect', '570/570335_6384533-hq.mp3'),
    ('ui/ui_kill', 144159, 'cinevid', 'BreakingNeck.wav', '144/144159_394245-hq.mp3'),
    # Act 3 "Run for Your Life" (ChaseSynth)
    ('act3/rumble', 217657, 'Reitanna', 'earth rumble.wav', '217/217657_950925-hq.mp3'),
    ('act3/stoneburst', 703247, 'xkeril', 'Big falling debris (crash)', '703/703247_13504080-hq.mp3'),
    ('act3/stoneburst', 703248, 'xkeril', 'Fall debris (crash)', '703/703248_13504080-hq.mp3'),
    ('act3/shatter', 755522, 'zatar', 'breaking_concrete', '755/755522_5338586-hq.mp3'),
    ('act3/thud', 346695, 'deleted_user_2104797', 'Body fall_01.wav', '346/346695_2104797-hq.mp3'),
    ('act3/whoosh', 683101, 'florianreichelt', 'quick woosh', '683/683101_6253486-hq.mp3'),
    ('act3/whoosh', 169867, 'Halgrimm', 'swoosh', '169/169867_2834921-hq.mp3'),
    ('act3/scream', 333832, 'nick121087', 'Demonic Woman Scream.wav', '333/333832_3840537-hq.mp3'),
    ('act3/glass', 141563, 'avrahamy', 'Glass Break', '141/141563_1422573-hq.mp3'),
    ('act3/step', 436525, 'KikeVilaplana', 'Footsteps Gravel Running-Stop', '436/436525_8938826-hq.mp3'),
    ('act3/land', 819656, 'DeqstersLab', 'Human jumping down to gravel w/ impact', '819/819656_189858-hq.mp3'),
    ('act3/heartbeat', 22416, 'Lunardrive', 'Four Heartbeats HQ_BeatSmith.wav', '22/22416_120830-hq.mp3'),
    ('act3/wind_loop', 159509, 'mistersherlock', 'Halloween - Graveyard At Night Howling Wind.mp3', '159/159509_2720985-hq.mp3'),
    # Act 4 "Up Is Down" (AbyssSynth)
    ('act4/clack', 268055, 'jobel0092', 'two large cobblestone blocks', '268/268055_2795042-hq.mp3'),
    ('act4/slide', 844329, 'NahuelMartinez', 'Stone Slab Door Grinding - Heavy Rock Scrape (Mono)', '844/844329_17689204-hq.mp3'),
    ('act4/flap', 389634, '_stubb', 'Wing Flap 1.wav', '389/389634_6068748-hq.mp3'),
    ('act4/flap', 389633, '_stubb', 'Wing Flap 2.wav', '389/389633_6068748-hq.mp3'),
    ('act4/roar', 476083, 'icyjim', 'cloverfield roar.wav', '476/476083_5626564-hq.mp3'),
    ('act4/groan', 222521, 'uagadugu', 'Cracking Earthquake (cracking soil, cracking stone)', '222/222521_255863-hq.mp3'),
    ('act4/shatter', 541601, 'matt_ratz', 'Shattering Chandelier.mp3', '541/541601_7664885-hq.mp3'),
    ('act4/gust', 146932, 'crashoverride6', 'Wind Gust', '146/146932_1274078-hq.mp3'),
    ('act4/impact', 513694, 'kasparsj', 'impact-stone-heavy.wav', '513/513694_914915-hq.mp3'),
    ('act4/grab', 743243, 'qubodup', 'Move Stone Rune 1', '743/743243_71257-hq.mp3'),
    ('act4/scrape', 816743, 'YannSauvin', 'Climbing a rock, shoes and hands', '816/816743_6921828-hq.mp3'),
    ('act4/wind_loop', 397947, 'squashy555', 'foreboding wind.wav', '397/397947_1149179-hq.mp3'),
    ('act4/rumble_loop', 203281, 'metrostock99', 'EARTHQUAKE OR DISTANT SPACE SHUTTLE RUMBLE.WAV', '203/203281_1256155-hq.mp3'),
    # Epilogue valley (AbyssSynth)
    ('epilogue/stream_loop', 231536, 'VKProduktion', 'Creek 06 (loop)', '231/231536_4034520-hq.mp3'),
    ('epilogue/breeze_loop', 181252, 'mario1298', 'a gentle breeze, wind 3', '181/181252_499617-hq.mp3'),
    ('epilogue/bird', 182500, 'swiftoid', 'Birds chirping 04', '182/182500_854782-hq.mp3'),
]

# target -> (max length in seconds, keep only the first hit)
SHAPE = {
    'player/dash': (0.6, False), 'player/jump': (0.32, True), 'player/land': (0.45, True), 'player/footstep': (0.45, True),
    'player/wall_jump': (0.42, True), 'player/slam_impact': (1.6, False), 'player/hurt': (0.45, True),
    'player/death': (1.1, False), 'player/parry_deflect': (0.6, False), 'player/parry_punch': (0.4, True),
    'weapons/sword_swing': (0.55, True), 'weapons/sword_hit_flesh': (0.75, False), 'weapons/sword_cut_projectile': (0.6, False),
    'weapons/sword_thrust_release': (1.0, False), 'weapons/shotgun_fire': (1.4, False), 'weapons/nailgun_fire': (0.2, True),
    'weapons/rocket_fire': (1.4, False), 'weapons/explosion': (3.0, False), 'weapons/impact_flesh': (0.45, True),
    'weapons/impact_stone': (0.45, True), 'weapons/sword_draw': (1.0, False), 'weapons/shotgun_draw': (0.5, False),
    'weapons/nailgun_draw': (0.8, False), 'weapons/rocket_draw': (1.0, False), 'enemies/husk_growl': (2.0, False),
    'enemies/husk_lunge': (0.9, False), 'enemies/husk_death': (1.5, False), 'gore/blood_spray': (0.9, False),
    'gore/gib_burst': (1.1, False), 'gore/gib_bounce': (0.4, True), 'ui/ui_hitmarker': (0.15, True), 'ui/ui_kill': (0.6, False),
    'act3/rumble': (1.8, False), 'act3/stoneburst': (1.1, False), 'act3/shatter': (1.0, False), 'act3/thud': (0.45, True),
    'act3/whoosh': (0.6, False), 'act3/scream': (2.2, False), 'act3/glass': (1.1, False), 'act3/step': (0.25, True),
    'act3/land': (0.45, True), 'act3/heartbeat': (0.7, False),
    'act4/clack': (0.3, True), 'act4/slide': (1.2, False), 'act4/flap': (1.2, False), 'act4/roar': (3.5, False),
    'act4/groan': (1.8, False), 'act4/shatter': (2.4, False), 'act4/gust': (1.8, False), 'act4/impact': (1.0, False),
    'act4/grab': (0.3, True), 'act4/scrape': (0.35, True), 'epilogue/bird': (1.4, False),
}
SLICE_STEPS = {521590: 3,   # "Hiking Boot Footsteps on Stone" holds several steps: footstep_02..04 are cut from it
               436525: 4, 268055: 3, 816743: 4, 182500: 3}
OFFSET = {217657: 4.0, 755522: 0.5, 844329: 1.0, 222521: 3.0, 816743: 6.0, 182500: 1.0}   # seconds skipped before the cut
LOOPS = {'act3/wind_loop': (7.0, 8.0), 'act4/wind_loop': (55.0, 8.0), 'act4/rumble_loop': (15.0, 6.0),
         'epilogue/stream_loop': (13.0, 10.0), 'epilogue/breeze_loop': (108.5, 10.0)}   # (start, length) s: the steadiest stretch
SYNTH = json.loads((HERE / 'synth_loudness.json').read_text())   # loudness of the synthesized Act 3/4 sounds

def load(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64)

def envelope(x, win=0.01):
    n = max(1, int(win * SR))
    return np.sqrt(np.convolve(x ** 2, np.ones(n) / n, 'same'))

def hits(x, gap=0.12, db=-30):
    """Start of every separate hit: the level stays below db (from the peak) for at least gap seconds in between."""
    e = envelope(x)
    loud = np.flatnonzero(e > e.max() * 10 ** (db / 20))
    if len(loud) == 0: return [0]
    return [int(loud[0])] + [int(b) for a, b in zip(loud[:-1], loud[1:]) if b - a > gap * SR]

def shape(x, max_len, first_only, start=None):
    x = sosfilt(butter(2, 30, 'high', fs=SR, output='sos'), x)
    found = hits(x)
    s = max(0, (found[0] if start is None else start) - int(0.004 * SR))
    end = min(len(x), s + int(max_len * SR))
    if first_only:
        later = [h for h in found if h > s + int(0.05 * SR)]
        if later: end = min(end, later[0] - int(0.01 * SR))
    y = x[s:end].copy()
    f = min(len(y) // 4, int(0.08 * SR))
    y[len(y) - f:] *= np.linspace(1, 0, f) ** 2               # soft end
    a = int(0.002 * SR); y[:a] *= np.linspace(0, 1, a)
    return y

def make_loop(x, start, length, fade=0.6):
    """length seconds from start that loop without a seam: the bit after the end is crossfaded into the beginning."""
    x = sosfilt(butter(2, 30, 'high', fs=SR, output='sos'), x)
    s, n, f = int(start * SR), int(length * SR), int(fade * SR)
    y = x[s:s + n + f].copy()
    assert len(y) == n + f, 'recording too short for this loop'
    t = np.linspace(0, np.pi / 2, f)
    y[:f] = y[:f] * np.sin(t) + y[n:n + f] * np.cos(t)     # equal-power crossfade
    return y[:n]

def limit(y, ceiling=10 ** (-1 / 20), most=9):
    """Peak limiter (6 ms look-around, at most `most` dB of reduction): recordings have sharper peaks than the
    synthesized sounds, so without it they would end up quieter than what they replace."""
    r = np.minimum(1, ceiling / np.maximum(np.abs(y), 1e-9))
    n = int(0.006 * SR)
    r = np.convolve(minimum_filter1d(r, 2 * n + 1), np.ones(n) / n, 'same')
    return np.clip(y * np.maximum(r, 10 ** (-most / 20)), -ceiling, ceiling)

def level_to(y, ref, measure):
    """Gain plus the limiter until measure() matches ref (the synthesized sound's level); at most 4 dB of extra push (more distorts)."""
    gain = first = ref / measure(y)
    for _ in range(5):
        out = limit(y * gain)
        m = measure(out)
        if abs(m / ref - 1) < 0.03 or gain >= first * 1.6: break
        gain = min(gain * ref / m, first * 1.6)
    return out

def loudness(x):
    """The loudest 50 ms (RMS): what the ear compares between short sounds."""
    return envelope(x, 0.05).max()

def old_loudness(path):
    if not path.exists(): return None
    w = wave.open(str(path))
    a = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32768
    if w.getnchannels() == 2: a = a.reshape(-1, 2).mean(1)
    return loudness(a)

def save(path, y, stereo):
    pcm = (np.clip(y, -1, 1) * 32767).astype(np.int16)
    if stereo: pcm = np.repeat(pcm[:, None], 2, 1)
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(2 if stereo else 1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())

def main():
    CACHE.mkdir(exist_ok=True)
    only = sys.argv[1:]
    counters, credits = {}, []
    for target, sid, user, title, preview in SOURCES:      # credits list every file, even when only some are rebuilt
        for _ in range(SLICE_STEPS.get(sid, 1)):
            counters[target] = counters.get(target, 0) + 1
            credits.append(f'| `{target}_{counters[target]:02d}.wav` | [{title}](https://freesound.org/people/{user}/sounds/{sid}/) | {user} |')
    counters = {}
    for target, sid, user, title, preview in SOURCES:
        if only and not any(o in target for o in only): continue
        src = CACHE / f'{sid}.mp3'
        if not src.exists():
            req = urllib.request.Request('https://cdn.freesound.org/previews/' + preview, headers={'User-Agent': 'Mozilla/5.0'})
            src.write_bytes(urllib.request.urlopen(req, timeout=30).read())
        x = load(src)
        if target in LOOPS:
            counters[target] = counters.get(target, 0) + 1
            name = f'{target}_{counters[target]:02d}.wav'
            y = make_loop(x, *LOOPS[target])
            (AUDIO / name).parent.mkdir(exist_ok=True)
            save(AUDIO / name, level_to(y, SYNTH[target]['rms'], lambda v: np.sqrt((v ** 2).mean())), False)
            print(f'{name:38s} <- {sid:>6} {title[:38]:38s} {len(y) / SR:.2f} s (loop)')
            continue
        x = x[int(OFFSET.get(sid, 0) * SR):]
        max_len, first = SHAPE[target]
        starts = hits(sosfilt(butter(2, 30, 'high', fs=SR, output='sos'), x))[:SLICE_STEPS[sid]] if sid in SLICE_STEPS else [None]
        for st in starts:
            counters[target] = counters.get(target, 0) + 1
            name = f'{target}_{counters[target]:02d}.wav'
            y = shape(x, max_len, first, st)
            synth = SYNTH.get(target) or SYNTH.get(f'{target}_01')
            if synth:                                   # Act 3/4: as loud as the synthesized sound it replaces
                (AUDIO / name).parent.mkdir(exist_ok=True)
                save(AUDIO / name, level_to(y, synth['peak50ms'], loudness), False)
                print(f'{name:38s} <- {sid:>6} {title[:38]:38s} {len(y) / SR:.2f} s')
                continue
            ref = old_loudness(AUDIO / name)
            gain = ref / loudness(y) if ref else 1.0
            gain = min(gain, 10 ** (-1 / 20) / np.abs(y).max())      # never above -1 dBFS
            save(AUDIO / name, y * gain, target.startswith('ui/'))
            print(f'{name:38s} <- {sid:>6} {title[:38]:38s} {len(y) / SR:.2f} s')
    (HERE / 'CREDITS.md').write_text(
        '# Recorded sound effects\n\nAll from [Freesound](https://freesound.org), all **CC0** (public domain). '
        'Trimmed, cut and leveled by `import_recorded.py`. The other files in `Resources/Audio` are synthesized by '
        '`make_game_sfx.py`; the `act3/`, `act4/` and `epilogue/` files replace sounds that Act 3 and Act 4 synthesize '
        'in code (ChaseSynth, AbyssSynth), and the sounds without a file there are still synthesized.\n\n| File (`Resources/Audio/...`) | Source | Author |\n|---|---|---|\n' + '\n'.join(credits) + '\n')
    print(len(credits), 'files, CREDITS.md written')

if __name__ == '__main__':
    main()
