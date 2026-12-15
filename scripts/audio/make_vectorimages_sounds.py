"""Synthesizes the vector reef skin's sounds (sounds/vectorimages/): under the ocean.

Everything is generated from oscillators and noise; no recorded or third-party audio is used.

    ocean.wav        background loop: deep underwater ocean, a surging roar, distant surf, rising bubble
                     plumes and a far-off whale; loops seamlessly
    bubbleblip.wav   next/previous game: a bubble's rising "bloop" and a smaller one after it

Bubbles follow the usual physical model of a bubble's sound (a damped sine whose pitch rises as it decays),
with the rise exaggerated a little so they read clearly as bubbles.

Usage: python scripts/audio/make_vectorimages_sounds.py [output folder]
"""

import os
import sys
import wave

import numpy as np
from scipy import signal

RATE = 44100
RNG = np.random.default_rng(2084)
LOOP_SECONDS = 48.0


def seconds(duration):
    return np.arange(int(duration * RATE)) / RATE


def bandpass(samples, low, high, order=2):
    sos = signal.butter(order, [low, high], btype="bandpass", fs=RATE, output="sos")
    return signal.sosfilt(sos, samples)


def lowpass(samples, cutoff, order=2):
    sos = signal.butter(order, cutoff, btype="lowpass", fs=RATE, output="sos")
    return signal.sosfilt(sos, samples)


def write_wave(path, samples):
    pcm = np.clip(samples * 32767.0, -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())
    rms = np.sqrt(np.mean(samples ** 2))
    print(f"{path}: {len(samples) / RATE:.2f} s, peak {np.max(np.abs(samples)):.2f}, RMS {rms:.3f}")


def bubble(radius_frequency, rise=0.6, length=0.12):
    """One bubble: a damped sine that rises in pitch as it dies away.

    Damping follows the usual approximation for an air bubble in water, d = 0.13 f + 0.0072 f^1.5.
    """
    t = seconds(length)
    damping = (0.13 * radius_frequency) + (0.0072 * radius_frequency ** 1.5)
    frequency = radius_frequency * (1.0 + (rise * damping * t))
    phase = 2 * np.pi * np.cumsum(frequency) / RATE
    attack = 1.0 - np.exp(-t / 0.0006)
    return np.sin(phase) * np.exp(-damping * t) * attack


def mix_circular(target, sound, start_sample, gain=1.0):
    """Mixes a sound into a loop, wrapping past the end back to the start."""
    indices = (start_sample + np.arange(len(sound))) % len(target)
    np.add.at(target, indices, gain * sound)


def seamless_noise(length):
    """Noise whose end crossfades into its start, so a filtered version loops without a seam."""
    overlap = int(1.0 * RATE)
    noise = RNG.standard_normal(length + overlap)
    fade = np.linspace(0.0, 1.0, overlap)
    noise[:overlap] = (noise[:overlap] * fade) + (noise[length:] * (1.0 - fade))
    return noise[:length]


def circular_filter(samples, apply):
    """Filters a loop as if it repeated forever: filter three copies and keep the middle one."""
    tripled = apply(np.concatenate([samples, samples, samples]))
    return tripled[len(samples):2 * len(samples)]


def circular_convolve(samples, impulse):
    """Convolves a loop with an impulse response as if it repeated forever, so echoes wrap round the seam."""
    size = len(samples)
    padded = np.zeros(size)
    padded[: min(size, len(impulse))] = impulse[:size]
    return np.real(np.fft.ifft(np.fft.fft(samples) * np.fft.fft(padded)))


def underwater_echo():
    """A long, dark, diffuse tail: sound carrying a long way through water."""
    t = seconds(2.6)
    tail = lowpass(RNG.standard_normal(len(t)), 1800) * np.exp(-t / 0.7)
    tail[0] = 0.0
    return tail / np.sqrt(np.sum(tail ** 2))


def periodic(t, cycles, phase=0.0):
    """A sine completing a whole number of cycles over the loop, so it joins cleanly."""
    return np.sin(2 * np.pi * (cycles / LOOP_SECONDS) * t + phase)


def whale_call(length):
    """A distant whale: a slow, low moan that rises and falls, with a little vibrato."""
    t = seconds(length)
    shape = np.sin(np.pi * np.clip(t / length, 0.0, 1.0))
    pitch = 150.0 + (130.0 * np.sin(np.pi * np.clip(t / length, 0.0, 1.0)) ** 1.5) - (40.0 * t / length)
    pitch *= 1.0 + (0.012 * np.sin(2 * np.pi * 4.5 * t))
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    voice = np.sin(phase) + (0.35 * np.sin(2 * phase)) + (0.12 * np.sin(3 * phase))
    return lowpass(voice * shape ** 1.6, 900)


