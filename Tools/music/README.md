# Music sources (LMMS)

Unity does not import this folder. The game uses the rendered files in `Assets/_Wrath/Audio/`.

| Track | Generator | In Unity |
|---|---|---|
| Sad ambient (A minor, 90 BPM) | `make_example.py` → `sad_example.mmp` | `Music/music_sad.ogg` |
| Epic (120 BPM) | `make_epic.py` → `epic_example.mmp` | `Music/music_epic.ogg` |
| Dark industrial (128 BPM) | `make_industrial.py` → `industrial_example.mmp` | `Music/music_industrial.ogg` |
| Thunder SFX | `make_sfx.py` → `sfx/*.wav` (needs numpy + scipy) | `SFX/sfx_thunder_*.ogg` |

Each script writes an `.mmp` you can open in LMMS 1.2. Render it with:

```bash
lmms render industrial_example.mmp -f wav -o industrial.wav
ffmpeg -i industrial.wav -c:a libvorbis -q:a 6 music_industrial.ogg
```

`industrial_example.mmp` stores the thunder path as an absolute path. On another computer, run `python3 make_industrial.py` first so the path points to your copy.
