# -*- coding: utf-8 -*-
"""Procedural sound design for Meat Your Maker.

Every effect is synthesised from scratch with numpy (no sampled/canned SFX),
written as 48 kHz / 24-bit mono WAV.  Run:  python Tools/Audio/sfxgen.py
"""
import json
import math
import os
import wave
import sys

import numpy as np

SR = 48000
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SFX = os.path.join(ROOT, "Assets", "Audio", "SFX")
MUSIC = os.path.join(ROOT, "Assets", "Audio", "Music")
PEAK_LIMIT = 10 ** (-1.5 / 20.0)


# ----------------------------------------------------------------------------
# basic helpers
# ----------------------------------------------------------------------------
def t(dur):
    return np.arange(int(round(dur * SR))) / SR


def tailfade(x, ms=8.0):
    x = np.asarray(x, dtype=np.float64)
    k = min(int(ms * SR / 1000.0), len(x))
    if k > 0:
        x[-k:] *= np.linspace(1.0, 0.0, k) ** 2
    return x


def fade(x, fin=0.002, fout=0.012):
    x = np.asarray(x, dtype=np.float64)
    a = min(int(fin * SR), len(x) // 2)
    b = min(int(fout * SR), len(x) // 2)
    if a > 0:
        x[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    if b > 0:
        x[-b:] *= np.sin(np.linspace(np.pi / 2, 0, b)) ** 2
    return x


def lowpass(x, fc, taps=129):
    taps = int(taps) | 1
    fc = min(fc, SR * 0.45)
    k = np.arange(taps) - (taps - 1) / 2.0
    h = np.sinc(2.0 * fc / SR * k) * np.hamming(taps)
    h /= h.sum()
    return np.convolve(x, h, mode="same")


def highpass(x, fc, reps=2):
    for _ in range(reps):
        x = x - lowpass(x, fc)
    return x


def bandpass_fft(x, lo, hi, soft=0.35):
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1.0 / SR)
    up = 1.0 / (1.0 + np.exp(-(f - lo) / max(1e-6, lo * soft)))
    down = 1.0 / (1.0 + np.exp((f - hi) / max(1e-6, hi * soft)))
    return np.fft.irfft(X * up * down, n=len(x))


def svf_band(x, fc, damp=0.7):
    """Time-varying 2-pole band-pass (Chamberlin). fc may be scalar or array."""
    n = len(x)
    fc = np.full(n, float(fc)) if np.isscalar(fc) else np.asarray(fc, dtype=float)
    fc = np.clip(fc, 20.0, SR * 0.43)
    low = band = 0.0
    out = np.zeros(n)
    for i in range(n):
        f = 2.0 * math.sin(math.pi * fc[i] / SR)
        high = x[i] - low - damp * band
        band += f * high
        low += f * band
        out[i] = band
    return out


def sweep_phase(f0, f1, dur, curve=2.2):
    n = int(round(dur * SR))
    u = np.linspace(0.0, 1.0, n)
    shape = (1.0 - np.exp(-curve * u)) / (1.0 - math.exp(-curve))
    freq = f0 + (f1 - f0) * shape
    return 2 * np.pi * np.cumsum(freq) / SR


def noise(n, seed=0):
    return np.random.default_rng(seed).standard_normal(n)


def pad(x, n):
    x = np.asarray(x)
    return x[:n] if len(x) >= n else np.concatenate([x, np.zeros(n - len(x))])


def periodic_texture(n, seed=0, lo=180.0, hi=4200.0, tilt=0.75):
    """Exactly n-sample periodic noise-like texture, built in the frequency domain."""
    rng = np.random.default_rng(seed)
    bins = np.arange(lo, hi, 1.0).astype(int)
    spec = np.zeros(n // 2 + 1, dtype=complex)
    amp = 1.0 / np.maximum(bins, 1.0) ** tilt
    spec[bins] = amp * np.exp(1j * rng.uniform(0, 2 * np.pi, len(bins)))
    x = np.fft.irfft(spec, n)
    x /= max(np.max(np.abs(x)), 1e-9)
    return x


def env(n, attack=0.004, decay=0.2, curve=1.0):
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-5), 0.0, 1.0)
    a = a * a * (3 - 2 * a)
    d = np.exp(-x / max(decay, 1e-5) * curve)
    return a * d


def thud(dur, f0, f1, decay, seed=0):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-tt / max(0.012, decay * 0.35))
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-tt / decay)
    click = bandpass_fft(noise(n, seed), 120, 1400) * np.exp(-tt / 0.012)
    return tailfade(body + 0.22 * click)


def bell(dur, freq, decay=0.35, amp=1.0, bright=1.0, seed=0, attack=0.003):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    parts = [(1.0, 1.0), (2.0, 0.42 * bright), (3.01, 0.22 * bright), (4.2, 0.12 * bright)]
    out = np.zeros(n)
    for ratio, gain in parts:
        out += gain * np.sin(2 * np.pi * freq * ratio * tt + seed * 0.13) * np.exp(-tt / (decay / (ratio ** 0.7)))
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-5), 0, 1)
    out *= a * a * (3 - 2 * a)
    out += 0.05 * amp * bandpass_fft(noise(n, seed + 7), 1800, 9000) * np.exp(-tt / 0.004)
    return tailfade(amp * out)


