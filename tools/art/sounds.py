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
FOLDER = "game/Assets/GlideZero/Art/Sounds"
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


def slide():
    """A loop of a board scrubbing sideways: a rough hiss, with a hum that wavers."""
    t = times(1.0)
    # Only whole waves in the second, so that its end runs into its start.
    rough = 1 + 0.35 * np.sin(TAU * 23 * t) + 0.2 * np.sin(TAU * 37 * t)
    hiss = band(noise("slide", len(t)), 700, 3800) * 3
    return finish(hiss * rough + 0.16 * np.sin(TAU * 310 * t + 2 * np.sin(TAU * 7 * t)), 0.5)


def charge(low, high):
    """The drift has earned a boost: a bright rising zip and a ping on top."""
    zip_up = sweep(pitch(low) / 2, pitch(low), 0.12, 0.8) * shape(0.12, 0.004, 4)
    return effect(layers(0.5, (0, zip_up, 0.8), (0.07, tone(pitch(low), 0.4, "square", decay=11), 0.5),
                         (0.1, tone(pitch(high), 0.4, "bell", decay=9), 0.8)))


def drift_boost():
    t = times(1.0)
    rush = band(noise("drift boost", len(t)), 400, 5000) * np.minimum(1, t / 0.02) * np.exp(-t * 4.5) * 3
    return effect(layers(1.0, (0, rush, 1.0), (0, sweep(190, 620, 1.0, 0.35) * shape(1.0, 0.01, 4, 0.2), 0.7),
                         (0, sweep(120, 42, 0.3, 0.5) * shape(0.3, 0.002, 9), 0.8)))


def scrape():
    t = times(0.4)
    grind = band(noise("scrape", len(t)), 1300, 6500) * (1 + 0.6 * np.sign(np.sin(TAU * 46 * t))) * 2.5
    return effect(grind * shape(0.4, 0.006, 7, 0.1) + 0.12 * tone(1870, 0.4, "bell", decay=9))


def stumble():
    return effect(layers(0.55, (0, sweep(190, 80, 0.18) * shape(0.18, 0.002, 14), 1.0), (0, burst("stumble", 0.25, 300, 3200, 20), 0.6),
                         (0.16, sweep(230, 110, 0.14) * shape(0.14, 0.002, 18), 0.55), (0.2, burst("stumble 2", 0.3, 900, 4500, 16), 0.35)))


def fall():
    """The heavy one: a deep thud, the board's crack, and it clattering away."""
    return effect(layers(1.3, (0, sweep(120, 30, 0.7, 0.45) * shape(0.7, 0.001, 5), 1.5), (0, burst("fall", 0.35, 60, 1500, 11), 1.1),
                         (0, burst("fall crack", 0.08, 1500, 9000, 45), 0.9), (0.24, burst("fall 2", 0.3, 400, 3500, 16), 0.55),
                         (0.24, sweep(150, 70, 0.2) * shape(0.2, 0.002, 14), 0.6), (0.47, burst("fall 3", 0.3, 700, 5000, 18), 0.4),
                         (0.66, burst("fall 4", 0.25, 900, 6000, 22), 0.28), (0.8, burst("fall 5", 0.2, 900, 6000, 26), 0.2)))


def shove():
    t = times(0.35)
    swish = band(noise("shove", len(t)), 500, 2600) * np.sin(np.pi * t / 0.35) ** 2 * 1.6
    return effect(layers(0.35, (0, swish, 0.6), (0.06, sweep(210, 75, 0.2) * shape(0.2, 0.002, 13), 1.0),
                         (0.06, burst("shove hit", 0.15, 200, 1800, 26), 0.8)))


