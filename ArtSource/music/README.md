# Music sources (LMMS)

Unity does not import this folder. The game uses the files in `Assets/_Wrath/Resources/Audio/`.

| Track | Generator | In Unity (`Resources/Audio/…`) |
|---|---|---|
| Sad ambient (A minor, 90 BPM, 16 bars) | `make_example.py` → `sad_example.mmp` | `music/music_sad.ogg` |
| "The Halo Breaks", Act IV climb: the choir rises over an A pedal (A minor, 132 BPM, 16 bars) | `make_halo.py` → `halo_ascend.mid`, played by FluidSynth like `make_wrath.py` → `halo_ascend_render.wav` | `music/music_epic.ogg` |
| Act 2 fight, phase 1: galloping strings, brass, men's choir shouts (A minor, 140 BPM, 16 bars) | `make_act2.py` (variants gallop = used, tremolo) → `act2_gallop.mid` → `act2_gallop_render.wav` | `music/music_act2.ogg` |
| Credits and epilogue: piano, strings, choir, ends on A major (76 BPM, 2:46, not a loop) | `make_credits.py` → `credits.mid` → `credits_render.wav` | `music/music_credits.ogg` |
| Old epic, no longer used (A minor, 120 BPM, 16 bars) | `make_epic.py` → `epic_example.mmp` | (replaced by `make_halo.py`) |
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

**Act IV (`music_epic`, "The Halo Breaks")** uses the same FluidSynth setup (132 BPM):

```bash
python3 make_halo.py            # variants: ascend (used), toll, colossus
python3 make_loop.py halo_ascend_render.wav loop.wav 132
ffmpeg -i loop.wav -c:a libvorbis -q:a 6 ../../Assets/_Wrath/Resources/Audio/music/music_epic.ogg
```

**Act 2 fight and credits** use the shared helpers in `sf_kit.py` (same FluidSynth setup):

```bash
python3 make_act2.py            # gallop (used) or tremolo
python3 make_loop.py act2_gallop_render.wav loop.wav 140
ffmpeg -i loop.wav -c:a libvorbis -q:a 6 ../../Assets/_Wrath/Resources/Audio/music/music_act2.ogg
python3 make_credits.py         # not a loop: encode the render directly
ffmpeg -i credits_render.wav -c:a libvorbis -q:a 6 ../../Assets/_Wrath/Resources/Audio/music/music_credits.ogg
```

**Loops from a full song** (for example one made elsewhere): `python3 song_to_loop.py song.mp3 loop.wav --bars 16`. It finds the tempo and the bars and cuts the best seamless stretch of the loud part.
