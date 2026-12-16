# Suburbs soft cumulus sky

The suburbs gameplay region now references the saved material `Assets/_Project/Materials/Environment/SuburbsSoftCumulusSky.mat`. Its shader is `Assets/_Project/Shaders/SuburbsSoftCumulusSky.shader`. The former cartoon material and the original static cubemap are retained for comparison.

The visual target is `Artifacts/SuburbsSkybox/Concepts/Suburbs_Soft_Cumulus_Concept.png`: irregular connected cumulus, softly shaded volume, warm sunlit tops, blue-grey undersides and open azure sky above the existing suburbs. Actual Unity renders are under `Artifacts/SuburbsSkybox/SoftCumulus/`; the finished 1920×1080 neighbourhood screenshot is `Artifacts/SuburbsSkybox/Suburbs_Soft_Cumulus_Complete.png`.

## Inspector settings

| Material setting | Effect |
| --- | --- |
| Authored cloud panorama | Saved RGBA cloud artwork; retains detailed shading and feathered alpha |
| Blue overhead / Blue horizon / Below horizon | Sky gradient independently of region lighting |
| Cloud colour tint / brightness / volume contrast | Tune the baked cloud tones |
| Cloud opacity | Main cloud coverage |
| Cloud distribution wraps | One or two wraps; the approved preset uses two to preserve the art's cloud proportions |
| Cloud starting rotation | Reframe the initial cloud composition in world degrees |
| Cloud drift | World turns per scaled second; default `0.00015`, about 0.054 degrees/second; zero stops all drift |
| Cloud vertical sizing | Higher values reduce the clouds' angular height |
| Cloud vertical placement | Higher values lower the formations |
| Distant cloud haze | Faint smaller formations near the horizon, drifting at 30% of the main angular speed |
| Sky exposure | Overall sky brightness |

The four authored groups repeat over two half-domes; this is a deliberate texture-reuse tradeoff. The upper and lower texture margins are transparent and guarded in the shader, so the cloud layer clears the poles. Longitude derivatives are corrected before mip sampling to avoid a blurred stripe at the meridian. The cloud layer uses repeat U/clamp V. The sky is independent of camera translation.

## Runtime cost and asset authoring

One skybox pass, two filtered samples of a single texture per visible sky pixel. No cloud GameObjects, raymarching, runtime noise loops, custom runtime components, per-frame C# material updates, allocations, dynamic ambient updates or reflection recapture loops were added. Existing ambient lighting, fog, region settings and scene/prefab customizations are preserved apart from the region's sky material reference.

Unity imports the cloud artwork at 4096×1024 with BC7 compression, mipmaps, sRGB colour and alpha colour dilation. CPU readability is disabled. Its compressed mip payload is approximately 5.33 MiB; the Editor's runtime texture-memory measurement is 11,185,824 bytes, within the validation budget of 12 MiB. The original 2172×724 PNG remains editable on disk. Power-of-two import sizing prevents an uncompressed non-power-of-two fallback.

The cloud layer was authored with the built-in image-generation tool from the approved concept. Scenario MCP was unavailable, and no Scenario connector was returned by the plugin directory. Prompt provenance is recorded in `ArtSource/Environment/SuburbsSky/README.md`. The art is a flat RGBA layer with explicit shader projection; it is not used as an unchecked generative 360 panorama. No assets rebuild on import, script reload or Play mode.

## Rendered review, 2026-12-16

All passes used Unity 6000.3.11f1 in an isolated, graphics-capable `-batchmode -force-d3d11` project, with the current saved suburbs region at seed 95123. No interactive Editor or live Editor integration was controlled.

| Pass | Finding | Correction and result |
| --- | --- | --- |
| 01 | Soft cloud shading was present, but the main bank was on the opposite side of the reference, the small bank sat too low, and the 2048×512 import softened internal detail. | Corrected longitude orientation and initial rotation, raised the layer and imported the full source detail into compressed 4096×1024 storage. |
| 02 | The main bank was tall and cropped; haze and tones needed refinement. | Adjusted vertical projection, subtle volume contrast, sky colour and distant opacity. |
| 03 | Mapping the whole flat sheet once around the dome stretched the small cloud bank horizontally. | Used two half-dome wraps with corresponding world rotation/drift scaling and restored suitable vertical proportions. |
| 04 | Rounded billows and cloud depth now read close to the concept. | Inspected the 1080p neighbourhood, 720p, 2560×1080 ultrawide, 1440×1080 4:3, sky-only, cardinal directions, meridian, zenith and below-horizon renders. Saved final evidence in `Pass04`. |

Final checks passed:

- Saved region/material/shader/texture references resolve; suburbs generation succeeds.
- Shader compiles, has one pass, and the cloud texture uses BC7 with the required import settings and memory budget.
- Actual shader-clock animation changes 10.44% of fixed-camera pixels over 8.01 seconds without changing material properties.
- Paused scaled time: 0.000% of pixels change over two real seconds.
- Zero wind: 0.000% of pixels change over two real seconds.

The approved image is concept art; the saved screenshot is an actual Unity render with the region's existing lighting and grading. Texture-resource assertions and the shader structure validate the cost controls. A target-device GPU timing benchmark and a standalone player build were not run. Unity Search logged its existing startup indexing exception during the isolated Play mode transition; capture and all skybox assertions completed successfully.

Re-run `Tools/run-suburbs-sky.ps1` for the non-interactive review harness. It stages current source dependencies and writes renders/report files to `Artifacts/SuburbsSkybox/SoftCumulus`; it does not save changes to scene or prefab assets.
