"""
Iron Clash sound effects from real recordings: trims, layers, levels and mixes the downloaded sounds in
ArtSource/audio/raw/ into the game's sounds in IronClash/Assets/_Game/Resources/Audio/.

  python ArtSource/audio/build_audio.py

Sources and licences are listed in ArtSource/legal/AudioCredits.md (Mixkit Sound Effects Free License; Pixabay Content License).
The raw recordings are never shipped as they are: only these mixes go into the game. A layer whose recording is not
downloaded yet (raw/pixabay is optional) is simply left out, so the build always works; rerun it after adding files.
Music: new pieces edited from licensed tracks in raw/music/ (see music() below), written as OGG; one battle piece is
picked per match. Without the tracks the existing music stays.

Mixing rules: every sound is mono, 44.1 kHz; low rumble under 35 Hz is removed; one-shots are peak-normalised,
loops are levelled by loudness and crossfaded so they repeat without a seam; impacts share a touch of the same arena
hall so layers from different recordings sit in one space.
"""
import glob
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audio_io  # noqa: E402
import make_audio as M  # noqa: E402  (filters and the arena hall)

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "raw")
OUT = os.path.join(HERE, "..", "..", "IronClash", "Assets", "_Game", "Resources", "Audio")
USED = {}          # recording -> the game sounds it went into (for the credits file)
MISSING = set()    # optional recordings not downloaded yet
_cache = {}


# ---------------------------------------------------------------- loading

def mk(item):
    """A Mixkit recording by its id."""
    return _load(os.path.join(RAW, "mixkit", f"mixkit-{item}.wav"))


def px(key):
    """A Pixabay recording by a distinctive part of its file name, or None while it is not downloaded."""
    hits = sorted(glob.glob(os.path.join(RAW, "pixabay", f"*{key}*.wav")))
    if not hits:
        MISSING.add(key)
        return None
    return _load(hits[0])


def _load(path):
    if SECTION[0] and os.path.exists(path):
        note(SECTION[0], path)
    if path in _cache:
        return _cache[path]
    if not os.path.exists(path):
        _cache[path] = None
        return None
    x, sr = audio_io.read(path)
    x = audio_io.resample(x, sr, SR)
    x = x - np.mean(x)
    _cache[path] = x
    return x


SECTION = [None]   # the part of the build running now: every recording it reads is credited to it


def note(game_sound, *paths):
    for p in paths:
        if p:
            USED.setdefault(p, set()).add(game_sound)


# ---------------------------------------------------------------- editing

def cut(x, start, end=None, fade_in=0.004, fade_out=0.03):
    """A slice in seconds with short fades so it never clicks."""
    if x is None:
        return None
    a, b = int(start * SR), len(x) if end is None else min(len(x), int(end * SR))
    y = x[a:b].copy()
    fi, fo = int(fade_in * SR), int(fade_out * SR)
    if fi:
        y[:fi] *= np.linspace(0, 1, fi)
    if fo and len(y) > fo:
        y[-fo:] *= np.linspace(1, 0, fo)
    return y


def onsets(x, thresh=0.25, gap=0.12):
    """Times (s) where a hit starts: the 5 ms envelope jumps above thresh x peak after being low."""
    w = int(0.005 * SR)
    env = np.sqrt(np.convolve(x ** 2, np.ones(w) / w, "same"))
    peak = env.max() or 1
    out, last = [], -1e9
    for i in range(1, len(env)):
        if env[i] > thresh * peak and env[i - 1] <= thresh * peak and (i - last) / SR > gap:
            out.append(max(0, i - w) / SR)
            last = i
    return out


def hit(x, index=0, length=1.2, thresh=0.25):
    """The index-th separate hit in a recording of several, from just before its attack."""
    if x is None:
        return None
    t = onsets(x, thresh)
    if not t:
        return cut(x, 0, length)
    s = t[min(index, len(t) - 1)]
    return cut(x, max(0, s - 0.005), s + length, fade_in=0.002)


def gain(x, g):
    return None if x is None else x * g


def speed(x, factor):
    """Plays faster (higher, shorter) or slower (lower, longer), like a tape: varies one recording into several."""
    if x is None or factor == 1:
        return x
    n = int(len(x) / factor)
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)


def mix(*layers):
    """layers: (offset seconds, signal) pairs; missing recordings (None) are skipped."""
    parts = [(o, s) for o, s in layers if s is not None]
    n = max(int(o * SR) + len(s) for o, s in parts)
    y = np.zeros(n)
    for o, s in parts:
        a = int(o * SR)
        y[a:a + len(s)] += s
    return y


def norm(x, peak=1.0):
    m = np.max(np.abs(x)) or 1
    return x / m * peak


def rms(x):
    return float(np.sqrt(np.mean(x ** 2))) or 1e-9


def tidy(x, hall=0.0, low=35, high=None):
    """Removes rumble below `low` Hz (and above `high`), adds a share of the arena hall, trims silence."""
    x = M.hp(x, low, order=2)
    if high:
        x = M.lp(x, high, order=2)
    if hall:
        x = M.hall(x, hall)
    loud = np.nonzero(np.abs(x) > np.max(np.abs(x)) * 0.003)[0]
    if len(loud):
        x = x[: loud[-1] + int(0.05 * SR)]
    return x


def loop(x, start, length, xfade=0.25):
    """A seamless loop from the steady part of a recording: the tail crossfades (equal power) into the head."""
    a, n, k = int(start * SR), int(length * SR), int(xfade * SR)
    seg = x[a:a + n + k]
    if len(seg) < n + k:
        raise ValueError("loop runs past the end of the recording")
    head, tail = seg[:k], seg[n:n + k]
    t = np.linspace(0, np.pi / 2, k)
    body = seg[:n].copy()
    body[:k] = head * np.sin(t) + tail * np.cos(t)
    return body


