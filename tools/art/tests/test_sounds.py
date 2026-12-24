"""The placeholder sounds: the same every time, never too loud, and loops with no click."""
import sys
import tempfile
import unittest
import wave
from pathlib import Path

import numpy as np

from test_clean import TOOLS

sys.path.insert(0, str(TOOLS))
import sounds  # noqa: E402

LOUDEST = 10 ** (-3 / 20)


class SoundTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.made = {name: make() for name, make in sounds.SOUNDS.items()}

    def test_the_same_on_every_run(self):
        for name, make in sounds.SOUNDS.items():
            np.testing.assert_array_equal(self.made[name], make(), name)

    def test_heard_but_never_over_minus_3_db(self):
        for name, samples in self.made.items():
            self.assertLessEqual(np.abs(samples).max(), LOUDEST, name)
            self.assertGreater(np.abs(samples).max(), 0.1, name)

    def test_loops_have_no_click(self):
        for name in sounds.LOOPS:
            samples = self.made[name]
            inside = np.abs(np.diff(samples)).max()
            self.assertLessEqual(abs(samples[0] - samples[-1]), inside, name)
            # A corner is heard too: the slope must carry on across the join.
            around = np.concatenate([samples[-4:], samples[:4]])
            self.assertLessEqual(np.abs(np.diff(around, 2)).max(), np.abs(np.diff(samples, 2)).max(), name)

    def test_effects_start_and_end_in_silence(self):
        for name in set(sounds.SOUNDS) - set(sounds.LOOPS):
            self.assertLess(abs(self.made[name][0]), 0.01, name)
            self.assertLess(abs(self.made[name][-1]), 0.01, name)

    def test_music_lasts_about_a_minute_and_never_stops(self):
        for name in ("music-skypark", "music-neon", "music-alleys", "music-neon-city"):
            samples = self.made[name]
            self.assertAlmostEqual(len(samples) / sounds.RATE, 60, delta=3)
            seconds = samples[: len(samples) // sounds.RATE * sounds.RATE].reshape(-1, sounds.RATE)
            self.assertGreater(np.sqrt((seconds ** 2).mean(axis=1)).min(), 0.02, name)

    def test_the_city_is_harder_than_neon_and_calmer_than_the_alleys(self):
        """By how loud it is all through, and by how much of it is in the bright, biting pitches."""
        def loud(name):
            return np.sqrt((self.made[name] ** 2).mean())

        def bite(name):
            power = np.abs(np.fft.rfft(self.made[name])) ** 2
            hertz = np.fft.rfftfreq(len(self.made[name]), 1 / sounds.RATE)
            return power[hertz > 2000].sum() / power.sum()

        for measure in (loud, bite):
            self.assertLess(measure("music-neon"), measure("music-neon-city"), measure.__name__)
            self.assertLess(measure("music-neon-city"), measure("music-alleys"), measure.__name__)

    def test_a_laser_cracks_and_a_wall_thuds(self):
        def middle(name):
            power = np.abs(np.fft.rfft(self.made[name])) ** 2
            hertz = np.fft.rfftfreq(len(self.made[name]), 1 / sounds.RATE)
            return (hertz * power).sum() / power.sum()

        self.assertGreater(middle("sound-laser"), 4 * middle("sound-wall"))
        self.assertLessEqual(len(self.made["sound-laser"]) / sounds.RATE, 0.6)

    def test_saved_as_a_file_unity_reads(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "a.wav"
            sounds.save(path, np.array([0.0, 0.5, -0.5]))
            with wave.open(str(path)) as file:
                self.assertEqual((1, 2, sounds.RATE, 3),
                                 (file.getnchannels(), file.getsampwidth(), file.getframerate(), file.getnframes()))


if __name__ == "__main__":
    unittest.main()
