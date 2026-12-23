# Delivery route HUD review

The reference was the approved gold destination, cyan cargo and faded unrelated delivery hierarchy. Each Pass01 through Pass04 directory contains Unity batch renders of the saved PlayerWeaponHud prefab using the live timer view with sample data.

* Route1920.png shows 1920×1080 truck cargo with a keyboard hint on a bright background.
* Route1280.png shows 1280×720 on foot with one selected job on a dark background. From Pass02 it includes a sample pickup number.
* Route1440.png shows 1440×1080 with five pings sharing the right edge, a critical timer and the gamepad hint.
* Route2560.png shows 2560×1080 truck cargo on a dark background.

1. Pass01 showed the long cycle hint crowding the gold header and overlapping dark diamond geometry on faded markers.
2. Pass02 shortened the control hint and confirmed number visibility beside the pickup key. Hiding the diamond also removed the arrow on unrelated deliveries.
3. Pass03 restored direction, reduced background badge size and increased faded text contrast. Bright backgrounds still revealed the overlapping diamond.
4. Pass04 used a single triangular tip on the saved timer and verified clear direction and separation. The isolated harness checked five badge bounds for overlap at all four resolutions.

Unity batch compilation and targeted editor checks passed for focus changes and countdown rounding, five timer reconstruction at two sizes, selected truck and hover truck slots, a carrying deck rider joining and leaving, pickup/drop, local attachment filtering and navigation cycling. The checks invoked test methods directly with simulated state. These solid-background previews do not cover live host/guest timing, actual driving, busy scenes, hardware inputs or profiling.
