# Suburbs cartoon sky

Historical first version. The suburbs region now uses the soft cumulus replacement documented in `Documentation/Suburbs_Soft_Cumulus_Sky.md`. The assets and captures below remain available for comparison.

This first version used `Assets/_Project/Materials/Environment/SuburbsCartoonSky.mat`, a saved material with the `Couch Guys/Suburbs Cartoon Sky` shader. The original `SunnyDay_Skybox.mat` remains available.

Adjust the material in the Inspector:

| Setting | Purpose |
| --- | --- |
| Blue overhead / Blue horizon / Below horizon | Sky gradient colours |
| Cloud sunlight / Cloud underside | Warm white puffs and cool shaded bases |
| Cloud repeats around horizon | Whole-number repeats keep the longitude seam closed; higher values give smaller clouds |
| Cloud opacity | Reduce cloud visibility |
| Wind UV per second (XY) | Direction and speed; `(0,0)` stops movement |
| Cloud starting offset (XY) | Reposition the cloud pattern |
| Cloud horizon fade | Hide compressed cloud tiles near the horizon |
| Exposure | Sky brightness independently of scene lighting |

Clouds drift using Unity's shader `_Time.y`, so ordinary game-time pause also pauses them. Longitude mapping keeps the cloud silhouettes upright, whole-number repeats close the wrap seam, and clouds fade out near the poles to avoid pinching. The sky is independent of camera position. It has no runtime authoring, cloud GameObjects, Update callbacks, allocations, physics, cloud shadows, or recurring ambient/reflection captures. Existing region lighting and fog are retained.

The single-pass shader uses one 1024-square linear cloud map sample for each visible sky pixel. The map has mipmaps, compression and repeat wrapping; CPU readability is disabled. The RG channels store coverage and pre-authored underside shading. It performs no runtime noise generation, raymarching or transparency blending.

## Explicit authoring and validation

`Tools/author_suburbs_cloud_map.py` is an optional offline source-art tool; saved assets work without it. Nothing regenerates on import, script reload or Play mode.

Run `Tools/run-suburbs-sky.ps1` to copy current region dependencies into the isolated `Artifacts/SuburbsSkybox/BatchProject` and launch Unity in non-interactive batch mode. It saves the old/new neighbourhood views, sky-only views, horizon/zenith checks and actual Play mode motion frames into `Artifacts/SuburbsSkybox`. The validator checks shader compilation, texture settings, pass count, region generation and pixel changes over eight seconds at a fixed camera. It does not save scene/prefab changes.

Resource assertions and renders validate this skybox's design; they are not a target-device GPU performance benchmark.

## Completed review (2026-12-16)

- Pass 1: compared against the actual static cubemap; identified dense horizon repetition and tilted puffs from planar projection.
- Pass 2: reviewed longitude mapping and fuller shapes; identified inverted silhouettes/shading, oversized clouds and polar distortion.
- Pass 3: corrected vertical orientation, reduced/varied the puffs, corrected seam mip derivatives and faded clouds before the poles. Inspected the rendered neighbourhood, sky-only, zenith and longitude seam views.
- Final validation: shader compiled; the suburbs region resolves the new saved material; region generation passed at seed 95123. Actual Play mode motion changed 5.16% of pixels over 8.01 seconds with the camera and material properties fixed.
- Texture: DXT1, 1024×1024, approximately 683 KiB compressed mip payload; Unity Editor reported 1,399,024 resident bytes. Linear import, repeat wrapping, mipmaps and disabled CPU readability were checked.
- Final screenshot: `Artifacts/SuburbsSkybox/Suburbs_Cartoon_Sky_Complete.png` (1920×1080). Individual review passes and motion frames are saved alongside it.

Unity's Search database logged a startup exception during the isolated Play mode transition; the rendering and motion assertions completed successfully. No interactive Unity Editor was opened or controlled.
