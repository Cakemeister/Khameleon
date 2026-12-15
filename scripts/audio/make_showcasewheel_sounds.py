"""Synthesizes the showcase wheel skin's event sounds (sounds/showcasewheel/).

Everything is generated from oscillators and noise; no recorded or third-party audio is used.

    showdownbeep.wav next/previous game: the wheel's electronic beep
    wheelclack.wav  one wooden peg striking the wheel's flapper (the building block of the spin)
    wheelspin.wav   page up/down: a quick spin, a ratchet of clacks that slows down
    winnerbell.wav  winner's bell, ding-ding-ding, into studio applause (showcasewheel.smp does not play it)
    applause.wav    select (launching a game): a studio audience's applause with a couple of whistles
    audiencegasp.wav the audience gasping in surprise (showcasewheel.smp does not play it)

Usage: python scripts/audio/make_showcasewheel_sounds.py [output folder]
"""

import os
import sys
import wave

import numpy as np
from scipy import signal

RATE = 44100
RNG = np.random.default_rng(1977)


def seconds(duration):
    return np.arange(int(duration * RATE)) / RATE


def bandpass(samples, low, high, order=2):
    sos = signal.butter(order, [low, high], btype="bandpass", fs=RATE, output="sos")
    return signal.sosfilt(sos, samples)


def lowpass(samples, cutoff, order=2):
    sos = signal.butter(order, cutoff, btype="lowpass", fs=RATE, output="sos")
    return signal.sosfilt(sos, samples)


def mix_into(target, sound, start_seconds, gain=1.0):
    start = int(start_seconds * RATE)
    end = min(len(target), start + len(sound))
    target[start:end] += gain * sound[: end - start]


def write_wave(path, samples, peak=0.89):
    samples = samples - np.mean(samples)
    samples = samples * (peak / max(1e-9, np.max(np.abs(samples))))
    fade = min(len(samples), int(0.004 * RATE))
    samples[-fade:] *= np.linspace(1.0, 0.0, fade)
    pcm = np.clip(samples * 32767.0, -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())
    print(f"{path}: {len(samples) / RATE:.2f} s")


def clack(pitch=1.0, brightness=1.0):
    """A big wheel's peg striking the flapper: a deep wooden thock, a short body ring and a bright plastic snap.

    Shaped after measurements of a real prize wheel (averaged peg hits, analysed but not copied): a strong thump
    near 300 Hz lasting 30-40 ms, a resonance near 900 Hz gone in about 15 ms, and a broadband 3-12 kHz snap
    with a tail of roughly 20 ms.
    """
    t = seconds(0.11)
    # The thock drops slightly in pitch as it rings, which makes it sound like a solid hit rather than a tone.
    thock_frequency = 300.0 * pitch * (1.0 + 0.12 * np.exp(-t / 0.006))
    thock = np.exp(-t / 0.032) * np.sin(2 * np.pi * np.cumsum(thock_frequency) / RATE + RNG.uniform(0, 2 * np.pi))
    body = thock
    for frequency, decay, gain in ((910, 0.009, 0.45), (1620, 0.006, 0.22), (2950, 0.004, 0.12)):
        body = body + gain * np.exp(-t / decay) * np.sin(2 * np.pi * frequency * pitch * t + RNG.uniform(0, 2 * np.pi))
    attack = 1.0 - np.exp(-t / 0.0004)
    snap_envelope = attack * (0.4 * np.exp(-t / 0.0035) + np.exp(-t / 0.03))
    snap = bandpass(RNG.standard_normal(len(t)), 2800, 12500) * snap_envelope * 0.9 * brightness
    # The flapper settles back against its stop a moment later, faint and dull.
    slap = np.zeros_like(t)
    delay = int(0.023 * RATE)
    slap[delay:] = 0.15 * snap[: len(t) - delay]
    sound = body * attack + snap + lowpass(slap, 4000)
    # Fade the last 15 ms so the faint end of the thock doesn't stop with a click.
    fade = int(0.015 * RATE)
    sound[-fade:] *= np.linspace(1.0, 0.0, fade)
    return sound


