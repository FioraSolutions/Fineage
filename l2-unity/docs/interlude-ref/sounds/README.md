# Interlude sound dumps and derived tables

See `../world/README.md` and `../world/gap-report.md`.

`anim-sequence-notifies.tsv.gz` binds each MeshAnimation sequence to official notify times.
The runtime copy is `StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv`.

`official-waves.tsv` maps every official item, monster, and character wave
(`itemsound*`, `EtcSound`, `monsound*`, `chrsound*`) to its Resources path.
The runtime copy is `StreamingAssets/Data/Meta/Sounds/official-waves.tsv`.

`interfacesound` and `messengersound` waves are in the same `official-waves.tsv`.
System-message `item_sound` tokens are in `StreamingAssets/Data/Meta/systemmsg-e.tsv`.
Window open/close tokens are in `StreamingAssets/Data/Meta/Sounds/interface-window-sounds.tsv`.

`ambsound` and `AmbSound2` waves are in the same `official-waves.tsv` under `Data/Sounds/AmbSound/` and `Data/Sounds/AmbSound2/`.
AmbientSoundObject placement for every official map (185277 actors, including Lobby) is `StreamingAssets/Data/Meta/Sounds/official-ambient-objects.tsv.gz`, played by `OfficialAmbientSoundPlayback`.

MusicVolume placement (392 live retail brushes; editor-deleted `bDeleteMe` volumes excluded) is `StreamingAssets/Data/Meta/Sounds/official-music-volumes.json.gz`, played by `OfficialMusicVolumePlayback` through `musicinfo-tracks.tsv` and confirmed `official-music-bank-events.tsv` paths in `Music.bank`. A track with no bank event is logged and is not replaced.

Regenerate the bank mapping after importing retail `Lineage II/music/*.ogg` and rebuilding `Music.bank`:

1. `python3 tools/interlude-extract/import_interlude_music_ogg.py --client-root "<Lineage II>"`
2. `python3 tools/interlude-extract/scaffold_fmod_music_events.py` (creates FMOD event metadata for imported OGG stems)
3. FMOD Studio: build the **Music** bank (or `scripts/rebuild-interlude-music.sh` when FMOD Studio is installed)
4. `python3 tools/interlude-extract/build_official_music_bank_events.py --write`
5. `python3 tools/interlude-extract/build_official_music_bank_events.py --audit` (must exit 0 before full MusicVolume bank coverage)