def barrel():
    """An empty steel drum: a few deep, off-key rings and a thump."""
    ring = sum(loud * np.sin(TAU * hertz * times(1.1)) * np.exp(-times(1.1) * decay)
               for hertz, loud, decay in ((146, 1.0, 5), (233, 0.7, 6), (391, 0.5, 8), (642, 0.35, 11), (1130, 0.2, 16)))
    return effect(layers(1.1, (0, ring, 0.7), (0, burst("barrel", 0.12, 200, 4000, 30), 1.0), (0.42, ring[: RATE // 3], 0.25),
                         (0.42, burst("barrel 2", 0.1, 500, 4000, 35), 0.35)))


def puddle():
    """A board ploughing into water: a slap, then spray falling back."""
    return effect(layers(0.8, (0, burst("puddle", 0.6, 250, 3800, 7), 1.2), (0, sweep(260, 70, 0.22) * shape(0.22, 0.002, 12), 0.9),
                         (0.14, burst("puddle spray", 0.6, 1800, 8000, 6), 0.5)))


def ice():
    """A crack, and a thin glassy hiss as the board skates away."""
    t = times(0.9)
    hiss = band(noise("ice", len(t)), 4200, 9500) * np.minimum(1, t / 0.05) * np.exp(-t * 4) * 2.2
    return effect(layers(0.9, (0, burst("ice crack", 0.07, 2000, 9000, 50), 1.0), (0, tone(2350, 0.3, "bell", decay=16), 0.5),
                         (0.05, burst("ice crack 2", 0.05, 2500, 9000, 60), 0.6), (0, hiss, 0.8)))


def laser():
    """Hit by a beam: a dry electric crack, and a buzz that jumps about and dies."""
    t = times(0.5)
    buzz = np.sign(np.sin(TAU * 118 * t + 5 * np.sin(TAU * 31 * t))) * (np.sin(TAU * 47 * t) > -0.3)
    return effect(layers(0.5, (0, burst("laser", 0.09, 1500, 10000, 40), 1.3), (0, sweep(2600, 180, 0.12, 0.4) * shape(0.12, 0.001, 18), 0.8),
                         (0.01, band(buzz, 200, 5200) * shape(0.5, 0.004, 9, 0.1), 0.6), (0.11, burst("laser 2", 0.05, 2500, 10000, 60), 0.6),
                         (0.19, burst("laser 3", 0.04, 2500, 10000, 70), 0.35)))


def shockwave_warning():
    """Half a second of power building up: it climbs, and beats faster and faster."""
    t = times(0.5)
    beat = 0.55 + 0.45 * np.sin(TAU * np.cumsum(9 + 40 * (t / 0.5) ** 2) / RATE)
    climb = sweep(130, 520, 0.5, 1.6) + 0.5 * sweep(260, 1040, 0.5, 1.6) + 0.25 * sweep(390, 1560, 0.5, 1.6)
    return effect((climb * beat + 0.4 * burst("warning", 0.5, 600, 3000, 0)) * (0.25 + 0.75 * t / 0.5) * shape(0.5, 0.01, 0, 0.02))


def crackle(name, seconds, sparks):
    """Dry little snaps, spread unevenly and fading."""
    at = np.sort(np.random.default_rng(zlib.crc32(name.encode())).uniform(0, seconds - 0.05, sparks))
    return [(start, burst(f"{name} {i}", 0.04, 2200, 10000, 70), 0.9 - 0.6 * start / seconds) for i, start in enumerate(at)]


def lightning():
    """The ball leaves: a snap, then a fizzing tone that flies off."""
    t = times(0.6)
    fizz = np.sign(np.sin(TAU * np.cumsum(900 - 620 * (t / 0.6) ** 0.6) / RATE)) * (0.6 + 0.4 * np.sin(TAU * 58 * t))
    return effect(layers(0.6, (0, burst("lightning", 0.07, 1500, 9000, 45), 1.2), (0, band(fizz, 300, 5200) * shape(0.6, 0.004, 6, 0.15), 0.6),
                         *crackle("lightning", 0.5, 7)))


def lightning_hit():
    """Struck: a hard crack, a thump under it, and sparks running off."""
    t = times(0.9)
    buzz = np.sign(np.sin(TAU * 96 * t + 4 * np.sin(TAU * 27 * t))) * (np.sin(TAU * 39 * t) > -0.2)
    return effect(layers(0.9, (0, burst("lightning hit", 0.12, 900, 11000, 28), 1.6), (0, sweep(170, 40, 0.4, 0.4) * shape(0.4, 0.001, 9), 1.1),
                         (0.02, band(buzz, 180, 4200) * shape(0.9, 0.004, 6, 0.2), 0.5), *crackle("lightning hit", 0.75, 9)))


def tyres():
    """Rubber: a low boing with no edge to it."""
    t = times(0.5)
    boing = np.sin(TAU * np.cumsum(95 + 38 * np.exp(-t * 7) * np.cos(TAU * 9 * t)) / RATE)
    return effect(boing * shape(0.5, 0.004, 8, 0.1) + 0.5 * layers(0.5, (0, burst("tyres", 0.2, 80, 700, 18), 1.0)))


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


def alleys():
    """A chase through the back streets: choked power chords, a galloping bass and a break-beat."""
    song = Song(144, 36)
    chords = "Em Em C D Em Em G D  Em Em C D C D Em Em  Am Am Em Em C C D D  Em Em C D C D Em Em  Em C G D".split()
    roots = {"Em": ("E2", "B2"), "C": ("C2", "G2"), "D": ("D2", "A2"), "G": ("G2", "D3"), "Am": ("A2", "E3")}
    tune = ["E5:3 G5:3 A5:2 G5:4 E5:4", "B4:3 D5:3 E5:6 -:4", "G5:3 E5:3 C5:2 E5:4 G5:4", "A5:6 F#5:2 D5:8",
            "E5:3 G5:3 B5:2 A5:4 G5:4", "E5:3 D5:3 B4:6 -:4", "C5:3 E5:3 G5:2 B5:4 A5:4", "F#5:6 A5:2 B5:8"]
    high = ["C6:6 B5:2 A5:4 E5:4", "A5:6 B5:2 C6:8", "B5:6 A5:2 G5:4 E5:4", "G5:12 -:4",
            "C6:6 B5:2 G5:4 E5:4", "G5:6 A5:2 C6:8", "D6:6 C6:2 B5:4 A5:4", "A5:4 B5:4 D6:8"]
    for bar, chord in enumerate(chords):
        root, fifth = roots[chord]
        part = min(bar // 8, 4)
        last = bar >= 32
        for step in (0, 2, 3, 6, 8, 10, 11, 14):
            song.note(bar, step, root, 2, "bass", 0.42 if step in (0, 8) else 0.3, decay=6)
        # The low strings ring on the first beat and are choked after it.
        for step in (0, 3, 6, 8, 11, 14) if not last else (0, 8):
            ringing = step == 0 or last
            for name, up in ((root, 1), (fifth, 1), (root, 2)):
                name = name[:-1] + str(int(name[-1]) + up)
                song.note(bar, step, name, 7 if ringing else 2, "saw", 0.15 if ringing else 0.12,
                          decay=2.5 if ringing else 16)
        song.drums(bar, "kick", "X.....X...X....." if bar % 2 == 0 else "X..X......X...x.", 0.95)
        song.drums(bar, "snare", "....X.......X.xX" if bar % 8 == 7 else "....X..x....X...", 0.75)
        song.drums(bar, "hat", "X.x.X.x.X.x.X.xx" if not last else "X...X...X...X...", 0.34)
        if part in (1, 3):
            song.melody(bar, tune[bar % 8], "square", 0.2, decay=2.4, attack=0.008)
        elif part == 2:
            song.melody(bar, high[bar % 8], "saw", 0.22, decay=1.4, attack=0.02, release=0.06)
    return song.done()


def neon_city():
    """A chase through a city at night: a driving bass in sixteenths, a cold run of notes and a tune that climbs."""
    song = Song(132, 32)
    chords = "Am Am F G Am Am F Em  Am F C G Am F Em Em  Dm Dm Am Am F G Em Em  Am F C G Am F G Am".split()
    first = ["A4:3 C5:3 E5:2 D5:4 C5:4", "A4:3 C5:3 F5:6 -:4", "G5:3 E5:3 C5:2 D5:4 E5:4", "D5:6 B4:2 G4:8",
             "A4:3 C5:3 E5:2 A5:4 G5:4", "F5:3 E5:3 C5:6 -:4", "B4:3 E5:3 G5:2 B5:4 A5:4", "G#5:12 -:4"]
    second = ["A5:6 F5:2 D5:8", "A5:4 G5:4 F5:4 E5:4", "E5:6 C5:2 A4:8", "C5:4 E5:4 A5:8",
              "C6:6 A5:2 F5:8", "B5:6 G5:2 D5:8", "E5:4 G5:4 B5:8", "G#5:8 B5:8"]
    for bar, chord in enumerate(chords):
        root, notes = CHORDS[chord]
        notes = notes.split()
        part = bar // 8
        # Off the beat between the kicks, and up an octave at the end of each half bar.
        for step in range(16):
            if step % 4:
                up = 1 if step in (7, 15) else 0
                song.note(bar, step, root[:-1] + str(int(root[-1]) + up), 1, "bass", 0.42 if step % 4 == 2 else 0.3, decay=7)
        for name in notes:
            song.note(bar, 0, name, 16, "saw", 0.06, attack=0.2, decay=0.4, release=0.3)
            if part in (1, 3):
                for step in (0, 6, 12):
                    song.note(bar, step, name, 2, "saw", 0.09, decay=11)
        run = [notes[0], notes[2], notes[1], notes[2], notes[0], notes[1]]
        for step in range(16):
            name = run[(bar * 16 + step) % 6]
            song.note(bar, step, name[:-1] + str(int(name[-1]) + 1), 1, "square", 0.1 if part else 0.075, decay=16)
        song.drums(bar, "kick", "X...X...X...X..." if part != 2 or bar % 8 > 3 else "X.......X.......", 0.92)
        if part or bar > 3:
            song.drums(bar, "snare", "....X.......X..x" if bar % 4 < 3 else "....X.......X.xX", 0.7)
        song.drums(bar, "hat", "x.X.x.X.x.X.x.Xx", 0.32)
        if part in (1, 3):
            song.melody(bar, first[bar % 8], "saw", 0.24, attack=0.012, decay=1.6, release=0.06)
        elif part == 2:
            song.melody(bar, second[bar % 8], "square", 0.17, attack=0.01, decay=1.8)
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
    "sound-shockwave-warning": shockwave_warning,
    "sound-lightning": lightning,
    "sound-lightning-hit": lightning_hit,
    "sound-shield": partial(tune, ("D6", "A6"), 0.05, "bell", 0.7, 6.0),
    "sound-wobble": wobble,
    "sound-spin": spin,
    "sound-lap": partial(tune, ("G5", "D6"), 0.12, "bell", 0.8, 5.0),
    "sound-finish": partial(tune, ("G4", "C5", "E5", "G5", "E5", "G5", "C6"), 0.13, "square", 0.6, 4.0),
    "sound-hum": hum,
    "sound-slide": slide,
    "sound-charge-1": partial(charge, "A5", "E6"),
    "sound-charge-2": partial(charge, "D6", "A6"),
    "sound-drift-boost": drift_boost,
    "sound-scrape": scrape,
    "sound-stumble": stumble,
    "sound-fall": fall,
    "sound-shove": shove,
    "sound-barrel": barrel,
    "sound-tyres": tyres,
    "sound-laser": laser,
    "sound-puddle": puddle,
    "sound-ice": ice,
    "music-skypark": skypark,
    "music-neon": neon,
    "music-alleys": alleys,
    "music-neon-city": neon_city,
}
LOOPS = ("sound-hum", "sound-slide", "music-skypark", "music-neon", "music-alleys", "music-neon-city")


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
