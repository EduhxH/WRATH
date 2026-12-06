"""Generates music_credits, the epilogue valley and the credits roll. Our own track: it replaces a licensed song.
Not a loop: about 2:50, played once from the start of the epilogue (CreditsRoll fades it in).
A minor, 76 BPM. After the war: a piano alone, strings and a hummed choir join, the full choir carries the
theme in the middle (the only bright part, in F and C), then it falls back to the piano and ends on an
A major chord with a bell (the pilgrim is free).
  bars  1-8   piano alone, theme A            Am F Dm E | Am F Dm-E Am
  bars  9-16  + strings, theme A again        (same)
  bars 17-24  + choir "ooh", theme B          F C Dm Am | F G E E
  bars 25-32  full choir "aah" on theme A, timpani swells
  bars 33-40  theme B, strings and choir thin out
  bars 41-48  piano alone, theme A, slower notes; last bar A major + bell, then the hall rings out
Usage: python3 make_credits.py -> credits.mid + credits_render.wav (no make_loop: see README.md)."""
from sf_kit import Part, voice, render, PC, TPQ, BAR

BPM = 76
A_CH = ['Am', 'F', 'Dm', 'E', 'Am', 'F', ('Dm', 'E'), 'Am']
B_CH = ['F', 'C', 'Dm', 'Am', 'F', 'G', 'E', 'E']
A_MEL = [[(76, 2), (72, 1), (74, 1)], [(76, 2), (69, 2)], [(77, 2), (76, 1), (74, 1)], [(71, 3), (68, 1)],
         [(69, 1), (72, 1), (76, 2)], [(77, 1), (76, 1), (72, 2)], [(74, 2), (71, 2)], [(69, 4)]]
B_MEL = [[(81, 2), (79, 1), (77, 1)], [(76, 2), (79, 2)], [(77, 2), (76, 1), (74, 1)], [(72, 2), (76, 2)],
         [(81, 2), (84, 1), (81, 1)], [(79, 2), (74, 2)], [(76, 1), (77, 1), (76, 1), (74, 1)], [(71, 2), (68, 2)]]
SECTIONS = [('A', 'piano'), ('A', 'strings'), ('B', 'oohs'), ('A', 'choir'), ('B', 'thin'), ('A', 'end')]

piano = Part(0, 0, 100, 70)
strings = Part(1, 48, 84, 100, 50)
cello = Part(2, 42, 88, 90, 74)
oohs = Part(3, 53, 86, 115)
choir = Part(4, 52, 104, 105, 66)
timp = Part(5, 47, 80, 90)
bells = Part(6, 14, 80, 110)
kit = Part(9, 0, 70, 90)

def chords_of(sec):
    flat = []
    for c in (A_CH if sec == 'A' else B_CH):
        flat.append(c if isinstance(c, str) else c[0])
    return flat

bar = 0
for idx, (sec, mood) in enumerate(SECTIONS):
    chs = A_CH if sec == 'A' else B_CH
    mel = A_MEL if sec == 'A' else B_MEL
    V = voice(chords_of(sec))
    for i in range(8):
        t = bar * BAR
        last = idx == len(SECTIONS) - 1 and i == 7
        halves = chs[i] if isinstance(chs[i], tuple) else (chs[i], chs[i])
        if last: halves = ('A', 'A')
        # piano left hand: gentle 8th arpeggios, one chord per half bar
        for h, name in enumerate(halves):
            pcs = PC[name]
            r = 45 + (pcs[0] - 45) % 12 - (12 if (pcs[0] - 45) % 12 > 6 else 0)
            third = r + (pcs[1] - pcs[0]) % 12
            cell = [r, r + 7, third + 12, r + 12]
            slow = mood == 'end'
            if last:
                for k in (33, 45, 52, 57, 61, 64): piano.note(t, 3 * BAR, k, 70)
                break
            for j in range(4):
                if slow and j % 2: continue
                piano.note(t + h * 2 * TPQ + j * TPQ // 2, TPQ * (1 if slow else 0.5) + 200, cell[j], 64 if j == 0 else 50)
        # theme: the piano's right hand sings it, the choir takes it in the big section
        tt = t
        for key, beats in mel[i]:
            if last: key, beats = 73, 4                          # C#5: A major
            lead = choir if mood == 'choir' else piano
            vel = 110 if mood == 'choir' else (74 if mood in ('piano', 'end') else 84)
            lead.note(tt, beats * TPQ - 30, key, vel)
            if mood == 'choir': piano.note(tt, beats * TPQ - 30, key + 12, 54)
            tt += beats * TPQ
        s, a, tn, bs = V[i]
        if last: s, a, tn, bs = 76, 73, 64, 45
        if mood in ('strings', 'oohs', 'choir', 'thin'):
            vol = {'strings': 72, 'oohs': 84, 'choir': 96, 'thin': 70}[mood]
            for k in (tn, a): strings.note(t, BAR, k, vol)
            cello.note(t, BAR, bs, vol + 8)
        if mood in ('oohs', 'choir'):
            for k in (s - 12, a, tn): oohs.note(t, BAR, k, 80 if mood == 'oohs' else 70)
        if mood == 'choir':
            if i % 2 == 0: choir.swell(t, 2 * BAR, 70, 120)
            choir.note(t, BAR, tn, 86); choir.note(t, BAR, bs + 12, 90)
            if i in (0, 4): timp.note(t, BAR, bs if bs >= 40 else bs + 12, 70)
            if i == 7:
                for j in range(12): timp.note(t + 2 * TPQ + j * TPQ // 6, TPQ // 6, 45, 40 + j * 3)
        if mood == 'thin' and i >= 4:
            strings.cc(t, 11, 127 - (i - 4) * 18); cello.cc(t, 11, 127 - (i - 4) * 18)
        if last:
            bells.note(t, 3 * BAR, 69, 96); bells.note(t, 3 * BAR, 76, 70)
            for k in (s, a, tn): strings.note(t, 3 * BAR, k, 60)
            cello.note(t, 3 * BAR, bs, 64)
        bar += 1
    if mood == 'choir': kit.note((bar - 8) * BAR, 2 * BAR, 49, 64)      # soft cymbal as the choir comes in
kit.note((bar + 4) * BAR, 10, 42, 1)                                        # silent note: let the hall ring out

render('credits', [piano, strings, cello, oohs, choir, timp, bells, kit], BPM, booms=[24], boom_gain=0.2, tail=0.22)