SHEET = []

MIXKIT_TITLES = {451: 'Sports crowd background', 450: 'Sports crowd ambience background', 2097: 'Ambient sports crowd sound', 462: 'Huge crowd cheering victory', 3022: 'Stadium joy shouting crowd', 2110: 'Crowd yelling at stadium', 363: 'Stadium chaotic loud applause, drums and chants', 463: 'Crowd disappointment long boo', 2980: 'Factory metal hard hit', 2983: 'Factory hit with echo', 3139: 'Warehouse metal hit', 2982: 'Industrial ambience hits', 396: 'Messy metal objects falling', 1687: 'Dramatic metal explosion impact', 833: 'Metal hammer hit', 836: 'Hammer bounce in the forge', 2774: 'Axe hits to a plate', 783: 'Submarine metal impact', 3158: 'Thin metal plate drop', 809: 'Metal Scrape', 823: 'Machine grinder loud', 822: 'Machine grinder working', 821: 'Saw cut machine working', 826: 'Table saw working', 825: 'Electric saw stops', 824: 'Welding and sparks', 817: 'Garage pneumatic screwer', 849: 'Mechanical gas release alert', 1458: 'Steam swoosh', 2709: 'Hydraulic bus door', 1333: 'Aggressive fire flame', 1341: 'Intense long fire beam', 1725: 'Rocket ignition flames', 1343: 'Fire explosion', 2599: 'Heavy electric shockwave impact', 2603: 'Electric welding and sparkles', 1455: 'Static electric crackles', 2967: 'Electric fence buzzing', 1562: 'Car explosion debris', 1704: 'Explosion hit', 1701: 'Explosion and glass debris', 941: 'Ice hockey sports buzzer', 1647: 'Basketball buzzer', 999: 'Facility alarm sound', 1001: 'Battleship alarm', 1004: 'Critical alarm', 918: 'Sport start bleeps', 1954: 'Start match countdown', 1953: 'Race countdown', 720: 'Truck horn', 2585: 'On or off light switch tap', 1808: 'Electric switch', 1122: 'Metal click', 2646: 'Spinning electric machine', 3178: 'Industrial machine engine hum loop'}


def write(name, x, peak=0.9, loudness=None):
    """One-shots peak-normalised; loops (loudness given) set to that RMS so they sit under the effects."""
    x = np.asarray(x, dtype=float)
    x = norm(x, peak) if loudness is None else np.clip(x / rms(x) * loudness, -0.98, 0.98)
    os.makedirs(OUT, exist_ok=True)
    audio_io.write(os.path.join(OUT, name + ".wav"), x)
    SHEET.append((name, x))


def variants(name, makers):
    """name, name_2, name_3...; removes higher-numbered takes left over from an earlier build."""
    for k, make in enumerate(makers):
        write(name if k == 0 else f"{name}_{k + 1}", make())
    for stale in glob.glob(os.path.join(OUT, f"{name}_*.wav")):
        tag = os.path.basename(stale)[len(name) + 1:-4]
        if tag.isdigit() and int(tag) > len(makers):
            os.remove(stale)
            meta = stale + ".meta"
            if os.path.exists(meta):
                os.remove(meta)


# ---------------------------------------------------------------- the sounds

