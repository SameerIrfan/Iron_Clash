"""
Iron Clash robot horns (flair, README 7m): seven horns a robot sounds when it wins and at each knockout it scores in a brawl.
Like every sound in the game they are mixed from the licensed recordings in ArtSource/audio/raw/ (credited in
ArtSource/legal/AudioCredits.md and README Appendix G): a truck horn, two air horns, a hockey buzzer and a steam swoosh,
held, re-pitched, cut into notes and layered. Plain Python, no packages needed.

  python ArtSource/audio/make_horns.py

Writes IronClash/Assets/_Game/Resources/Audio/horn_<id>.wav (16-bit mono, 44.1 kHz) and prints each one's length and level.
The ids are Flair.Horns' (Core/Runtime/Progression/Flair.cs). build_audio.py adds SOURCES below to the credits it writes.
"""
import math
import os
import random
import struct
import wave

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "raw")
OUT = os.path.join(HERE, "..", "..", "IronClash", "Assets", "_Game", "Resources", "Audio")

# The recordings used (file under raw/, and its steady part in seconds); build_audio.py's credits() lists SOURCES
TRUCK = ("mixkit/mixkit-720.wav", 0.12, 0.80)                                     # Mixkit #720 "Truck horn", about 96 Hz
AIR = ("pixabay/waitwhatimsignedin-air-horn-273892.wav", 0.15, 1.40)              # Pixabay, a clean air horn, about 302 Hz
BIG_AIR = ("pixabay/soundreality-air-horn-186076.wav", 0.10, 1.70)                # Pixabay, the arena's own air horn
BUZZER = ("mixkit/mixkit-941.wav", 0.15, 1.10)                                    # Mixkit #941 "Ice hockey sports buzzer"
STEAM = ("mixkit/mixkit-1458.wav", 0.0, 1.68)                                     # Mixkit #1458 "Steam swoosh"
SOURCES = [TRUCK[0], AIR[0], BIG_AIR[0], BUZZER[0], STEAM[0]]

_cache = {}


# ---------------------------------------------------------------- loading and shaping

def load(src):
    """A recording as mono floats (16- or 24-bit WAV), cached."""
    path = src[0] if isinstance(src, tuple) else src
    if path not in _cache:
        with wave.open(os.path.join(RAW, path)) as w:
            n, ch, sw = w.getnframes(), w.getnchannels(), w.getsampwidth()
            raw = w.readframes(n)
        scale = float(1 << (8 * sw - 1))
        out = [0.0] * n
        for i in range(n):
            s = 0
            for c in range(ch):
                o = (i * ch + c) * sw
                s += int.from_bytes(raw[o:o + sw], "little", signed=True)
            out[i] = s / ch / scale
        _cache[path] = out
    return _cache[path]


