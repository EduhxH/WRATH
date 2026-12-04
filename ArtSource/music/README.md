# Music sources (LMMS)

Unity does not import this folder. The game uses the files in `Assets/_Wrath/Resources/Audio/`.

| Track | Generator | In Unity (`Resources/Audio/…`) |
|---|---|---|
| Sad ambient (A minor, 90 BPM, 16 bars) | `make_example.py` → `sad_example.mmp` | `music/music_sad.ogg` |
| Epic (A minor, 120 BPM, 16 bars) | `make_epic.py` → `epic_example.mmp` | `music/music_epic.ogg` |
| Dark industrial (A minor, 128 BPM, 16 bars) | `make_industrial.py` → `industrial_example.mmp` | `music/music_industrial.ogg` |
| Phase 2: a choir praying as if a god descends (A minor, 140 BPM, 16 bars) | `make_wrath.py` → `wrath.mid`, played by FluidSynth with the GeneralUser GS SoundFont → `wrath_render.wav` (see below) | `music/music_wrath.ogg` |
| Thunder | `make_sfx.py` → `sfx/*.wav` (needs numpy + scipy) | `ambience/thunder_near_01.ogg`, `ambience/thunder_far_01.ogg` |

Each `make_*.py` writes an `.mmp` that opens in LMMS 1.2 (shared helpers in `lmms_kit.py`).

**Rendering a track for the game** (example: industrial, 128 BPM):

```bash
python3 make_industrial.py
lmms render industrial_example.mmp -f wav -o render.wav
python3 make_loop.py render.wav loop.wav 128          # seamless 16-bar loop, peaks at about -1 dBFS
ffmpeg -i loop.wav -c:a libvorbis -q:a 6 ../../Assets/_Wrath/Resources/Audio/music/music_industrial.ogg
```

`industrial_example.mmp` stores the thunder path as an absolute path. On another computer, run `python3 make_industrial.py` first so the path points to your copy.

**Phase 2 (`music_wrath`)** is written as MIDI and played with real sampled instruments: choir, piano, church organ, timpani and taiko.
1. Install FluidSynth (Arch: `sudo pacman -S fluidsynth`).
2. Download the free [GeneralUser GS](https://github.com/mrbumpy409/GeneralUser-GS) SoundFont (`GeneralUser-GS.sf2`) to `~/.local/share/soundfonts/`, or pass its path as the first argument. Its license allows any music use. The SoundFont is not in the repo.
3. Render it like this (the 2nd step loops 16 bars at 140 BPM):

```bash
python3 make_wrath.py
python3 make_loop.py wrath_render.wav loop.wav 140
ffmpeg -i loop.wav -c:a libvorbis -q:a 6 ../../Assets/_Wrath/Resources/Audio/music/music_wrath.ogg
```

`wrath.mid` also opens in any DAW or in MuseScore.

**Loops from a full song** (for example one made elsewhere): `python3 song_to_loop.py song.mp3 loop.wav --bars 16`. It finds the tempo and the bars and cuts the best seamless stretch of the loud part.
