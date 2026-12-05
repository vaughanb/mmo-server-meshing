"""Unit tests for rigsecret (the rig's server secret): python -m unittest Tools/ServerMeshing/test_rigsecret.py"""
import os
import tempfile
import unittest

import rigsecret

LONG = "0123456789abcdef0123456789abcdef"


class ChooseTests(unittest.TestCase):
    def test_the_environments_secret_wins_when_the_kit_would_take_it(self):
        self.assertEqual(rigsecret.choose(LONG, "another-secret-of-the-file", lambda: "made"), (LONG, False))

    def test_a_short_or_missing_environment_secret_falls_to_the_file(self):
        for from_env in (None, "", "short", "   "):
            self.assertEqual(rigsecret.choose(from_env, LONG + "\n", lambda: "made"), (LONG, False), repr(from_env))

    def test_with_neither_a_new_one_is_made_and_saved(self):
        self.assertEqual(rigsecret.choose(None, None, lambda: LONG), (LONG, True))
        self.assertEqual(rigsecret.choose("short", "also short", lambda: LONG), (LONG, True))

    def test_usable_is_the_kits_minimum_after_trimming(self):
        self.assertTrue(rigsecret.usable("x" * rigsecret.MINIMUM_LENGTH))
        self.assertFalse(rigsecret.usable("x" * (rigsecret.MINIMUM_LENGTH - 1)))
        self.assertFalse(rigsecret.usable(" " * 40))


class ValueTests(unittest.TestCase):
    def test_the_first_call_makes_the_file_and_the_next_reads_it(self):
        with tempfile.TemporaryDirectory() as root:
            first = rigsecret.value(root, environ={})
            self.assertTrue(rigsecret.usable(first))
            self.assertTrue(os.path.exists(rigsecret.path(root)))
            self.assertEqual(rigsecret.value(root, environ={}), first)

    def test_the_environment_is_used_and_nothing_is_written(self):
        with tempfile.TemporaryDirectory() as root:
            self.assertEqual(rigsecret.value(root, environ={rigsecret.ENV: LONG}), LONG)
            self.assertFalse(os.path.exists(rigsecret.path(root)))


class ClockTests(unittest.TestCase):
    def test_clocks_within_the_kits_limit_are_fine(self):
        self.assertIsNone(rigsecret.clock_problem(0.4, "B"))
        self.assertIsNone(rigsecret.clock_problem(-30, "B"))

    def test_a_clock_too_far_off_says_which_way(self):
        self.assertIn("ahead of", rigsecret.clock_problem(75, "10.0.0.2"))
        self.assertIn("behind", rigsecret.clock_problem(-75, "10.0.0.2"))
        self.assertIn("10.0.0.2", rigsecret.clock_problem(58, "10.0.0.2"))


if __name__ == "__main__":
    unittest.main()
