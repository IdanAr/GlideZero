"""Makes the placeholder sounds and music from plain maths: no samples, nobody else's work.

Run as tools/art/run.sh sounds. It writes a WAV for each of SOUNDS, the same on every run.
"""
import os
import wave
import zlib
from functools import lru_cache, partial
from pathlib import Path

import numpy as np

RATE = 44100
FOLDER = "game/Assets/Hoverboard/Art/Sounds"
EFFECT_PEAK = 0.7
# Under the effects, so that a crash is still heard over a chorus.
MUSIC_PEAK = 0.5
TAU = 2 * np.pi

SEMITONES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def pitch(name):
    """A4 is 440 Hz; F#3 is the F sharp below the middle C."""
    note = SEMITONES[name[0]] + (name[1] == "#") + 12 * (int(name[-1]) + 1)
    return 440 * 2 ** ((note - 69) / 12)


def times(seconds):
    return np.arange(int(round(seconds * RATE))) / RATE


def noise(name, count):
    return np.random.default_rng(zlib.crc32(name.encode())).uniform(-1, 1, count)


def band(samples, low, high):
    """Only the sound between two pitches, with soft shoulders."""
    spectrum = np.fft.rfft(samples)
    hertz = np.fft.rfftfreq(len(samples), 1 / RATE)
    spectrum *= 1 / (1 + (hertz / high) ** 4) * (1 - 1 / (1 + (hertz / max(low, 1)) ** 4))
    return np.fft.irfft(spectrum, len(samples))


def shape(seconds, attack=0.004, decay=0.0, release=0.01):
    t = times(seconds)
    return np.minimum(1, t / attack) * np.exp(-t * decay) * np.clip((seconds - t) / release, 0, 1)


def sweep(start, end, seconds, bend=1.0):
    """A pure tone sliding from one pitch to another."""
    t = times(seconds)
    return np.sin(TAU * np.cumsum(start + (end - start) * (t / seconds) ** bend) / RATE)


@lru_cache(maxsize=None)
def tone(hertz, seconds, timbre, attack=0.004, decay=3.0, release=0.03):
    """One note. The overtones stop well short of what the rate can hold."""
    t = times(seconds)
    if timbre == "bell":
        overtones = [(1, 1), (2.76, 0.45), (5.4, 0.2)]
    else:
        falloff, step, dull = {"soft": (2.0, 2, 9000), "saw": (1.0, 1, 3200), "bass": (1.3, 1, 1400),
                               "square": (1.0, 2, 4200)}[timbre]
        overtones = [(h, h ** -falloff * np.exp(-h * hertz / dull)) for h in range(1, 40, step) if h * hertz < 12000]
    samples = np.zeros(len(t))
    for number, loudness in overtones:
        samples += loudness * np.sin(TAU * hertz * number * t)
    return samples * shape(seconds, attack, decay, release)


def add(track, start, samples, loudness=1.0):
    """Lays a sound over the track. What runs past the end comes in again at the start."""
    at = (int(round(start * RATE)) + np.arange(len(samples))) % len(track)
    track[at] += samples * loudness


def layers(seconds, *parts):
    track = np.zeros(int(round(seconds * RATE)))
    for start, samples, loudness in parts:
        first = int(round(start * RATE))
        samples = samples[: len(track) - first]
        track[first: first + len(samples)] += samples * loudness
    return track


def finish(samples, peak):
    return samples * (peak / np.abs(samples).max())


def effect(samples):
    fade = shape(len(samples) / RATE, 0.002, 0, 0.006)[: len(samples)]
    return finish(samples * fade, EFFECT_PEAK)


# --- Effects ---------------------------------------------------------------------------------

def tune(notes, step, timbre="soft", length=0.35, decay=9.0):
    parts = [(i * step, tone(pitch(note), length, timbre, decay=decay), 1.0) for i, note in enumerate(notes)]
    return effect(layers(step * (len(notes) - 1) + length, *parts))


