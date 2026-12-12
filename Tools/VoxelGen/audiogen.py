"""GRUDGE - Procedural music and sound effects (Mahabharata theme). Everything here is
synthesised from scratch with numpy, so there are no licences to track.

Writes Assets/Resources/Audio/*.ogg (mono, 32 kHz, Vorbis) via ffmpeg.
Run:  python3 audiogen.py <unity_project_root>

Instruments (all approximations): tabla (dayan + bayan), dhol, tanpura drone,
shehnai-style double reed, bansuri-style flute, shankh (conch), manjira (small cymbals).
"""
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import lfilter

SR = 32000
rng = np.random.default_rng(11)


# ------------------------------------------------------------------ basics
def t_axis(dur):
    return np.arange(int(dur * SR)) / SR


def env_exp(dur, decay, attack=0.002):
    t = t_axis(dur)
    a = np.clip(t / attack, 0, 1) if attack > 0 else 1.0
    return a * np.exp(-t / decay)


def noise(dur):
    return rng.uniform(-1, 1, int(dur * SR))


def lp(x, cutoff):
    """One-pole low-pass."""
    a = np.exp(-2 * np.pi * cutoff / SR)
    return lfilter([1 - a], [1, -a], x)


def biquad_bp(x, f0, q):
    w0 = 2 * np.pi * f0 / SR
    alpha = np.sin(w0) / (2 * q)
    b = [alpha, 0, -alpha]
    a = [1 + alpha, -2 * np.cos(w0), 1 - alpha]
    return lfilter(b, a, x)


def hp(x, cutoff):
    return x - lp(x, cutoff)


def sine_sweep(f_start, f_end, dur, curve=4.0):
    t = t_axis(dur)
    f = f_end + (f_start - f_end) * np.exp(-t * curve / max(dur, 1e-3) * 3)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def saw(freq_curve):
    ph = np.cumsum(freq_curve) / SR
    return 2 * (ph % 1.0) - 1


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


def mix_into(buf, x, start_s, gain=1.0, loop=True):
    """Adds x into buf at start_s. With loop=True the tail wraps to the start (seamless loops)."""
    i = int(start_s * SR)
    n = len(x)
    L = len(buf)
    end = i + n
    if end <= L:
        buf[i:end] += x * gain
    else:
        buf[i:L] += x[:L - i] * gain
        if loop:
            rest = x[L - i:]
            while len(rest) > 0:
                k = min(len(rest), L)
                buf[:k] += rest[:k] * gain
                rest = rest[k:]


def normalize(x, peak=0.89):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak


def soft_clip(x, drive=1.4):
    return np.tanh(x * drive) / np.tanh(drive)


# ------------------------------------------------------------------ percussion
def tabla_na(pitch=520, dur=0.35):
    t = t_axis(dur)
    tone = (np.sin(2 * np.pi * pitch * t) + 0.5 * np.sin(2 * np.pi * pitch * 2.01 * t)
            + 0.25 * np.sin(2 * np.pi * pitch * 3.02 * t))
    click = hp(noise(dur), 2500) * env_exp(dur, 0.006)
    return tone * env_exp(dur, 0.12) * 0.7 + click * 0.5


def tabla_tin(pitch=520):
    return tabla_na(pitch, 0.2) * env_exp(0.2, 0.05) * 1.2


def tabla_ge(dur=0.6):
    t = t_axis(dur)
    f = 85 + 35 * np.clip(t / 0.15, 0, 1)            # the bayan "wah": pitch slides up under the palm
    tone = np.sin(2 * np.pi * np.cumsum(f) / SR)
    thump = lp(noise(dur), 300) * env_exp(dur, 0.02)
    return tone * env_exp(dur, 0.28) * 0.9 + thump * 0.8


def tabla_ka(dur=0.12):
    return lp(noise(dur), 1800) * env_exp(dur, 0.025) * 0.9


def tabla_dha():
    ge = tabla_ge()
    na = tabla_na()
    ge[:len(na)] += na
    return ge


