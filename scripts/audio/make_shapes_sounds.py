"""Synthesizes the shapes skin's sounds (sounds/shapes/): a juggling act under the big top.

Everything is generated from oscillators and noise; no recorded or third-party audio is used, and the waltz
melody is an original composition (it is not "Entry of the Gladiators" or any other existing circus tune).

    circusloop.wav   background music: a steam-calliope waltz, oom-pah-pah, 32 bars that loop seamlessly
    juggletoss.wav   next/previous game: a slide-whistle toss up and a wooden catch

Usage: python scripts/audio/make_shapes_sounds.py [output folder]
"""

import os
import sys
import wave

import numpy as np
from scipy import signal

RATE = 44100
RNG = np.random.default_rng(1897)

TEMPO_BPM = 168.0
BEAT = 60.0 / TEMPO_BPM
BEATS_PER_BAR = 3

NOTE_OFFSETS = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}


def seconds(duration):
    return np.arange(int(duration * RATE)) / RATE


def midi(name):
    pitch, octave = name[:-1], int(name[-1])
    return 12 * (octave + 1) + NOTE_OFFSETS[pitch]


def frequency(note):
    return 440.0 * 2.0 ** ((note - 69) / 12.0)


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


def write_wave(path, samples):
    pcm = np.clip(samples * 32767.0, -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())
    rms = np.sqrt(np.mean(samples ** 2))
    print(f"{path}: {len(samples) / RATE:.2f} s, peak {np.max(np.abs(samples)):.2f}, RMS {rms:.3f}")


def gate_envelope(t, hold, attack, release):
    """Rises over attack, holds until hold, then dies away over release."""
    rise = np.clip(t / attack, 0.0, 1.0)
    fall = np.clip(1.0 - (t - hold) / release, 0.0, 1.0)
    return rise * fall


# --- Instruments -------------------------------------------------------------------------------------------

def calliope_pipe(note, beats):
    """A steam-calliope whistle: a bright, slightly breathy pipe with a wide, fast vibrato.

    Two pipes a few cents apart sound each note, which gives the wobbly, out-of-tune shimmer of a real
    calliope.
    """
    hold = beats * BEAT * 0.9
    t = seconds(hold + 0.08)
    base = frequency(note)
    envelope = gate_envelope(t, hold, 0.016, 0.06)
    # A little "chiff" as the steam catches.
    envelope *= 1.0 + 0.25 * np.exp(-t / 0.02)
    vibrato_depth = 0.0075 * np.clip((t - 0.05) / 0.12, 0.0, 1.0)
    harmonics = (1.0, 0.55, 0.42, 0.22, 0.18, 0.09, 0.07, 0.04)
    sound = np.zeros_like(t)
    for detune, pipe_gain in ((1.0, 1.0), (2.0 ** (7.0 / 1200.0), 0.55)):
        vibrato = 1.0 + vibrato_depth * np.sin(2 * np.pi * 6.3 * t + RNG.uniform(0, 2 * np.pi))
        phase = 2 * np.pi * np.cumsum(base * detune * vibrato) / RATE
        for index, gain in enumerate(harmonics, start=1):
            if base * index < 9000:
                sound += pipe_gain * gain * np.sin(index * phase)
    breath = bandpass(RNG.standard_normal(len(t)), min(base * 1.5, 7000), min(base * 5.0, 15000)) * 0.08
    return lowpass((sound + breath) * envelope, 6500)


def tuba(note):
    """The "oom": a short, round brass bass note."""
    t = seconds(0.42)
    base = frequency(note)
    envelope = gate_envelope(t, 0.3, 0.02, 0.1) * (0.55 + 0.45 * np.exp(-t / 0.12))
    phase = 2 * np.pi * base * t
    sound = sum(gain * np.sin(index * phase) for index, gain in enumerate((1.0, 0.75, 0.4, 0.22, 0.1), start=1))
    return lowpass(sound * envelope, 1400)


def chord_stab(notes):
    """The "pah": a short reedy organ chord."""
    t = seconds(0.2)
    envelope = gate_envelope(t, 0.13, 0.01, 0.06)
    sound = np.zeros_like(t)
    for note in notes:
        phase = 2 * np.pi * frequency(note) * t + RNG.uniform(0, 2 * np.pi)
        for index, gain in enumerate((1.0, 0.45, 0.32, 0.2, 0.14), start=1):
            sound += gain * np.sin(index * phase)
    return lowpass(sound * envelope, 4000)


def bass_drum():
    t = seconds(0.3)
    pitch = 48.0 + 50.0 * np.exp(-t / 0.035)
    body = np.sin(2 * np.pi * np.cumsum(pitch) / RATE) * np.exp(-t / 0.11)
    click = lowpass(RNG.standard_normal(len(t)), 2500) * np.exp(-t / 0.004) * 0.3
    return body + click


def brush():
    t = seconds(0.09)
    return bandpass(RNG.standard_normal(len(t)), 3000, 9000) * np.exp(-t / 0.025)


# --- The waltz ---------------------------------------------------------------------------------------------

# One entry per bar: (chord, melody), melody as (note, beats) with "R" for a rest. An original tune in C major,
# AABA: a chirpy opening phrase answered three times, with a bridge that climbs through F and D7.
PHRASE_A_OPENING = [
    ("C", [("E5", 1), ("D#5", 0.5), ("E5", 0.5), ("G5", 1)]),
    ("C", [("E5", 1), ("C5", 1), ("G4", 1)]),
    ("G7", [("F5", 1), ("E5", 0.5), ("F5", 0.5), ("A5", 1)]),
    ("G7", [("G5", 2), ("F5", 1)]),
    ("G7", [("D5", 1), ("C#5", 0.5), ("D5", 0.5), ("F5", 1)]),
    ("G7", [("B4", 1), ("G4", 1), ("B4", 1)]),
]

