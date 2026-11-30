"""Soft food foley: granular pulp, crumbs and damped mass, without hard kick drums."""
import numpy as np


def material_sound(g, kind, seed=1, ratio=1.0, event="hit"):
    landing = event != "hit"
    dur = .46 if kind == "tomato" else .38
    n = int(dur * g.SR)
    t = np.arange(n) / g.SR
    rng = np.random.default_rng(seed)
    # A broad pressure pulse with a rounded attack, rather than a sharp sine kick.
    weight = {"bun": .20, "patty": .75, "cheese": .26, "tomato": .22}[kind]
    mass = g.lowpass(g.noise(n, seed), 210 if kind == "patty" else 440)
    mass /= max(np.std(mass), 1e-8)
    pressure = g.env(n, .012 if landing else .004, .065 if kind == "patty" else .035)
    mix = mass * pressure * weight
    if kind == "patty":
        # Low, dense flesh compression plus irregular damp fibre movement.
        mix += .22 * g.lowpass(g.noise(n, seed + 1), 1150) * g.env(n, .008, .09)
        for j in range(7):
            at = rng.uniform(.009, .10)
            pulse = g.bandpass_fft(g.noise(n, seed + 20 + j), 220, 1600)
            mix += .16 * pulse * np.exp(-np.maximum(t-at, 0)/.012) * (t >= at)
        cutoff = 1750
    elif kind == "bun":
        # Air squeezed out of soft bread; crust is restrained on a landing.
        mix += .80 * g.lowpass(g.noise(n, seed + 2), 1600) * g.env(n, .009, .055)
        for j in range(9):
            at = rng.uniform(.004, .085)
            crumb = g.bandpass_fft(g.noise(n, seed + 30 + j), 1300, 4300)
            mix += (.08 if landing else .21) * crumb * np.exp(-np.maximum(t-at, 0)/.004) * (t >= at)
        cutoff = 3300
    elif kind == "cheese":
        # Slow sticky compression, with an understated rubbery release.
        mix += .85 * g.lowpass(g.noise(n, seed + 3), 800) * g.env(n, .014, .09)
        phase = g.sweep_phase(260*ratio, 135*ratio, dur)
        mix += .09 * np.sin(phase + 1.5*np.sin(2*np.pi*19*t)) * g.env(n, .018, .075)
        cutoff = 1600
    else:
        # Skin gives way to a wet pulp burst, followed by uneven liquid droplets.
        pulp = g.bandpass_fft(g.noise(n, seed + 4), 350, 2900)
        modulation = .25 + .75 * np.sin(2*np.pi*37*t + .9*np.sin(2*np.pi*11*t))**2
        mix += 1.4 * pulp * modulation * g.env(n, .006, .085)
        for j in range(14):
            at = rng.uniform(.012, .23)
            u = np.maximum(t-at, 0)
            freq = rng.uniform(550, 1550)*ratio
            bubble = np.sin(2*np.pi*freq*(u + .006*(1-np.exp(-u/.012))))
            mix += rng.uniform(.035, .085) * bubble * (u/.004)*np.exp(-u/.006) * (t >= at)
        if not landing:
            mix += .18 * g.bandpass_fft(g.noise(n, seed+5), 1500, 3800) * g.env(n, .003, .009)
        cutoff = 3500
    mix = g.lowpass(mix, cutoff)
    # Softer crest and longer attack for bodies; food pieces are lighter.
    rms = (-26.5 if event == "food" else -25.5) if landing else -22.5
    if kind == "patty" and landing:
        rms += 1.0
    return g.finish(mix, rms, -8.0 if landing else -5.5,
                    fin=.008 if landing else .002, fout=.035)
