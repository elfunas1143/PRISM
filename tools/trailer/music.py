"""Música original del tráiler, sintetizada: 120 pulsos por minuto (un compás = 2 s), 41 compases.

python music.py salida.wav
Los cortes de compose.py caen sobre estos compases; si cambia uno, cambia el otro.
"""
import sys
import wave

import numpy as np

SR = 48000
BEAT = 0.5
BAR = 2.0
BARS = 41
N = int((BARS * BAR + 2) * SR)
rng = np.random.default_rng(7)


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def filt(x, low=None, high=None, slope=3):
    """Filtro suave en frecuencia (fase cero)."""
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    if low:
        spec *= 1 / (1 + (f / low) ** (2 * slope)) ** 0.5
    if high:
        spec *= 1 / (1 + (high / np.maximum(f, 1e-3)) ** (2 * slope)) ** 0.5
    return np.fft.irfft(spec, len(x))


def saw(freq, t, phase=0.0):
    """Diente de sierra de banda limitada (suma de armónicos)."""
    out = np.zeros_like(t)
    for k in range(1, max(2, min(40, int(9000 / freq)))):
        out += np.sin(2 * np.pi * k * (freq * t + phase)) / k
    return out * 0.6


def put(track, at, sound, gain=1.0, pan=0.0):
    i = int(at * SR)
    if i >= N:
        return
    s = sound[: N - i]
    track[0, i : i + len(s)] += s * gain * np.cos((pan + 1) * np.pi / 4) * 1.414
    track[1, i : i + len(s)] += s * gain * np.sin((pan + 1) * np.pi / 4) * 1.414


def tt(d):
    return np.arange(int(d * SR)) / SR


# --- Sonidos ---------------------------------------------------------------
def kick():
    t = tt(0.42)
    f = 46 + 120 * np.exp(-t * 34)
    return np.tanh(1.7 * np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 8.5)) + 0.25 * rng.standard_normal(len(t)) * np.exp(-t * 400)


def clap():
    t = tt(0.32)
    env = np.exp(-t * 17) + sum(0.7 * np.exp(-np.abs(t - d) * 300) for d in (0.0, 0.011, 0.023))
    return filt(rng.standard_normal(len(t)) * env, low=7500, high=900) * 0.6


def hat(d=0.05):
    t = tt(d * 4)
    return filt(rng.standard_normal(len(t)) * np.exp(-t / d), high=8000)


def pluck(m, d=0.55, bright=3200):
    t = tt(d)
    x = saw(hz(m), t) * 0.6 + saw(hz(m) * 1.005, t, 0.3) * 0.5
    dull = filt(x, low=bright * 0.35)
    mix = np.exp(-t * 14)
    return (filt(x, low=bright) * mix + dull * (1 - mix)) * np.exp(-t * 6.5) * np.minimum(1, t / 0.003)


def bell(m, d=1.6):
    t = tt(d)
    f = hz(m)
    return (np.sin(2 * np.pi * f * t + 1.6 * np.exp(-t * 5) * np.sin(2 * np.pi * f * 3.01 * t)) * np.exp(-t * 3.2)) * np.minimum(1, t / 0.002)


def bass(m, d):
    t = tt(d)
    x = saw(hz(m), t) + 0.9 * np.sin(2 * np.pi * hz(m) * t)
    return np.tanh(filt(x, low=420) * 1.3) * np.minimum(1, t / 0.006) * np.minimum(1, (d - t) / 0.03)


def pad(notes, d, bright):
    t = tt(d + 0.6)
    env = np.minimum(1, t / 0.5) * np.clip((d + 0.6 - t) / 0.6, 0, 1)
    out = []
    for side in (0, 1):
        x = np.zeros_like(t)
        for m in notes:
            for det in (-0.09, 0.02, 0.11):
                x += saw(hz(m + det * (1 if side else -1)), t, rng.random())
        out.append(filt(x, low=bright, high=140) * env / len(notes) / 2)
    return np.array(out)


def riser(d):
    t = tt(d)
    n = rng.standard_normal(len(t))
    low, high = filt(n, low=1200, high=300), filt(n, high=3000)
    p = t / d
    tone = np.sin(2 * np.pi * np.cumsum(180 * 2 ** (p * 2.5)) / SR)
    return (low * (1 - p) + high * p * 0.7 + tone * 0.18) * p**2.2


def impact():
    t = tt(3.2)
    f = 34 + 60 * np.exp(-t * 7)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 1.7) + 0.35 * filt(rng.standard_normal(len(t)), low=2600) * np.exp(-t * 2.6)


# --- Armonía: re menor, IV y VI abiertos (Bb · F · C · Dm / Bb · C · Dm · F) ---
CHORDS = [
    (34, [58, 62, 65, 69]),
    (29, [57, 60, 65, 69]),
    (36, [55, 60, 64, 67]),
    (38, [57, 62, 65, 72]),
]


def chord(bar):
    return CHORDS[bar % 4]


drums, music, lows, fx = (np.zeros((2, N)) for _ in range(4))
K, C, H, HO = kick(), clap(), hat(0.028), hat(0.09)