def impacts():
    debris = mk(396)                     # messy metal objects falling: the clatter after a big hit
    # The two big booms lose their sub-bass: phone speakers cannot play it, and it would only push the metal down
    boom = M.hp(mk(1687), 90)            # dramatic metal impact: weight under the hits
    deep = M.hp(mk(783), 110)            # submarine metal impact: a huge hull being struck
    scrap = px("debris-on-metal")        # debris landing on steel

    # Heavy hits: a real steel strike on top, the boom for weight, debris raining down after
    variants("hit_heavy", [
        lambda: tidy(mix((0, hit(mk(2980), 0, 1.4)), (0, gain(hit(px("impact-on-metal"), 0, 1.4), 0.8)),
                         (0, gain(cut(boom, 0, 1.4), 0.5)), (0.06, gain(cut(scrap, 0, 2.3), 0.4))), hall=0.12),
        lambda: tidy(mix((0, hit(mk(2774), 0, 1.4)), (0, gain(hit(px("hammer-steel-impact"), 0, 0.9), 0.8)),
                         (0, gain(hit(px("iron-smash"), 0, 1.6), 0.6)), (0.08, gain(hit(debris, 1, 1.6, 0.3), 0.35))), hall=0.12),
        lambda: tidy(mix((0, speed(hit(mk(2983), 0, 1.5), 0.92)), (0, gain(hit(px("metal-crash"), 0, 0.9), 0.7)),
                         (0, gain(cut(boom, 0, 1.4), 0.55)), (0.07, gain(hit(debris, 2, 1.6, 0.3), 0.35)))
                     , hall=0.12)])
    variants("hit_light", [
        lambda: tidy(mix((0, hit(mk(833), 0, 0.7)), (0, gain(hit(px("metal-hit"), 0, 0.8), 0.8))), hall=0.1),
        lambda: tidy(mix((0, hit(mk(3139), 0, 0.9)), (0, gain(hit(px("hammer-steel-impact"), 0, 0.8), 0.7))), hall=0.1),
        lambda: tidy(mix((0, speed(hit(mk(3158), 0, 1.0), 0.9)), (0, gain(hit(px("metal-crash"), 0, 0.8), 0.6))), hall=0.1)])
    # Rear hits crush thinner armour: the iron smash and the hull boom
    variants("rear_hit", [
        lambda: tidy(mix((0, hit(px("iron-smash"), 0, 3.0)), (0, gain(hit(mk(2980), 0, 1.4), 0.7)),
                         (0, gain(hit(deep, 0, 2.0), 0.5))), hall=0.12),
        lambda: tidy(mix((0, hit(mk(2774), 0, 1.4)), (0, gain(hit(deep, 1, 2.0), 0.6)),
                         (0.03, gain(cut(scrap, 0, 2.3), 0.6)), (0.02, gain(hit(debris, 3, 1.8, 0.3), 0.4))), hall=0.12)])
    # Shield clang: a thick plate ringing like a bell
    variants("shield_clang", [
        lambda: tidy(mix((0, hit(mk(836), 0, 1.3)), (0, gain(hit(px("knocking-empty-metal-tank"), 0, 1.4), 0.8)),
                         (0, gain(hit(mk(2983), 0, 1.6), 0.4))), hall=0.15),
        lambda: tidy(mix((0, speed(hit(mk(836), 0, 1.3), 0.85)), (0, gain(hit(px("metal-hammer-on-metal"), 2, 1.5), 0.9)),
                         (0, gain(hit(mk(2980), 0, 1.0), 0.35))), hall=0.15)])
    # Shield break: a strike, the plate scraping and tearing free, then clattering away
    write("shield_break", tidy(mix((0, hit(mk(2774), 0, 1.2)), (0.05, gain(cut(px("metal-scrape"), 1.7, 3.6), 0.8)),
                                   (0.05, gain(cut(mk(809), 0, 0.6), 0.6)), (0.3, gain(cut(scrap, 0, 2.3), 0.7)),
                                   (0.5, gain(cut(debris, 0.2, 3.5), 0.6))), hall=0.12))
    # Robot into the arena wall: the hull boom, the frame rattling, the dull thud of the mallet on concrete
    variants("wall_hit", [
        lambda: tidy(mix((0, hit(deep, 0, 2.2)), (0, gain(hit(mk(2983), 0, 1.4), 0.9)),
                         (0, gain(hit(px("mallet-hits-cement"), 0, 1.2), 1.0))), hall=0.1),
        lambda: tidy(mix((0, speed(hit(deep, 1, 2.2), 1.08)), (0, gain(hit(mk(2982), 0, 1.6), 0.9)),
                         (0, gain(hit(px("mallet-hits-cement"), 4, 1.2), 1.0))), hall=0.1)])
    # Finisher: everything at once, the biggest hit of the match
    write("finisher_slam", tidy(mix((0, hit(mk(2980), 0, 1.4)), (0, gain(hit(px("iron-smash"), 0, 3.0), 0.9)),
                                    (0, gain(cut(boom, 0, 2.2), 0.8)), (0, gain(hit(deep, 0, 2.5), 0.6)),
                                    (0.04, gain(cut(mk(1701), 0.1, 3.3), 0.5)), (0.1, gain(cut(scrap, 0, 2.3), 0.6)),
                                    (0.3, gain(cut(debris, 0.2, 3.5), 0.5))), hall=0.15))


def machines():
    # Swing: a pneumatic ram firing (air blast) and the clunk at the end of the stroke; the second a hydraulic arm
    variants("swing", [
        lambda: tidy(mix((0, cut(px("release_air_pffft"), 0.25, 1.7)), (0, gain(cut(px("compressed-air-gun"), 3.0, 3.9), 0.7)),
                         (0.14, gain(hit(mk(833), 0, 0.5), 0.35))), hall=0.08),
        lambda: tidy(mix((0, cut(px("hydraulics-87154"), 5.0, 6.4)), (0, gain(cut(mk(1458), 0.22, 1.25), 0.6)),
                         (0.18, gain(hit(mk(836), 0, 0.5), 0.3))), hall=0.08)])
    # Spikes fire on compressed air and bang home
    write("hazard_spikes", tidy(mix((0, gain(cut(px("compressed-air-gun"), 3.0, 4.2), 0.45)), (0, gain(cut(mk(849), 0.18, 1.2), 0.4)),
                                    (0.08, hit(mk(2980), 0, 1.2)), (0.08, gain(hit(px("impact-on-metal"), 0, 1.2), 0.7))), hall=0.1))
    # Sparks: an angle grinder biting steel and a shower of welding sparks
    write("sparks", tidy(mix((0, cut(px("foley-grinding-metal"), 4.0, 4.7)), (0, gain(cut(mk(824), 0.1, 0.8), 0.7))), low=300))
    # Zap: a high-voltage short crackling over a buzz
    write("zap", tidy(mix((0, cut(px("electric-sparks-6130"), 6.0, 7.1)), (0, gain(cut(mk(1455), 0.0, 1.0), 0.7)),
                          (0, gain(cut(mk(2967), 0, 0.6), 0.5)), (0, gain(cut(mk(2599), 3.62, 4.6), 0.4))), hall=0.06))
    # Boost: drive motors spinning up hard and the tyres screeching on steel
    write("boost", tidy(mix((0, cut(px("tire-screech"), 0, 1.1)), (0, gain(cut(px("remoted-controlled-toy-car"), 10.0, 11.6), 0.7)),
                            (0, gain(cut(mk(2646), 0.1, 1.6), 0.5))), hall=0.08))
    # Disabled: a robot dying in a burst of smoke, fire and debris
    write("explosion", tidy(mix((0, cut(mk(1562), 0, 4.8)), (0, gain(cut(mk(1704), 0, 3.5), 0.6)),
                                (0.15, gain(cut(mk(396), 0.2, 3.5), 0.8))), hall=0.12, low=90))