def steady(src, seconds, xfade=0.06):
    """The recording's steady part, held for as long as wanted by crossfading copies of it (as a horn held down)."""
    x = load(src)
    part = x[int(src[1] * SR):int(src[2] * SR)]
    n, f = int(seconds * SR), int(xfade * SR)
    out = [0.0] * n
    pos = 0
    rnd = random.Random(len(part))  # each copy starts at a different point, so the seam never repeats
    while pos < n:
        piece = part[rnd.randrange(0, max(1, len(part) // 3)):]
        first = pos == 0
        for j, v in enumerate(piece):
            k = pos + j
            if k >= n:
                break
            g = min(1.0, (len(piece) - j) / f) if first else min(1.0, j / f, (len(piece) - j) / f)
            out[k] += v * g
        pos += len(piece) - f
    return out


def lowpass(x, fc):
    """RBJ low-pass (Q 0.707): removes what re-pitching up would fold back."""
    w0 = 2 * math.pi * min(fc, SR * 0.45) / SR
    alpha = math.sin(w0) / (2 * 0.7071)
    c = math.cos(w0)
    b0, b1, b2 = (1 - c) / 2, 1 - c, (1 - c) / 2
    a0, a1, a2 = 1 + alpha, -2 * c, 1 - alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    y, x1, x2, y1, y2 = [0.0] * len(x), 0.0, 0.0, 0.0, 0.0
    for i, v in enumerate(x):
        o = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, o
        y[i] = o
    return y


def highpass(x, fc):
    a = 1 - math.exp(-2 * math.pi * fc / SR)
    lo, out = 0.0, [0.0] * len(x)
    for i, v in enumerate(x):
        lo += a * (v - lo)
        out[i] = v - lo
    return out


def top_speed(speed, seconds):
    return max(speed(t / 20) for t in range(int(seconds * 20) + 1)) if callable(speed) else speed


def pitched(x, speed, seconds):
    """Played faster or slower, as a tape: the pitch goes up by `speed`. speed may be a function of time (s)."""
    top = top_speed(speed, seconds)
    if top > 1:
        x = lowpass(x, SR * 0.45 / top)
    n = int(seconds * SR)
    out, pos = [0.0] * n, 0.0
    for i in range(n):
        j = int(pos)
        if j + 1 >= len(x):
            break
        fr = pos - j
        out[i] = x[j] * (1 - fr) + x[j + 1] * fr
        pos += speed(i / SR) if callable(speed) else speed
    return out


def held(src, speed, seconds):
    """A horn note: the recording held long enough, then re-pitched to last `seconds`."""
    return pitched(steady(src, seconds * top_speed(speed, seconds) + 0.1), speed, seconds)


def envelope(x, attack, release):
    n = len(x)
    a, r = max(1, int(attack * SR)), max(1, int(release * SR))
    return [v * min(1.0, i / a, (n - i) / r) for i, v in enumerate(x)]


def mix(length, *layers):
    """Layers of (start in seconds, sound, gain) into one sound of the given length."""
    out = [0.0] * int(length * SR)
    for at, x, g in layers:
        i0 = int(at * SR)
        for j, v in enumerate(x):
            if i0 + j >= len(out):
                break
            out[i0 + j] += v * g
    return out


def norm(x, peak=1.0):
    top = max(abs(v) for v in x) or 1.0
    return [v / top * peak for v in x]


def drive(x, amount):
    """A little overdrive, as a horn's speaker gives; peak-normalised first so every horn drives alike."""
    k = math.tanh(amount)
    return [math.tanh(v * amount) / k for v in norm(x)]


def hall(x, wet_level=0.18):
    """A small arena hall like the one build_audio's sounds sit in: four damped comb filters and two all-passes."""
    dry = x + [0.0] * int(0.6 * SR)
    wet = [0.0] * len(dry)
    for delay_ms, fb in ((29.7, 0.78), (37.1, 0.76), (41.1, 0.74), (43.7, 0.72)):
        d = int(delay_ms / 1000 * SR)
        buf = [0.0] * len(dry)
        for i in range(len(dry)):
            buf[i] = dry[i] + (fb * buf[i - d] if i >= d else 0.0)
            wet[i] += buf[i] * 0.25
    for delay_ms, g in ((5.0, 0.7), (1.7, 0.7)):
        d = int(delay_ms / 1000 * SR)
        out = [0.0] * len(wet)
        for i in range(len(wet)):
            out[i] = -g * wet[i] + (wet[i - d] if i >= d else 0.0) + g * (out[i - d] if i >= d else 0.0)
        wet = out
    return [a + wet_level * b for a, b in zip(dry, wet)]


# ---------------------------------------------------------------- the horns

def klaxon():
    """The old 'a-oo-gah': the truck horn sped up into a small horn, its pitch winding up, holding and winding down."""
    speed = lambda t: 1.5 + 0.9 * min(1.0, t / 0.22) - 0.55 * min(1.0, max(0.0, (t - 0.72) / 0.2))
    return drive(envelope(held(TRUCK, speed, 0.95), 0.015, 0.06), 2.2)


def beep():
    """A car's twin-tone horn, beeped twice: the clean air horn at two pitches a major third apart."""
    def note():
        return envelope(mix(0.19, (0, held(AIR, 1.36, 0.19), 1.0), (0, held(AIR, 1.36 * 1.26, 0.19), 0.85)), 0.006, 0.03)
    return drive(mix(0.47, (0, note(), 1.0), (0.27, note(), 1.0)), 1.8)


def steam():
    """A steam whistle: the air horn pitched up into a three-pipe chord, sliding up as the steam comes on, over a swoosh."""
    scoop = lambda t: 1 - 0.08 * math.exp(-t * 8)
    chord = mix(1.1, *[(0, envelope(held(AIR, (lambda t, k=k: 2.05 * k * scoop(t)), 1.1), 0.07, 0.15), g)
                       for k, g in ((1.0, 1.0), (1.26, 0.75), (1.5, 0.6))])
    hiss = envelope(highpass(load(STEAM)[int(0.3 * SR):int(1.4 * SR)], 1800), 0.05, 0.3)
    return mix(1.2, (0, norm(chord), 1.0), (0, norm(hiss), 0.35))


def twotone():
    """The two-tone horn of a works lorry, high and low twice: the air horn with the hockey buzzer's edge under it."""
    notes = []
    for k in range(4):
        hi = k % 2 == 0
        a = held(AIR, 1.94 if hi else 1.46, 0.3)
        b = held(BUZZER, 4.55 if hi else 3.41, 0.3)
        notes.append((k * 0.3, envelope(mix(0.3, (0, a, 1.0), (0, norm(b), 0.35)), 0.012, 0.025), 1.0))
    return drive(mix(1.2, *notes), 1.8)


def foghorn():
    """A ship's foghorn: the truck horn slowed to half speed, deep and rough, the arena's air horn far below it."""
    deep = held(TRUCK, 0.56, 1.5)
    under = held(BIG_AIR, 0.42, 1.5)
    return drive(envelope(mix(1.5, (0, norm(deep), 1.0), (0, norm(under), 0.3)), 0.14, 0.25), 1.5)


def fanfare():
    """The air horn played as a little rising call: three short notes up and a long one at the top."""
    notes = ((0.0, 0.13, 1.0), (0.17, 0.13, 1.26), (0.34, 0.13, 1.5), (0.51, 0.62, 2.0))
    return drive(mix(1.15, *[(at, envelope(held(AIR, s, length), 0.008, 0.04), 1.0) for at, length, s in notes]), 1.7)


def titan():
    """A Titan's horn: both air horns and the truck horn slowed into one huge low chord."""
    wobble = lambda base: (lambda t: base * (1 - 0.05 * math.exp(-t * 9)) * (1 + 0.003 * math.sin(2 * math.pi * 4.5 * t)))
    layers = [(held(AIR, wobble(0.5), 1.45), 1.0), (held(AIR, wobble(0.75), 1.45), 0.7),
              (held(BIG_AIR, wobble(0.5), 1.45), 0.6), (held(TRUCK, wobble(0.78), 1.45), 0.9)]
    return drive(envelope(mix(1.45, *[(0, norm(x), g) for x, g in layers]), 0.05, 0.2), 1.6)


HORNS = {"klaxon": klaxon, "beep": beep, "twotone": twotone, "steam": steam, "foghorn": foghorn, "fanfare": fanfare, "titan": titan}


# ---------------------------------------------------------------- writing

def finish(x, peak=0.85):
    """No rumble under 35 Hz (as build_audio), the silent end trimmed, short fades, peak-normalised."""
    x = highpass(x, 35)
    top = max(abs(v) for v in x) or 1.0
    last = max(i for i, v in enumerate(x) if abs(v) > top * 0.002)
    x = x[: min(len(x), last + int(0.05 * SR))]
    fade = int(0.004 * SR)
    for i in range(fade):
        x[i] *= i / fade
        x[-1 - i] *= i / fade
    return norm(x, peak)


def write(name, x):
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in x))


if __name__ == "__main__":
    for name, make in HORNS.items():
        x = finish(hall(make()))
        write("horn_" + name, x)
        body = x[: int(len(x) * 0.8)]
        rms = math.sqrt(sum(v * v for v in body) / len(body))
        print(f"horn_{name}: {len(x) / SR:.2f} s, rms {20 * math.log10(rms):.1f} dBFS")