def showdown_beep():
    """The wheel's electronic beep: a buzzer-like tone built from odd harmonics with a bright 5th.

    Modelled on measurements of a reference recording the user supplied (measured, not copied): a steady
    ~484 Hz tone whose 3rd, 5th, 7th and 9th harmonics sit about 6, 2, 12 and 21 dB below the fundamental,
    with a faint 6th; it rises in ~10 ms, holds to ~170 ms and eases off over the next ~110 ms.
    """
    total = 0.29
    t = seconds(total)
    fundamental = 484.0
    tone = np.zeros_like(t)
    for harmonic, level_db in ((1, 0.0), (3, -6.0), (5, -2.0), (6, -22.0), (7, -12.0), (9, -21.0)):
        tone += 10.0 ** (level_db / 20.0) * np.sin(2 * np.pi * fundamental * harmonic * t)
    attack = np.minimum(1.0, t / 0.01)
    # Holds, then eases off from ~170 ms: about -9 dB by 220 ms and -19 dB by 280 ms.
    release_start = 0.17
    release = np.where(t < release_start, 1.0, np.exp(-(t - release_start) / 0.05))
    flutter = 1.0 + 0.04 * np.sin(2 * np.pi * 9.0 * t)
    envelope = attack * release * flutter
    fade = int(0.01 * RATE)
    envelope[-fade:] *= np.linspace(1.0, 0.0, fade)
    return tone * envelope


def wheel_clack():
    sound = np.zeros(int(0.12 * RATE))
    mix_into(sound, clack(), 0.0)
    return sound


def wheel_spin():
    # Clacks start fast and spread out as the wheel slows, each a little quieter and slightly different.
    total = 0.62
    sound = np.zeros(int(total * RATE))
    time_now = 0.0
    interval = 0.026
    level = 1.0
    while time_now < total - 0.1:
        mix_into(sound, clack(pitch=RNG.uniform(0.96, 1.04), brightness=RNG.uniform(0.8, 1.1)), time_now, level)
        time_now += interval
        interval *= 1.13
        level *= 0.93
    return sound


def bell_strike(base):
    """A bright desk/winner's bell: inharmonic partials with long, staggered decays."""
    t = seconds(1.6)
    tone = np.zeros_like(t)
    for ratio, decay, gain in ((1.0, 0.9, 1.0), (2.0, 0.55, 0.45), (2.76, 0.38, 0.55), (5.40, 0.18, 0.3), (8.93, 0.09, 0.18)):
        tone += gain * np.exp(-t / decay) * np.sin(2 * np.pi * base * ratio * t)
    strike = bandpass(RNG.standard_normal(len(t)), 3000, 9000) * np.exp(-t / 0.002) * 0.6
    return tone + strike


def applause(duration, swell=0.35, release=0.9, clappers=26):
    """Many people clapping: each clap a short band-passed noise burst, each person at their own tempo."""
    length = int(duration * RATE)
    crowd = np.zeros(length)
    clap_t = seconds(0.05)
    for _ in range(clappers):
        low = RNG.uniform(700, 1300)
        high = low * RNG.uniform(2.2, 3.4)
        shape = np.exp(-clap_t / RNG.uniform(0.006, 0.012)) * (1.0 - np.exp(-clap_t / 0.0007))
        clap_sound = bandpass(RNG.standard_normal(len(clap_t)), low, high) * shape
        time_now = RNG.uniform(0.0, 0.18)
        rate = RNG.uniform(5.0, 7.5)
        while time_now < duration:
            mix_into(crowd, clap_sound, time_now, RNG.uniform(0.5, 1.0))
            time_now += (1.0 / rate) * RNG.uniform(0.85, 1.15)
    # A soft wash of distant hands and room underneath the individual claps.
    wash = bandpass(RNG.standard_normal(length), 600, 5000) * 0.05
    t = np.arange(length) / RATE
    envelope = np.minimum(1.0, t / swell) * np.clip((duration - t) / release, 0.0, 1.0)
    return (crowd + wash) * envelope


def room(sound, length_seconds=0.7, decay=0.16, mix=0.22):
    """A studio's reverb: the sound convolved with a short, darkening burst of decaying noise."""
    t = seconds(length_seconds)
    impulse = lowpass(RNG.standard_normal(len(t)), 3800) * np.exp(-t / decay)
    impulse /= np.sqrt(np.sum(impulse ** 2))
    wet = signal.fftconvolve(sound, impulse)[: len(sound)]
    return sound + mix * wet