def burst(name, seconds, low, high, decay):
    return band(noise(name, len(times(seconds))), low, high) * shape(seconds, 0.003, decay, 0.05) * 3


def go():
    return effect(sum(tone(pitch(note), 0.7, "square", decay=4) for note in ("C5", "E5", "G5", "C6")))


def jump():
    return effect(sweep(260, 720, 0.28, 0.7) * shape(0.28, 0.01, 5) + 0.5 * burst("jump", 0.28, 800, 5000, 8))


def crash():
    return effect(layers(0.8, (0, burst("crash", 0.8, 80, 2600, 7), 1.0), (0, sweep(170, 45, 0.5) * shape(0.5, 0.002, 7), 1.0),
                         (0.13, burst("clatter", 0.4, 700, 5000, 14), 0.5), (0.27, burst("clatter 2", 0.3, 700, 5000, 18), 0.35)))


def wall():
    return effect(layers(0.3, (0, sweep(240, 90, 0.2) * shape(0.2, 0.002, 16), 1.0), (0, burst("wall", 0.3, 300, 3000, 22), 0.7)))


def splash():
    return effect(layers(1.0, (0, burst("splash", 1.0, 300, 4500, 4.5), 1.0), (0, sweep(420, 110, 0.3) * shape(0.3, 0.004, 9), 0.6),
                         (0.3, sweep(300, 640, 0.09) * shape(0.09, 0.01), 0.25), (0.45, sweep(380, 820, 0.08) * shape(0.08, 0.01), 0.2)))


def boost():
    t = times(1.0)
    rush = band(noise("boost", len(t)), 300, 3500) * np.minimum(1, t / 0.08) * np.exp(-t * 3) * 3
    return effect(rush + 0.6 * sweep(110, 330, 1.0, 0.5) * shape(1.0, 0.03, 3.5, 0.2)
                  + 0.25 * sweep(220, 660, 1.0, 0.5) * shape(1.0, 0.03, 4, 0.2))


def use():
    return effect(sweep(900, 300, 0.22, 0.6) * shape(0.22, 0.004, 8) + 0.4 * burst("use", 0.22, 1000, 6000, 14))


def shockwave():
    return effect(layers(1.1, (0, sweep(140, 38, 1.1, 0.5) * shape(1.1, 0.004, 3, 0.3), 1.0),
                         (0, burst("shockwave", 1.1, 100, 1800, 5), 0.6)))


def wobble():
    t = times(0.45)
    return effect(np.sin(TAU * 340 * t + 9 * np.sin(TAU * 11 * t)) * shape(0.45, 0.01, 4, 0.08))


def spin():
    t = times(0.8)
    return effect(np.sin(TAU * np.cumsum(620 - 480 * t / 0.8 + 90 * np.sin(TAU * 9 * t)) / RATE) * shape(0.8, 0.01, 2, 0.15))


def hum():
    """Two seconds of the board's motor. Every pitch in it is a whole number of turns, so it closes on itself."""
    t = times(2.0)
    motor = sum(np.sin(TAU * 90 * h * t + h) / h ** 1.2 for h in range(1, 8))
    shimmer = 0.25 * np.sin(TAU * 361 * t) + 0.25 * np.sin(TAU * 359 * t)
    return finish((motor + shimmer) * (1 + 0.12 * np.sin(TAU * 6 * t)), 0.5)


# --- Music -----------------------------------------------------------------------------------

@lru_cache(maxsize=None)
def drum(kind):
    if kind == "kick":
        return sweep(130, 46, 0.22, 0.4) * shape(0.22, 0.002, 12)
    if kind == "snare":
        return burst("snare", 0.2, 900, 7000, 20) * 0.6 + sweep(230, 150, 0.2) * shape(0.2, 0.002, 25) * 0.6
    return burst("hat", 0.06, 6000, 12000, 60) * 0.5