def weapons():
    """
    Each weapon's own sounds: what its hit sounds like, what firing it sounds like and, for the saws and blades, the
    grind of the edge on armour. All real recordings, layered so every weapon is told apart by ear:
    the hammer is a slow, deep strike with the floor thudding; the ram a blast of air and a crash; the wedge a scrape
    and a hollow clank as the robot goes over; the lance a sharp bright puncture; the forks a hydraulic heave;
    the claws and the shocker two different electrical shorts.
    """
    boom = M.hp(mk(1687), 90)
    deep = M.hp(mk(783), 110)
    debris = mk(396)
    scrap = px("debris-on-metal")
    air = px("compressed-air-gun")

    variants("hammer_hit", [
        lambda: tidy(mix((0, hit(mk(2980), 0, 1.4)), (0, gain(hit(px("hammer-steel-impact"), 0, 1.0), 0.9)),
                         (0.01, gain(hit(px("mallet-hits-cement"), 0, 1.2), 1.1)), (0, gain(cut(boom, 0, 1.8), 0.7)),
                         (0.08, gain(hit(debris, 1, 1.6, 0.3), 0.35))), hall=0.14),
        lambda: tidy(mix((0, speed(hit(mk(833), 0, 1.0), 0.8)), (0, gain(hit(px("iron-smash"), 0, 1.8), 0.8)),
                         (0.01, gain(hit(px("mallet-hits-cement"), 4, 1.2), 1.1)), (0, gain(hit(deep, 0, 2.0), 0.6)),
                         (0.07, gain(cut(scrap, 0, 2.0), 0.3))), hall=0.14)])
    variants("ram_hit", [
        lambda: tidy(mix((0, gain(hit(air, 0, 0.7, 0.4), 0.8)), (0.04, hit(px("metal-crash"), 0, 0.9)),
                         (0.04, gain(hit(mk(2774), 0, 1.3), 0.8)), (0.04, gain(cut(boom, 0, 1.4), 0.5)),
                         (0.12, gain(cut(px("release_air"), 0.25, 1.4), 0.4))), hall=0.12),
        lambda: tidy(mix((0, gain(hit(px("pneumatic-71078"), 2, 0.5), 0.8)), (0.03, hit(px("impact-on-metal"), 0, 1.3)),
                         (0.03, gain(hit(deep, 1, 1.8), 0.5)), (0.1, gain(hit(debris, 2, 1.4, 0.3), 0.3))), hall=0.12)])
    variants("wedge_hit", [
        lambda: tidy(mix((0, gain(cut(px("metal-scrape"), 1.7, 2.4), 0.9)), (0.05, hit(px("universfield-metal-hit"), 0, 1.0)),
                         (0.08, gain(hit(px("knocking-empty-metal-tank"), 0, 1.4), 0.9)), (0.02, gain(hit(px("hydraulics-87154"), 1, 0.6), 0.5))), hall=0.12),
        lambda: tidy(mix((0, gain(speed(cut(mk(809), 0, 0.6), 0.85), 0.9)), (0.04, hit(mk(3139), 0, 1.0)),
                         (0.1, gain(speed(hit(px("knocking-empty-metal-tank"), 0, 1.4), 0.9), 0.9)), (0.2, gain(hit(debris, 3, 1.2, 0.3), 0.3))), hall=0.12)])
    variants("lance_hit", [
        lambda: tidy(mix((0, speed(hit(px("universfield-metal-hit"), 0, 0.7), 1.25)), (0, gain(hit(px("spinopel-impact"), 0, 1.2), 0.8)),
                         (0.02, gain(speed(cut(mk(809), 0, 0.4), 1.4), 0.6)), (0.03, gain(hit(mk(3158), 0, 0.8), 0.4))), hall=0.1),
        lambda: tidy(mix((0, speed(hit(px("hammer-steel-impact"), 0, 0.8), 1.3)), (0, gain(hit(px("spinopel-impact"), 0, 1.2), 0.7)),
                         (0.02, gain(cut(px("metal-scrape"), 7.6, 8.0), 0.6))), hall=0.1)])
    variants("forks_hit", [
        lambda: tidy(mix((0, gain(cut(mk(2709), 0, 1.0), 0.7)), (0.05, hit(px("knocking-empty-metal-tank"), 0, 1.3)),
                         (0.05, gain(hit(mk(3139), 0, 0.9), 0.7)), (0, gain(cut(px("hydraulics-87154"), 5.0, 6.0), 0.6))), hall=0.12),
        lambda: tidy(mix((0, gain(hit(px("hydraulics-87154"), 0, 1.0), 0.7)), (0.04, hit(mk(2980), 0, 1.0)),
                         (0.04, gain(hit(px("knocking-empty-metal-tank"), 0, 1.3), 0.7))), hall=0.12)])
    variants("claws_hit", [
        lambda: tidy(mix((0, hit(mk(833), 0, 0.6)), (0, gain(cut(mk(2603), 0.9, 1.9), 0.9)),
                         (0, gain(cut(px("electric-sparks-6130"), 2.0, 2.9), 0.8)), (0, gain(cut(mk(1455), 0.2, 1.1), 0.6))), hall=0.08),
        lambda: tidy(mix((0, hit(mk(3139), 0, 0.7)), (0, gain(cut(mk(2603), 4.2, 5.2), 0.9)),
                         (0, gain(cut(px("electricity-sparks-long"), 18.0, 18.9), 0.8))), hall=0.08)])
    variants("shocker_hit", [
        lambda: tidy(mix((0, gain(cut(mk(2599), 3.62, 4.9), 1.0)), (0, gain(cut(px("electricity-sparks-long"), 35.0, 36.2), 0.8)),
                         (0, gain(cut(mk(1455), 0, 1.0), 0.6)), (0, gain(cut(mk(2967), 0, 0.7), 0.6))), hall=0.08),
        lambda: tidy(mix((0, gain(speed(cut(mk(2599), 3.62, 4.9), 0.85), 1.0)), (0, gain(cut(px("electric-sparks-6130"), 6.0, 7.2), 0.9)),
                         (0.05, gain(cut(mk(1455), 0.5, 1.5), 0.6))), hall=0.08)])
    # Flames catching on armour: the burst of a flamethrower and a fire whooshing up
    write("flame_hit", tidy(mix((0, cut(px("blast-flamethrower-cooldown"), 0, 1.8)), (0, gain(cut(mk(1343), 0.1, 2.0), 0.6))), hall=0.08))

    # Edges on armour, played every few hundredths while a continuous weapon cuts
    write("grind_chain", tidy(mix((0, cut(px("chainsaw-cutting-long"), 44.0, 44.6)), (0, gain(cut(mk(809), 0, 0.5), 0.5)),
                                  (0, gain(cut(px("foley-grinding-metal"), 29.0, 29.6), 0.5))), low=150))
    write("grind_blade", tidy(mix((0, cut(px("angle-grinder-on-metal"), 13.0, 13.6)), (0, gain(cut(mk(824), 0.1, 0.7), 0.6)),
                                  (0, gain(hit(mk(3158), 0, 0.4), 0.3))), low=250))

    # Firing: each mechanism's own action
    write("swing_hammer", tidy(mix((0, speed(cut(px("hydraulics-87154"), 5.0, 6.4), 0.8)), (0, gain(speed(cut(mk(1458), 0.22, 1.25), 0.7), 0.7))), hall=0.08))
    write("swing_ram", tidy(mix((0, cut(air, 3.0, 3.9)), (0, gain(cut(px("release_air"), 0.25, 1.0), 0.6))), hall=0.08))
    write("swing_lance", tidy(mix((0, speed(cut(air, 3.0, 3.6), 1.2)), (0, gain(cut(px("servo-motor"), 0, 0.5), 0.6))), hall=0.08))
    write("swing_forks", tidy(mix((0, cut(px("hydraulics-87154"), 0.8, 2.0)), (0, gain(cut(px("servo-motor"), 1.3, 2.3), 0.5))), hall=0.08))
    write("swing_wedge", tidy(mix((0, cut(px("servo-motor"), 1.3, 2.2)), (0, gain(cut(px("robotic-arm"), 7.4, 8.3), 0.7))), hall=0.08))
    write("charge_shock", tidy(mix((0, cut(mk(2967), 0, 0.9)), (0, gain(speed(cut(px("electricity-sparks-long"), 10.0, 11.0), 1.2), 0.6))), hall=0.06))

    # The Final Blow: a low drone and a heartbeat under the slow motion, a rising swell into the hit, and the hit
    # itself slowed to half speed so it lands as a huge, deep impact
    hum = loop(mk(3178), 2.0, 2.0)
    rumble = M.lp(loop(px("electricity-sparks-long"), 20.0, 4.0), 400, circular=True)
    drone = speed(np.tile(hum, 2), 0.5)[: len(rumble)]
    write("fb_drone", M.hp(drone + 0.5 * matched(drone, rumble), 45, circular=True), loudness=0.18)
    beat = M.lp(speed(hit(px("mallet-hits-cement"), 0, 0.6), 0.6), 220)
    write("fb_heartbeat", tidy(mix((0, beat), (0.26, gain(beat, 0.7))), hall=0.05, low=30))
    # A struck plate's ring with the hall on it, played backwards: it swells up to the moment of the hit
    rise = speed(M.hall(hit(mk(2983), 0, 2.0), 0.5)[::-1], 0.8)[-int(1.4 * SR):]
    rise = cut(rise, 0, None, fade_in=0.3, fade_out=0.01)
    write("fb_rise", mix((0, rise), (0.2, gain(speed(cut(mk(1458), 0.0, 0.6), 0.5), 0.5))))
    write("fb_impact", tidy(mix((0, speed(hit(mk(2980), 0, 1.4), 0.6)), (0, gain(speed(hit(px("iron-smash"), 0, 3.0), 0.55), 0.9)),
                                (0, gain(speed(cut(boom, 0, 2.2), 0.6), 0.9)), (0.05, gain(speed(cut(mk(1701), 0.1, 3.3), 0.7), 0.5)),
                                (0.2, gain(speed(cut(debris, 0.2, 3.5), 0.7), 0.5))), hall=0.2))


