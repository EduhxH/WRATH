# Music sources (LMMS)

Unity does not import this folder. The game uses the files in `Assets/_Wrath/Resources/Audio/`.

| Track | Generator | In Unity (`Resources/Audio/…`) |
|---|---|---|
| Sad ambient (A minor, 90 BPM, 16 bars) | `make_example.py` → `sad_example.mmp` | `music/music_sad.ogg` |
| Epic (A minor, 120 BPM, 16 bars) | `make_epic.py` → `epic_example.mmp` | `music/music_epic.ogg` |
| Dark industrial (A minor, 128 BPM, 16 bars) | `make_industrial.py` → `industrial_example.mmp` | `music/music_industrial.ogg` |
| Phase 2: terrifying and driving (A Phrygian, 144 BPM, 16 bars) | `make_wrath.py` → `wrath_example.mmp`, plus the choir and organ rendered in Python into `sfx/wrath_choir.wav` and `sfx/wrath_organ.wav` (it imports `ArtSource/sfx/make_game_sfx.py`; needs numpy + scipy) | `music/music_wrath.ogg` |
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
