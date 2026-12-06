"""Render the original startup ambience and a quiet focus whoosh (48 kHz PCM)."""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 48_000
OUT = Path(__file__).resolve().parents[1] / "assets"
TAU = math.tau


def smooth(value):
    x = min(1.0, max(0.0, value))
    return x * x * (3.0 - 2.0 * x)


def write_pcm(path, samples, right=None):
    if right is None:
        frame_count = len(samples)
        peak = max(max(abs(left), abs(channel_right)) for left, channel_right in samples) or 1.0
        pairs = samples
    else:
        frame_count = len(samples)
        peak = max(max(abs(left), abs(channel_right)) for left, channel_right in zip(samples, right)) or 1.0
        pairs = zip(samples, right)
    gain = 0.19 / peak
    data = bytearray(frame_count * 4)
    for index, (left, channel_right) in enumerate(pairs):
        struct.pack_into("<hh", data, index * 4,
                         round(max(-1, min(1, left * gain)) * 32767),
                         round(max(-1, min(1, channel_right * gain)) * 32767))
    with wave.open(str(path), "wb") as output:
        output.setparams((2, 2, RATE, len(samples), "NONE", "not compressed"))
        output.writeframes(data)


def render_music():
    """A 15-second restrained pad; the app ducks it under both spoken cues."""
    duration = 15.0
    frames = round(RATE * duration)
    left = [0.0] * frames
    right = [0.0] * frames
    chords = [
        (0.0, 6.5, (45, 52, 59)),
        (5.7, 10.8, (41, 48, 55)),
        (10.0, 15.0, (45, 52, 60)),
    ]
    pans = (-0.28, 0.36, -0.12)
    for chord_index, (start, end, notes) in enumerate(chords):
        for note_index, midi in enumerate(notes):
            frequency = 440.0 * 2 ** ((midi - 69) / 12)
            omega = TAU * frequency
            angle = (pans[note_index] + 1.0) * math.pi / 4.0
            gl, gr = math.cos(angle), math.sin(angle)
            amplitude = (0.037, 0.025, 0.018)[note_index]
            phase_offset = chord_index * 0.7 + note_index * 1.4
            first, last = round(start * RATE), min(frames, round(end * RATE))
            for frame in range(first, last):
                t = frame / RATE
                local = t - start
                envelope = smooth(local / 1.0) * smooth((end - t) / 1.1)
                phase = omega * t + phase_offset
                # Close detuned partials and slow stereo motion add warmth without
                # creating a sharp transient or a conspicuous synthetic shimmer.
                tone = (math.sin(phase) + .19 * math.sin(2 * phase + .13) +
                        .055 * math.sin(3 * phase + .31))
                motion = .035 * math.sin(TAU * .11 * t + note_index * 1.8)
                sample = envelope * amplitude * tone
                left[frame] += sample * gl * (1 + motion)
                right[frame] += sample * gr * (1 - motion)

    # A few very soft, rounded high notes provide a sense of arrival; speech
    # remains prominent because the app dynamically lowers the bed under VO.
    for start, midi, amplitude, pan in (
        (2.65, 76, .012, -.30), (6.25, 71, .014, .32),
        (9.55, 76, .011, -.28), (12.0, 83, .012, .25),
    ):
        omega = TAU * 440.0 * 2 ** ((midi - 69) / 12)
        gl = math.cos((pan + 1) * math.pi / 4)
        gr = math.sin((pan + 1) * math.pi / 4)
        first = round(start * RATE)
        for frame in range(first, min(frames, first + round(1.8 * RATE))):
            t = (frame - first) / RATE
            envelope = smooth(t / .045) * math.exp(-2.0 * t)
            tone = math.sin(omega * t) + .18 * math.sin(2.01 * omega * t)
            value = amplitude * envelope * tone
            left[frame] += value * gl
            right[frame] += value * gr

    # Smooth playback start/end. Runtime separately fades the bed with the image.
    for frame in range(frames):
        t = frame / RATE
        edge = smooth(t / .45) * smooth((duration - t) / .8)
        left[frame] *= edge
        right[frame] *= edge
    write_pcm(OUT / "intro-bgm.wav", left, right)


def render_whoosh():
    """A short filtered-air sweep with a soft rising tone, no sharp impact."""
    duration = .72
    frames = round(RATE * duration)
    rng = random.Random(91473)
    alpha = math.exp(-TAU * 520 / RATE)
    previous_input = previous_low = 0.0
    result = []
    phase = 0.0
    for frame in range(frames):
        t = frame / RATE
        progress = t / duration
        envelope = math.sin(math.pi * progress) ** 1.45
        noise = rng.uniform(-1.0, 1.0)
        low = (1 - alpha) * noise + alpha * previous_low
        high = alpha * (previous_low + noise - previous_input)
        previous_input, previous_low = noise, low

        frequency = 360 + 940 * smooth(progress)
        phase += TAU * frequency / RATE
        shimmer = math.sin(phase) * .13 + math.sin(phase * 1.51 + .4) * .035
        air = high * .072 + shimmer
        pan = -0.42 + 0.84 * smooth(progress)
        angle = (pan + 1) * math.pi / 4
        result.append((air * envelope * math.cos(angle),
                       air * envelope * math.sin(angle)))
    write_pcm(OUT / "intro-whoosh.wav", result)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    render_music()
    render_whoosh()