def whistle(duration):
    """A fan's two-finger whistle: a breathy 2-3 kHz tone that swoops up and falls away."""
    t = seconds(duration)
    start = RNG.uniform(1900, 2400)
    peak = start * RNG.uniform(1.18, 1.32)
    # Up quickly, hold, then drop at the end, like a "wheee-oo".
    contour = start + (peak - start) * np.minimum(1.0, t / 0.12)
    contour -= (peak - start) * 1.4 * np.clip((t - 0.7 * duration) / (0.3 * duration), 0.0, 1.0) ** 2
    vibrato = 1.0 + 0.006 * np.sin(2 * np.pi * 6.0 * t)
    tone = np.sin(2 * np.pi * np.cumsum(contour * vibrato) / RATE)
    breath = bandpass(RNG.standard_normal(len(t)), 1800, 4200) * 0.25
    envelope = np.minimum(1.0, t / 0.04) * np.clip((duration - t) / 0.08, 0.0, 1.0)
    return (tone + breath) * envelope


def studio_applause():
    """A studio audience applauding a contestant: a full crowd that breaks in, peaks and dies away, with whistles.

    Each clapper has their own hand shape (cupped hands are lower and duller, flat hands brighter and sharper),
    their own tempo, and claps a little slower and softer as the applause dies down.
    """
    duration = 3.2
    length = int(duration * RATE)
    crowd = np.zeros(length)
    clap_t = seconds(0.06)
    for _ in range(64):
        cupped = RNG.uniform(0.0, 1.0)
        low = 450 + 900 * (1.0 - cupped) * RNG.uniform(0.7, 1.3)
        high = low * RNG.uniform(2.4, 4.0)
        decay = RNG.uniform(0.005, 0.009) + 0.006 * cupped
        shape = np.exp(-clap_t / decay) * (1.0 - np.exp(-clap_t / 0.0006))
        clap_sound = bandpass(RNG.standard_normal(len(clap_t)), low, min(high, 9000)) * shape
        time_now = RNG.uniform(0.0, 0.25)
        rate = RNG.uniform(5.5, 8.0)
        stop = duration - RNG.uniform(0.0, 0.9)
        level = RNG.uniform(0.45, 1.0)
        while time_now < stop:
            # Slower and softer as each person winds down over the last part of their applause.
            winding = np.clip((stop - time_now) / 1.2, 0.35, 1.0)
            mix_into(crowd, clap_sound, time_now, level * RNG.uniform(0.6, 1.0) * winding)
            time_now += (1.0 / (rate * (0.8 + 0.2 * winding))) * RNG.uniform(0.85, 1.15)
    # Hands further back blur into a wash under the individual claps.
    wash = bandpass(RNG.standard_normal(length), 500, 6000) * 0.07
    t = np.arange(length) / RATE
    envelope = np.minimum(1.0, t / 0.18) * np.clip((duration - t) / 1.1, 0.0, 1.0) ** 0.8
    sound = (crowd + wash) * envelope
    mix_into(sound, whistle(0.55), 0.35, 0.10)
    mix_into(sound, whistle(0.45), 1.15, 0.07)
    return room(sound)


def formant_noise(length, formants):
    """Breath noise shaped by a vowel's formants: (frequency, bandwidth, gain) resonances summed."""
    source = RNG.standard_normal(length)
    voice = np.zeros(length)
    for frequency, bandwidth, gain in formants:
        voice += gain * bandpass(source, frequency - bandwidth / 2, frequency + bandwidth / 2)
    return voice


def gasper(scale):
    """One person's sharp intake of breath, "hhuh!": aspirated noise through an open vowel whose formants rise
    as the throat tightens, starting fast and stopping almost as quickly."""
    duration = RNG.uniform(0.32, 0.5)
    t = seconds(duration)
    open_vowel = [(f * scale, b * scale, g) for f, b, g in ((780, 260, 1.0), (1250, 320, 0.7), (2600, 500, 0.35))]
    tight_vowel = [(f * scale, b * scale, g) for f, b, g in ((560, 220, 0.8), (1700, 360, 0.8), (2900, 520, 0.4))]
    # The two vowel colours crossfade, which moves the formants upward through the gasp.
    blend = np.clip(t / duration, 0.0, 1.0)
    breath = (1.0 - blend) * formant_noise(len(t), open_vowel) + blend * formant_noise(len(t), tight_vowel)
    hiss = bandpass(RNG.standard_normal(len(t)), 3500, 8000) * 0.12
    attack = RNG.uniform(0.025, 0.05)
    envelope = np.minimum(1.0, t / attack) ** 1.5 * np.exp(-np.maximum(0.0, t - attack) / (0.4 * duration))
    fade = int(0.02 * RATE)
    envelope[-fade:] *= np.linspace(1.0, 0.0, fade)
    return (breath + hiss) * envelope


