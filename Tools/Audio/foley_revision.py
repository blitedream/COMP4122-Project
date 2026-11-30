"""Dry sampled impacts, recorded frying, and a shared soft cartoon landing."""
from pathlib import Path
from functools import lru_cache
import numpy as np
import soundfile as sf

SOURCE = Path(__file__).parent / 'source' / 'foley'


@lru_cache(None)
def recording(name):
    x, sr = sf.read(SOURCE / name, always_2d=True)
    x = x.mean(axis=1)
    if sr != 48000:
        x = np.interp(np.arange(round(len(x)*48000/sr))*sr/48000, np.arange(len(x)), x)
    return x - x.mean()


def segment(g, name, seed, duration, speed=1):
    x = recording(name)
    count = int(duration*48000)
    # Choose a dense recorded gesture, then vary the crop by a few milliseconds.
    width = min(int(count*speed), len(x))
    energy = np.convolve(x*x, np.ones(240)/240, 'same')
    start = max(0, int(np.argmax(energy)) - int(.018*48000) + (seed%3-1)*240)
    start = min(start, max(0,len(x)-width))
    out = np.interp(np.arange(count)*speed, np.arange(width), x[start:start+width], right=0)
    out /= max(np.max(np.abs(out)), 1e-8)
    return g.fade(out, .0015, .025)


def hit(g, kind, seed=1, ratio=1):
    n = int(.24*g.SR)
    wet = segment(g, 'tomato_squish.mp3', seed, .24, {'patty':.72,'cheese':.85,'tomato':1.0,'bun':1.25}[kind])
    cut = segment(g, 'tomato_cut.mp3', seed, .24, 1.05)
    if kind == 'tomato':
        texture=segment(g, 'tomato_texture.mp3', seed, .24, .95)
        mix = g.lowpass(.55*wet + .55*texture + .16*cut, 5400)
    elif kind == 'patty':
        mix = g.lowpass(segment(g, 'meat_cut.mp3', seed, .24, .88), 3300)
        # A small unpitched pressure body adds mass without a hollow synth tone.
        mix += .15*g.lowpass(g.noise(n, seed), 250)*g.env(n,.003,.04)
    elif kind == 'cheese':
        sticky=segment(g,'rubber_squish.mp3',seed,.24,.92)
        dough=segment(g,'dough_squish.mp3',seed,.24,.88)
        mix = g.lowpass(.75*sticky+.35*dough, 3300)
    else:
        mix = g.highpass(segment(g, 'bread_cut.mp3', seed, .24, 1.05), 500, 1)*np.exp(-np.arange(n)/g.SR/.10)
        mix += .08*g.lowpass(g.noise(n,seed),1100)*g.env(n,.003,.035)
    if kind in ("cheese", "tomato"):
        ceiling=max(np.quantile(np.abs(mix),.96),1e-5)
        mix=np.tanh(mix/ceiling)*ceiling
    return g.finish(mix, -22, -5, fout=.025)


def duang(g, variant=0, food=False):
    # Recorded jaw-harp bounce: shorten the ring and soften its metal edge.
    x = segment(g, 'bounce_real.mp3', variant, .48 if not food else .34, 1.10 if food else .92)
    x = g.lowpass(x, 2300 if food else 1800)
    tt = np.arange(len(x))/g.SR
    x *= np.exp(-tt/(.15 if food else .22))
    return g.finish(x, -27 if food else -24, -8, fin=.005, fout=.04)


def oven(g):
    x=recording('oven_fan.mp3')[int(3*g.SR):int(9*g.SR)].copy()
    x=g.lowpass(g.highpass(x,70,1),2600)
    c=int(.3*g.SR)
    body=x[c:].copy()
    u=np.linspace(0,1,c)
    body[-c:]=body[-c:]*(1-u)+x[:c]*u
    ceiling=max(np.quantile(np.abs(body),.98),1e-5)
    body=np.tanh(body/ceiling)*ceiling
    return g.finish(body,-28,-12,loop=True)


def oven_bell(g):
    x=segment(g,'oven_bell.mp3',1,1.25,1.0)
    return g.finish(g.lowpass(g.highpass(x,250,1),6500),-24,-7,fin=.002,fout=.12)


def frying(g):
    x=recording('frying_loop.mp3').copy()
    # Crossfade a steady interior section back to its own head.
    x=x[int(.25*g.SR):int(4.5*g.SR)]
    overlap=int(.25*g.SR)
    body=x[overlap:].copy()
    u=np.linspace(0,1,overlap)
    body[-overlap:]=body[-overlap:]*(1-u)+x[:overlap]*u
    body=g.highpass(body,160,1)
    body=g.lowpass(body,10000)
    ceiling=max(np.quantile(np.abs(body),.94),1e-5)
    body=np.tanh(body/ceiling)*ceiling
    return g.finish(body,-23,-7,loop=True)
