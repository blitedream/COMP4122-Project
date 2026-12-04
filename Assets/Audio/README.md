# Meat Your Maker audio

- `SFX/` — 58 original 48 kHz / 24-bit mono one-shots and 2 s cooking loops plus `manifest.json`.
  Ingredient hits are grouped per food; jump and land sounds are included.
- `Music/` — the official Bumbly March lobby loop and its attribution.

Rebuild the sound set with `python Tools/Audio/sfxgen.py` (numpy).
Rebuild the lobby loop with `python Tools/Audio/make_music.py`.
Refresh Unity's catalog with **Meat Your Maker → Rebuild Audio Catalog**.
See `Docs/Audio.md` for the event map and validation notes.