def dhol_boom(dur=0.7):
    t = t_axis(dur)
    tone = sine_sweep(110, 55, dur, 2.0)
    body = lp(noise(dur), 200) * env_exp(dur, 0.05)
    return (tone * env_exp(dur, 0.32) + body * 0.9) * 1.1


def dhol_tak(dur=0.15):
    t = t_axis(dur)
    ring = np.sin(2 * np.pi * 380 * t) * env_exp(dur, 0.04)
    slap = biquad_bp(noise(dur), 2200, 1.5) * env_exp(dur, 0.02)
    return ring * 0.6 + slap * 1.4


def manjira(dur=1.0, gain=1.0):
    t = t_axis(dur)
    partials = [3150, 4720, 6080, 7930, 9350]
    x = sum(np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) / (i + 1) for i, f in enumerate(partials))
    return x * env_exp(dur, 0.35) * 0.35 * gain


# ------------------------------------------------------------------ tonal
def tanpura(freq, dur, bright=1.0):
    """Plucked drone string with the buzzing 'jawari' shimmer."""
    t = t_axis(dur)
    x = np.zeros_like(t)
    for h in range(1, 14):
        amp = (1.0 / h) * (1 + 0.6 * np.sin(2 * np.pi * (0.4 + h * 0.13) * t + h)) * bright ** (h / 6)
        x += amp * np.sin(2 * np.pi * freq * h * t * (1 + 0.0004 * h))
    return x * env_exp(dur, dur * 0.55, 0.01) * 0.18


def reed(notes, bpm, vib=5.5, bright=1.0):
    """Shehnai-style double reed. notes = [(midi or None, beats)], with glides between notes."""
    beat = 60.0 / bpm
    total = sum(b for _, b in notes) * beat
    n = int(total * SR)
    f = np.zeros(n)
    amp = np.zeros(n)
    pos = 0
    prev = None
    for m, b in notes:
        k = int(b * beat * SR)
        if m is None:
            f[pos:pos + k] = prev if prev else 200
            amp[pos:pos + k] = 0
        else:
            target = midi(m)
            seg = np.full(k, target)
            if prev:                                            # meend: slide into the note
                g = min(k, int(0.06 * SR))
                seg[:g] = np.linspace(prev, target, g)
            f[pos:pos + k] = seg
            a = np.ones(k)
            r = min(k, int(0.03 * SR))
            a[:r] = np.linspace(0, 1, r)
            a[-r:] *= np.linspace(1, 0.2, r)
            amp[pos:pos + k] = a
            prev = target
        pos += k
    t = np.arange(n) / SR
    f = f * (1 + 0.012 * np.sin(2 * np.pi * vib * t) * np.clip(t * 2, 0, 1))
    x = saw(f) + 0.6 * np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR))   # reedy odd harmonics
    x = biquad_bp(x, 1300 * bright, 1.2) * 1.4 + biquad_bp(x, 2900 * bright, 2.5) * 0.6 + lp(x, 900) * 0.5
    x += lp(noise(len(x) / SR), 3000) * 0.04                          # breath
    amp = lp(amp, 40)
    return x * amp * 0.5


def flute(notes, bpm):
    """Bansuri-style breathy sine flute."""
    beat = 60.0 / bpm
    out = []
    for m, b in notes:
        dur = b * beat
        t = t_axis(dur)
        if m is None:
            out.append(np.zeros_like(t))
            continue
        fr = midi(m) * (1 + 0.006 * np.sin(2 * np.pi * 5 * t) * np.clip(t * 3, 0, 1))
        ph = np.cumsum(fr) / SR
        tone = np.sin(2 * np.pi * ph) + 0.2 * np.sin(4 * np.pi * ph)
        breath = biquad_bp(noise(dur), midi(m) * 2, 4) * 0.15
        a = np.clip(t / 0.05, 0, 1) * np.clip((dur - t) / 0.08, 0, 1)
        out.append((tone + breath) * a * 0.3)
    return np.concatenate(out)