class Song:
    """A loop of whole bars, in steps of a sixteenth note."""

    def __init__(self, beats_a_minute, bars):
        self.step = 60 / beats_a_minute / 4
        self.bars = bars
        self.track = np.zeros(int(round(bars * 16 * self.step * RATE)))

    def drums(self, bar, kind, pattern, loudness):
        for i, mark in enumerate(pattern):
            if mark != ".":
                add(self.track, (bar * 16 + i) * self.step, drum(kind), loudness * (1 if mark == "X" else 0.55))

    def note(self, bar, step, name, steps, timbre, loudness, **more):
        add(self.track, (bar * 16 + step) * self.step, tone(pitch(name), steps * self.step, timbre, **more), loudness)

    def melody(self, bar, line, timbre, loudness, **more):
        """Notes as "E5:3", with a rest as "-:1", one after another."""
        step = 0
        for part in line.split():
            name, steps = part.split(":")
            if name != "-":
                self.note(bar, step, name, int(steps), timbre, loudness, **more)
            step += int(steps)

    def done(self):
        # Rounds off the loudest moments, as tape would.
        return finish(np.tanh(self.track / np.abs(self.track).max() * 1.8), MUSIC_PEAK)


CHORDS = {
    "C": ("C2", "E4 G4 C5"), "G": ("G2", "D4 G4 B4"), "Am": ("A2", "E4 A4 C5"), "F": ("F2", "F4 A4 C5"),
    "Dm": ("D2", "F4 A4 D5"), "Em": ("E2", "E4 G4 B4"),
}


