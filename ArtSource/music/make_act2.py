"""Generates music_act2, the Act 2 fight (the fallen angel's phase 1). Our own track: it replaces a licensed song.
A minor, 140 BPM, 16 bars (27.4 s), loops seamlessly; phase 2 crossfades into music_wrath (same key and tempo),
so this one leaves the choir-and-piano sound to Wrath and drives with strings, brass and drums instead.
Variants (pick one by ear):
  gallop   staccato low strings galloping, brass swells, men's choir shouts on the downbeats, taiko and toms;
           bars 9-16 the horns take a slow theme and a high piano shivers on A-Bb
  tremolo  shivering high strings (a minor second at first), marcato low brass, pizzicato ostinato,
           timpani and toms; bars 9-16 the women's choir holds long notes over Am - Bb - Dm - E
Usage: python3 make_act2.py [VARIANT=gallop] -> act2_VARIANT.mid + act2_VARIANT_render.wav,
then make_loop.py act2_VARIANT_render.wav loop.wav 140 (see README.md)."""
import sys
from sf_kit import Part, voice, render, PC, TPQ, BAR, SIX

VARIANT = sys.argv[1] if len(sys.argv) > 1 else 'gallop'
BPM = 140

kit = Part(9, 0, 92, 80)
for bar in (0, 8):
    kit.note(bar * BAR, 2 * BAR, 49, 110)                     # crash on bars 1 and 9
kit.note(18 * BAR, 10, 42, 1)                                 # silent note: 2 more bars of reverb tail
timp = Part(6, 47, 104, 75)

if VARIANT == 'gallop':
    CH = ['Am', 'Am', 'Bb', 'Bb', 'Am', 'Am', 'G', 'E',   'Am', 'Am', 'Bb', 'Bb', 'F', 'F', 'E', 'E']
    V = voice(CH)
    THEME = [(76, 2), (77, 2), (76, 4), (74, 2), (72, 2), (74, 4), (76, 2), (77, 2), (81, 4),
             (77, 2), (76, 2), (71, 4)]                         # horns, bars 9-16 (32 beats)
    strings = Part(0, 48, 110, 60, 50)
    brass = Part(1, 61, 96, 85, 78)
    horns = Part(2, 60, 104, 95, 70)
    choir = Part(3, 52, 112, 90)
    piano = Part(4, 0, 80, 60)
    toms = Part(5, 117, 96, 60, 40)
    taiko = Part(7, 116, 100, 60, 88)
    BOOMS = [0, 4, 8, 12]
    for b, (s, a, tn, bs) in enumerate(V):
        t, hot = b * BAR, b >= 8
        root = bs + 12 if bs < 45 else bs
        for beat in range(4):                                   # gallop: 8th + two 16ths
            for pos, vel in ((0, 112), (2, 86), (3, 92)):
                strings.note(t + beat * TPQ + pos * SIX, SIX - 30, root, vel + (6 if hot else 0))
                strings.note(t + beat * TPQ + pos * SIX, SIX - 30, root + 12, vel - 20)
        if b % 2 == 0:
            brass.swell(t, 2 * BAR, 50, 120)
        for k in (tn - 12, a - 12, s - 12):
            brass.note(t, BAR, k, 96)
        choir.note(t, TPQ, bs + 12, 120); choir.note(t, TPQ, bs + 19, 110)       # "HA" on 1
        if b % 2 == 1:
            choir.note(t + 2 * TPQ, TPQ, bs + 12, 108); choir.note(t + 2 * TPQ, TPQ, bs + 19, 98)
        for pos in (0, 3, 6, 8, 10, 12, 14, 15):
            taiko.note(t + pos * SIX, SIX * 2, 48, 120 if pos in (0, 8) else 84)
        if b % 4 == 3:
            for i, k in enumerate((50, 48, 47, 45, 43, 41, 41, 40)):            # tom fill into the next phrase
                toms.note(t + 2 * TPQ + i * SIX, SIX, k, 90 + i * 4)
        timp.note(t, BAR // 2, bs if bs >= 40 else bs + 12, 120 if b in BOOMS else 96)
        if hot:
            for i in range(16):
                piano.note(t + i * SIX, SIX - 10, 81 if i % 2 == 0 else 82, 70 if i % 4 == 0 else 52)
    tt = 8 * BAR
    for key, beats in THEME:
        horns.note(tt, beats * TPQ - 20, key - 12, 112); tt += beats * TPQ
    parts = [strings, brass, horns, choir, piano, toms, timp, taiko, kit]

else:  # tremolo
    CH = ['Am', 'Am', 'Am', 'Am', 'F', 'F', 'E', 'E',   'Am', 'Bb', 'Am', 'Bb', 'Dm', 'Bb', 'E', 'E']
    V = voice(CH)
    trem = Part(0, 44, 100, 90, 44)
    low = Part(1, 57, 108, 70, 70)       # trombones
    tuba = Part(2, 58, 104, 60, 64)
    pizz = Part(3, 45, 96, 60, 84)
    women = Part(4, 52, 112, 100, 60)
    toms = Part(5, 117, 96, 60, 40)
    taiko = Part(7, 116, 92, 60, 88)
    BOOMS = [0, 4, 8, 10, 12, 14]
    for b, (s, a, tn, bs) in enumerate(V):
        t, hot = b * BAR, b >= 8
        root = bs + 12 if bs < 45 else bs
        if b % 2 == 0: trem.swell(t, 2 * BAR, 60, 120)
        if not hot:
            for k in (69, 70) if CH[b] == 'Am' else (s - 12, s - 11):          # a shivering minor second
                trem.note(t, BAR, k, 96)
        else:
            for k in (s, a, tn + 12):
                trem.note(t, BAR, k, 104)
            if b % 2 == 0: women.swell(t, 2 * BAR, 70, 127)
            women.note(t, BAR, s, 118); women.note(t, BAR, a, 104)
        for pos in (0, 3, 6, 10, 12):                                          # marcato low brass
            v = 120 if pos == 0 else 100
            low.note(t + pos * SIX, SIX * 2 - 40, root - 12 if root - 12 >= 40 else root, v)
            tuba.note(t + pos * SIX, SIX * 2 - 40, root - 12 if root - 12 >= 28 else root, v - 6)
        third = (PC[CH[b]][1] - PC[CH[b]][0]) % 12
        cell = [root + 12, root + 19, root + 24, root + 12 + third, root + 19, root + 24, root + 19, root + 12 + third]
        for i in range(8):
            pizz.note(t + i * 2 * SIX, SIX * 2, cell[i], 100 if i % 2 == 0 else 80)
        timp.note(t, BAR // 2, bs if bs >= 40 else bs + 12, 122 if b in BOOMS else 96)
        timp.note(t + 2 * TPQ + 2 * SIX, SIX * 2, bs if bs >= 40 else bs + 12, 90)
        for pos in ((4, 12) if not hot else (4, 7, 12, 14, 15)):
            taiko.note(t + pos * SIX, SIX * 2, 48, 104)
        if b % 4 == 3:
            for i, k in enumerate((50, 48, 47, 45, 43, 41, 41, 40)):
                toms.note(t + 2 * TPQ + i * SIX, SIX, k, 90 + i * 4)
    parts = [trem, low, tuba, pizz, women, toms, timp, taiko, kit]

render(f'act2_{VARIANT}', parts, BPM, booms=BOOMS)