def shankh(dur=2.6):
    """Conch: breathy, harmonic-rich horn that swells and rises a little in pitch."""
    t = t_axis(dur)
    f = 233 * (1 + 0.03 * np.clip(t / 0.4, 0, 1)) * (1 + 0.008 * np.sin(2 * np.pi * 4.5 * t))
    ph = np.cumsum(f) / SR
    x = sum(np.sin(2 * np.pi * h * ph) * (0.9 ** h) * (1.5 if h in (2, 3) else 1) for h in range(1, 12))
    x = biquad_bp(x, 700, 0.8) + lp(x, 400) * 0.6
    x += biquad_bp(noise(dur), 900, 1.0) * 0.25
    env = np.clip(t / 0.35, 0, 1) ** 1.5 * np.clip((dur - t) / 0.5, 0, 1)
    return soft_clip(x * env * 0.5, 1.6)


# ------------------------------------------------------------------ music
SA = 50  # D3 as Sa (tonic)


def keherwa(buf, bpm, bars, start=0.0, vol=1.0, fill_every=4, heavy=False):
    """8-beat Keherwa theka: Dha Ge Na Ti | Na Ka Dhi Na, in eighth notes."""
    beat = 60.0 / bpm
    step = beat / 2
    pattern = ["dha", "ge", "na", "tin", "na", "ka", "dhi", "na"]
    for bar in range(bars):
        for i, s in enumerate(pattern):
            tt = start + (bar * 8 + i) * step
            fill = fill_every and (bar % fill_every == fill_every - 1) and i >= 4
            if s in ("dha", "dhi"):
                mix_into(buf, tabla_dha(), tt, 0.55 * vol)
            elif s == "ge":
                mix_into(buf, tabla_ge(), tt, 0.5 * vol)
            elif s == "na":
                mix_into(buf, tabla_na(), tt, 0.4 * vol)
            elif s == "tin":
                mix_into(buf, tabla_tin(), tt, 0.35 * vol)
            elif s == "ka":
                mix_into(buf, tabla_ka(), tt, 0.4 * vol)
            if fill:                                         # rolls on the last half bar
                mix_into(buf, tabla_na(560), tt + step / 2, 0.3 * vol)
            if heavy and i in (0, 4):
                mix_into(buf, dhol_boom(), tt, 0.5 * vol)
            if heavy and i in (2, 6):
                mix_into(buf, dhol_tak(), tt, 0.4 * vol)


def drone(buf, bpm, beats, vol=1.0, sa=SA):
    """Tanpura cycle: Pa, Sa', Sa', Sa  (one pluck per beat)."""
    beat = 60.0 / bpm
    cycle = [sa - 5, sa, sa, sa - 12]
    for b in range(beats):
        mix_into(buf, tanpura(midi(cycle[b % 4]), beat * 4), b * beat, 0.9 * vol)


def track_dossier():
    bpm, beats = 72, 32
    buf = np.zeros(int(beats * 60 / bpm * SR))
    drone(buf, bpm, beats, 1.0)
    # soft dadra-ish pulse: bayan + tin
    for b in range(beats):
        tt = b * 60 / bpm
        if b % 4 == 0:
            mix_into(buf, tabla_ge(), tt, 0.35)
        if b % 2 == 1:
            mix_into(buf, tabla_tin(500), tt, 0.18)
    # bansuri line in Yaman-ish (sharp Ma), calm
    S = SA + 12
    line = [(S, 2), (S + 2, 1), (S + 4, 1), (S + 6, 2), (S + 4, 2), (S + 2, 2), (S, 2), (None, 4),
            (S + 7, 2), (S + 6, 1), (S + 4, 1), (S + 2, 2), (S + 4, 2), (S, 4), (None, 4)]
    fl = flute(line, bpm)
    mix_into(buf, fl, 0.0, 0.8)
    return normalize(buf * 1.0, 0.7)


