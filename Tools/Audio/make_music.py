# -*- coding: utf-8 -*-
"""Prepare the official Kevin MacLeod "Bumbly March" for the lobby.

Source: https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bumbly%20March.mp3
Licence: CC BY 4.0 - attribution is in Assets/Audio/Music/ATTRIBUTION.txt and in game.

The only edits are: decode to PCM, 48 kHz, trim dead air and crossfade the tail
into the head so the lobby loop is seamless.  The music itself is untouched.
"""
import math
import os
import wave

import numpy as np
import soundfile as sf

SR = 48000
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(HERE, "source", "BumblyMarch.mp3")
OUT = os.path.join(ROOT, "Assets", "Audio", "Music", "lobby_bumbly_march.wav")


def resample_fft(x, sr_in, sr_out):
    """Band-limited sample-rate conversion via FFT (stereo aware)."""
    n_in = x.shape[0]
    n_out = int(round(n_in * sr_out / float(sr_in)))
    out = np.zeros((n_out, x.shape[1]))
    for ch in range(x.shape[1]):
        spec = np.fft.rfft(x[:, ch])
        target = np.zeros(n_out // 2 + 1, dtype=complex)
        k = min(len(spec), len(target))
        target[:k] = spec[:k]
        out[:, ch] = np.fft.irfft(target, n_out) * (n_out / float(n_in))
    return out


def crossfade_loop(x, sr, seconds=0.9):
    """Drop the head, morph the tail into the head: loop[-1] -> loop[0] is continuous."""
    c = int(seconds * sr)
    body = x[c:len(x) - c].copy()
    head = x[:c]
    tail = body[-c:]
    u = np.linspace(0.0, 1.0, c)[:, None]
    body[-c:] = tail * np.cos(u * np.pi / 2) + head * np.sin(u * np.pi / 2)
    return body


def lufs_stereo(x, sr):
    # BS.1770 K-weighting, ungated (short programme material)
    b1 = [1.53512485958697, -2.69169618940638, 1.19839281085285]
    a1 = [1.0, -1.69065929318241, 0.73248077421585]
    b2 = [1.0, -2.0, 1.0]
    a2 = [1.0, -1.99004745483398, 0.99007225036621]

    def filt(v, b, a):
        y = np.zeros_like(v)
        x1 = x2 = y1 = y2 = 0.0
        for i in range(len(v)):
            n = b[0] * v[i] + b[1] * x1 + b[2] * x2 - a[1] * y1 - a[2] * y2
            x2, x1, y2, y1 = x1, v[i], y1, n
            y[i] = n
        return y

    ms = 0.0
    for ch in range(x.shape[1]):
        y = filt(filt(x[:, ch], b1, a1), b2, a2)
        ms += float(np.mean(y ** 2))
    return -0.691 + 10 * math.log10(max(ms, 1e-20))


def write_wav24(path, x):
    ints = np.round(np.clip(x, -1.0, 1.0) * 8388607.0).astype("<i4")
    raw = ints.view(np.uint8).reshape(x.shape[0], x.shape[1], 4)[:, :, :3]
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(3)
        w.setframerate(SR)
        w.writeframes(raw.tobytes())


def main():
    assert os.path.isfile(SRC), "missing official source: " + SRC
    data, sr = sf.read(SRC, always_2d=True)
    print("source %.2fs %d Hz, peak %.3f" % (len(data) / sr, sr, np.max(np.abs(data))))
    x = resample_fft(data, sr, SR)
    # trim dead air on both ends (keep a 10 ms pre-roll)
    mono = np.max(np.abs(x), axis=1)
    idx = np.where(mono > 10 ** (-62 / 20.0))[0]
    a = max(0, idx[0] - int(0.01 * SR))
    b = min(len(x), idx[-1] + int(0.02 * SR))
    x = x[a:b]
    print("trimmed %.2fs -> %.2fs" % (len(data) / sr, len(x) / SR))
    loop = crossfade_loop(x, SR, 0.9)
    # gentle loudness match and a safety peak, no dynamics processing
    target_lufs = -18.0
    gain = 10 ** ((target_lufs - lufs_stereo(loop, SR)) / 20.0)
    loop = loop * gain
    peak = float(np.max(np.abs(loop)))
    if peak > 10 ** (-1.0 / 20.0):
        loop *= 10 ** (-1.0 / 20.0) / peak
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    write_wav24(OUT, loop)
    m = loop.mean(axis=1)
    print("wrote %s  %.3fs  peak %.2f dBFS  LUFS %.1f" % (
        OUT, len(loop) / SR, 20 * math.log10(np.max(np.abs(loop))), lufs_stereo(loop, SR)))
    print("seam sample step %.5f, typical max step %.5f" % (
        abs(float(loop[0, 0]) - float(loop[-1, 0])), float(np.max(np.abs(np.diff(m))))))
    print("silent frames: %d" % int(np.sum(np.max(np.abs(loop), axis=1) < 1e-7)))


if __name__ == "__main__":
    main()
