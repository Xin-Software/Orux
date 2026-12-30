import unittest
from continuous import ARMS, SEEDS, calibrate, feedback, tasks


class ContinuousTests(unittest.TestCase):
    def test_no_lookahead(self):
        for seed in SEEDS:
            cases = list(tasks(seed))
            self.assertEqual(cases, list(tasks(seed)))
            self.assertEqual(len(set(c.text for c in cases)), 80)
            past = []
            for c in cases:
                for arm in ARMS:
                    self.assertNotIn(c.text, feedback(arm, past))
                past.append(dict(task=c.text, correct=False, confidence=90))
            for arm in ("control", "calibrated"):
                self.assertFalse(feedback(arm, past))
            self.assertNotIn("task", feedback("summary", past))
            self.assertNotIn("performance", feedback("history", past))
            self.assertIn(past[-1]["task"], feedback("combined", past))
            self.assertNotIn(past[-7]["task"], feedback("combined", past))

    def test_shift(self):
        for seed in SEEDS:
            for family in ("stable", "shift"):
                seq = [c.key for c in tasks(seed) if c.family == family]
                self.assertEqual(seq[:2]*4, seq[:8])
                self.assertEqual(seq[8:10]*4, seq[8:])
                self.assertEqual(seq[:8] == seq[8:], family == "stable")

    def test_calibration(self):
        self.assertEqual(calibrate(91, []), 91)
        self.assertEqual(calibrate(90, [{"correct": True}] + [{"correct": False}]*8), 18)
        self.assertEqual(calibrate(50, [{"correct": True}]*2), 75)


if __name__ == "__main__":
    unittest.main()
