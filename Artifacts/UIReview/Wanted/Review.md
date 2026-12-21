# Wanted HUD review

Headless Unity 6000.3.11f1, isolated project, saved PlayerWeaponHud prefab and Barlow Semi Condensed Bold Italic. Compared with the existing cash display and Couch Guys visor palette. No external concept supplied.

Each Pass01 through Pass03 folder contains WantedDispatch.png (1920×1080), WantedChase.png (1280×720), WantedSearch.png (1440×1080 with vehicle health enabled) and WantedEnd.png (2560×1080). These are HUD previews over flat backgrounds.

1. The label rendered but the stars were missing. Added serialized CanvasRenderer components and enabled edit-time rendering of the star graphic.
2. Stars appeared. At 720p their tips nearly touched, and the all-green escape state implied maximum heat. Reduced the icons from 29 to 26 units, tightened the gap under the currency panel by 8 units and changed the escape display to zero active stars.
3. All four states fit without overlap. The escape message is green with three dim stars. The search label distinguishes that state without relying on the alternating colors.

The panel accepts no pointer input and adds no navigation. Full multiplayer sessions, live audio balance, moving gameplay backgrounds and performance profiling were outside the isolated preview checks.

Additional edge checks in Pass03 at 1920×1080 cover the alternate search color phase (WantedFlash.png) and a three-star dispatch interrupting an escape notice (WantedRealert.png). Both were driven directly through the view in the preview scene.
