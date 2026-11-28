"""
Iron Clash sound effects and music, synthesised from scratch (no samples, no third-party sounds).

  python ArtSource/audio/make_audio.py

Writes 16-bit mono WAV files into IronClash/Assets/_Game/Resources/Audio/ and a contact sheet of waveforms to
ArtSource/out/Audio/. Everything is built from oscillators, filtered noise and envelopes, so any sound can be
re-tuned here and regenerated. Loops (saw, flame, engine, music) are cut to whole cycles so they repeat seamlessly.
"""
import os
import wave

import numpy as np

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Audio")
rng = np.random.default_rng(20261126)


# ---------------------------------------------------------------- building blocks

def t(seconds):
    return np.arange(int(seconds * SR)) / SR


def env(n, attack=0.005, decay=None, hold=0.0, curve=4.0):
    """Attack, optional hold, then exponential decay to silence over the rest of n samples."""
    a = max(1, int(attack * SR))
    h = int(hold * SR)
    e = np.ones(n)
    e[:a] = np.linspace(0, 1, a)
    rest = n - a - h
    if rest > 0:
        e[a + h:] = np.exp(-curve * np.linspace(0, 1, rest))
    return e


def noise(n):
    return rng.uniform(-1, 1, n)


def lowpass(x, cutoff):
    """One-pole low-pass; cutoff may be a number or an array (sweeps)."""
    c = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = 1 - np.exp(-2 * np.pi * c / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def bandpass(x, lo, hi):
    return lowpass(highpass(x, lo), hi)


def sine(freq, n):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def saw(freq, n):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    ph = np.cumsum(f) / SR
    return 2 * (ph - np.floor(ph + 0.5))


def square(freq, n, duty=0.5):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    ph = np.cumsum(f) / SR
    return np.where((ph % 1.0) < duty, 1.0, -1.0)


def ring(n, partials, decay=6.0, amp=1.0):
    """Metallic ring: inharmonic partials, the high ones dying first."""
    tt = np.arange(n) / SR
    y = np.zeros(n)
    for i, (f, a) in enumerate(partials):
        y += a * np.sin(2 * np.pi * f * tt) * np.exp(-decay * (1 + i * 0.6) * tt)
    return amp * y


def drive(x, amount=2.0):
    return np.tanh(x * amount) / np.tanh(amount)


def reverb(x, mix=0.25, room=0.82):
    """Small room: four feedback combs."""
    out = np.copy(x)
    tail = np.zeros(len(x) + int(SR * 1.2))
    tail[:len(x)] = x
    wet = np.zeros_like(tail)
    for d_ms in (29.7, 37.1, 41.1, 43.7):
        d = int(SR * d_ms / 1000)
        buf = np.copy(tail)
        for i in range(d, len(buf)):
            buf[i] += room * buf[i - d] * 0.5
        wet += buf
    wet = lowpass(wet / 4, 5000)
    res = np.zeros_like(tail)
    res[:len(out)] = out * (1 - mix)
    res += wet * mix
    return res


def place(n, *parts):
    y = np.zeros(n)
    for start, part in parts:
        s = int(start * SR)
        e = min(n, s + len(part))
        y[s:e] += part[:e - s]
    return y


def fade_edges(x, ms=4):
    k = int(SR * ms / 1000)
    x = np.copy(x)
    x[:k] *= np.linspace(0, 1, k)
    x[-k:] *= np.linspace(1, 0, k)
    return x


def loopable(x, ms=30):
    """Crossfades the tail into the head so the loop has no click."""
    k = int(SR * ms / 1000)
    y = x[k:].copy()
    # The last k samples blend into the first k, so the end runs straight on into y[0] (= x[k]) when it repeats
    y[-k:] = y[-k:] * np.linspace(1, 0, k) + x[:k] * np.linspace(0, 1, k)
    return y


def write(name, x, peak=0.89, loop=False):
    x = np.asarray(x, dtype=float)
    if not loop:
        # Trim the silent end (reverb tails pad every sound by a second)
        loud = np.nonzero(np.abs(x) > np.max(np.abs(x)) * 0.003)[0]
        if len(loud): x = x[: min(len(x), loud[-1] + int(0.05 * SR))]
        x = fade_edges(x)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    SHEET.append((name, x))


SHEET = []


# ---------------------------------------------------------------- interface

def ui():
    n = int(0.07 * SR)
    write("ui_click", sine(1900, n) * env(n, 0.001, curve=9) * 0.6 + highpass(noise(n), 3000) * env(n, 0.0005, curve=30) * 0.5)
    n = int(0.22 * SR)
    a = sine(880, n) * env(n, 0.002, curve=7)
    b = sine(1320, n) * env(n, 0.002, curve=6)
    write("ui_confirm", place(n, (0, a[: n // 2]), (0.07, b)))
    n = int(0.16 * SR)
    write("ui_back", sine(np.linspace(1200, 700, n), n) * env(n, 0.002, curve=6))


# ---------------------------------------------------------------- match flow

def match():
    n = int(0.25 * SR)
    beep = (sine(880, n) + 0.35 * sine(1760, n) + 0.15 * square(440, n)) * env(n, 0.003, hold=0.08, curve=8)
    write("countdown", beep)
    n = int(1.1 * SR)
    chord = sum(saw(f * (1 + 0.003 * k), n) for k, f in enumerate((110, 138.6, 164.8, 220)))
    horn = drive(lowpass(chord, 2200) * env(n, 0.02, hold=0.5, curve=5), 2.5)
    write("fight_horn", reverb(horn, 0.3))
    n = int(0.9 * SR)
    alarm = square(np.where((np.arange(n) // int(0.12 * SR)) % 2 == 0, 980, 740), n, 0.35)
    write("hazard_warning", lowpass(alarm, 3500) * env(n, 0.005, hold=0.6, curve=6) * 0.6)
    n = int(1.3 * SR)
    sweep = saw(np.linspace(120, 900, n), n) + 0.5 * saw(np.linspace(121, 905, n), n)
    write("final_blow_start", reverb(lowpass(sweep, np.linspace(600, 6000, n)) * np.linspace(0.2, 1, n) * env(n, 0.01, hold=1.1, curve=3), 0.25))
    # Victory: rising major arpeggio; defeat: falling minor
    def stinger(notes, step, length):
        n = int(length * SR)
        parts = []
        for i, f in enumerate(notes):
            m = int(0.9 * SR)
            tone = (square(f, m, 0.3) * 0.6 + saw(f * 1.005, m) * 0.4)
            parts.append((i * step, lowpass(tone, 3500) * env(m, 0.005, hold=0.08, curve=4)))
        return reverb(place(n, *parts), 0.3)
    write("victory", stinger([261.6, 329.6, 392.0, 523.3, 659.3], 0.11, 1.6))
    write("defeat", stinger([392.0, 311.1, 261.6, 196.0], 0.18, 1.6))


# ---------------------------------------------------------------- combat

def impact(length, thump_hz, ring_partials, crack=0.6, ring_amp=0.5, body=1.0):
    n = int(length * SR)
    tt = np.arange(n) / SR
    thump = sine(thump_hz * np.exp(-tt * 8) + thump_hz * 0.45, n) * env(n, 0.001, curve=10) * body
    hit = lowpass(noise(n), 2400) * env(n, 0.0005, curve=40) * crack
    metal = ring(n, ring_partials, decay=7.0, amp=ring_amp)
    return drive(thump + hit + metal, 1.6)


def combat():
    write("hit_heavy", reverb(impact(0.7, 70, [(310, 1), (743, 0.7), (1187, 0.5), (1903, 0.3)], crack=0.9, ring_amp=0.45), 0.18))
    write("hit_light", impact(0.35, 120, [(620, 1), (1490, 0.6), (2320, 0.4)], crack=0.7, ring_amp=0.35, body=0.6))
    write("rear_hit", reverb(impact(0.8, 55, [(260, 1), (610, 0.8), (1530, 0.6), (2650, 0.4)], crack=1.2, ring_amp=0.6, body=1.3), 0.22))
    write("shield_clang", impact(0.6, 160, [(880, 1), (1340, 0.9), (2210, 0.7), (3570, 0.5)], crack=0.4, ring_amp=0.9, body=0.4))
    n = int(1.0 * SR)
    crunch = lowpass(noise(n), np.linspace(5000, 600, n)) * env(n, 0.001, curve=5)
    fall = ring(n, [(700, 1), (1100, 0.7), (1650, 0.5)], decay=3.5) * sine(np.linspace(1, 0.6, n), n) * 0.5
    rattle = place(n, *[(0.15 + 0.07 * i + rng.uniform(0, 0.03), impact(0.12, 300, [(1800 + 300 * i, 1)], crack=0.4, ring_amp=0.3, body=0.2) * (0.6 - 0.07 * i)) for i in range(7)])
    write("shield_break", reverb(drive(crunch + fall + rattle, 1.8), 0.2))
    n = int(0.45 * SR)
    sw = lowpass(noise(n), np.concatenate([np.linspace(400, 3500, n // 2), np.linspace(3500, 300, n - n // 2)])) * np.sin(np.linspace(0, np.pi, n))
    write("swing", sw * 0.8)
    n = int(0.5 * SR)
    seg = int(0.035 * SR)
    freqs = np.repeat(rng.uniform(70, 260, n // seg + 1), seg)[:n]
    zap = square(freqs, n, 0.4) * 0.6 + highpass(noise(n), 2500) * 0.5
    write("zap", drive(zap * env(n, 0.002, hold=0.25, curve=6), 2.0))
    n = int(0.35 * SR)
    clicks = np.zeros(n)
    for _ in range(26):
        i = rng.integers(0, n - 200)
        clicks[i:i + 160] += highpass(noise(160), 3000) * np.exp(-np.linspace(0, 6, 160)) * rng.uniform(0.3, 1)
    write("sparks", clicks)
    n = int(0.9 * SR)
    whoosh = lowpass(noise(n), np.concatenate([np.linspace(300, 4500, n // 3), np.linspace(4500, 200, n - n // 3)]))
    jet = saw(np.linspace(80, 160, n), n) * 0.25
    write("boost", (whoosh + lowpass(jet, 800)) * np.sin(np.linspace(0, np.pi, n)) ** 0.7)
    n = int(2.2 * SR)
    tt = np.arange(n) / SR
    boom = lowpass(noise(n), 900 * np.exp(-tt * 1.2) + 120) * env(n, 0.002, curve=3.5) * 1.4
    sub = sine(55 * np.exp(-tt * 2) + 25, n) * env(n, 0.002, curve=5)
    debris = place(n, *[(0.2 + rng.uniform(0, 1.2), impact(0.15, 400, [(1500 + rng.uniform(0, 1500), 1)], crack=0.5, ring_amp=0.25, body=0.2) * rng.uniform(0.15, 0.4)) for _ in range(12)])
    write("explosion", reverb(drive(boom + sub + debris, 2.2), 0.25))
    n = int(1.2 * SR)
    slam = impact(1.2, 45, [(200, 1), (480, 0.8), (1210, 0.6), (2300, 0.4)], crack=1.4, ring_amp=0.7, body=1.6)
    write("finisher_slam", reverb(slam, 0.3))
    # Hazards
    n = int(0.6 * SR)
    write("hazard_spikes", impact(0.6, 90, [(420, 1), (980, 0.6)], crack=1.0, ring_amp=0.4) + lowpass(noise(n), 1500) * env(n, 0.01, curve=4) * 0.3)


# ---------------------------------------------------------------- loops

def loops():
    # Saw: 1 s, 120 Hz whine with grinding noise; whole cycles so it loops cleanly
    n = SR
    tt = np.arange(n) / SR
    whine = saw(120, n) * 0.5 + saw(240, n) * 0.25 + saw(361, n) * 0.12
    grind = bandpass(noise(n), 1200, 5000) * (0.6 + 0.4 * np.sin(2 * np.pi * 15 * tt))
    write("saw_loop", loopable(drive(lowpass(whine, 3500) + grind * 0.5, 1.5)), loop=True)
    # Flame: roaring low noise with crackle
    roar = lowpass(noise(n), 700) * 1.6 + bandpass(noise(n), 300, 2000) * 0.4
    crack = np.zeros(n)
    for _ in range(40):
        i = rng.integers(0, n - 300)
        crack[i:i + 240] += highpass(noise(240), 2000) * np.exp(-np.linspace(0, 5, 240)) * rng.uniform(0.2, 0.7)
    write("flame_loop", loopable(roar + crack), loop=True)
    # Engine: low saw hum with a slow wobble; the game raises its pitch with speed
    hum = saw(55, n) * 0.6 + saw(110, n) * 0.3 + sine(27.5, n) * 0.5
    write("engine_loop", loopable(lowpass(hum, 600) * (0.85 + 0.15 * np.sin(2 * np.pi * 6 * tt))), loop=True, peak=0.7)


# ---------------------------------------------------------------- music

def drum_kit():
    n = int(0.5 * SR)
    tt = np.arange(n) / SR
    kick = sine(50 + 110 * np.exp(-tt * 30), n) * env(n, 0.001, curve=7) * 1.2 + lowpass(noise(n), 3000) * env(n, 0.0005, curve=60) * 0.4
    n2 = int(0.3 * SR)
    snare = bandpass(noise(n2), 800, 7000) * env(n2, 0.001, curve=9) + sine(190, n2) * env(n2, 0.001, curve=14) * 0.5
    n3 = int(0.06 * SR)
    hat = highpass(noise(n3), 7000) * env(n3, 0.0005, curve=12) * 0.5
    n4 = int(0.25 * SR)
    clank = ring(n4, [(523, 1), (1270, 0.6), (2110, 0.4)], decay=12) * 0.5  # anvil hit for the industrial feel
    return kick, snare, hat, clank


def song(name, bpm, bars, bassline, chords, intensity):
    beat = 60.0 / bpm
    n = int(bars * 4 * beat * SR)
    kick, snare, hat, clank = drum_kit()
    parts = []
    for b in range(bars):
        for q in range(4):
            t0 = (b * 4 + q) * beat
            if q in (0, 2) or (intensity > 1 and q == 3 and b % 2 == 1):
                parts.append((t0, kick))
            if q in (1, 3):
                parts.append((t0, snare * 0.8))
            for e in range(2 if intensity < 2 else 4):
                parts.append((t0 + e * beat / (2 if intensity < 2 else 4), hat * (0.7 if e % 2 else 1.0)))
            if q == 3 and b % 4 == 3:
                parts.append((t0 + beat / 2, clank))
    drums = place(n, *parts)
    # Bass: one note per eighth from the bassline (cycled), distorted saw through a low-pass
    bass_parts = []
    step = beat / 2
    for i in range(int(bars * 8)):
        f = bassline[i % len(bassline)]
        m = int(step * SR)
        tone = drive(lowpass(saw(f, m) + 0.5 * square(f / 2, m), 900), 2.0) * env(m, 0.004, hold=step * 0.5, curve=4)
        bass_parts.append((i * step, tone))
    bass = place(n, *bass_parts) * 0.55
    # Pad: one chord per bar, detuned saws, slow filter
    pad_parts = []
    for b in range(bars):
        notes = chords[b % len(chords)]
        m = int(4 * beat * SR)
        tone = sum(saw(f * d, m) for f in notes for d in (0.997, 1.003))
        tone = lowpass(tone, 1400) * np.sin(np.linspace(0, np.pi, m)) ** 0.5
        pad_parts.append((b * 4 * beat, tone))
    pad = place(n, *pad_parts) * (0.12 if intensity < 2 else 0.09)
    mix = drums * 0.8 + bass + pad
    write(name, loopable(drive(mix, 1.3), ms=20), loop=True, peak=0.8)


def music():
    E, G, A, B, D = 82.41, 98.0, 110.0, 123.47, 73.42
    song("music_menu", 110, 8, [E, E, G, E, A, E, G, D],
         [[164.8, 196.0, 246.9], [130.8, 164.8, 196.0], [146.8, 185.0, 220.0], [123.5, 155.6, 185.0]], 1)
    song("music_battle", 140, 8, [E, E, E, G, E, E, A, B, E, E, E, G, D, D, A, G],
         [[164.8, 196.0, 246.9], [146.8, 174.6, 220.0], [130.8, 164.8, 196.0], [123.5, 146.8, 185.0]], 2)


def sheet():
    try:
        from PIL import Image, ImageDraw
    except ImportError:
        return
    out = os.path.join(ROOT, "ArtSource", "out", "Audio")
    os.makedirs(out, exist_ok=True)
    w, h = 600, 70
    img = Image.new("RGB", (w, h * len(SHEET)), (20, 22, 26))
    d = ImageDraw.Draw(img)
    for i, (name, x) in enumerate(SHEET):
        y0 = i * h
        cols = np.array_split(np.abs(x), w)
        for c, chunk in enumerate(cols):
            a = float(chunk.max()) if len(chunk) else 0
            d.line([(c, y0 + h / 2 - a * h * 0.42), (c, y0 + h / 2 + a * h * 0.42)], fill=(240, 180, 40))
        d.text((6, y0 + 4), f"{name}  {len(x) / SR:.2f}s", fill=(230, 230, 235))
    img.save(os.path.join(out, "waveforms.png"))


if __name__ == "__main__":
    ui()
    match()
    combat()
    loops()
    music()
    sheet()
    print("wrote", len(SHEET), "sounds to", OUT)