def skypark():
    """A sunny fairground bounce: off-beat chords, a hopping bass and a whistled tune."""
    song = Song(128, 32)
    chords = "C C F G C Am F G  F G Em Am F G C C  C C F G C Am F G  Am F C G Am F G G".split()
    tune_a = ["E5:3 G5:3 E5:2 C5:4 D5:4", "E5:6 G5:2 A5:4 G5:4", "A5:3 C6:3 A5:2 F5:4 A5:4", "G5:6 D5:2 E5:4 D5:4",
              "E5:3 G5:3 E5:2 C5:4 D5:4", "E5:6 A5:2 C6:4 B5:4", "A5:3 G5:3 F5:2 A5:4 F5:4", "G5:8 -:4 G4:2 B4:2"]
    tune_b = ["C6:6 A5:2 F5:4 A5:4", "B5:6 G5:2 D5:4 G5:4", "G5:3 E5:3 B4:2 E5:4 G5:4", "A5:8 -:4 C6:4",
              "C6:3 A5:3 F5:2 A5:4 C6:4", "D6:3 B5:3 G5:2 B5:4 D6:4", "C6:6 G5:2 E5:4 G5:4", "C6:8 -:8"]
    calm = ["-:16", "-:4 A5:4 C6:4 A5:4", "G5:12 -:4", "-:4 D5:4 G5:4 B5:4", "-:16", "-:4 C6:4 A5:4 F5:4",
            "D5:4 G5:4 B5:4 D6:4", "-:8 G4:2 A4:2 B4:2 D5:2"]
    for bar, chord in enumerate(chords):
        root, notes = CHORDS[chord]
        fifth = {"C": "G2", "G": "D3", "Am": "E3", "F": "C3", "Dm": "A2", "Em": "B2"}[chord]
        quiet = bar >= 24
        for step, name in ((0, root), (6, root), (8, fifth), (14, root)):
            song.note(bar, step, name, 2, "bass", 0.45, decay=5)
        for step in (2, 6, 10, 14):
            for name in notes.split():
                song.note(bar, step, name, 1, "square", 0.1, decay=12)
        song.drums(bar, "kick", "X.......X......." if quiet else "X...X...X...X...", 0.8)
        if not quiet:
            song.drums(bar, "snare", "....X.......X..x" if bar % 4 == 3 else "....X.......X...", 0.55)
        song.drums(bar, "hat", "..x...x...x...x." if quiet else "x.X.x.X.x.X.x.X.", 0.3)
        line = (tune_a, tune_b, tune_a, calm)[bar // 8][bar % 8]
        song.melody(bar, line, "soft", 0.42, decay=2.2, attack=0.012)
        if bar // 8 == 2:
            song.melody(bar, line, "bell", 0.1, decay=5)
    return song.done()


def neon():
    """A night drive: a pulsing bass, a slow pad and a glittering run of notes."""
    song = Song(112, 28)
    chords = "Am F C G Am F C G  Am F C G Dm F Em Em  Am F C G Am F C G  F G Am Am".split()
    lead = {8: "E5:6 D5:2 C5:4 A4:4", 9: "C5:6 D5:2 C5:8", 10: "E5:6 G5:2 E5:4 D5:4", 11: "D5:12 B4:4",
            12: "F5:6 E5:2 D5:4 A4:4", 13: "A5:6 G5:2 F5:4 C5:4", 14: "E5:12 G5:4", 15: "B5:8 G5:4 E5:4",
            16: "A5:6 G5:2 E5:4 C5:4", 17: "A5:6 C6:2 A5:8", 18: "G5:6 E5:2 G5:4 C6:4", 19: "B5:12 G5:4",
            20: "A5:6 G5:2 E5:4 C5:4", 21: "F5:6 A5:2 C6:8", 22: "G5:6 E5:2 C5:4 E5:4", 23: "D5:16"}
    for bar, chord in enumerate(chords):
        root, notes = CHORDS[chord]
        notes = notes.split()
        for step in range(0, 16, 2):
            song.note(bar, step, root, 2, "bass", 0.4 if step % 4 else 0.26, decay=4)
        for name in notes:
            song.note(bar, 0, name, 16, "saw", 0.1, attack=0.25, decay=0.3, release=0.4)
        run = [notes[0], notes[1], notes[2], notes[1]]
        for step in range(16):
            name = run[step % 4]
            song.note(bar, step, name[:-1] + str(int(name[-1]) + 1), 1, "square",
                      0.12 if bar >= 4 else 0.07, decay=14)
        full = 4 <= bar < 24
        song.drums(bar, "kick", "X...X...X...X..." if full else "X.......X.......", 0.85)
        if full:
            song.drums(bar, "snare", "....X.......X...", 0.65)
            song.drums(bar, "hat", "..X...X...X...Xx", 0.35)
        if bar in lead:
            song.melody(bar, lead[bar], "saw", 0.24, attack=0.03, decay=1.2, release=0.08)
    return song.done()


SOUNDS = {
    "sound-count": partial(tune, ("G4",), 0.1, "square", 0.25),
    "sound-go": go,
    "sound-jump": jump,
    "sound-land": partial(tune, ("G5", "C6", "E6"), 0.06, "bell", 0.5),
    "sound-crash": crash,
    "sound-wall": wall,
    "sound-splash": splash,
    "sound-respawn": partial(tune, ("C5", "G5", "C6"), 0.09, "soft", 0.3),
    "sound-boost": boost,
    "sound-pickup": partial(tune, ("E5", "A5", "C#6", "E6"), 0.05, "square", 0.22),
    "sound-use": use,
    "sound-shockwave": shockwave,
    "sound-shield": partial(tune, ("D6", "A6"), 0.05, "bell", 0.7, 6.0),
    "sound-wobble": wobble,
    "sound-spin": spin,
    "sound-lap": partial(tune, ("G5", "D6"), 0.12, "bell", 0.8, 5.0),
    "sound-finish": partial(tune, ("G4", "C5", "E5", "G5", "E5", "G5", "C6"), 0.13, "square", 0.6, 4.0),
    "sound-hum": hum,
    "music-skypark": skypark,
    "music-neon": neon,
}
LOOPS = ("sound-hum", "music-skypark", "music-neon")


def save(path, samples):
    with wave.open(str(path), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(np.round(samples * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    folder = Path(os.environ["ART_ROOT"]) / FOLDER
    folder.mkdir(parents=True, exist_ok=True)
    for name, make in SOUNDS.items():
        samples = make()
        save(folder / f"{name}.wav", samples)
        print(f"{name}: {len(samples) / RATE:.2f} s")