def rubber(dur, f_start, f_end, wobble=0.35, rate=16.0, decay=0.13, seed=1):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    glide = f_end + (f_start - f_end) * np.exp(-tt / max(0.02, decay * 0.5))
    f = glide * (1.0 + wobble * np.exp(-tt / (decay * 0.8)) * np.sin(2 * np.pi * rate * tt))
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph)
    body += 0.22 * np.sin(2 * ph + 0.4)
    return tailfade(body * np.exp(-tt / decay))


def reverb(x, wet=0.14, decay=0.28, seed=3):
    n = int(decay * SR)
    tt = np.arange(n) / SR
    ir = noise(n, seed) * np.exp(-tt / (decay * 0.35))
    ir[: int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
    ir /= math.sqrt(np.sum(ir ** 2))
    m = len(x) + n - 1
    size = 1 << (m - 1).bit_length()
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)[: len(x)]
    return (1 - wet) * x + wet * y


def soft(x, drive=1.6):
    return np.tanh(x * drive) / np.tanh(drive)


def finish(x, rms_db, peak_db=-1.5, trim_db=-62.0, fin=0.002, fout=0.02, loop=False):
    x = np.asarray(x, dtype=np.float64)
    if not loop:
        x = highpass(x, 28, reps=1)
    # trim leading/trailing digital silence, keeping a tiny natural pre-roll
    if not loop:
        win = max(1, int(0.001 * SR))
        absc = np.abs(x)
        thr = (10 ** (trim_db / 20.0)) * max(absc.max(), 1e-9)
        idx = np.where(absc > thr)[0]
        if len(idx) == 0:
            raise RuntimeError("silent render")
        a = max(0, idx[0] - win)
        b = min(len(x), idx[-1] + win + 1)
        x = x[a:b]
    # remove DC and apply short edge fades so no step reaches the speaker
    x = x - np.mean(x)
    if not loop:
        x = fade(x, fin, fout)
    rms = math.sqrt(float(np.mean(x ** 2)))
    peak = float(np.max(np.abs(x)))
    gain = (10 ** (rms_db / 20.0)) / max(rms, 1e-9)
    gain = min(gain, (10 ** (peak_db / 20.0)) / max(peak, 1e-9))
    x = x * gain
    peak = float(np.max(np.abs(x)))
    if peak > PEAK_LIMIT:
        x *= PEAK_LIMIT / peak
    if float(np.max(np.abs(x))) >= 0.999:
        raise RuntimeError("clipping")
    return x


