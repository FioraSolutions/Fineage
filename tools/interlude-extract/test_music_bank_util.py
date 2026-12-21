#!/usr/bin/env python3
from __future__ import annotations

import unittest

from build_official_music_bank_events import build_rows
from music_bank_util import (
    MASTER_STRINGS_BANK,
    MUSIC_BANK,
    bank_has_guid,
    conventional_event_path,
    guess_ogg_category,
    iter_fmod_music_event_specs,
)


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

    def test_built_rows_resolve_s16_l_and_speaking_to_real_fmod_events(self) -> None:
        rows, _ = build_rows()
        by_track = {r["track"]: r["event_path"] for r in rows}
        self.assertEqual(by_track["S16_L"], "event:/Music/17_25/17_25_weaponsmith")
        self.assertEqual(by_track["s16_l"], "event:/Music/17_25/17_25_weaponsmith")
        self.assertEqual(by_track["NT_Speaking"], "event:/Music/17_25/17_25_talkingisland")
        self.assertEqual(by_track["CT_Human"], "event:/Music/l2_lobby/ct_human")
        self.assertNotIn("T14_F", by_track)

    def test_every_built_row_targets_verified_bank_event_guid(self) -> None:
        music_bank = MUSIC_BANK.read_bytes()
        strings_bank = MASTER_STRINGS_BANK.read_bytes()
        verified = {
            path
            for path, _, guid, _ in iter_fmod_music_event_specs()
            if bank_has_guid(music_bank, guid) and bank_has_guid(strings_bank, guid)
        }
        rows, _ = build_rows()
        self.assertGreater(len(rows), 0)
        for row in rows:
            self.assertIn(row["event_path"], verified)


if __name__ == "__main__":
    unittest.main()