def surprised_oh(scale):
    """A voiced "oh!" that some of the audience let out after gasping: a glottal buzz through "oh" formants,
    the pitch jumping up and sliding down."""
    duration = RNG.uniform(0.45, 0.7)
    t = seconds(duration)
    base = RNG.uniform(115, 145) * scale ** 2.2
    pitch = base * (1.0 + 0.35 * np.exp(-t / 0.08)) * (1.0 - 0.12 * t / duration)
    phase = np.cumsum(pitch) / RATE
    # A band-limited sawtooth stands in for the vocal folds' buzz.
    buzz = np.zeros_like(t)
    for harmonic in range(1, 30):
        buzz += np.where(harmonic * pitch < 6000, np.sin(2 * np.pi * harmonic * phase) / harmonic, 0.0)
    voice = np.zeros_like(t)
    for frequency, bandwidth, gain in ((470, 120, 1.0), (840, 160, 0.55), (2600, 300, 0.12)):
        voice += gain * bandpass(buzz, (frequency - bandwidth / 2) * scale, (frequency + bandwidth / 2) * scale)
    breath = formant_noise(len(t), [(470 * scale, 200, 0.3), (840 * scale, 240, 0.2)])
    envelope = np.minimum(1.0, t / 0.03) * np.exp(-t / (0.45 * duration))
    fade = int(0.03 * RATE)
    envelope[-fade:] *= np.linspace(1.0, 0.0, fade)
    return (voice + 0.5 * breath) * envelope


def audience_gasp():
    """A studio audience gasping in surprise: a crowd of sharp intakes of breath landing almost together, a few
    voiced "oh!"s on the back of it, and the room ringing out."""
    total = 1.75
    sound = np.zeros(int(total * RATE))
    for _ in range(34):
        # Men's and women's vocal tracts: women's formants sit up to about 20 % higher.
        scale = RNG.uniform(1.0, 1.22)
        start = abs(RNG.normal(0.0, 0.045)) + (RNG.uniform(0.08, 0.16) if RNG.uniform() < 0.15 else 0.0)
        mix_into(sound, gasper(scale), 0.02 + start, RNG.uniform(0.5, 1.0))
    for _ in range(9):
        scale = RNG.uniform(1.0, 1.2)
        mix_into(sound, surprised_oh(scale), 0.24 + RNG.uniform(0.0, 0.14), RNG.uniform(0.25, 0.5))
    return room(sound, length_seconds=0.9, decay=0.2, mix=0.3)


def winner_bell():
    total = 2.05
    sound = np.zeros(int(total * RATE))
    for index, start in enumerate((0.0, 0.14, 0.28)):
        mix_into(sound, bell_strike(1568.0), start, 0.55 if index < 2 else 0.75)
    mix_into(sound, applause(1.75), 0.30, 0.9)
    return sound


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join("sounds", "showcasewheel")
    os.makedirs(folder, exist_ok=True)
    # Each sound gets its own fixed seed, so changing one sound never alters the others.
    reseed(1)
    write_wave(os.path.join(folder, "wheelclack.wav"), wheel_clack())
    reseed(2)
    write_wave(os.path.join(folder, "wheelspin.wav"), wheel_spin())
    reseed(3)
    write_wave(os.path.join(folder, "winnerbell.wav"), winner_bell(), peak=0.75)
    reseed(4)
    write_wave(os.path.join(folder, "showdownbeep.wav"), showdown_beep(), peak=0.35)
    reseed(5)
    write_wave(os.path.join(folder, "applause.wav"), studio_applause(), peak=0.72)
    reseed(6)
    write_wave(os.path.join(folder, "audiencegasp.wav"), audience_gasp(), peak=0.72)


def reseed(seed):
    global RNG
    RNG = np.random.default_rng(seed)


if __name__ == "__main__":
    main()