# Secciones, en compases
INTRO, DROP, BREAK, MUSIC, RUSH, END = 0, 4, 22, 28, 34, 37
kicks = []
for bar in range(BARS):
    at = bar * BAR
    root, notes = chord(bar)
    full = DROP <= bar < BREAK or MUSIC <= bar < END
    calm = BREAK <= bar < BREAK + 2
    build = BREAK + 2 <= bar < MUSIC

    bright = 700 + 350 * bar if bar < DROP else 900 if calm else 1500 if build else 2600 if full else 1300
    p = pad(notes, BAR, bright)
    i = int(at * SR)
    m = min(p.shape[1], N - i)
    music[:, i : i + m] += p[:, :m] * (0.34 if not full else 0.27)

    # Arpegio de semicorcheas; en la intro entra poco a poco
    pattern = [0, 2, 1, 3, 2, 0, 3, 1] * 2
    for s in range(16):
        if bar < 2 and s % 4:
            continue
        if bar < DROP and bar >= 2 and s % 2:
            continue
        if (calm or bar >= END) and s % 2:
            continue
        note = notes[pattern[s]] + (12 if (s // 4) % 2 else 0)
        put(music, at + s * BEAT / 4, pluck(note, bright=1800 if not full else 3800), 0.20 if full else 0.17, pan=0.55 * np.sin(s * 1.3 + bar))

    if full or build:
        # Bajo a contratiempo con el bombo
        for s in range(8):
            if s % 2 == 1 or full and s in (0,):
                put(lows, at + s * BEAT / 2, bass(root + (12 if s == 7 else 0), BEAT / 2 * 0.95), 0.42 if full else 0.28)
    elif bar >= END or calm:
        put(lows, at, bass(root, BAR * 0.98), 0.22)

    if full:
        for b in range(4):
            put(drums, at + b * BEAT, K, 0.85)
            kicks.append(at + b * BEAT)
            put(drums, at + (b + 0.5) * BEAT, HO, 0.16, 0.2)
        for b in (1, 3):
            put(drums, at + b * BEAT, C, 0.5)
        for s in range(16):
            put(drums, at + s * BEAT / 4, H, 0.10 if s % 2 else 0.05, -0.3)
    elif build:
        hits = 4 if bar < MUSIC - 2 else 8 if bar == MUSIC - 2 else 16
        for s in range(hits):
            put(drums, at + s * BAR / hits, C, 0.12 + 0.2 * (bar - BREAK - 2 + s / hits) / 4)
        if bar < MUSIC - 1:
            for b in (0, 2):
                put(drums, at + b * BEAT, K, 0.6)
                kicks.append(at + b * BEAT)

# Melodía de campanas: el tema de PRISM (dos compases de llamada, dos de respuesta)
THEME = [(0, 77), (0.75, 74), (1.5, 72), (2, 74), (3, 69), (4, 72), (4.75, 69), (5.5, 67), (6, 69), (7, 65),
         (8, 72), (8.75, 74), (9.5, 76), (10, 79), (11, 76), (12, 77), (13, 76), (14, 74)]
for start, gain in ((0, 0.10), (DROP, 0.20), (DROP + 8, 0.17), (18, 0.17), (BREAK, 0.17), (MUSIC, 0.20), (32, 0.18), (END, 0.20)):
    for beat, note in THEME:
        if start == 32 and beat >= 8 or start == 0 and beat % 1:
            continue
        put(music, start * BAR + beat * BEAT, bell(note), gain, pan=0.25 * np.sin(beat))

# Efectos: subidas antes de cada entrada e impactos al entrar
for hit, length, gain in ((DROP, 4, 0.34), (7, 1, 0.12), (12, 2, 0.17), (18, 2, 0.17), (MUSIC, 4, 0.3), (RUSH, 2, 0.17), (END, 2, 0.22)):
    put(fx, hit * BAR - length, riser(length), gain)
for hit, gain in ((0, 0.35), (DROP, 0.95), (12, 0.45), (18, 0.45), (BREAK, 0.6), (MUSIC, 0.7), (RUSH, 0.5), (END, 0.95)):
    put(fx, hit * BAR, impact(), gain)

# El bombo aparta al resto (compresión lateral)
duck = np.ones(N)
for k in kicks:
    i = int(k * SR)
    t = tt(0.34)[: N - i]
    duck[i : i + len(t)] = np.minimum(duck[i : i + len(t)], 0.30 + 0.70 * np.clip(t / 0.30, 0, 1) ** 1.3)
music *= duck
lows *= duck


def space(x, seconds=2.6, wet=0.3):
    """Reverberación: convolución con ruido que decae, distinto en cada lado."""
    t = tt(seconds)
    out = np.empty_like(x)
    for side in (0, 1):
        ir = filt(rng.standard_normal(len(t)) * np.exp(-t * 6.9 / seconds * 1.1), low=5200, high=250)
        ir /= np.sqrt((ir**2).sum())
        size = N + len(ir)
        out[side] = np.fft.irfft(np.fft.rfft(x[side], size) * np.fft.rfft(ir, size), size)[:N]
    return x + out * wet


def echo(x, wet=0.28):
    out = x.copy()
    for n in range(1, 5):
        d = int(n * 0.75 * BEAT * SR)
        out[:, d:] += (x[::-1] if n % 2 else x)[:, :-d] * wet**n
    return out


mix = space(echo(music), wet=0.42) + space(drums, 0.7, 0.10) + lows + space(fx, 3.0, 0.35)
fade = np.ones(N)
last = int(BARS * BAR * SR)
fade[last - 3 * SR : last] = np.linspace(1, 0, 3 * SR) ** 1.4
fade[last:] = 0
mix = mix * fade
mix /= np.percentile(np.abs(mix), 99.7)
mix = np.tanh(mix * 0.95)
mix = (mix[:, :last] / np.abs(mix).max() * 0.94 * 32767).astype(np.int16)
with wave.open(sys.argv[1], "wb") as out:
    out.setnchannels(2)
    out.setsampwidth(2)
    out.setframerate(SR)
    out.writeframes(mix.T.tobytes())
print(f"{last / SR:.1f} s")