def track_waves():
    bpm, bars = 112, 16
    beat = 60.0 / bpm
    buf = np.zeros(int(bars * 4 * beat * SR))
    drone(buf, bpm, bars * 4, 0.7)
    keherwa(buf, bpm, bars, vol=1.0, fill_every=4, heavy=True)
    for bar in range(bars):                                      # manjira on the off-beats
        for k in (1, 3):
            mix_into(buf, manjira(0.5, 0.6), (bar * 4 + k) * beat, 0.25)
    # short reed hook (Kafi-ish: flat Ga, flat Ni), plays in the second half
    S = SA + 12
    hook = [(S, 1), (S + 3, 0.5), (S + 5, 0.5), (S + 7, 1), (S + 5, 0.5), (S + 3, 0.5),
            (S + 5, 1), (S + 3, 0.5), (S + 2, 0.5), (S, 2), (None, 1),
            (S + 7, 1), (S + 10, 0.5), (S + 12, 0.5), (S + 10, 1), (S + 7, 1), (S + 5, 1), (S + 3, 1), (S, 2), (None, 2)]
    r = reed(hook, bpm)
    mix_into(buf, r, bars * 2 * beat, 0.55)
    return normalize(soft_clip(buf * 0.8, 1.2), 0.8)


def track_nemesis():
    bpm, bars = 132, 16
    beat = 60.0 / bpm
    buf = np.zeros(int(bars * 4 * beat * SR))
    drone(buf, bpm, bars * 4, 0.8, sa=SA - 1)                   # a semitone darker
    keherwa(buf, bpm, bars, vol=1.1, fill_every=2, heavy=True)
    for b in range(bars * 4):                                    # pounding dhol on every beat
        mix_into(buf, dhol_boom(), b * beat, 0.45 if b % 2 else 0.6)
    # Bhairav-flavoured shehnai: komal Re and komal Dha give it menace
    S = SA + 11
    a = [(S, 1), (S + 1, 1), (S + 4, 1), (S + 5, 1), (S + 7, 2), (S + 8, 1), (S + 7, 1),
         (S + 5, 1), (S + 4, 1), (S + 1, 2), (S, 2), (None, 2)]
    b = [(S + 7, 1), (S + 8, 0.5), (S + 11, 0.5), (S + 12, 2), (S + 11, 1), (S + 8, 1), (S + 7, 2),
         (S + 5, 1), (S + 4, 1), (S + 1, 1), (S, 3), (None, 2)]
    r = reed(a + b + a + b, bpm, vib=6.2, bright=1.1)
    mix_into(buf, r, 0.0, 0.6)
    return normalize(soft_clip(buf * 0.9, 1.5), 0.82)


def stinger_win():
    bpm = 120
    S = SA + 12
    r = reed([(S, 0.5), (S + 4, 0.5), (S + 7, 0.5), (S + 12, 2.5)], bpm, bright=1.2)
    buf = np.zeros(int(3.0 * SR))
    mix_into(buf, r, 0.0, 0.7, loop=False)
    for i, tt in enumerate((0.0, 0.25, 0.5, 0.75)):
        mix_into(buf, dhol_boom(), tt, 0.6, loop=False)
    mix_into(buf, manjira(2.0, 1.4), 0.75, 0.6, loop=False)
    mix_into(buf, tanpura(midi(SA), 2.5), 0.75, 0.8, loop=False)
    return normalize(buf, 0.8)


def stinger_lose():
    bpm = 70
    S = SA + 11
    r = reed([(S + 8, 1), (S + 7, 1), (S + 1, 1), (S, 3)], bpm, vib=4.5)
    buf = np.zeros(int(5.0 * SR))
    mix_into(buf, r, 0.2, 0.6, loop=False)
    mix_into(buf, dhol_boom(1.5), 0.0, 0.8, loop=False)
    mix_into(buf, tanpura(midi(SA - 13), 4.0, bright=0.6), 0.0, 1.0, loop=False)
    return normalize(buf, 0.75)


