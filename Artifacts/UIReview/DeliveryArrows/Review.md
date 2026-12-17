# Automatic delivery house arrows

Implemented the user's revised reference: a simple coloured downward arrow above each active delivery house, slowly moving up and down. The earlier badge concept was superseded; there are no labels, distances, couch icons, or manual input prompts.

Saved prefab: `Assets/_Project/Prefabs/UI/DeliveryHouseArrow.prefab`.
Configuration: `Assets/_Project/Resources/UI/DeliveryPings.asset`, with a serialized reference to that prefab. DeliveryManager also exposes an optional settings override.

The prefab contains its complete Canvas/arrow hierarchy. Runtime only instantiates it and applies delivery state. Roof clearance, bob amplitude/period, scale, screen size limits, graphic reference, Canvas reference, outline and colour are editable through serialized Inspector fields. Default bob: +/-0.25 metres over 2.8 seconds. The arrow tip stays at least 0.85 metres above the highest house visual bounds. Display height stays between 38 and 56 pixels. Colour comes directly from the existing Easy/Medium/Hard delivery assets.

The existing replicated delivery list drives client presentation. Accepted, CouchSpawned and Transport deliveries show an arrow; completed/failed/removed deliveries clear it. A destination has at most one arrow. Initial client state and region generation request a refresh; region clearing, client shutdown and manager destruction clean up arrows. No arrow network object or new ping RPC is needed. Middle mouse input, manual ping RPC/state, world/map ping presenters and their obsolete saved prefabs were removed. Existing delivery navigation on the map remains.

## Render review

All screenshots below were rendered by Unity 6000.3.11f1 in an isolated batch-mode project using the saved production arrow prefab and saved project house models. These are representative house captures rather than screenshots of a full multiplayer match. The interactive Editor was not controlled.

| Pass | Findings and corrections | Evidence/result |
| --- | --- | --- |
| 01 | Confirmed three coloured down arrows and no marker over the fourth, inactive house. Distant red arrow was smaller than desired; dark outline was thin. Probe background material rendered white, and framing clipped the outer houses. A motion assertion incorrectly sampled an already advanced phase. | [1080p baseline](Pass01/Active-1920x1080.png). Motion assertion failed in the probe; this pass is not reported as a functional success. |
| 02 | Increased the minimum height from 30 to 38 pixels and outline width from 0.055 to 0.07; changed world scale to 0.04 and capped height at 56 pixels. Preserved bob phase when delivery state changes. Corrected the probe phase baseline and ground/road materials. Arrows read clearly at 720p; completion/failure left only the remaining red arrow. | [1080p](Pass02/Active-1920x1080.png), [720p](Pass02/Active-1280x720.png), [resolved](Pass02/Resolved-1920x1080.png), [checks](Pass02/checks.txt). All checks passed. |
| 03 | Corrected Inspector minimum for the world-scale field so its 0.04 default remains editable. Improved capture framing and reduced capture light intensity to retain house detail. Final targeted edge audit: 720p, 1080p, ultrawide, dark backdrop, another 100 metres of viewing distance, behind-camera hiding, bob high/low, and delivery resolution. No remaining arrow clipping or readability issue found in these views. | [1080p](Pass03/Active-1920x1080.png), [720p](Pass03/Active-1280x720.png), [ultrawide](Pass03/Active-2560x1080.png), [dark](Pass03/Dark-1920x1080.png), [distant](Pass03/Distant-1920x1080.png), [bob high](Pass03/Bob-High.png), [bob low](Pass03/Bob-Low.png), [resolved](Pass03/Resolved-1920x1080.png), [checks](Pass03/checks.txt). All checks passed. |

The size bounds were asserted for every rendered arrow. Other checks cover prefab references, tier colours, no text, simultaneous deliveries, instance reuse, duplicate destination handling, completed/failed removal, cleanup, reconstruction from an existing snapshot, smooth bob phase and removal of the old input/RPC.

## Validation limits and rerun

Runtime and probe compilation passed in batch mode. Passes 02 and 03 completed with exit code 0. `git diff --check` passed for the affected existing implementation files. The first probe needed fixes for Unity's editor-script attachment restriction and startup domain reload; the final probe completes synchronously to avoid reload interruption. Unity also logged an unrelated SearchDatabase indexing exception during startup, which did not prevent the completed checks or captures.

Full multiplayer transport/late-join sessions and full-town camera movement were not exercised. The snapshot test invokes the actual production reconciliation with an existing active-delivery snapshot; it is not an end-to-end network test. No full gameplay profiler capture was performed. UI navigation/focus checks do not apply to this passive, non-raycastable world marker.

Rerun from the project root: `./Tools/run-delivery-arrows.ps1 -Pass 03`. This stages only an isolated validation project and runs headless batch rendering. Existing project scenes and unrelated customized assets are not rebuilt.
