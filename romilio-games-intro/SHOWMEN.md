# Showmen Games intro

Composition: `ShowmenGamesIntro` — 1920×1080, 30 fps, 150 frames / 5 seconds. Silent.

The source artwork is preserved in `public/showmen/reference.png`. All visible lettering comes from the original raster pixels; no font or generated lettering is used. Geometry and framing stay fixed at the reference's original 16:9 layout. The original 1280×720 artwork is upscaled to the requested delivery resolution.

`src/ShowmenGamesIntro.tsx` contains the complete composition and registration. `src/Root.tsx` adds its registration without altering other compositions. Copy the component plus `public/showmen/` to reuse it in another Remotion project.

`scripts/showmen-extract.ps1` extracts original RGB title/GAMES layers and luminance-weighted surface and specular alpha maps. These response masks retain the photographed bevels rather than filling the letters with flat white. The extraneous flare outside the N is excluded. Extraction is an offline asset preparation step, never required while previewing or rendering.

The animation uses frame-derived SVG illumination fields, a broad cool reflection, a narrower bevel response, and restrained bloom. Ambient exposure remains after the specular reflection passes. GAMES fades from 2–3 seconds with a small reflection. All values settle by frame 90; frames 90–149 hold the same image. No CSS animations, randomness, geometry animation, particles or added lens flares.

Preview (from this directory):

```powershell
.\node_modules\.bin\remotion.cmd studio --no-open
```

Open `http://localhost:3000/ShowmenGamesIntro` (or the port printed by Studio).

Render:

```powershell
.\node_modules\.bin\remotion.cmd render ShowmenGamesIntro out/ShowmenGamesIntro.mp4 --codec=h264 --crf=14 --pixel-format=yuv420p --concurrency=4
```

Review frames are saved in `out/showmen-checks/`.
