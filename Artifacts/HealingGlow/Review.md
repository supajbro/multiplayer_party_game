# Healing glow visual review

Implemented a saved, editable healing aura for all three healing items. Reference: the generated green-glow concept and the default Couch Guy from `Artifacts/UIReview/CharacterSelectionImplementation/Pass01/Customise-couch-guy.png`.

The saved prefabs are `Assets/_Project/Prefabs/VFX/Healing/HealingUseGlow.prefab` and `HealingCompleteGlow.prefab`. They contain a camera-facing soft aura, a horizontal ground pool, and a green point light with shadows disabled. Two quads and one light replace the old healing particles. No runtime hierarchy building, texture generation, or material instantiation. Material property blocks animate the colour/intensity. Colour, pulse, intensity, ground intensity, fade-in and completion timing are Inspector settings; mesh size and light position/range are editable in the prefab.

HealingItem continues to use its existing replicated start/cancel state and completion observer RPC. New glow prefabs align to the player root, while other/custom effect types retain the existing anchor behaviour. Item settings change only their two effect references; audio, duration, prices and healing percentages are preserved. Player prefab assets are not modified by this task.

## Actual Unity render passes

All screenshots were rendered by Unity 6000.3.11f1 in graphics-capable headless batch mode in `Temp/MediumCouchesAuthoring`, using a freshly staged copy of the current player and its asset dependencies. No interactive Editor was used. These are studio captures of the saved player/effect prefabs using the actual `HealingGlow.Present` method, not a live network game or generated concept art.

| Pass | Finding and correction |
| --- | --- |
| Pass01 | Aura too broad, shell light excessive, capture showed the rear. Tightened aura around body, reduced strength, corrected camera. |
| Pass02 | Halo readable on dark background but too faint on bright ground; shell light behind body. Strengthened green and moved light in front. Preview lacked runtime CRT initialization, so initialized the existing face display only in the unsaved preview scene. |
| Pass03 | Happy cyan face and bright-background feedback readable, but front light washed too much of the white shell green. Reduced light intensity and moved it toward one side. |
| Pass04 | White shell better preserved. Completion end frame revealed residual glow: corrected the completion fade to use normalized time with Mathf.SmoothStep. |
| Pass05 | Final verification: completion at 0.7 seconds fully clears both aura and lighting; active healing stays green with a clear cyan face. No further visual correction identified. |

Final evidence in `Pass05`: `Healing.png` (1920x1080), `Healing-Bright.png`, `Completed.png` (0.2 seconds), `Completion-Faded.png` (0.7 seconds), `Healing-Start.png` (zero intensity), `Healing-720p.png` (1280x720), `Healing-Ultrawide.png` (2560x1080), `Healing-4x3.png` (1440x1080), and `Healing-High.png` (higher camera angle). The default saved player floats above its root; the ground pool stays at root ground level rather than being raised under the ring for the studio screenshot.

The concept's exact silhouette rim is interpreted as a soft surrounding aura plus shell bounce light. Unlike the concept, this does not add volumetric wisps or alter the character's surface shader. On very bright surfaces the surrounding additive halo is naturally less visible, while the green shell light remains visible.

## Validation and limits

Unity compilation and shader checks completed with exit code 0; five rendered passes were completed. Final saved assets were copied with GUIDs intact from the validation project. Diff whitespace checks passed for the changed runtime files, shader and healing settings. The capture harness samples the runtime presentation at fixed times; it does not simulate network gameplay. Full multiplayer, cancellation under live networking, and GPU/performance profiling were not run. No HUD layouts or navigation were changed.

To capture again: stage the current assets with `py Tools/stage_healing_glow.py`, then run `Tools/run-healing-glow.ps1 Capture <pass-folder>`. Author and Refine modes are explicit asset edits; Capture does not author or retune prefabs. Do not copy older staged player prefabs back into the main project.