def loops_weapons():
    # Chainsaw: a real chainsaw cutting flat out; spinning blade: an angle grinder's disc at full speed, pitched down
    cs = loop(px("chainsaw-cutting-long"), 10.0, 2.0)
    write("chain_loop", M.hp(cs, 80, circular=True), loudness=0.2)
    g = speed(loop(px("angle-grinder-on-metal"), 15.0, 2.4), 0.8)
    write("blade_loop", M.hp(g, 80, circular=True), loudness=0.18)


def matched(a, b):
    """Scales b to a's loudness, so a recipe's gains mean the same whatever the recordings' levels."""
    return b * rms(a) / rms(b)


def loops():
    # Drive motors: a real electric motor whirring steadily, a machine hum and a little track rattle under it
    whir = loop(px("electric-motor-whir"), 5.0, 2.0)
    eng = whir + 0.5 * matched(whir, M.hp(loop(mk(3178), 2.0, 2.0), 90, circular=True)) \
        + 0.35 * matched(whir, M.hp(loop(px("tank-track-ratteling"), 1.0, 2.0, xfade=0.2), 150, circular=True))
    write("engine_loop", eng, loudness=0.16)
    # Saw: a circular saw running flat out, the bigger power saw under it
    cs = loop(px("circular-saw-1"), 2.2, 2.0)
    write("saw_loop", cs + 0.5 * matched(cs, loop(mk(825), 3.0, 2.0)), loudness=0.2)
    # Flamethrower: a real flamethrower's sustained burst over a fire beam's roar
    ft = loop(px("flamethrower_weapon_long_bursts"), 4.0, 2.0)
    fl = ft + 0.4 * matched(ft, M.hp(loop(mk(1341), 2.5, 2.0), 140, circular=True))
    write("flame_loop", M.hp(fl, 70, circular=True), loudness=0.2)


