"""
Iron Clash sound effects and music, synthesised from scratch (no samples, no third-party sounds).

  python ArtSource/audio/make_audio.py

Writes 16-bit mono WAV files into IronClash/Assets/_Game/Resources/Audio/ and a contact sheet of waveforms to
ArtSource/out/Audio/. The effects aim at a live robot-combat event, not an arcade machine:

  * Impacts are steel on steel: a sharp contact click, the thud of a heavy chassis, the ring of thick plate (many
    inharmonic plate modes, the high ones dying first), crumpling metal on big hits and bits of debris after, all in
    the big reverberant hall of an arena. Each hit comes in several variants (name, name_2, name_3) so repeats differ.
  * Robots run on electric drive motors (a motor whine with gear and PWM noise, not an engine), hammers on pneumatics
    (air blast and clunk), saws whine with their tooth rate, flamethrowers roar like propane jets, shockers crackle.
  * The arena: an air horn to start, a buzzer to end, a klaxon for hazards, countdown beeps through the PA, a live
    crowd that murmurs, gasps at big hits and cheers knockouts, and robots thumping into the arena walls.

Everything is oscillators, filtered noise, envelopes and a synthetic hall reverb (numpy only), so any sound can be
re-tuned here and regenerated. Loops are cut so they repeat seamlessly.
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
    """One-pole low-pass; cutoff may be a number or an array (sweeps). Slow: use lp() for fixed cutoffs."""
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


def spectral(x, response, circular=False):
    """Filters x by a zero-phase magnitude response(freqs) using the FFT. Padded so nothing wraps round, unless the
    sound is a loop (circular), where wrapping is exactly what keeps the seam clean."""
    n = len(x)
    m = n if circular else n + SR // 2
    X = np.fft.rfft(x, m)
    f = np.fft.rfftfreq(m, 1 / SR)
    f[0] = 1e-3
    y = np.fft.irfft(X * response(f), m)
    return y[:n]


def lp(x, fc, order=2, circular=False):
    return spectral(x, lambda f: 1 / np.sqrt(1 + (f / fc) ** (2 * order)), circular)


def hp(x, fc, order=2, circular=False):
    return spectral(x, lambda f: 1 / np.sqrt(1 + (fc / f) ** (2 * order)), circular)


def bp(x, lo, hi, order=2, circular=False):
    return spectral(x, lambda f: 1 / np.sqrt(1 + (f / hi) ** (2 * order)) / np.sqrt(1 + (lo / f) ** (2 * order)), circular)


def formants(x, peaks, circular=False):
    """Resonances [(centre Hz, width Hz, gain)] like a vocal tract or a body cavity."""
    def resp(f):
        r = np.zeros_like(f)
        for fc, w, g in peaks:
            r += g / (1 + ((f - fc) / (w / 2)) ** 2)
        return r
    return spectral(x, resp, circular)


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


def plate(n, f0, modes=22, decay=5.0, aspect=1.37, bright=1.0, seed=None):
    """Thick steel plate struck once: the modes of a rectangular plate (f ~ m^2 + (n/aspect)^2), each with its own
    level and a decay that gets faster with frequency, so it rings low and dull after the strike."""
    g = np.random.default_rng(seed)
    tt = np.arange(n) / SR
    fs = sorted({f0 * ((m ** 2) + (k / aspect) ** 2) / (1 + 1 / aspect ** 2) for m in range(1, 8) for k in range(1, 8)})[:modes]
    y = np.zeros(n)
    for i, f in enumerate(fs):
        if f > SR * 0.45:
            break
        a = g.uniform(0.3, 1.0) / (1 + i * 0.12) * (bright ** (i / modes))
        d = decay * (f / f0) ** 0.6 * g.uniform(0.8, 1.25)
        y += a * np.sin(2 * np.pi * f * tt + g.uniform(0, 6.28)) * np.exp(-d * tt)
    return y


def click(n, length=0.002, lo=1500):
    """The contact transient: a millisecond-scale broadband crack."""
    k = max(8, int(length * SR))
    c = np.zeros(n)
    c[:k] = noise(k) * np.exp(-np.linspace(0, 7, k))
    return hp(c, lo)


def thud(n, f_start, f_end, curve=10.0, decay=9.0):
    """The low body of a heavy object hitting: a sine sliding down in pitch plus filtered noise."""
    tt = np.arange(n) / SR
    f = f_end + (f_start - f_end) * np.exp(-tt * curve)
    body = sine(f, n) * np.exp(-tt * decay)
    puff = lp(noise(n), 300) * np.exp(-tt * decay * 2.5) * 0.8
    return body + puff


def crumple(n, length=0.12, density=900, lo=500, hi=5000):
    """Metal bending and tearing: a dense crackle of tiny grains, band-limited."""
    k = int(length * SR)
    y = np.zeros(n)
    count = int(density * length)
    for _ in range(count):
        i = int(rng.integers(0, max(1, k - 64)))
        m = int(rng.integers(16, 64))
        y[i:i + m] += noise(m) * np.exp(-np.linspace(0, 5, m)) * rng.uniform(0.2, 1.0) * (1 - i / k)
    return bp(y, lo, hi)


def debris(n, count=6, start=0.08, spread=0.6, level=0.25, seed=None):
    """Small pieces landing and bouncing on a steel floor after a hit."""
    g = np.random.default_rng(seed)
    parts = []
    for _ in range(count):
        m = int(0.09 * SR)
        f = g.uniform(1800, 5200)
        tink = (ring(m, [(f, 1), (f * 2.76, 0.5), (f * 5.4, 0.25)], decay=40) + click(m, 0.0008, 3000) * 0.6)
        at = start + g.uniform(0, spread) ** 1.5
        parts.append((at, tink * level * g.uniform(0.3, 1.0) * (1 - at / (start + spread + 0.2))))
    return place(n, *parts)


def drive(x, amount=2.0):
    return np.tanh(x * amount) / np.tanh(amount)


def hall_ir(rt=1.9, length=None, seed=7):
    """Impulse response of a big arena hall: early reflections off walls and the floor, then a dense tail that dies
    faster in the treble than in the bass (air and seats absorb highs)."""
    length = length or rt * 1.3
    n = int(length * SR)
    g = np.random.default_rng(seed)
    tt = np.arange(n) / SR
    tail = np.zeros(n)
    for lo, hi, k in ((20, 400, 1.25), (400, 2500, 1.0), (2500, 12000, 0.5)):
        band = bp(g.uniform(-1, 1, n), lo, hi)
        tail += band * np.exp(-6.9 * tt / (rt * k))
    tail *= np.clip((tt - 0.025) / 0.04, 0, 1)        # the tail builds up after the first reflections
    early = np.zeros(n)
    for _ in range(14):
        d = g.uniform(0.006, 0.07)
        early[int(d * SR)] += g.choice([-1, 1]) * g.uniform(0.3, 0.9) * (1 - d / 0.08)
    ir = early * 0.8 + tail / (np.sqrt(np.mean(tail ** 2)) * np.sqrt(n) / 8)
    return ir


_HALL = {}


def hall(x, mix=0.3, rt=1.9):
    """Convolution with the arena hall (fast, by FFT). mix is the share of reverberant sound."""
    if rt not in _HALL:
        _HALL[rt] = hall_ir(rt)
    ir = _HALL[rt]
    m = len(x) + len(ir)
    wet = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m)[:m]
    wet *= (np.max(np.abs(x)) or 1) / (np.max(np.abs(wet)) or 1)
    out = np.zeros(m)
    out[:len(x)] = x * (1 - mix)
    return out + wet * mix


def reverb(x, mix=0.25, room=0.82):
    """Kept for the music: a small room of four feedback combs."""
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
        if s >= n:
            continue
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
    x = hp(x, 30, order=2, circular=loop)   # no DC, no sub-bass a phone cannot play anyway
    if not loop:
        # Trim the silent end (reverb tails pad every sound)
        loud = np.nonzero(np.abs(x) > np.max(np.abs(x)) * 0.002)[0]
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


def variants(name, make, count=3, **kw):
    """Writes name, name_2, name_3...: the game picks one at random each time."""
    for k in range(count):
        write(name if k == 0 else f"{name}_{k + 1}", make(k), **kw)


SHEET = []


# ---------------------------------------------------------------- interface: switchgear, not beeps

def ui():
    # A metal toggle: two contacts a few ms apart with a small tinny ring
    n = int(0.09 * SR)
    def tick(f, level=1.0, at=0.0):
        m = int(0.06 * SR)
        k = click(m, 0.0012, 2000) * 1.2 + ring(m, [(f, 0.5), (f * 2.3, 0.3)], decay=60)
        return (at, k * level)
    write("ui_click", place(n, tick(3200), tick(4100, 0.45, 0.007)))
    # Confirm: a heavier latch, a clunk and a click
    n = int(0.2 * SR)
    clunk = thud(int(0.12 * SR), 300, 140, curve=40, decay=35) * 0.7 + plate(int(0.12 * SR), 900, modes=8, decay=40, seed=1) * 0.25
    write("ui_confirm", place(n, (0.0, click(int(0.03 * SR), 0.001, 1800)), (0.004, clunk), tick(3600, 0.6, 0.05)))
    # Back: a lighter release
    n = int(0.12 * SR)
    write("ui_back", place(n, tick(2500, 0.9), tick(1900, 0.4, 0.012)))


# ---------------------------------------------------------------- the arena's own sounds

def air_horn(length, notes=(233.1, 277.2, 349.2), level=1.0):
    """Arena air horn: three brassy reed tones, a quick pitch scoop at the start, a horn-shaped body."""
    n = int(length * SR)
    tt = np.arange(n) / SR
    scoop = 1 - 0.06 * np.exp(-tt * 18)
    y = np.zeros(n)
    for k, f in enumerate(notes):
        wob = 1 + 0.002 * np.sin(2 * np.pi * (5.5 + k) * tt)
        y += square(f * scoop * wob, n, 0.32) * 0.6 + saw(f * scoop * wob * 1.004, n) * 0.4
    y = formants(y, [(600, 500, 1.0), (1400, 900, 0.8), (2800, 1400, 0.45)])
    e = np.clip(tt / 0.03, 0, 1) * np.clip((length - tt) / 0.08, 0, 1)
    return drive(y * e * level, 1.8)


def buzzer(length=0.9, f=110):
    """End-of-match buzzer: a harsh square through a small speaker horn."""
    n = int(length * SR)
    y = square(f, n, 0.5) * 0.6 + square(f * 1.5, n, 0.4) * 0.3 + square(f * 2.02, n) * 0.2
    y = formants(y, [(700, 600, 1.0), (1800, 900, 0.7)])
    return drive(y * env(n, 0.01, hold=length * 0.8, curve=10), 2.5)


def match():
    # Countdown: the arena's countdown tone through the PA, then a hall
    n = int(0.32 * SR)
    beep = (sine(1046.5, n) + 0.3 * sine(2093, n) + 0.12 * square(1046.5, n)) * env(n, 0.004, hold=0.16, curve=10)
    write("countdown", hall(formants(beep, [(1100, 1600, 1.0), (3000, 2500, 0.4)]), 0.32))
    # Fight: the air horn blast
    write("fight_horn", hall(air_horn(1.25), 0.3))
    # Hazards arming: an industrial klaxon, two-tone, horn-loaded
    n = int(1.1 * SR)
    tt = np.arange(n) / SR
    f = np.where((tt * 2.6).astype(int) % 2 == 0, 440, 349)
    klax = saw(f, n) * 0.5 + square(f * 2, n, 0.4) * 0.3
    klax = formants(klax, [(800, 500, 1.0), (1900, 700, 0.8), (3200, 1200, 0.3)])
    write("hazard_warning", hall(drive(klax * env(n, 0.01, hold=0.9, curve=8), 2.2) * 0.7, 0.35))
    # Final Blow: a siren swelling up under the crowd
    n = int(1.4 * SR)
    tt = np.arange(n) / SR
    f = 300 + 500 * (1 - np.exp(-tt * 2.2))
    siren = formants(saw(f, n) + 0.5 * square(f * 1.5, n, 0.3), [(900, 700, 1.0), (2200, 1000, 0.6)])
    write("final_blow_start", hall(drive(siren * np.linspace(0.3, 1, n) * env(n, 0.02, hold=1.2, curve=4), 1.6), 0.35))
    # Win: horn and the crowd erupting; loss: the buzzer and a groan
    n = int(3.2 * SR)
    win = place(n, (0.0, air_horn(0.55, (277.2, 349.2, 415.3))), (0.62, air_horn(1.1, (277.2, 349.2, 415.3))))
    write("victory", hall(win, 0.3) [:n + SR] + np.pad(crowd_burst(3.4, "cheer", seed=11) * 0.9, (0, SR))[: n + SR])
    n = int(2.6 * SR)
    lose = place(n, (0.0, buzzer(1.0, 98)))
    write("defeat", hall(lose, 0.3)[: n + SR] + np.pad(crowd_burst(2.6, "aww", seed=12) * 0.7, (0, SR))[: n + SR])


# ---------------------------------------------------------------- combat

def steel_hit(size, k, crunch=0.0, body=1.0, ring_amp=0.6, tail=0.25, seed=0):
    """One impact between steel robots. size ~ 1 for a normal heavy hit; bigger is lower and longer."""
    length = 0.6 + 0.5 * size
    n = int(length * SR)
    g = np.random.default_rng(seed * 31 + k)
    f0 = g.uniform(260, 340) / size
    y = click(n, 0.0015, 1200) * 1.4
    y += thud(n, 220 / size, 70 / size ** 0.5, curve=14, decay=8 / size) * body * 0.45
    y += plate(n, f0, modes=24, decay=4.5 / size, seed=seed * 7 + k) * ring_amp * 1.4
    y += plate(n, f0 * g.uniform(1.6, 2.3), modes=14, decay=9 / size, seed=seed * 7 + k + 100) * ring_amp * 0.7
    y += bp(noise(n), 400, 2500) * np.exp(-np.arange(n) / SR * 30 / size) * 0.5 * body   # the body's mid-range smack
    if crunch:
        y += crumple(n, 0.07 + 0.08 * size, 1200) * crunch
    y += debris(n, count=int(3 + 4 * size), start=0.06, spread=0.5 * size, level=0.2 * size, seed=seed * 13 + k)
    return hall(drive(y, 1.5), tail)


def combat():
    variants("hit_heavy", lambda k: steel_hit(1.25, k, crunch=0.5, body=1.3, ring_amp=0.55, tail=0.28, seed=1))
    variants("hit_light", lambda k: steel_hit(0.7, k, crunch=0.0, body=0.6, ring_amp=0.7, tail=0.22, seed=2))
    # Rear hit: armour caving in where it is thinnest, a deeper crunch
    variants("rear_hit", lambda k: steel_hit(1.5, k, crunch=1.0, body=1.5, ring_amp=0.45, tail=0.3, seed=3), count=2)
    # Shield clang: a thick bolted plate taking it; bright and long, like a struck bell
    def clang(k):
        n = int(1.4 * SR)
        y = click(n, 0.001, 1500) * 1.2 + plate(n, 560 + 60 * k, modes=26, decay=2.2, bright=1.4, seed=40 + k) * 0.9
        y += thud(n, 200, 90, curve=20, decay=14) * 0.4
        return hall(drive(y, 1.3), 0.28)
    variants("shield_clang", clang, count=2)
    # Shield break: bolts shearing (sharp pings), the plate tearing, then falling and clattering on the floor
    n = int(2.0 * SR)
    pings = place(n, *[(0.02 * i + rng.uniform(0, 0.02), ring(int(0.2 * SR), [(rng.uniform(2500, 4200), 1), (rng.uniform(5000, 7000), 0.4)], decay=18) * 0.5) for i in range(4)])
    tear = crumple(n, 0.35, 1600, 400, 6000) * 1.2
    land = place(n, (0.55, steel_hit(0.9, 0, crunch=0.2, body=0.8, ring_amp=0.8, tail=0.0, seed=50)[: int(0.9 * SR)] * 0.7),
                 (0.85, steel_hit(0.6, 1, body=0.4, ring_amp=0.6, tail=0.0, seed=51)[: int(0.6 * SR)] * 0.4))
    write("shield_break", hall(drive(click(n) + pings + tear + land, 1.5), 0.28))
    # Swing: a pneumatic actuator firing, a blast of air and the clunk at full stroke
    n = int(0.55 * SR)
    tt = np.arange(n) / SR
    air = hp(noise(n), 1500) * np.exp(-tt * 9) * np.clip(tt / 0.004, 0, 1)
    air += bp(noise(n), 300, 1500) * np.exp(-tt * 14) * 0.5
    stroke = place(n, (0.09, thud(int(0.2 * SR), 220, 90, curve=30, decay=25) * 0.6 + click(int(0.2 * SR), 0.001, 1500) * 0.5))
    exhaust = place(n, (0.18, hp(noise(int(0.3 * SR)), 2500) * env(int(0.3 * SR), 0.01, curve=6) * 0.25))
    write("swing", hall(air + stroke + exhaust, 0.18))
    # Zap: a high-voltage arc, crackling discharge over a mains-like buzz
    n = int(0.6 * SR)
    tt = np.arange(n) / SR
    crack = np.zeros(n)
    for _ in range(140):
        i = int(rng.integers(0, n - 200))
        m = int(rng.integers(20, 160))
        crack[i:i + m] += noise(m) * np.exp(-np.linspace(0, 6, m)) * rng.uniform(0.3, 1.0)
    buzz = square(120 + 4 * np.sin(2 * np.pi * 9 * tt), n, 0.3) * 0.35
    zap = hp(crack, 900) * 1.2 + formants(buzz, [(1200, 1600, 1.0), (3000, 2000, 0.5)])
    write("zap", hall(drive(zap * env(n, 0.002, hold=0.38, curve=7), 2.0), 0.15))
    # Sparks: steel grinding on steel, a spray of hot crackle
    n = int(0.45 * SR)
    grind = bp(noise(n), 2000, 9000) * (0.5 + 0.5 * np.abs(np.sin(2 * np.pi * 37 * np.arange(n) / SR)))
    pop = np.zeros(n)
    for _ in range(60):
        i = int(rng.integers(0, n - 150))
        pop[i:i + 120] += hp(noise(120), 4000) * np.exp(-np.linspace(0, 6, 120)) * rng.uniform(0.3, 1)
    write("sparks", (grind * 0.6 + pop) * env(n, 0.003, hold=0.2, curve=5))
    # Boost: the drive motors surging and the tyres scrubbing on steel
    n = int(1.0 * SR)
    tt = np.arange(n) / SR
    f = 220 + 380 * (1 - np.exp(-tt * 5))
    whine = sine(f, n) * 0.5 + sine(f * 2, n) * 0.3 + sine(f * 6.4, n) * 0.12
    scrub = formants(noise(n), [(1600, 900, 1.0), (2700, 700, 0.6)]) * np.exp(-tt * 3) * 0.7
    write("boost", hall((whine * np.sin(np.pi * np.clip(tt / 0.95, 0, 1)) ** 0.6 + scrub) * env(n, 0.02, hold=0.5, curve=4), 0.2))
    # Disabled: something big lets go: the bang of a battery pack, debris everywhere, fire crackling after
    n = int(3.2 * SR)
    tt = np.arange(n) / SR
    bang = click(n, 0.003, 300) * 2 + thud(n, 160, 50, curve=6, decay=3) * 0.6 + bp(noise(n), 150, 3500) * np.exp(-tt * 4) * 1.6
    bang += plate(n, 210, modes=20, decay=3, seed=61) * 0.6
    junk = debris(n, count=18, start=0.12, spread=1.4, level=0.7, seed=60)
    fire = np.zeros(n)
    for _ in range(120):
        i = int(rng.integers(int(0.3 * SR), n - 300))
        fire[i:i + 200] += hp(noise(200), 2500) * np.exp(-np.linspace(0, 5, 200)) * rng.uniform(0.1, 0.5)
    fire += lp(noise(n), 400) * np.clip((tt - 0.3) / 0.4, 0, 1) * np.exp(-(tt - 0.3).clip(0) * 0.8) * 0.4
    write("explosion", hall(drive(bang + junk + fire * 1.0, 2.0), 0.35))
    # Finisher: the biggest slam of the match, two stacked heavy hits and the arena walls shaking
    n = int(2.4 * SR)
    slam = steel_hit(1.8, 0, crunch=1.4, body=1.2, ring_amp=0.7, tail=0.0, seed=70)
    write("finisher_slam", hall(place(n, (0.0, slam), (0.05, wall_boom(1.4, seed=71) * 0.6)), 0.35))
    # Hazards: spikes fire on compressed air and bang into the robot
    n = int(0.8 * SR)
    tt = np.arange(n) / SR
    blast = hp(noise(n), 1200) * np.exp(-tt * 16) * 0.8
    write("hazard_spikes", hall(blast + steel_hit(0.8, 0, crunch=0.3, body=0.8, ring_amp=0.5, tail=0.0, seed=80)[:n], 0.25))
    # Wall: a robot slamming into the polycarbonate wall and its steel frame
    variants("wall_hit", lambda k: hall(wall_boom(1.0, seed=90 + k), 0.25), count=2)


def wall_boom(size=1.0, seed=0):
    """A big polycarbonate panel taking a hit: a low flexing boom, the frame rattling, the kick plate ringing."""
    n = int((0.8 + 0.4 * size) * SR)
    tt = np.arange(n) / SR
    g = np.random.default_rng(seed)
    flex = sum(sine(f, n) * np.exp(-tt * d) * a for f, d, a in ((g.uniform(85, 100), 8, 0.7), (g.uniform(150, 175), 10, 0.6), (g.uniform(260, 300), 13, 0.5), (g.uniform(410, 460), 18, 0.3)))
    rattle = np.zeros(n)
    for i in range(10):
        at = int((0.01 + i * g.uniform(0.012, 0.03)) * SR)
        m = int(0.05 * SR)
        if at + m < n:
            rattle[at:at + m] += (click(m, 0.001, 800) + ring(m, [(g.uniform(900, 1600), 0.4)], decay=50)) * (1 - i / 10) * 0.7
    kick = plate(n, 240, modes=18, decay=6, seed=seed + 5) * 0.8
    return drive(click(n, 0.002, 400) + flex * size + rattle + kick, 1.6)


# ---------------------------------------------------------------- loops

def whole(freq, seconds):
    """Rounds a frequency so it fits whole cycles into a loop of this length (no seam)."""
    return round(freq * seconds) / seconds


def loops():
    L = 2.0
    n = int(L * SR)
    tt = np.arange(n) / SR
    # Drive motors: brushless whine (fundamental, pole-pass harmonics), a gearbox tone, PWM hiss, tyre rumble
    f = whole(310, L)
    motor = sine(f, n) * 0.5 + sine(2 * f, n) * 0.35 + sine(3 * f, n) * 0.15 + sine(whole(f * 6, L), n) * 0.12
    gear = sine(whole(f * 4.62, L), n) * 0.1 * (1 + 0.3 * np.sin(2 * np.pi * whole(3, L) * tt))
    pwm = hp(noise(n), 7000, circular=True) * 0.05
    rumble = bp(noise(n), 120, 600, circular=True) * 0.18
    rattle = np.zeros(n)
    for _ in range(30):
        i = int(rng.integers(0, n - 400))
        rattle[i:i + 300] += click(300, 0.0008, 1500) * rng.uniform(0.05, 0.2)
    write("engine_loop", loopable(motor + gear + pwm + rumble + rattle), loop=True, peak=0.7)
    # Saw: a blade at speed; the tooth rate whines, the rotation beats in the air, the motor drones under it
    rps = whole(60, L)
    teeth = whole(60 * 24, L)
    blade = (sine(teeth, n) * 0.4 + sine(2 * teeth, n) * 0.2 + sine(whole(teeth * 3.01, L), n) * 0.08) * (0.75 + 0.25 * np.sin(2 * np.pi * rps * tt))
    airy = bp(noise(n), 800, 6000, circular=True) * (0.6 + 0.4 * np.sin(2 * np.pi * rps * tt)) * 0.35
    grind = bp(noise(n), 2500, 9000, circular=True) * (0.5 + 0.5 * np.abs(np.sin(2 * np.pi * whole(13, L) * tt))) * 0.45
    drone = sine(whole(290, L), n) * 0.25 + sine(whole(580, L), n) * 0.12
    write("saw_loop", loopable(drive(blade + airy + grind + drone, 1.4)), loop=True)
    # Flamethrower: a propane jet, a broadband roar with slow turbulence and hiss at the nozzle
    turb = 0.75 + 0.25 * np.sin(2 * np.pi * whole(2.5, L) * tt) * np.sin(2 * np.pi * whole(7, L) * tt + 1.0)
    roar = lp(noise(n), 900, circular=True) * 1.5 + bp(noise(n), 200, 3000, circular=True) * 0.5
    hiss = hp(noise(n), 4000, circular=True) * 0.2
    pops = np.zeros(n)
    for _ in range(50):
        i = int(rng.integers(0, n - 300))
        pops[i:i + 250] += lp(noise(250), 2000) * np.exp(-np.linspace(0, 4, 250)) * rng.uniform(0.2, 0.6)
    write("flame_loop", loopable(roar * turb + hiss + pops), loop=True)


# ---------------------------------------------------------------- the crowd

VOWELS = {  # first three formants (Hz) of an open vowel, a shouted "ay", an "oo" and an "aw"
    "a": (800, 1200, 2600), "e": (550, 1900, 2600), "o": (450, 800, 2500), "u": (330, 900, 2300), "aw": (650, 1000, 2500),
}


def voice(n, f0, vowel, contour=None, breath=0.35, g=None):
    """One person in the crowd: a buzzing voice (pitch with jitter, following a contour) through vowel formants."""
    g = g or rng
    tt = np.arange(n) / SR
    pitch = f0 * (contour if contour is not None else 1.0) * (1 + 0.02 * np.sin(2 * np.pi * g.uniform(4, 7) * tt + g.uniform(0, 6)))
    src = saw(pitch, n) * (1 - breath) + noise(n) * breath
    F = VOWELS[vowel]
    return formants(src, [(F[0] * g.uniform(0.9, 1.1), 110, 1.0), (F[1] * g.uniform(0.9, 1.1), 150, 0.6), (F[2] * g.uniform(0.95, 1.05), 220, 0.3)])


def crowd_bed(seconds, people=90, seed=1):
    """A full arena talking among themselves: many voices babbling in syllables, far away in the hall."""
    n = int(seconds * SR)
    g = np.random.default_rng(seed)
    tt = np.arange(n) / SR
    y = np.zeros(n)
    for p in range(people):
        f0 = g.uniform(95, 140) if g.random() < 0.6 else g.uniform(170, 260)
        v = voice(n, f0, g.choice(list(VOWELS)), breath=g.uniform(0.3, 0.6), g=g)
        # Syllables: a rough on-off at 3-6 per second, with pauses between phrases
        rate = whole(g.uniform(3, 6), seconds)
        syl = np.clip(np.sin(2 * np.pi * rate * tt + g.uniform(0, 6)), 0, 1) ** 0.6
        phrase = np.clip(np.sin(2 * np.pi * whole(g.uniform(0.2, 0.5), seconds) * tt + g.uniform(0, 6)) + 0.3, 0, 1)
        y += v * syl * phrase * g.uniform(0.4, 1.0)
    y = bp(y, 150, 4000, circular=True)
    y += lp(noise(n), 500, circular=True) * np.std(y) * 0.6   # the room's own rumble: feet, seats, air
    return y


def crowd_burst(seconds, kind, seed=0, people=70):
    """A crowd reaction: 'cheer' (everyone shouting, whistles, clapping), 'ooh' (a gasp rising and falling),
    'aww' (a groan sinking)."""
    n = int(seconds * SR)
    g = np.random.default_rng(seed)
    tt = np.arange(n) / SR
    y = np.zeros(n)
    for p in range(people):
        start = g.uniform(0, 0.25)
        k = np.clip((tt - start) / g.uniform(0.08, 0.3), 0, 1)
        if kind == "cheer":
            shape = k * np.exp(-np.clip(tt - start - g.uniform(0.6, 1.6), 0, None) * g.uniform(0.8, 1.6))
            contour = 1.0 + 0.25 * k
            vowel = g.choice(["a", "e", "aw"])
            f0 = g.uniform(150, 230) if g.random() < 0.6 else g.uniform(260, 380)
        elif kind == "ooh":
            shape = np.sin(np.pi * np.clip((tt - start) / g.uniform(0.9, 1.4), 0, 1)) ** 1.2
            contour = 1.0 + 0.3 * np.sin(np.pi * np.clip((tt - start) / 1.2, 0, 1))
            vowel = "u" if g.random() < 0.7 else "o"
            f0 = g.uniform(110, 170) if g.random() < 0.6 else g.uniform(200, 300)
        else:  # aww
            shape = np.sin(np.pi * np.clip((tt - start) / g.uniform(1.2, 1.9), 0, 1)) ** 1.0
            contour = 1.0 - 0.25 * np.clip((tt - start) / 1.5, 0, 1)
            vowel = "aw"
            f0 = g.uniform(110, 170) if g.random() < 0.6 else g.uniform(200, 280)
        y += voice(n, f0, vowel, contour, breath=g.uniform(0.25, 0.5), g=g) * shape * g.uniform(0.5, 1.0)
    if kind == "cheer":
        for _ in range(8):  # whistles
            s = g.uniform(0.1, 1.2)
            m = int(g.uniform(0.4, 0.9) * SR)
            fw = g.uniform(2200, 3200) * (1 + 0.08 * np.sin(np.linspace(0, np.pi, m)))
            y += place(n, (s, sine(fw, m) * np.sin(np.linspace(0, np.pi, m)) * g.uniform(0.04, 0.1) * np.std(y) * 8))
        claps = np.zeros(n)
        for _ in range(int(seconds * 60)):
            i = int(g.uniform(0.15, seconds * 0.9) * SR)
            m = 400
            if i + m < n:
                claps[i:i + m] += bp(noise(m), 800, 5000) * np.exp(-np.linspace(0, 9, m)) * g.uniform(0.2, 1)
        y += claps * np.std(y) * 2
    y = bp(y, 120, 6000)
    return hall(y, 0.45, rt=2.2)[:n] * env(n, 0.05, hold=seconds * 0.6, curve=3)


def crowd():
    write("crowd_loop", loopable(hall_loop(crowd_bed(8.0)), ms=60), loop=True, peak=0.6)
    variants("crowd_ooh", lambda k: crowd_burst(2.0, "ooh", seed=20 + k), count=2)
    variants("crowd_cheer", lambda k: crowd_burst(3.2, "cheer", seed=30 + k), count=2)


def hall_loop(x):
    """Hall reverb for a loop: the tail wraps round to the start so the loop stays seamless."""
    ir = hall_ir(2.2)
    n = len(x)
    wet = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir[:n] if len(ir) > n else np.pad(ir, (0, n - len(ir)))), n)
    wet *= np.std(x) / (np.std(wet) or 1)
    return x * 0.45 + wet * 0.8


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
    # Sound effects now come from real recordings (build_audio.py); this script only makes the music. The synthesised
    # effects above stay as building blocks (filters, hall reverb) and can still be written with --synth-effects.
    if "--synth-effects" in __import__("sys").argv:
        ui()
        match()
        combat()
        loops()
        crowd()
    if os.path.exists(os.path.join(OUT, "music_menu.ogg")):
        # A music_menu.wav beside music_menu.ogg would give the game two files with one name
        raise SystemExit("The game already has edited music (music_*.ogg, build_audio.py); delete those first to use the synthesised music.")
    music()
    sheet()
    print("wrote", len(SHEET), "sounds to", OUT)
