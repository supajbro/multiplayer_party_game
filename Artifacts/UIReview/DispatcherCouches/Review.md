# Dispatcher visual review

Compared the delivery board with the couch concept using Unity batch captures in an isolated review project. The preview uses the NPC anchor, saved menu prefab and real couch models, with simplified materials and simulated delivery replies.

1. [First pass](Pass01/Board.png) — The close framing clipped the bottom of the terminal. The longest job name nearly touched the fee divider.
2. [Second pass](Pass02/Board.png) — Widened the review camera from 36 to 38 degrees, adjusted lighting and spacing, and refined focus and lock visibility. The unavailable reason shrank too much and rejection repeated the row warning.
3. [Final pass](Pass03/Board.png) — Shortened unavailable text, used brief status feedback in the heading and inset couch art. The fixed cash header, fee and payout remain visible through [acceptance](Pass03/Started.png). Captures cover 1280×720, 1920×1080, 1440×1080 and 2560×1080.

[All 16 UI checks passed](Pass03/Validation.txt). Runtime and review sources compiled separately using Unity Roslyn. The isolated render does not validate full project URP lighting, FishNet weaving or live network play, audio playback or physical input devices.