def arena():
    # Countdown beeps: one bleep of the sport start sequence; a real air horn at FIGHT
    write("countdown", tidy(hit(mk(918), 0, 0.5, 0.3), hall=0.2))
    write("fight_horn", tidy(mix((0, cut(px("air-horn-186076"), 0, 1.9)), (0, gain(cut(mk(720), 0.08, 0.95), 0.4))), hall=0.25))
    write("hazard_warning", tidy(cut(mk(999), 0.0, 2.2), hall=0.15))
    write("final_blow_start", tidy(cut(mk(1004), 0.1, 3.0), hall=0.2))
    # Win: the horn and the crowd erupting; loss: the buzzer and a groan
    write("victory", tidy(mix((0, cut(px("air-horn-186076"), 0, 1.9)), (0.4, gain(cut(mk(462), 0.5, 6.5, fade_out=1.5), 0.9))), hall=0.12))
    write("defeat", tidy(mix((0, cut(mk(1647), 0.0, 1.6)), (0.5, gain(cut(px("crowd-disappointment-reaction"), 0, 3.0), 0.9))), hall=0.1))
    # Crowd: two stadium beds blended into a loop; reactions over it
    a = loop(mk(2097), 8.0, 20.0, xfade=1.5)
    b = loop(px("crowd-noise-375725"), 3.0, 20.0, xfade=1.5)
    write("crowd_loop", M.hp(a + 0.8 * matched(a, b), 80), loudness=0.12)
    variants("crowd_cheer", [lambda: cut(mk(462), 0.4, 6.4, fade_out=1.5),
                             lambda: cut(px("crowd-cheers-314919"), 1.6, 7.6, fade_out=1.5),
                             lambda: cut(px("live-football-match"), 5.0, 11.0, fade_in=0.4, fade_out=1.5)])
    variants("crowd_ooh", [lambda: cut(px("crowd-shocked-reaction"), 0.2, 2.6),
                           lambda: cut(mk(2110), 0.25, 2.6, fade_out=0.8)])


def ui():
    write("ui_click", tidy(hit(mk(2585), 0, 0.12), low=200), peak=0.7)
    write("ui_confirm", tidy(hit(mk(1808), 0, 0.2), low=150), peak=0.8)
    write("ui_back", tidy(hit(mk(1122), 0, 0.15), low=200), peak=0.6)


