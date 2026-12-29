# Emote wheel

Reference [iteration 4](../../../ArtSource/UI/EmoteWheelConcepts/Pass-04.png). Unity 6000.3.11f1 rendered the saved UGUI prefab in batch mode in an isolated project with the wheel scripts, definitions and Barlow fonts. Camera captures use existing depot and railgun screenshots behind the canvas, with the Expand scale factor applied for each render target. The game uses an overlay canvas. Scenery is dimmed without a camera blur pass.

Each pass contains 1920.png (1920×1080 finger guns), 1280.png (1280×720 dance), 1440.png (1440×1080 neutral) and 2560.png (2560×1080 spin).

1. [First render](Pass01/1920.png) replaced the names and numbers with poses. Wide seams let signage compete with the wheel. The triangular pointer looked upright even at lower right.
2. [Second render](Pass02/1920.png) tightened the geometry, deepened the navy and separated the finger gestures. The pointer still merged with scenery and the prompt spacing was uneven.
3. [Final render](Pass03/1920.png) tightened the seams again, outlined and notched the pointer, refined the silhouettes and balanced the keycap and hint. [720p](Pass03/1280.png), [4:3](Pass03/1440.png) and [ultrawide](Pass03/2560.png) showed complete poses and unclipped prompts.

The batch probe called Present on all six directions, checked focused and resting art, repeated selection, centre, outside and reopening. Asset checks confirmed the player reference and emote order. Live input, multiplayer playback, full project compilation and profiling were outside this isolated render run.