# ------------------------------------------------------------------ sfx
def sfx_bow():
    dur = 0.22
    t = t_axis(dur)
    string = sine_sweep(260, 150, dur, 3) * env_exp(dur, 0.05)
    whoosh = biquad_bp(noise(dur), 1800, 0.8) * env_exp(dur, 0.04, 0.01)
    return normalize(string * 0.8 + whoosh * 0.6, 0.7)


def sfx_arrow_hit():
    dur = 0.16
    thunk = sine_sweep(320, 120, dur, 4) * env_exp(dur, 0.035)
    crack = lp(noise(dur), 2500) * env_exp(dur, 0.012)
    return normalize(thunk + crack * 0.8, 0.75)


def sfx_sword():
    dur = 0.45
    t = t_axis(dur)
    ring = sum(np.sin(2 * np.pi * f * t) * a for f, a in ((2210, 1), (3370, 0.7), (4720, 0.5), (6130, 0.35)))
    scrape = hp(noise(dur), 3000) * env_exp(dur, 0.03)
    return normalize(ring * env_exp(dur, 0.12) * 0.5 + scrape * 0.7, 0.65)


def sfx_dash():
    dur = 0.3
    t = t_axis(dur)
    x = noise(dur)
    out = np.zeros_like(x)
    for i, fc in enumerate(np.linspace(600, 2600, 6)):           # rising band sweep in pieces
        seg = slice(int(i * len(x) / 6), int((i + 1) * len(x) / 6))
        out[seg] = biquad_bp(x, fc, 1.2)[seg]
    env = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.5
    return normalize(out * env, 0.6)


def sfx_player_hurt():
    dur = 0.35
    thump = sine_sweep(140, 60, dur, 3) * env_exp(dur, 0.08)
    grunt = biquad_bp(saw(np.full(int(dur * SR), 120.0)), 700, 3) * env_exp(dur, 0.1, 0.01)
    return normalize(thump + grunt * 0.6, 0.8)


def sfx_enemy_death():
    dur = 0.5
    fall = sine_sweep(300, 70, dur, 1.5) * env_exp(dur, 0.18)
    thud = lp(noise(dur), 400) * env_exp(dur, 0.05)
    return normalize(fall * 0.7 + thud, 0.75)


def sfx_nemesis_death():
    buf = np.zeros(int(2.5 * SR))
    mix_into(buf, dhol_boom(1.2), 0.0, 1.0, loop=False)
    mix_into(buf, sfx_sword(), 0.0, 0.8, loop=False)
    mix_into(buf, sine_sweep(400, 50, 2.0, 1.0) * env_exp(2.0, 0.6), 0.05, 0.6, loop=False)
    return normalize(buf, 0.85)


def sfx_upgrade():
    buf = np.zeros(int(1.0 * SR))
    mix_into(buf, manjira(0.9, 1.3), 0.0, 1.0, loop=False)
    mix_into(buf, tabla_tin(700), 0.0, 0.8, loop=False)
    mix_into(buf, tabla_tin(940), 0.08, 0.6, loop=False)
    return normalize(buf, 0.6)


def sfx_click():
    return normalize(tabla_tin(620), 0.5)


def sfx_wave():
    buf = np.zeros(int(1.0 * SR))
    mix_into(buf, dhol_boom(), 0.0, 1.0, loop=False)
    mix_into(buf, dhol_boom(), 0.18, 0.8, loop=False)
    mix_into(buf, dhol_tak(), 0.36, 0.8, loop=False)
    return normalize(buf, 0.75)


def sfx_bomb():
    dur = 0.6
    boom = sine_sweep(90, 40, dur, 2) * env_exp(dur, 0.2)
    rumble = lp(noise(dur), 250) * env_exp(dur, 0.15)
    return normalize(soft_clip(boom + rumble * 1.2, 1.5), 0.8)


