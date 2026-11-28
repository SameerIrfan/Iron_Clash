"""
Reading and writing audio for the sound builder (build_audio.py), with numpy only.

read(path) returns (mono float array, sample rate) for WAV files in 16/24/32-bit PCM or 32/64-bit float, including the
WAVE_FORMAT_EXTENSIBLE header many recorders write. MP3s are decoded once to WAV by Blender's audio library
(decode_mp3s), so the builder itself never needs a codec.
"""
import os
import struct
import subprocess

import numpy as np


def read(path, stereo=False):
    """(signal, rate): mono by default; stereo=True gives an (n, 2) array (mono files are doubled)."""
    with open(path, "rb") as f:
        data = f.read()
    if data[:4] != b"RIFF" or data[8:12] != b"WAVE":
        raise ValueError(f"{path}: not a WAV file")
    pos, fmt, pcm = 12, None, None
    while pos + 8 <= len(data):
        cid, size = data[pos:pos + 4], struct.unpack("<I", data[pos + 4:pos + 8])[0]
        body = data[pos + 8:pos + 8 + size]
        if cid == b"fmt ":
            tag, ch, sr, _, _, bits = struct.unpack("<HHIIHH", body[:16])
            if tag == 0xFFFE and len(body) >= 26:   # extensible: the real format is in the sub-format GUID
                tag = struct.unpack("<H", body[24:26])[0]
            fmt = (tag, ch, sr, bits)
        elif cid == b"data":
            pcm = body
        pos += 8 + size + (size & 1)
    if fmt is None or pcm is None:
        raise ValueError(f"{path}: missing fmt or data chunk")
    tag, ch, sr, bits = fmt
    if tag == 3:
        x = np.frombuffer(pcm[: len(pcm) // (bits // 8) * (bits // 8)], np.float32 if bits == 32 else np.float64).astype(float)
    elif bits == 16:
        x = np.frombuffer(pcm[: len(pcm) // 2 * 2], np.int16) / 32768.0
    elif bits == 24:
        b = np.frombuffer(pcm[: len(pcm) // 3 * 3], np.uint8).reshape(-1, 3).astype(np.int32)
        x = ((b[:, 0] | (b[:, 1] << 8) | (b[:, 2] << 16)) << 8 >> 8) / 8388608.0
    elif bits == 32:
        x = np.frombuffer(pcm[: len(pcm) // 4 * 4], np.int32) / 2147483648.0
    elif bits == 8:
        x = (np.frombuffer(pcm, np.uint8).astype(float) - 128) / 128.0
    else:
        raise ValueError(f"{path}: unsupported {bits}-bit format {tag}")
    x = x[: len(x) // ch * ch].reshape(-1, ch)
    if stereo:
        return (np.repeat(x, 2, axis=1) if ch == 1 else x[:, :2]), sr
    return x.mean(axis=1), sr


def resample(x, sr, to=44100):
    """Linear-interpolation resample (enough for sound effects; everything here is 44.1 or 48 kHz)."""
    if sr == to:
        return x
    n = int(round(len(x) * to / sr))
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)


def write(path, x, sr=44100):
    """16-bit WAV; x is mono (n,) or stereo (n, 2)."""
    x = np.clip(np.asarray(x, dtype=float), -1, 1)
    ch = 1 if x.ndim == 1 else x.shape[1]
    pcm = (x * 32767).astype("<i2").tobytes()
    hdr = b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVE" + b"fmt " + struct.pack("<IHHIIHH", 16, 1, ch, sr, sr * 2 * ch, 2 * ch, 16)
    with open(path, "wb") as f:
        f.write(hdr + b"data" + struct.pack("<I", len(pcm)) + pcm)


DECODE = r'''
import aud, sys
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
ch = aud.CHANNELS_STEREO if "--stereo" in sys.argv else aud.CHANNELS_MONO
aud.Sound(src).resample(44100, True).write(dst, rate=44100, channels=ch, container=aud.CONTAINER_WAV, codec=aud.CODEC_PCM, format=aud.FORMAT_S16)
'''


def decode_mp3s(folder, blender=r"D:\Blender\blender.exe", stereo=False):
    """Writes name.wav next to every name.mp3 in folder that has none yet, using Blender's audio library."""
    script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_decode_mp3.py")
    with open(script, "w", encoding="utf-8") as f:
        f.write(DECODE)
    for name in sorted(os.listdir(folder)):
        if not name.lower().endswith(".mp3"):
            continue
        dst = os.path.join(folder, name[:-4] + ".wav")
        if os.path.exists(dst):
            continue
        subprocess.run([blender, "-b", "--factory-startup", "-P", script, "--", os.path.join(folder, name), dst]
                       + (["--stereo"] if stereo else []), check=True, capture_output=True)
    os.remove(script)
