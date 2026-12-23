# Pass 03 HUD review

Reference — Artifacts/PlayerWeaponHud/PlayerWeaponHud-RedesignConcept-Pass03.png

Unity 6000.3.11f1 batch captures use the saved HUD in a preview scene with scripted viewport coordinates, inventory and delivery times. The driveway is a project gameplay still. The map texture is a framing fixture. The pickup key marks a simulated interaction point.

- [Pass 1](Pass01/CompactHouse.png) showed truncated seconds, stretched corners, a duplicate preview prompt and [rear timers over the aiming area](Pass01/CompactBehind.png).
- [Pass 2](Pass02/CompactHouse.png) switched to Barlow, adjusted capsule slicing and separated the rear timers horizontally. The selection ring was missing and the health marker blended into grass.
- [Pass 3](Pass03/CompactHouse.png) used the real item sprites with the inset selection ring and added contrast behind the status icons. The single-colour repair item lost interior detail.
- Pass 4 adds internal shading to inventory silhouettes and reserves space for police and currency feedback. The test fixture exercises the actual prompt presenter and saved timer layout.

Live host and guest sessions, controller hardware and performance profiling were outside the staged capture run.
The final staged batch passed the multiple-delivery snapshot and placement checks at all four sizes. Inspected [1920×1080 pickup and house](Pass04/CompactHouse.png), [1280×720 five rear pings](Pass04/CompactBehind.png), [1440×1080 mounted](Pass04/CompactVehicle.png) and [2560×1080 left edge](Pass04/CompactNight.png). Countdown digits are complete, selection is visible and the five rear badges fit above the hotbar. The repair tape icon still looks close to a solid disc at small sizes.