def music():
    """
    The game's music, edited from licensed tracks (Pixabay Content License: modification and use in games allowed; the
    sources are credited in ArtSource/legal/AudioCredits.md). Three new pieces, in stereo:

      music_battle    Battle A: two 129 BPM tracks (MrClaps "Industrial", AlexGrohl "Motivation") alternating in
                      16-bar sections, beat-matched, every change marked by a real metal hit on the downbeat.
      music_battle_2  Battle B: Alec_Koff "Epic cyber rock" with VasilYatsevich "Icebreaker" dropping in halfway;
                      their tempos differ, so each change punches through a metal impact and an air blast.
      music_menu      ikoliks_aj "Stadium" over a real stadium crowd bed: a big match-day atmosphere.

    Each is levelled to the same quiet loudness, its end crossfaded on the beat into its start so it loops, and
    written as OGG Vorbis (Blender's audio library) to keep the project small. Without the source tracks in
    raw/music, the existing music stays.
    """
    root = os.path.join(RAW, "music")
    if not glob.glob(os.path.join(root, "*.mp3")) and not glob.glob(os.path.join(root, "*.wav")):
        return
    if os.path.isdir(root):
        audio_io.decode_mp3s(root, stereo=True)       # only MP3s that have no WAV yet; decoded WAVs alone are enough

    def track(key):
        hits = [p for p in sorted(glob.glob(os.path.join(root, f"*{key}*.wav"))) if "(1)" not in p]
        if not hits:
            raise FileNotFoundError(key)
        note("music", hits[0])
        x, sr = audio_io.read(hits[0], stereo=True)
        return x - x.mean(axis=0)

    def mono(x):
        return x.mean(axis=1)

    def grid(x):
        """(seconds per beat, time of the first beat) from the rhythm of the track."""
        m = mono(x)
        hop, n = 512, 2048
        frames = np.lib.stride_tricks.sliding_window_view(m[: SR * 90], n)[::hop] * np.hanning(n)
        S = np.log1p(np.abs(np.fft.rfft(frames, axis=1)))
        f = np.maximum(0, np.diff(S, axis=0)).sum(1)
        f = np.maximum(f - np.convolve(f, np.ones(16) / 16, "same"), 0)
        ac = np.correlate(f, f, "full")[len(f) - 1:]
        fps = SR / hop
        lag = np.arange(len(ac))
        ok = (lag > fps * 60 / 190) & (lag < fps * 60 / 70)
        beat = lag[ok][np.argmax(ac[ok])]
        # refine on the 16-beat peak, which pins the tempo ~16x more precisely
        lo, hi = int(beat * 16 - 8), int(beat * 16 + 8)
        k = lo + np.argmax(ac[lo:hi])
        y0, y1, y2 = ac[k - 1], ac[k], ac[k + 1]
        k = k + 0.5 * (y0 - y2) / (y0 - 2 * y1 + y2 or 1)
        period = k / 16 / fps
        steps = np.arange(0, period * fps, 0.25)
        phase = steps[np.argmax([f[np.clip(np.round(np.arange(p, len(f) - 1, period * fps)).astype(int), 0, len(f) - 1)].sum() for p in steps])]
        return period, phase / fps

    def seg(x, a, b):
        return x[int(a * SR):int(b * SR)].copy()

    def onset_env(x):
        m = np.abs(np.diff(mono(x)))
        w = int(0.01 * SR)
        return np.convolve(m, np.ones(w) / w, "same")[::w]

    def align(a_tail, b, b_start, search=0.35):
        """Shifts b_start (s) so b's beats land on a_tail's beats (cross-correlating their onset envelopes)."""
        e1 = onset_env(a_tail)
        best, best_t = -1e18, b_start
        for d in np.arange(-search, search, 0.005):
            t = b_start + d
            if t < 0:
                continue
            e2 = onset_env(seg(b, t, t + len(a_tail) / SR))
            n = min(len(e1), len(e2))
            c = float(np.dot(e1[:n] - e1[:n].mean(), e2[:n] - e2[:n].mean()))
            if c > best:
                best, best_t = c, t
        return best_t

    def join(parts, xfade):
        """Equal-power crossfades between consecutive (signal) parts, each overlapping the next by xfade seconds."""
        k = int(xfade * SR)
        out = parts[0]
        t = np.linspace(0, np.pi / 2, k)[:, None]
        for p in parts[1:]:
            mixd = out[-k:] * np.cos(t) + p[:k] * np.sin(t)
            out = np.concatenate([out[:-k], mixd, p[k:]])
        return out

    def level(x, target=0.11):
        r = float(np.sqrt(np.mean(x ** 2))) or 1
        x = x / r * target
        peak = np.max(np.abs(x))
        return x / peak * 0.97 if peak > 0.97 else x

    def accents(x, times, which, gain_db=-14):
        """Real metal hits (from the effects recordings) on the given downbeats: the arena's signature on the music."""
        g = 10 ** (gain_db / 20)
        for t, k in zip(times, which):
            h = k()
            if h is None:
                continue
            h = norm(h) * g * float(np.max(np.abs(x)))
            a = int(t * SR)
            n = min(len(h), len(x) - a)
            if n > 0:
                x[a:a + n] += h[:n, None]
        return x

    def loop_on_beat(x, period, bars=2):
        """The last `bars` bars crossfade into the first ones, so the piece loops without a seam."""
        k = int(bars * 4 * period * SR)
        t = np.linspace(0, np.pi / 2, k)[:, None]
        head, tail = x[:k], x[-k:]
        body = x[:-k].copy()
        body[:k] = head * np.sin(t) + tail * np.cos(t)
        return body

    # ---- Battle A: two 129 BPM tracks trading 16-bar sections
    ind, mot = track("mrclaps-industrial"), track("motivation-epic-rock")
    p_ind, b_ind = grid(ind)
    p_mot, b_mot = grid(mot)
    beat = (p_ind + p_mot) / 2
    bar = 4 * beat
    # Bring Motivation exactly to Industrial's tempo (a fraction of a percent: inaudible)
    r = p_mot / p_ind
    if abs(r - 1) > 0.002:
        mot = np.stack([np.interp(np.arange(0, len(mot), r), np.arange(len(mot)), mot[:, c]) for c in range(2)], axis=1)
        b_mot /= r
    xf = 2 * bar
    sections = [(ind, b_ind + 0 * bar, 24), (mot, b_mot + 8 * bar, 24), (ind, b_ind + 40 * bar, 16), (mot, b_mot + 40 * bar, 16), (ind, b_ind + 0 * bar, 4)]
    parts, starts = [], []
    prev = None
    for src, start, bars in sections:
        if prev is not None:
            start = align(prev[-int(xf * SR):], src, start)
        p = seg(src, start, start + bars * bar + xf)
        parts.append(p)
        prev = p
    battle_a = join(parts, xf)
    # Section changes, where the accents hit (the end of each crossfade)
    t, changes = 0.0, []
    for _, _, bars in sections[:-1]:
        t += bars * bar
        changes.append(t)
    battle_a = accents(battle_a, changes, [lambda: hit(mk(2980), 0, 1.4), lambda: hit(mk(2774), 0, 1.4),
                                          lambda: hit(px("impact-on-metal"), 0, 1.4), lambda: hit(mk(2983), 0, 1.4)])
    battle_a = loop_on_beat(M_hp_stereo(battle_a), beat, bars=4)

    # ---- Battle B: the industrial metal track with Icebreaker's drop in the middle
    cyber, ice = track("epic-cyber-rock"), track("icebreaker")
    p_c, b_c = grid(cyber)
    p_i, b_i = grid(ice)
    bar_c, bar_i = 4 * p_c, 4 * p_i
    a1 = seg(cyber, b_c + 4 * bar_c, b_c + 20 * bar_c)              # the riff once it is in full flight
    drop = seg(ice, b_i + 12 * bar_i, b_i + 36 * bar_i)             # Icebreaker's main drop
    a2 = seg(cyber, b_c + 24 * bar_c, b_c + 40 * bar_c)             # back to the metal for the second half
    for p in (a1, drop, a2):
        f = int(0.08 * SR)
        p[:f] *= np.linspace(0, 1, f)[:, None]
        p[-int(0.25 * SR):] *= np.linspace(1, 0, int(0.25 * SR))[:, None]
    gap = np.zeros((int(0.12 * SR), 2))
    battle_b = np.concatenate([a1, gap, drop, gap, a2])
    tb = [len(a1) / SR, (len(a1) + len(gap) + len(drop)) / SR]
    battle_b = accents(battle_b, tb, [lambda: hit(px("iron-smash"), 0, 2.0), lambda: hit(mk(2980), 0, 1.4)], gain_db=-8)
    blast = cut(px("compressed-air-gun"), 3.0, 3.9)
    if blast is not None:
        battle_b = accents(battle_b, [t - 0.05 for t in tb], [lambda: blast, lambda: blast], gain_db=-18)
    battle_b = loop_on_beat(M_hp_stereo(battle_b), p_c, bars=2)

    # ---- Menu: the stadium track over a real stadium crowd
    stad = track("stadium-background")
    bed = loop(mk(2097), 8.0, 20.0, xfade=1.5)                     # the seamless 20 s crowd loop, repeated under the track
    bed = np.tile(bed, len(stad) // len(bed) + 1)[: len(stad)]
    crowd = np.stack([bed, np.roll(bed, SR * 7)], axis=1)          # a different stretch on each side: a wide crowd
    crowd = M_hp_stereo(crowd, 150)
    menu = stad[: len(crowd)] + crowd * (float(np.sqrt(np.mean(stad ** 2))) / float(np.sqrt(np.mean(crowd ** 2)) or 1)) * 0.22
    p_s, b_s = grid(stad)
    menu = loop_on_beat(M_hp_stereo(menu[int(b_s * SR):]), p_s, bars=2)

    for name, x in (("music_battle", battle_a), ("music_battle_2", battle_b), ("music_menu", menu)):
        write_music(name, level(x))
    for stale in glob.glob(os.path.join(OUT, "music_battle_[3-9]*")):
        os.remove(stale)


def M_hp_stereo(x, fc=35):
    return np.stack([M.hp(x[:, c], fc) for c in range(x.shape[1])], axis=1)


ENCODE = r'''
import aud, sys
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
aud.Sound(src).write(dst, rate=44100, channels=aud.CHANNELS_STEREO, container=aud.CONTAINER_OGG, codec=aud.CODEC_VORBIS, bitrate=160000)
'''


def write_music(name, x):
    """Stereo music as OGG Vorbis (encoded by Blender's audio library); removes any older WAV of the same name."""
    import subprocess
    import tempfile
    os.makedirs(OUT, exist_ok=True)
    tmp = os.path.join(tempfile.gettempdir(), name + ".wav")
    audio_io.write(tmp, x)
    script = os.path.join(HERE, "_encode_ogg.py")
    with open(script, "w", encoding="utf-8") as f:
        f.write(ENCODE)
    dst = os.path.join(OUT, name + ".ogg")
    subprocess.run([r"D:\Blender\blender.exe", "-b", "--factory-startup", "-P", script, "--", tmp, dst], check=True, capture_output=True)
    os.remove(script)
    os.remove(tmp)
    for old in (os.path.join(OUT, name + ".wav"), os.path.join(OUT, name + ".wav.meta")):
        if os.path.exists(old):
            os.remove(old)
    SHEET.append((name, x.mean(axis=1)))


def credits():
    path = os.path.join(HERE, "..", "legal", "AudioCredits.md")
    lines = ["# Audio credits", "",
             "Every sound effect in the game is mixed by `ArtSource/audio/build_audio.py` (the robot horns by `make_horns.py`) from these recordings. None is",
             "shipped as downloaded. The three music pieces are new edits of the Pixabay tracks marked \"music\" below (the",
             "Pixabay Content License allows modifying them and using them in a game; it forbids selling them on their own).", "",
             "- **Mixkit**: Mixkit Sound Effects Free License (https://mixkit.co/license/#sfxFree). Commercial use including",
             "  video games, no attribution required. The items may not be redistributed on their own.",
             "- **Pixabay**: Pixabay Content License (https://pixabay.com/service/license-summary/). Commercial use, no",
             "  attribution required. Credited by author anyway. \"freesound_community\" uploads are Freesound recordings.", "",
             "| Recording | Source page | Used in |", "| --- | --- | --- |"]
    import make_horns  # the robot horns are mixed there (plain Python); credit what they use too
    for src in make_horns.SOURCES:
        USED.setdefault(os.path.normpath(os.path.join(RAW, src)), set()).add("horns")
    for p in sorted(USED):
        name = os.path.basename(p)[:-4]
        if name.startswith("mixkit-"):
            src = f"Mixkit #{name[7:]} \"{MIXKIT_TITLES.get(int(name[7:]), '?')}\""
        else:
            slug = name.split("-", 1)[1] if "-" in name else name
            src = f"Pixabay, author {name.split('-', 1)[0]}, {slug}"
        lines.append(f"| {name} | {src} | {', '.join(sorted(USED[p]))} |")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    import argparse
    argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter).parse_args()
    pix = os.path.join(RAW, "pixabay")
    if os.path.isdir(pix) and glob.glob(os.path.join(pix, "*.mp3")):
        audio_io.decode_mp3s(pix)
    for section in (impacts, machines, weapons, loops, loops_weapons, arena, ui, music):
        SECTION[0] = section.__name__.replace("loops_weapons", "loops")
        section()
    credits()
    print(f"wrote {len(SHEET)} sounds from {len(USED)} recordings; not downloaded yet: {sorted(MISSING) or 'none'}")
