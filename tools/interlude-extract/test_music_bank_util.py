#!/usr/bin/env python3
from __future__ import annotations

import unittest

from music_bank_util import bank_has_name, conventional_event_path, guess_ogg_category


class MusicBankUtilTests(unittest.TestCase):
    def test_conventional_orc_town_track(self) -> None:
        self.assertEqual(conventional_event_path("T14_F"), "event:/Music/Interior/t14_f")

    def test_nt_uses_l2_lobby(self) -> None:
        self.assertEqual(conventional_event_path("NT_Orc"), "event:/Music/l2_lobby/nt_orc")

    def test_guess_category_from_fmod_assets(self) -> None:
        self.assertEqual(guess_ogg_category("T13_F"), "Interior")
        self.assertEqual(guess_ogg_category("NT_Speaking"), "City")

    def test_special_field_tracks_ignore_duplicate_interior_ogg(self) -> None:
        self.assertEqual(guess_ogg_category("S04_F"), "Special")
        self.assertEqual(guess_ogg_category("S13_F"), "Special")
        self.assertEqual(conventional_event_path("S04_F"), "event:/Music/Special/s04_f")


if __name__ == "__main__":
    unittest.main()