"""Tiny helpers to write LMMS 1.2 projects (.mmp) from Python."""
BAR, BEAT = 192, 48  # LMMS ticks

# LMMS key numbers: A4 = 57, so key = octave*12 + semitone (C=0 ... B=11)
N = {'C':0,'D':2,'E':4,'F':5,'G':7,'A':9,'B':11}
def k(name):  # "A2" -> 33; sharps and flats too: "A#1" / "Bb1" -> 22
    key, rest = N[name[0]], name[1:]
    if rest[0] in '#b':
        key += 1 if rest[0] == '#' else -1
        rest = rest[1:]
    return int(rest) * 12 + key

NAMES = ['C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'B']
def name(key):  # 22 -> "A#1" (the inverse of k)
    return NAMES[key % 12] + str(key // 12)

def env(amt, att=0, hold=0, dec=0.5, sus=1, rel=0.1, lamt=0, lspd=0.1):
    return (f'lspd_denominator="4" sustain="{sus}" pdel="0" userwavefile="" dec="{dec}" lamt="{lamt}" '
            f'syncmode="0" latt="0" rel="{rel}" amt="{amt}" x100="0" att="{att}" lpdel="0" hold="{hold}" '
            f'lshp="0" lspd="{lspd}" ctlenvamt="0" lspd_numerator="4"')

def osc(*o):  # each o = (wavetype, vol, coarse, finel, finer); wave 0 sine 1 tri 2 saw 3 square 4 moogsaw
    a = []
    for i, (w, v, c, fl, fr) in enumerate(o):
        a.append(f'wavetype{i}="{w}" vol{i}="{v}" coarse{i}="{c}" finel{i}="{fl}" finer{i}="{fr}" '
                 f'pan{i}="0" phoffset{i}="0" stphdetun{i}="0" userwavefile{i}=""')
    return ' '.join(a) + ' modalgo1="2" modalgo2="2" modalgo3="2"'

REVERB = '''<fxchain numofeffects="1" enabled="1">
        <effect autoquit_numerator="4" autoquit_denominator="4" syncmode="0" autoquit="8000" gate="0" name="ladspaeffect" wet="1" on="1">
          <ladspacontrols ports="4"><port02 data="0.75"/><port03 data="{tail}"/><port04 data="0.4"/><port05 data="{mix}"/></ladspacontrols>
          <key><attribute value="caps" name="file"/><attribute value="Plate2x2" name="plugin"/></key>
        </effect>
      </fxchain>'''

def _track(name, vol, instrument, eldata, notes, tail, mix):
    nx = '\n'.join(f'        <note pan="0" key="{k(n)}" vol="{v}" pos="{p}" len="{l}"/>' for n, p, l, v in notes)
    return f'''      <track muted="0" type="0" name="{name}" solo="0">
        <instrumenttrack pan="0" fxch="0" pitchrange="1" pitch="0" basenote="57" vol="{vol}" usemasterpitch="1">
          {instrument}
          {eldata}
          <chordcreator chord="0" chordrange="1" chord-enabled="0"/>
          <arpeggiator arptime="100" arprange="1" arptime_denominator="4" syncmode="0" arpmode="0" arp-enabled="0" arp="0" arptime_numerator="4" arpdir="0" arpgate="100"/>
          <midiport inputcontroller="0" fixedoutputvelocity="-1" inputchannel="0" outputcontroller="0" writable="0" outputchannel="1" fixedinputvelocity="-1" fixedoutputnote="-1" outputprogram="1" basevelocity="127" readable="0"/>
          {REVERB.format(tail=tail, mix=mix)}
        </instrumenttrack>
        <pattern pos="0" muted="0" steps="16" name="{name}" type="1">
{nx}
        </pattern>
      </track>'''

def track(name, vol, oscs, filt, envs, notes, tail, mix):
    """Synth track (TripleOscillator). filt = (cutoff Hz, resonance, filter on 0/1); envs = (volume env, cutoff env)."""
    fcut, fres, fwet = filt
    ev, ec = envs
    eld = f'''<eldata fres="{fres}" ftype="0" fcut="{fcut}" fwet="{fwet}">
            <elvol {ev}/>
            <elcut {ec}/>
            <elres {env(0)}/>
          </eldata>'''
    return _track(name, vol, f'<instrument name="tripleoscillator"><tripleoscillator {oscs}/></instrument>',
                  eld, notes, tail, mix)

def sample_track(name, vol, src, notes, tail=0.6, mix=0.2, reversed=False):
    """Sample track (AudioFileProcessor), src relative to LMMS samples dir, e.g. 'drums/kick01.ogg'.
    Play notes on A4 for the original pitch, A3 = octave lower."""
    inst = (f'<instrument name="audiofileprocessor"><audiofileprocessor src="{src}" amp="100" sframe="0" '
            f'eframe="1" lframe="0" looped="0" reversed="{int(reversed)}" stutter="0" interp="1"/></instrument>')
    eld = f'''<eldata fres="0.5" ftype="0" fcut="14000" fwet="0">
            <elvol {env(0)}/>
            <elcut {env(0)}/>
            <elres {env(0)}/>
          </eldata>'''
    return _track(name, vol, inst, eld, notes, tail, mix)

def project(bpm, bars, tracks):
    body = '\n'.join(tracks)
    return f'''<?xml version="1.0"?>
<!DOCTYPE lmms-project>
<lmms-project version="1.0" creator="LMMS" creatorversion="1.2.2" type="song">
  <head timesig_numerator="4" bpm="{bpm}" timesig_denominator="4" mastervol="100" masterpitch="0"/>
  <song>
    <trackcontainer width="900" x="5" y="5" maximized="0" height="300" visible="1" type="song" minimized="0">
{body}
    </trackcontainer>
    <fxmixer maximized="0" height="332" visible="0" minimized="0" x="9" y="530" width="530">
      <fxchannel muted="0" num="0" name="Master" volume="1" soloed="0"><fxchain enabled="0" numofeffects="0"/></fxchannel>
    </fxmixer>
    <timeline lp1pos="{bars*BAR}" lpstate="1" lp0pos="0"/>
    <controllers/>
  </song>
</lmms-project>
'''
