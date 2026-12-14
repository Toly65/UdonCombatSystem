"""Procedural bullet surface impacts: crack + thud + debris grains. Original work, no samples."""
import os
import sys
import wave

import numpy as np

SR = 44100
OUT = sys.argv[1]


def band(x, lo, hi):
    """Soft-edged FFT band-pass."""
    spec = np.fft.rfft(x, 2 * len(x))
    f = np.fft.rfftfreq(2 * len(x), 1 / SR)
    gain = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(spec * gain)[: len(x)]


def norm(x):
    return x / np.max(np.abs(x))


def impact(seed, crack, thud, thud_hz, grit, grit_lo, grit_hi, ring=()):
    rng = np.random.default_rng(seed)
    n = int(SR * 0.45)
    t = np.arange(n) / SR

    # supersonic slap: a few milliseconds of bright noise
    out = crack * norm(band(rng.standard_normal(n) * np.exp(-t / 0.0035), 1200, 11000))

    # body of the hit: falling-pitch sine plus low noise
    freq = thud_hz * (0.55 + 0.45 * np.exp(-t / 0.02))
    body = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t / 0.035)
    body += 0.8 * norm(band(rng.standard_normal(n), 60, 600) * np.exp(-t / 0.028))
    out += thud * norm(body)

    # ejected debris: short grains, dense at first then sparse and quieter
    debris = np.zeros(n)
    for _ in range(110):
        start = int(min(rng.exponential(0.065) + 0.006, 0.38) * SR)
        length = int(rng.uniform(0.0008, 0.005) * SR)
        grain = rng.standard_normal(length) * np.hanning(length)
        debris[start:start + length] += grain * rng.uniform(0.2, 1) * np.exp(-start / SR / 0.11)
    out += grit * norm(band(debris, grit_lo, grit_hi))

    for hz, amp, decay in ring:
        out += amp * np.sin(2 * np.pi * hz * rng.uniform(0.96, 1.04) * t) * np.exp(-t / decay)

    out = np.tanh(2.2 * norm(out))  # saturate for punch
    fade = int(SR * 0.04)
    out[-fade:] *= np.linspace(1, 0, fade)
    return 0.89 * norm(out)


def save(name, x):
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


PRESETS = {
    "Impact_Dirt": dict(crack=0.55, thud=1.0, thud_hz=130, grit=0.55, grit_lo=500, grit_hi=4500),
    "Impact_Concrete": dict(crack=1.0, thud=0.6, thud_hz=210, grit=0.6, grit_lo=1800, grit_hi=9000),
    "Impact_Wood": dict(crack=0.7, thud=0.8, thud_hz=190, grit=0.3, grit_lo=900, grit_hi=6000,
                        ring=((340, 0.35, 0.03), (870, 0.2, 0.018))),
}

os.makedirs(OUT, exist_ok=True)
gap = np.zeros(int(SR * 0.6))
preview = []
for i, (name, preset) in enumerate(PRESETS.items()):
    for v in range(1, 4):
        x = impact(100 * i + v, **preset)
        assert np.isfinite(x).all() and np.max(np.abs(x)) <= 0.9
        save(f"{name}_{v}.wav", x)
        preview += [x, gap]
    preview.append(gap)
save("preview_dirt_concrete_wood.wav", np.concatenate(preview))
print(sorted(os.listdir(OUT)))