def ocean():
    """Underwater in open ocean: a deep, surging roar, distant surf, rising bubble plumes and a far-off whale."""
    length = int(LOOP_SECONDS * RATE)
    t = np.arange(length) / RATE
    mix = np.zeros(length)

    # The deep bed: dark, rumbling water noise, swelling and easing as the swells pass overhead.
    # Brown noise, with its drift taken out so its end meets its start (otherwise the seam clicks).
    brown = np.cumsum(seamless_noise(length))
    brown -= np.linspace(0.0, brown[-1] - brown[0], length)
    rumble = circular_filter(brown, lambda x: bandpass(x, 25, 380))
    rumble /= np.std(rumble)
    swell = 0.72 + (0.18 * periodic(t, 6, 0.3)) + (0.1 * periodic(t, 2, 1.7))
    mix += 0.5 * rumble * swell

    # Water rushing past with each swell: a softer, slightly brighter surge that leans into the swell.
    surge = circular_filter(seamless_noise(length), lambda x: bandpass(x, 120, 900))
    surge /= np.std(surge)
    surge_envelope = np.clip(periodic(t, 6, 0.3), 0.0, 1.0) ** 2
    mix += 0.22 * surge * surge_envelope

    # Waves breaking at the surface far above: muffled, irregular rumbles.
    position = RNG.uniform(0.5, 2.0)
    while position < LOOP_SECONDS:
        crash_length = RNG.uniform(2.0, 3.5)
        ct = seconds(crash_length)
        crash_envelope = (1.0 - np.exp(-ct / 0.25)) * np.exp(-ct / (crash_length * 0.35))
        crash = lowpass(RNG.standard_normal(len(ct)), 650) * crash_envelope
        mix_circular(mix, crash / np.max(np.abs(crash)), int(position * RATE), RNG.uniform(0.18, 0.3))
        position += RNG.uniform(5.0, 9.0)

    # Plumes of bubbles drifting up from somewhere below: a few at a time, soft and distant.
    for plume_start in (4.0, 17.5, 29.0):
        position = plume_start + RNG.uniform(-1.0, 1.0)
        plume_end = position + RNG.uniform(1.2, 2.2)
        while position < plume_end:
            frequency = RNG.uniform(260.0, 1100.0)
            pop = lowpass(bubble(frequency, rise=0.7, length=0.14), 2200)
            mix_circular(mix, pop, int(position * RATE), RNG.uniform(0.05, 0.12))
            position += RNG.exponential(0.09)

    # A whale, very far off, calling once and answering itself a little later.
    mix_circular(mix, whale_call(3.4), int(11.0 * RATE), 0.07)
    mix_circular(mix, 0.8 * whale_call(2.6), int(15.2 * RATE), 0.05)

    # Everything carries through the water with a long, dark echo.
    wet = circular_convolve(mix, underwater_echo())
    mix = (0.65 * mix) + (0.55 * wet / np.std(wet) * np.std(mix))
    mix = circular_filter(mix, lambda x: lowpass(x, 3500))
    mix -= np.mean(mix)
    # Background level: a quiet bed under the event sounds.
    return mix * (0.32 / np.max(np.abs(mix)))


def bubble_blip():
    """A bubble's "bloop" rising from about C5, then a smaller bubble just after it."""
    sound = np.zeros(int(0.22 * RATE))
    t = seconds(0.14)
    frequency = 520.0 * (1.0 + (1.4 * np.clip(t / 0.07, 0.0, 1.0)))
    phase = 2 * np.pi * np.cumsum(frequency) / RATE
    envelope = (1.0 - np.exp(-t / 0.002)) * np.exp(-t / 0.04)
    main = np.sin(phase) * envelope
    sound[: len(main)] += main
    small = bubble(1350.0, rise=0.9, length=0.08)
    start = int(0.055 * RATE)
    sound[start:start + len(small)] += 0.45 * small
    fade = int(0.01 * RATE)
    sound[-fade:] *= np.linspace(1.0, 0.0, fade)
    return sound * (0.75 / np.max(np.abs(sound)))


def main():
    output = sys.argv[1] if len(sys.argv) > 1 else os.path.join("sounds", "vectorimages")
    os.makedirs(output, exist_ok=True)
    write_wave(os.path.join(output, "ocean.wav"), ocean())
    write_wave(os.path.join(output, "bubbleblip.wav"), bubble_blip())


if __name__ == "__main__":
    main()
