"""Procedural bullet fly-bys: supersonic snap + doppler-falling hiss and whine. Original work, no samples."""
import os
import sys
import wave

import numpy as np

SR = 44100
OUT = sys.argv[1]


def norm(x):
    return x / np.max(np.abs(x))


def resonant_sweep(noise, freq, q):
    """State-variable band-pass whose centre follows freq per sample."""
    low = mid = 0.0
    out = np.empty_like(noise)
    for i, (x, f) in enumerate(zip(noise, freq)):
        k = 2 * np.sin(np.pi * f / SR)
        low += k * mid
        high = x - low - mid / q
        mid += k * high
        out[i] = mid
    return out


def whizz(seed, f_in, f_out, pass_at, width, snap, whine):
    rng = np.random.default_rng(seed)
    n = int(SR * (pass_at + 0.035))
    t = np.arange(n) / SR
    rel = t - pass_at

    # pitch drops as the round passes
    freq = f_out + (f_in - f_out) * 0.5 * (1 - np.tanh(rel / (width * 0.6)))
    # loudness: swell in, then cut off almost at once (matches the previous clips)
    env = np.where(rel < 0, np.exp(rel / (width * 0.7)), np.exp(-rel / 0.006))

    hiss = norm(resonant_sweep(rng.standard_normal(n), freq, 4.0) * env)
    wobble = 1 + 0.02 * np.sin(2 * np.pi * rng.uniform(25, 45) * t)
    tone = np.sin(2 * np.pi * np.cumsum(freq * 0.5 * wobble) / SR) * env
    out = hiss + whine * tone

    # supersonic N-wave: very short bright burst just as it arrives
    start = int((pass_at - 0.002) * SR)
    length = int(0.006 * SR)
    burst = np.diff(rng.standard_normal(length + 1)) * np.exp(-np.arange(length) / SR / 0.0012)
    out[start:start + length] += snap * norm(burst)

    out = np.tanh(1.5 * norm(out))
    fade = int(SR * 0.008)
    out[:fade] *= np.linspace(0, 1, fade)
    out[-fade:] *= np.linspace(1, 0, fade)
    return 0.89 * norm(out)


def save(name, x):
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


VARIANTS = [
    dict(f_in=5200, f_out=1500, pass_at=0.135, width=0.045, snap=1.6, whine=0.15),
    dict(f_in=4200, f_out=1100, pass_at=0.155, width=0.060, snap=1.2, whine=0.25),
    dict(f_in=6500, f_out=2200, pass_at=0.130, width=0.038, snap=2.0, whine=0.08),
    dict(f_in=3600, f_out=1000, pass_at=0.145, width=0.050, snap=0.9, whine=0.25),
]

os.makedirs(OUT, exist_ok=True)
gap = np.zeros(int(SR * 0.5))
preview = []
for i, v in enumerate(VARIANTS, 1):
    x = whizz(500 + i, **v)
    assert np.isfinite(x).all() and np.max(np.abs(x)) <= 0.9
    save(f"Whizz_{i}.wav", x)
    preview += [x, gap]
save("preview_whizzes.wav", np.concatenate(preview))
print(sorted(os.listdir(OUT)))
