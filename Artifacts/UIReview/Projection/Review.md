# Empty crew dock projections

Target supplied by the player was the existing static cyan robot, with animated projection effects confined to vacant bays. Captures use the saved MainMenu and CrewLobbyScreen in an isolated Unity 6000.3.11f1 batch project with offline roster fixtures. It uses the menu validation copy of the gameplay dependencies. Gameplay time is frozen for the motion tests.

- Pass01 caught a Direct3D shader compiler error. Renamed the reserved identifier and reran the sweep. Do not use these frames for appearance.
- [Pass02](Pass02/Frame5.png) showed independent hover but the wide white band washed out the visor. Reduced the band width and scanline amplitude, tinted the highlight cyan and protected the white invite mark.
- [Pass03](Pass03/Frame1.png) restored visor contrast. The bright outlines were losing the moving highlight at 720p. Added a small highlight restricted to cyan regions and guarded edit mode from animation.
- Pass04 uses the final saved assets. Frame0 through Frame7 sample live unscaled time at 1920 by 1080. Still10 and Still11 use Reduced Motion. Wide is 2560 by 1080. Joined is 1440 by 1080 and Reopened is 1280 by 720. Sequence samples the same shader and hover function at fixed times for the 24 fps silent preview. The occupied robot pose is held for that clip.

The existing roster logic enables each saved vacancy. The effect resets the beam when disabled. Lift, period and beam pulse are editable on each VacancyProjection. The shared material controls scanlines, sweep, distortion and flicker. No live Steam or full player build testing. An unrelated Unity Search startup indexing exception occurred in the batch project.
Final batch exit code was 0 with 216 passing checks. The six-second preview is Pass04/Holograms.mp4.