def write_wav24(path, x, channels=1):
    x = np.asarray(x)
    if channels == 2 and x.ndim == 1:
        x = np.stack([x, x], axis=1)
    frames = x.shape[0]
    ints = np.round(np.clip(x, -1.0, 1.0) * 8388607.0).astype("<i4")
    raw = ints.view(np.uint8).reshape(frames, channels, 4)[:, :, :3]
    with wave.open(path, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(3)
        w.setframerate(SR)
        w.writeframes(raw.tobytes())


def write_wav16(path, x, channels=1):
    x = np.asarray(x)
    if channels == 2 and x.ndim == 1:
        x = np.stack([x, x], axis=1)
    pcm = np.round(np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def stats(x):
    x = np.asarray(x)
    rms = math.sqrt(float(np.mean(x ** 2)))
    peak = float(np.max(np.abs(x)))
    spec = np.abs(np.fft.rfft(x * np.hanning(len(x)), 1 << 16))
    freqs = np.fft.rfftfreq(1 << 16, 1.0 / SR)
    centroid = float(np.sum(freqs[: len(spec)] * spec) / max(1e-9, np.sum(spec[: len(spec)])))
    zc = float(np.mean(np.abs(np.diff(np.signbit(x)))) * SR / 2)
    return {
        "duration": round(len(x) / SR, 4),
        "peak_dbfs": round(20 * math.log10(max(peak, 1e-9)), 2),
        "rms_dbfs": round(20 * math.log10(max(rms, 1e-9)), 2),
        "crest_db": round(20 * math.log10(max(peak, 1e-9) / max(rms, 1e-9)), 2),
        "centroid_hz": round(centroid, 1),
        "zero_cross_rate": round(zc, 1),
        "dc": round(float(np.mean(x)), 8),
    }


# ----------------------------------------------------------------------------
# individual effects
# ----------------------------------------------------------------------------
def knife_hit(seed=1, ratio=1.0, swish=2400.0):
    dur = 0.24
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # short airy slash
    air = noise(n, seed)
    air = svf_band(air, np.linspace(swish, 1150, n), damp=1.5)
    air *= np.exp(-tt / 0.032) * (1 - np.exp(-tt / 0.0015))
    # soft palm slap
    slap = lowpass(noise(n, seed + 2), 900.0)
    slap *= np.exp(-tt / 0.028)
    body = pad(thud(0.16, 210 * ratio, 105 * ratio, 0.05, seed + 3), n)
    tick = bandpass_fft(noise(n, seed + 4), 1400, 4200) * np.exp(-tt / 0.006)
    mix = 0.40 * air + 0.5 * slap + 0.78 * body + 0.06 * tick
    mix = soft(mix, 1.4)
    mix = lowpass(mix, 6800, 65)
    return finish(mix, -22.0, -5.5)


def food_drop(seed=1, ratio=1.0):
    dur = 0.62
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # comedic boing as the ingredient pops off the body
    boing = pad(rubber(0.42, 520 * ratio, 150 * ratio, wobble=0.28, rate=13.0, decay=0.14, seed=seed), n)
    boing *= np.exp(-tt / 0.24)
    pop = bandpass_fft(noise(n, seed + 2), 700, 3200) * np.exp(-tt / 0.018)
    # ejection whoosh
    whoosh = svf_band(noise(n, seed + 3), np.linspace(400, 2200, n), damp=0.9)
    whoosh *= np.exp(-np.maximum(0, tt - 0.03) / 0.07) * (tt > 0.02)
    whoosh *= 0.28
    thump = pad(thud(0.18, 130, 62, 0.07, seed + 4), n)
    mix = 0.85 * boing + 0.5 * pop + 0.5 * whoosh + 0.5 * thump
    mix = soft(mix, 1.5)
    mix = reverb(mix, 0.10, 0.18, seed + 9)
    mix = lowpass(mix, 9000)
    return finish(mix, -19.0, -2.8)


def pickup(seed=1, f_start=520.0, f_end=960.0):
    dur = 0.30
    n = int(dur * SR)
    tt = np.arange(n) / SR
    ph = sweep_phase(f_start, f_end, dur, curve=2.6)
    glide = np.sin(ph) + 0.18 * np.sin(2 * ph)
    glide *= env(n, 0.006, 0.13, 1.4)
    air = svf_band(noise(n, seed), np.linspace(600, 2600, n), 1.1)
    air *= np.exp(-np.maximum(0, tt - 0.01) / 0.09) * 0.18
    # final tiny pop at the top
    pop_t = 0.17
    pop = bandpass_fft(noise(n, seed + 2), 500, 1800)
    pop *= np.where(tt >= pop_t, np.exp(-(tt - pop_t) / 0.012), 0.0)
    mix = 0.75 * glide + 0.4 * pop + air
    mix = soft(mix, 1.2)
    mix = reverb(mix, 0.06, 0.12, seed + 4)
    return finish(mix, -22.5, -6.0)


def throw_whoosh(seed=1, dur=0.24):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    x = noise(n, seed)
    band = svf_band(x, np.linspace(650, 2400, n), damp=1.25)
    band *= np.sin(np.clip(tt / dur, 0, 1) * np.pi) ** 1.2
    low = svf_band(noise(n, seed + 1), np.linspace(180, 420, n), damp=1.4)
    low *= np.sin(np.clip(tt / dur, 0, 1) * np.pi) * 0.5
    mix = 0.7 * band + low
    mix = lowpass(mix, 7000)
    return finish(mix, -25.5, -7.0)


def land(seed=1, ratio=1.0, roll=True):
    dur = 0.42
    n = int(dur * SR)
    tt = np.arange(n) / SR
    soft_drop = pad(thud(0.22, 145 * ratio, 70 * ratio, 0.075, seed), n)
    puff = lowpass(noise(n, seed + 1), 700) * np.exp(-tt / 0.05) * 0.4
    mix = soft_drop + puff
    if roll:
        # tiny second contact and a soft rolling wobble
        bt = 0.095
        bounce = pad(thud(0.16, 120 * ratio, 66 * ratio, 0.05, seed + 2), n)
        bounce *= np.where(tt >= bt, np.exp(-(tt - bt) / 0.07), 0.0)
        mix += 0.35 * bounce
        wob = 1.0 + 0.08 * np.sin(2 * np.pi * 7.0 * tt) * np.exp(-tt / 0.18)
        mix *= wob
    mix = lowpass(mix, 2600, 65)
    mix = soft(mix, 1.25)
    return finish(mix, -21.0, -3.5)


def pan_place(seed=1):
    dur = 0.62
    n = int(dur * SR)
    tt = np.arange(n) / SR
    pat = pad(thud(0.15, 155, 82, 0.05, seed), n) * 0.85
    pat += lowpass(noise(n, seed + 1), 900) * np.exp(-tt / 0.025) * 0.25
    # light metal ring of the pan
    ring = np.zeros(n)
    for f, d in ((780, 0.09), (1160, 0.07), (1710, 0.05)):
        ring += 0.10 * np.sin(2 * np.pi * f * tt) * np.exp(-tt / d)
    ring *= (tt >= 0.012)
    # very short sizzle
    sz = highpass(noise(n, seed + 2), 3200, 2)
    mod = 0.55 + 0.45 * np.sin(2 * np.pi * 17 * tt + 1.1) * np.sin(2 * np.pi * 5 * tt)
    sz *= np.clip((tt - 0.03) / 0.04, 0, 1) * np.exp(-np.maximum(0, tt - 0.05) / 0.16) * mod * 0.22
    mix = pat + ring + sz
    mix = lowpass(mix, 9000)
    return finish(mix, -24.0, -3.5)


def pan_done(seed=1):
    dur = 0.72
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # two-note "ding" of the timer, soft toy bell
    ding = pad(bell(0.5, 1046.5, 0.20, 0.55, 0.9, seed), n)
    ding2 = bell(0.5, 1318.5, 0.22, 0.42, 1.0, seed + 1)
    ding2 = pad(np.concatenate([np.zeros(int(0.09 * SR)), ding2]), n)
    # patty flips out and lands
    boing = rubber(0.28, 330, 190, wobble=0.3, rate=14, decay=0.09, seed=seed + 3)
    boing = pad(np.concatenate([np.zeros(int(0.16 * SR)), boing]), n) * 0.5
    land_t = 0.36
    drop = pad(thud(0.2, 125, 62, 0.06, seed + 4), n)
    drop *= np.where(tt >= land_t, np.exp(-(tt - land_t) / 0.06), 0.0) * 0.7
    mix = 0.55 * ding + 0.5 * ding2 + boing + drop
    mix = reverb(mix, 0.10, 0.2, seed + 8)
    mix = lowpass(mix, 8500)
    return finish(mix, -20.0, -3.0)


def oven_close(seed=1):
    dur = 0.5
    n = int(dur * SR)
    tt = np.arange(n) / SR
    slide = noise(n, seed)
    slide = svf_band(slide, np.linspace(420, 1250, n), damp=1.6)
    slide *= np.clip((tt - 0.01) / 0.3, 0, 1) ** 1.4 * 0.55
    rumble = svf_band(noise(n, seed + 1), 120, damp=1.2) * 0.3 * np.clip(tt / 0.3, 0, 1)
    # light latch click at the end of the upward swing
    click_t = 0.33
    click = bandpass_fft(noise(n, seed + 2), 900, 5200)
    click *= np.where(tt >= click_t, np.exp(-(tt - click_t) / 0.006), 0.0) * 0.5
    for f, d in ((2100, 0.02), (3150, 0.015), (4700, 0.01)):
        click += 0.08 * np.sin(2 * np.pi * f * tt) * np.exp(-np.abs(tt - click_t) / d)
    mix = slide + rumble + click
    mix = lowpass(mix, 9000)
    return finish(mix, -22.0, -3.0)


def oven_open(seed=1):
    dur = 0.62
    n = int(dur * SR)
    tt = np.arange(n) / SR
    slide = noise(n, seed)
    slide = svf_band(slide, np.linspace(1500, 420, n), damp=1.6)
    slide *= np.clip((tt - 0.01) / 0.32, 0, 1) * np.exp(-np.maximum(0, tt - 0.36) / 0.22) * 0.6
    rumble = svf_band(noise(n, seed + 1), 100, damp=1.0) * 0.22 * np.clip(tt / 0.3, 0, 1)
    # soft rubber stop at the bottom
    stop_t = 0.4
    stop = pad(thud(0.18, 115, 58, 0.06, seed + 2), n) * 0.6
    stop *= np.where(tt >= stop_t, np.exp(-(tt - stop_t) / 0.06), 0.0)
    mix = slide + rumble + stop
    mix = lowpass(mix, 5000, 65)
    return finish(mix, -22.5, -3.5)


def bun_pop(seed=1):
    dur = 0.72
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # warm "pu" puff
    puff = lowpass(noise(n, seed), 1400) * np.exp(-tt / 0.05) * 0.5
    pu = np.sin(sweep_phase(250, 155, 0.2, 2.0)) * env(int(0.2 * SR), 0.006, 0.11)
    pu = np.concatenate([pu, np.zeros(n - len(pu))]) * 0.7
    # rounded "bo" as the bun pops out
    bo = rubber(0.34, 340, 190, wobble=0.18, rate=10, decay=0.16, seed=seed + 2)
    bo = pad(np.concatenate([np.zeros(int(0.12 * SR)), bo]), n) * 0.8
    air = svf_band(noise(n, seed + 3), np.linspace(700, 1800, n), 1.2)
    air *= np.exp(-np.maximum(0, tt - 0.1) / 0.13) * 0.16
    mix = puff + pu + bo + air
    mix = lowpass(mix, 4200, 65)
    mix = soft(mix, 1.35)
    mix = reverb(mix, 0.08, 0.14, seed + 7)
    return finish(mix, -19.0, -3.0)


def plate_place(seed=1):
    dur = 0.38
    n = int(dur * SR)
    tt = np.arange(n) / SR
    drop = pad(thud(0.18, 150, 78, 0.06, seed), n) * 0.9
    puff = lowpass(noise(n, seed + 1), 1200) * np.exp(-tt / 0.03) * 0.2
    # plate tink, clearly a dish but gentle
    tink = np.zeros(n)
    for f, gain, d in ((2070, 0.16, 0.12), (3120, 0.10, 0.09), (4680, 0.05, 0.06)):
        tink += gain * np.sin(2 * np.pi * f * tt) * np.exp(-tt / d)
    tink *= np.clip((tt - 0.01) / 0.01, 0, 1)
    mix = drop + puff + tink
    mix = reverb(mix, 0.07, 0.12, seed + 3)
    mix = lowpass(mix, 6000)
    return finish(mix, -23.0, -4.0)


def layer_lit(seed=1):
    dur = 0.5
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # one clear, bright little chime; short so it can sit over the plate sound
    a = bell(0.5, 1318.5, 0.20, 0.5, 1.2, seed)
    b = bell(0.5, 1975.5, 0.16, 0.28, 1.4, seed + 1)
    spark = np.sin(2 * np.pi * 2637.0 * tt) * np.exp(-tt / 0.08) * 0.08
    mix = a + b + spark
    mix = reverb(mix, 0.12, 0.18, seed + 4)
    mix = highpass(mix, 180)
    return finish(mix, -22.5, -5.0)


def dash_charge(seed=1, dur=1.0):
    # Exactly periodic in one second: every partial is an integer number of Hz,
    # so the loop seam is a continuous waveform (no fade, no click).
    n = int(dur * SR)
    tt = np.arange(n) / SR
    drone = (
        0.34 * np.sin(2 * np.pi * 110 * tt)
        + 0.17 * np.sin(2 * np.pi * 165 * tt + 0.4)
        + 0.09 * np.sin(2 * np.pi * 220 * tt + 1.1)
        + 0.05 * np.sin(2 * np.pi * 55 * tt + 2.0)
    )
    trem = 0.74 + 0.26 * np.sin(2 * np.pi * 4.0 * tt)
    # springy creak: periodic noise-like texture gated by a 2 Hz rise
    creak = periodic_texture(n, seed + 1, 500, 3200, 0.6)
    creak *= 0.09 * (0.45 + 0.55 * (0.5 + 0.5 * np.sin(2 * np.pi * 2.0 * tt - 1.2)))
    # ratchet ticks at 8 per second, each a short decaying tone
    ticks = np.zeros(n)
    for k in range(8):
        i = k * int(0.125 * SR)
        ln = min(int(0.03 * SR), n - i)
        tt2 = np.arange(ln) / SR
        ticks[i:i + ln] += 0.14 * np.sin(2 * np.pi * 1250 * tt2) * np.exp(-tt2 / 0.006)
    mix = drone * trem * 0.55 + creak + ticks
    mix = lowpass(mix, 5200)
    return finish(mix, -23.0, -8.0, loop=True)


def dash_launch(seed=1):
    dur = 0.38
    n = int(dur * SR)
    tt = np.arange(n) / SR
    spring = pad(rubber(0.3, 260, 520, wobble=0.22, rate=20, decay=0.09, seed=seed), n)
    spring *= np.exp(-tt / 0.16)
    whoosh = svf_band(noise(n, seed + 1), np.linspace(700, 2800, n), damp=1.1)
    whoosh *= np.clip((tt - 0.005) / 0.06, 0, 1) * np.exp(-np.maximum(0, tt - 0.05) / 0.09)
    pop = bandpass_fft(noise(n, seed + 2), 900, 4200) * np.exp(-tt / 0.01)
    mix = 0.7 * spring + 0.45 * whoosh + 0.3 * pop
    mix = soft(mix, 1.3)
    mix = lowpass(mix, 8000)
    return finish(mix, -20.0, -3.0)


def dash_knock(seed=1):
    dur = 0.48
    n = int(dur * SR)
    tt = np.arange(n) / SR
    # soft padded boom, then the ingredient pops out of the hands
    boom = soft(pad(thud(0.24, 95, 52, 0.13, seed), n), 1.8) * 0.9
    puff = lowpass(noise(n, seed + 1), 600) * np.exp(-tt / 0.05) * 0.35
    boing = rubber(0.3, 430, 220, wobble=0.3, rate=15, decay=0.1, seed=seed + 2)
    boing = pad(np.concatenate([np.zeros(int(0.045 * SR)), boing]), n) * 0.6
    mix = boom + puff + boing
    mix = lowpass(mix, 2200, 65)
    mix = soft(mix, 1.3)
    mix = reverb(mix, 0.08, 0.16, seed + 5)
    return finish(mix, -19.0, -2.8)


def win(seed=1):
    dur = 2.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    out = np.zeros(n)

    def add(sig, at):
        i = int(at * SR)
        m = min(len(sig), n - i)
        out[i:i + m] += sig[:m]

    # playful rising fanfare in A major
    notes = [(0.00, 440.0, 0.5, 0.55), (0.115, 554.37, 0.45, 0.5), (0.23, 659.25, 0.5, 0.5), (0.35, 880.0, 0.3, 0.5)]
    for at, f, amp, dec in notes:
        add(bell(0.9, f, dec * 0.45, amp, 1.1, seed + int(f)), at)
    # body chord under the tail
    for f, amp in ((220.0, 0.20), (277.18, 0.16), (329.63, 0.14), (440.0, 0.16)):
        add(bell(1.0, f, 0.5, amp, 0.7, seed + int(f) + 3), 0.44)
    # goofy kazoo-ish slide up, then a tiny elastic "boing"
    u = np.linspace(0, 1, int(0.26 * SR))
    ph = 2 * np.pi * np.cumsum(440.0 * (1 + 0.5 * u ** 1.5)) / SR
    kaz = np.sin(ph) + 0.3 * np.sin(2 * ph) + 0.15 * np.sin(3 * ph)
    kaz *= np.sin(np.pi * u) ** 0.7
    kaz = lowpass(kaz, 3500)
    add(kaz * 0.18, 1.02)
    add(rubber(0.28, 380, 240, 0.2, 13, 0.09, seed + 9) * 0.25, 1.3)
    # sparkle at the top of the fanfare
    add(bell(0.8, 2637.0, 0.22, 0.10, 1.6, seed + 11), 0.37)
    out = reverb(out, 0.14, 0.3, seed + 20)
    out = lowpass(out, 9000)
    out = out[: int(1.86 * SR)]
    return finish(out, -16.0, -2.2, fout=0.06)


def ui_click(seed=1, f=760.0):
    dur = 0.09
    n = int(dur * SR)
    tt = np.arange(n) / SR
    tone = np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.018)
    tone += 0.25 * np.sin(2 * np.pi * f * 1.98 * tt) * np.exp(-tt / 0.009)
    tick = lowpass(noise(n, seed), 2200) * np.exp(-tt / 0.003) * 0.12
    mix = tone * 0.55 + tick
    return finish(mix, -27.0, -10.0)


def ui_ready(seed=1):
    dur = 0.28
    n = int(dur * SR)
    tt = np.arange(n) / SR
    a = np.sin(sweep_phase(523.25, 523.25, 0.08)) * np.exp(-np.arange(int(0.08 * SR)) / SR / 0.05)
    b = np.sin(sweep_phase(659.25, 783.99, 0.18, 2.0)) * np.exp(-np.arange(int(0.18 * SR)) / SR / 0.09)
    mix = np.zeros(n)
    mix[: len(a)] += a * 0.5
    mix[int(0.075 * SR): int(0.075 * SR) + len(b)] += b * 0.7
    mix = reverb(mix, 0.08, 0.1, seed + 2)
    return finish(mix, -22.0, -5.0)


def event_warning():
    # A tight, rising pair of kitchen-bell strikes, heard as one warning cue.
    first = bell(0.30, 659.25, decay=0.09, bright=0.72, seed=41)
    second = bell(0.48, 932.33, decay=0.14, bright=0.85, seed=42)
    offset = int(0.14 * SR)
    mix = pad(first, offset + len(second))
    mix[offset:] += second
    return finish(mix, -17.0, -3.0)


def ui_start(seed=1):
    dur = 0.55
    n = int(dur * SR)
    mix = np.zeros(n)

    def add(sig, at):
        i = int(at * SR)
        m = min(len(sig), n - i)
        mix[i:i + m] += sig[:m]

    # three snappy notes: ba - da - DUM
    for at, f, amp in ((0.0, 392.0, 0.5), (0.095, 523.25, 0.55), (0.19, 659.25, 0.6)):
        add(bell(0.35, f, 0.14, amp, 1.2, seed + int(f)), at)
    # bright toy snare + sparkle on the last hit
    sn = highpass(noise(n, seed + 3), 1600, 2) * 0.18
    sn *= np.where(np.arange(n) >= int(0.19 * SR), np.exp(-(np.arange(n) / SR - 0.19) / 0.05), 0)
    mix += sn
    add(bell(0.5, 1318.5, 0.18, 0.18, 1.4, seed + 5), 0.2)
    mix = reverb(mix, 0.1, 0.16, seed + 7)
    mix = lowpass(mix, 9000)
    return finish(mix, -18.0, -3.0)


def result_layer(seed, freq, bright=1.0, tail=0.55):
    dur = tail
    n = int(dur * SR)
    tt = np.arange(n) / SR
    mal = bell(dur, freq, tail * 0.55, 0.7, bright, seed, attack=0.002)
    mal += 0.12 * np.sin(2 * np.pi * freq * 2 * tt) * np.exp(-tt / (tail * 0.25))
    # a soft "placed" little thump so each layer reads as a physical placement
    mal += 0.18 * pad(thud(0.12, 120, 70, 0.04, seed + 1), n)
    mal = reverb(mal, 0.1, 0.2, seed + 2)
    mal = lowpass(mal, 8000)
    return finish(mal, -22.0, -5.0)


# ----------------------------------------------------------------------------
# ingredient-specific combat, jump/land and cooking loops
# ----------------------------------------------------------------------------
def ingredient_hit(kind, seed=1, ratio=1.0):
    from foley_revision import hit
    return hit(sys.modules[__name__], kind, seed, ratio)


def jump_sfx(seed=1, style=1):
    dur = 0.20
    n = int(dur * SR)
    tt = np.arange(n) / SR
    if style == 1:
        spring = pad(rubber(0.16, 300, 560, 0.25, 18, 0.06, seed), n) * 0.8
        spring *= np.exp(-tt / 0.12)
        air = bandpass_fft(noise(n, seed + 1), 700, 2600) * np.exp(-tt / 0.045) * 0.18
        mix = spring + air
    elif style == 2:
        body = np.sin(sweep_phase(420, 720, 0.12, 2.2)) * env(int(0.12 * SR), 0.003, 0.055)
        body = pad(body, n) * 0.7
        puff = lowpass(noise(n, seed + 2), 1500) * np.exp(-tt / 0.04) * 0.35
        mix = body + puff
    else:
        air = svf_band(noise(n, seed + 3), np.linspace(600, 2800, n), damp=1.1)
        air *= np.sin(np.clip(tt / dur, 0, 1) * np.pi) ** 1.2 * 0.65
        pop = bandpass_fft(noise(n, seed + 4), 800, 3500) * np.exp(-tt / 0.01) * 0.28
        mix = air + pop
    mix = lowpass(mix, 6500)
    mix = soft(mix, 1.15)
    return finish(mix, -24.5, -7.0)


def player_land(kind, seed=1, ratio=1.0):
    from foley_revision import duang
    return duang(sys.modules[__name__], seed % 2)


def _cook_crackle(mix, at, seed, gain, lo, hi, length=0.045):
    i = int(at * SR)
    ln = min(int(length * SR), len(mix) - i)
    if ln <= 0:
        return
    tt = np.arange(ln) / SR
    burst = bandpass_fft(noise(ln, seed), lo, hi) * np.exp(-tt / (length * 0.18))
    mix[i:i + ln] += burst * gain


def cook_loop(kind, seed=1, dur=2.0):
    if kind == "oven":
        from foley_revision import oven
        return oven(sys.modules[__name__])
    if kind == "pan":
        from foley_revision import frying
        return frying(sys.modules[__name__])
    """Seamless 2 s cooking bed. Every component completes whole cycles in 2 s."""
    n = int(dur * SR)
    tt = np.arange(n) / SR
    if kind == "pan":
        sizzle = periodic_texture(n, seed, 2600, 9000, 0.62)
        mod = 0.62 + 0.20 * np.sin(2 * np.pi * 5.5 * tt) + 0.10 * np.sin(2 * np.pi * 11.0 * tt + 1.2) + 0.08 * np.sin(2 * np.pi * 2.5 * tt)
        low = periodic_texture(n, seed + 1, 350, 1600, 0.8) * 0.05
        mix = sizzle * mod * 0.20 + low
        for k, at in enumerate((0.16, 0.41, 0.67, 0.93, 1.18, 1.47, 1.71, 1.88)):
            _cook_crackle(mix, at, seed + 10 + k, 0.13, 1000, 5200, 0.04)
            _cook_crackle(mix, at, seed + 30 + k, 0.05, 250, 700, 0.035)
        mix = lowpass(mix, 9500)
        return finish(mix, -26.0, -9.0, loop=True)
    # oven: warm airflow, low hum, sparse dry crackles (not frying)
    air = periodic_texture(n, seed + 2, 90, 1500, 0.9)
    mod = 0.55 + 0.20 * np.sin(2 * np.pi * 0.5 * tt) + 0.10 * np.sin(2 * np.pi * 1.5 * tt + 0.7)
    hum = 0.045 * np.sin(2 * np.pi * 55 * tt) + 0.022 * np.sin(2 * np.pi * 82 * tt)
    mix = air * mod * 0.16 + hum
    for k, at in enumerate((0.35, 0.83, 1.28, 1.72)):
        _cook_crackle(mix, at, seed + 50 + k, 0.06, 700, 2600, 0.03)
        _cook_crackle(mix, at, seed + 70 + k, 0.035, 150, 500, 0.025)
    mix = lowpass(mix, 3000)
    return finish(mix, -27.0, -12.0, loop=True)

# ----------------------------------------------------------------------------
# render
# ----------------------------------------------------------------------------
def main():
    os.makedirs(SFX, exist_ok=True)
    os.makedirs(MUSIC, exist_ok=True)
    manifest = {}

    def out(name, x, rms=None, peak=-1.5):
        if rms is not None:
            x = finish(x, rms, peak)
        path = os.path.join(SFX, name + ".wav")
        write_wav24(path, x)
        manifest[name] = stats(x)
        print("  %-22s %.3fs peak %6.2f rms %6.2f centroid %6.0f Hz" % (
            name, len(x) / SR, manifest[name]["peak_dbfs"], manifest[name]["rms_dbfs"], manifest[name]["centroid_hz"]))

    print("knife hits")
    for i in range(3):
        out("knife_hit_%d" % (i + 1), knife_hit(seed=10 + i, ratio=(0.94, 1.0, 1.07)[i], swish=(2200, 2500, 2750)[i]))
    print("ingredient hits")
    ingredient_seeds = {"patty": 300, "bun": 310, "cheese": 320, "tomato": 330}
    for kind in ("patty", "bun", "cheese", "tomato"):
        for i in range(3):
            out("knife_hit_%s_%d" % (kind, i + 1),
                ingredient_hit(kind, seed=ingredient_seeds[kind] + i, ratio=(0.94, 1.0, 1.07)[i]))
    print("jump")
    for i in range(3):
        out("jump_%d" % (i + 1), jump_sfx(seed=350 + i, style=i + 1))
    print("player landing")
    for kind, base in (("bun", 360), ("patty", 370), ("cheese", 380), ("tomato", 390)):
        for i in range(2):
            out("player_land_%s_%d" % (kind, i + 1), player_land(kind, seed=base + i, ratio=(0.95, 1.05)[i]))
    print("cooking loops")
    for name, kind, sd in (("pan_cook_loop", "pan", 420), ("oven_cook_loop", "oven", 430)):
        loop = cook_loop(kind, seed=sd)
        manifest[name] = stats(loop)
        write_wav24(os.path.join(SFX, name + ".wav"), loop)
        print("  %-22s %.3fs peak %6.2f rms %6.2f (loop)" % (name, len(loop) / SR, manifest[name]["peak_dbfs"], manifest[name]["rms_dbfs"]))
    print("food drops")
    for i in range(3):
        out("food_drop_%d" % (i + 1), food_drop(seed=20 + i, ratio=(0.9, 1.0, 1.12)[i]))
    print("pickups")
    for i in range(3):
        out("pickup_%d" % (i + 1), pickup(seed=30 + i, f_start=(470, 520, 565)[i], f_end=(880, 960, 1040)[i]))
    print("throws / landings")
    for i in range(2):
        out("throw_%d" % (i + 1), throw_whoosh(seed=40 + i, dur=(0.22, 0.26)[i]))
    for i in range(3):
        out("land_%d" % (i + 1), land(seed=50 + i, ratio=(0.9, 1.0, 1.1)[i], roll=(True, True, False)[i]))
    from material_sfx import material_sound
    for k, kind in enumerate(("bun", "patty", "cheese", "tomato")):
        for i in range(3):
            out("food_land_%s_%d" % (kind, i + 1), __import__("foley_revision").duang(sys.modules[__name__], i, food=True))
    print("cooking")
    out("pan_place", pan_place(60))
    out("pan_done", pan_done(61))
    out("oven_done", __import__("foley_revision").oven_bell(sys.modules[__name__]))
    out("oven_close", oven_close(62))
    out("oven_open", oven_open(63))
    out("bun_pop", bun_pop(64))
    print("plating")
    out("plate_place", plate_place(70))
    out("layer_lit", layer_lit(71))
    print("dash")
    charge = dash_charge(80)
    manifest["dash_charge"] = stats(charge)
    write_wav24(os.path.join(SFX, "dash_charge.wav"), charge)
    print("  dash_charge            %.3fs peak %6.2f rms %6.2f (loop seam)" % (len(charge) / SR, manifest["dash_charge"]["peak_dbfs"], manifest["dash_charge"]["rms_dbfs"]))
    out("dash_launch", dash_launch(81))
    out("dash_knock", dash_knock(82))
    out("win", win(90))
    print("lobby")
    for i in range(2):
        out("ui_click_%d" % (i + 1), ui_click(100 + i, (720, 820)[i]))
    out("ui_ready", ui_ready(102))
    out("ui_start", ui_start(103))
    out("event_warning", event_warning())
    print("result layers")
    layers = [("result_1_bun", 220.0, 0.75, 0.55), ("result_2_patty", 277.18, 0.85, 0.55),
              ("result_3_cheese", 329.63, 1.0, 0.6), ("result_4_tomato", 440.0, 1.15, 0.75)]
    for i, (name, freq, bright, tail) in enumerate(layers):
        out(name, result_layer(110 + i, freq, bright, tail))

    with open(os.path.join(SFX, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print("wrote", len(manifest), "files to", SFX)


if __name__ == "__main__":
    main()