def sfx_gada_slam():
    """Gada hits the floor: deep boom, stone cracking, and a crackle of golden lightning."""
    dur = 1.1
    t = t_axis(dur)
    boom = sine_sweep(85, 38, dur, 1.6) * env_exp(dur, 0.35)
    body = lp(noise(dur), 180) * env_exp(dur, 0.12)
    crack = np.zeros_like(t)
    for i in range(14):                                       # stone splitting: a run of sharp ticks
        at = 0.02 + i * 0.045 + rng.uniform(0, 0.02)
        tick = hp(noise(0.03), 1500) * env_exp(0.03, 0.006)
        mix_into(crack, tick, at, 0.9 * (1 - i / 16), loop=False)
    zap = biquad_bp(noise(dur), 3200, 3) * (rng.uniform(0, 1, len(t)) > 0.82) * env_exp(dur, 0.25, 0.03)
    return normalize(soft_clip(boom * 1.2 + body + crack * 0.8 + zap * 0.5, 1.6), 0.85)


def giant_step(gain=1.0, pitch=1.0):
    """One giant footstep: a sub-bass dhol boom, the skin slap, and the ground rumbling after."""
    dur = 0.5
    boom = sine_sweep(70 * pitch, 32 * pitch, dur, 1.2) * env_exp(dur, 0.22, 0.004)
    thud = lp(noise(dur), 140) * env_exp(dur, 0.09)
    slap = dhol_tak(0.12) * 0.35
    rumble = lp(noise(dur), 70) * env_exp(dur, 0.3, 0.03)
    body = sine_sweep(150 * pitch, 70 * pitch, dur, 2.0) * env_exp(dur, 0.12, 0.003)   # audible on laptop speakers
    x = boom * 1.1 + body * 0.9 + thud * 1.2 + rumble * 0.9
    x[:len(slap)] += slap
    return soft_clip(x * gain, 2.0)


def giant_footsteps():
    """DANGER cue: four heavy footsteps over 2 s, getting louder, like a giant walking in.
    The game repeats it for as long as the DANGER screen is up and shakes the camera on each step."""
    buf = np.zeros(int(2.0 * SR))
    for i, at in enumerate((0.0, 0.5, 1.0, 1.5)):
        mix_into(buf, giant_step(0.7 + 0.1 * i, 1.0 if i % 2 == 0 else 0.92), at, 1.0, loop=False)
    return normalize(buf, 0.9)


SOUNDS = {
    "music_dossier": track_dossier,
    "music_waves": track_waves,
    "music_nemesis": track_nemesis,
    "stinger_danger": giant_footsteps,
    "stinger_win": stinger_win,
    "stinger_lose": stinger_lose,
    "sfx_bow": sfx_bow,
    "sfx_arrow_hit": sfx_arrow_hit,
    "sfx_sword": sfx_sword,
    "sfx_dash": sfx_dash,
    "sfx_player_hurt": sfx_player_hurt,
    "sfx_enemy_death": sfx_enemy_death,
    "sfx_nemesis_death": sfx_nemesis_death,
    "sfx_upgrade": sfx_upgrade,
    "sfx_click": sfx_click,
    "sfx_wave": sfx_wave,
    "sfx_bomb": sfx_bomb,
    "sfx_gada_slam": sfx_gada_slam,
}


def write_ogg(x, path, quality=3):
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
        with wave.open(tmp.name, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm.tobytes())
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp.name, "-c:a", "libvorbis", "-q:a", str(quality), path], check=True)
    os.remove(tmp.name)


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    only = sys.argv[2:] if len(sys.argv) > 2 else None
    out = os.path.join(root, "Assets", "Resources", "Audio")
    os.makedirs(out, exist_ok=True)
    for name, fn in SOUNDS.items():
        if only and name not in only:
            continue
        x = fn()
        path = os.path.join(out, name + ".ogg")
        write_ogg(x, path)
        print(f"{name:20s} {len(x) / SR:5.1f}s  {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    main()
