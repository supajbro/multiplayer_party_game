# Teammate grab review

Each pass contains Unity batch renders of the saved PlayerWeaponHud and SharedSettingsMenu. Grab and Controls filenames use the viewport width. The sizes are 1280×720, 1440×1080, 1920×1080 and 2560×1080. The references were the existing interaction ring, Controls toggles and Couch Guys design system.

- Pass01/Grab1280.png showed the Space label shrinking inside the keycap and white text losing contrast. Pass01/Controls1280.png revealed missing TMP shader includes in the temporary project.
- Pass02/Grab1280.png moved Space into the instruction and used the ring for a percentage. The built-in backing sprite did not resolve. Restoring the staged shader includes made Pass02/Controls1280.png readable and revealed a focus arrow touching the checkbox.
- Pass03/Grab1280.png uses the saved HUD rounded shape for a navy backing. Pass03/Grab1440.png shows controller escape at zero, Grab1920.png shows keyboard escape partway through and Grab2560.png shows full throw charge. Pass03/Controls1280.png separates the arrow and checkmark. All tested sizes passed the settings text overflow checks.

The prompt renders are static states against solid backgrounds. Live action with two separate clients, the debug menu appearance, full controller navigation, in-world animation timing and performance profiling were not visually validated. The runtime report covers the local FishNet host test with a generated navigation floor and saved player and bot prefabs.