TUNE = (
    PHRASE_A_OPENING
    + [
        ("C", [("C5", 1), ("E5", 1), ("G5", 1)]),
        ("C", [("C6", 2), ("R", 1)]),
    ]
    + PHRASE_A_OPENING
    + [
        ("C", [("E5", 1), ("D5", 1), ("C5", 1)]),
        ("C", [("C5", 2), ("R", 1)]),
    ]
    + [
        ("F", [("A5", 1), ("G#5", 0.5), ("A5", 0.5), ("C6", 1)]),
        ("F", [("A5", 1), ("F5", 1), ("C5", 1)]),
        ("C", [("G5", 1), ("F#5", 0.5), ("G5", 0.5), ("E5", 1)]),
        ("C", [("C5", 2), ("E5", 1)]),
        ("D7", [("F#5", 1), ("A5", 1), ("D6", 1)]),
        ("D7", [("C6", 1), ("A5", 1), ("F#5", 1)]),
        ("G7", [("G5", 1), ("A5", 0.5), ("G5", 0.5), ("F5", 1)]),
        ("G7", [("D5", 1), ("B4", 1), ("G4", 1)]),
    ]
    + PHRASE_A_OPENING
    + [
        ("C", [("G5", 1), ("E5", 1), ("D5", 1)]),
        # The last beat is a pickup back into the first bar, so the loop runs straight on.
        ("C", [("C5", 2), ("G4", 1)]),
    ]
)

# (oom root, oom fifth, pah voicing) for each chord.
CHORDS = {
    "C": ("C2", "G2", ("G3", "C4", "E4")),
    "F": ("F2", "C2", ("F3", "A3", "C4")),
    "G7": ("G2", "D2", ("F3", "B3", "D4")),
    "D7": ("D2", "A2", ("F#3", "C4", "D4")),
}


def circus_loop():
    bar_seconds = BEATS_PER_BAR * BEAT
    loop_seconds = len(TUNE) * bar_seconds
    # Render with room for the last notes to ring, then fold that tail back onto the start: the loop is seamless.
    mix = np.zeros(int((loop_seconds + 2.0) * RATE))
    for bar_index, (chord, melody) in enumerate(TUNE):
        bar_start = bar_index * bar_seconds
        root, fifth, voicing = CHORDS[chord]
        oom = root if bar_index % 2 == 0 else fifth
        mix_into(mix, tuba(midi(oom)), bar_start, 0.55)
        mix_into(mix, bass_drum(), bar_start, 0.35)
        for beat in (1, 2):
            mix_into(mix, chord_stab([midi(note) for note in voicing]), bar_start + beat * BEAT, 0.09)
            mix_into(mix, brush(), bar_start + beat * BEAT, 0.05)
        position = 0.0
        for note, beats in melody:
            if note != "R":
                mix_into(mix, calliope_pipe(midi(note), beats), bar_start + position * BEAT, 0.3)
            position += beats
    loop_samples = int(loop_seconds * RATE)
    tail = mix[loop_samples:]
    loop = mix[:loop_samples].copy()
    loop[: len(tail)] += tail
    loop -= np.mean(loop)
    # Background level: quiet enough to talk over, well under the event sounds.
    return loop * (0.36 / np.max(np.abs(loop)))


# --- Event sounds ------------------------------------------------------------------------------------------

def juggle_toss():
    """A ball tossed up on a quick slide-whistle "whoop", then caught with a light wooden tock.

    The whistle glides up an octave from C5 to C6 and the catch rings at C6, so it sits in the waltz's key.
    """
    sound = np.zeros(int(0.3 * RATE))
    t = seconds(0.13)
    glide = frequency(midi("C5")) * 2.0 ** (np.clip(t / 0.1, 0.0, 1.0) ** 0.8)
    phase = 2 * np.pi * np.cumsum(glide) / RATE
    envelope = gate_envelope(t, 0.09, 0.008, 0.035)
    whistle = (np.sin(phase) + 0.12 * np.sin(2 * phase)) * envelope
    breath = bandpass(RNG.standard_normal(len(t)), 1500, 6000) * envelope * 0.06
    mix_into(sound, whistle + breath, 0.0, 0.8)

    t = seconds(0.12)
    catch_pitch = frequency(midi("C6"))
    tock = np.zeros_like(t)
    for ratio, decay, gain in ((1.0, 0.028, 1.0), (2.76, 0.009, 0.35), (5.4, 0.004, 0.15)):
        tock += gain * np.exp(-t / decay) * np.sin(2 * np.pi * catch_pitch * ratio * t + RNG.uniform(0, 2 * np.pi))
    tock += bandpass(RNG.standard_normal(len(t)), 2000, 9000) * np.exp(-t / 0.002) * 0.5
    tock *= 1.0 - np.exp(-t / 0.0004)
    mix_into(sound, tock, 0.15, 0.9)

    fade = int(0.01 * RATE)
    sound[-fade:] *= np.linspace(1.0, 0.0, fade)
    return sound * (0.75 / np.max(np.abs(sound)))


def main():
    output = sys.argv[1] if len(sys.argv) > 1 else os.path.join("sounds", "shapes")
    os.makedirs(output, exist_ok=True)
    write_wave(os.path.join(output, "circusloop.wav"), circus_loop())
    write_wave(os.path.join(output, "juggletoss.wav"), juggle_toss())


if __name__ == "__main__":
    main()
