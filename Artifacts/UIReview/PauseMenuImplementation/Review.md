# Pause menu implementation

Approved reference: `Artifacts/PauseMenu/LeftEntryConcept/Pass03-Final.png`, adapted by adding Settings between Resume and Exit Game. Main-menu font/button assets govern actual typography and shape.

Saved editable prefab: `Assets/_Project/Prefabs/UI/PauseMenu.prefab`. Its GUID `48d111ada58dc004293ba6869e5ae0f6` and SessionMenuView file ID `136` are retained, preserving solo and Steam bootstrap references. The old asset path was moved, not duplicated. Game-over assets were not migrated.

The prefab contains the title, all three buttons, focus decoration, input module, contrast scrim, and content group. Runtime code animates saved objects and applies selection; it does not construct the hierarchy. Settings is interactable/selectable with no callback. Resume and Exit Game retain their controller binding. Escape and gamepad Start toggle pause; gamepad B closes it when open.

Inspector-editable fields include content/opacity references, Settings button, entrance/fade durations, offscreen padding, gradient stops, button labels, fonts, navigation, colors and dimensions. Default entrance is 280 ms, cubic ease-out, from fully offscreen left. Reduced motion uses a 120 ms fade without translation. Closing retains immediate resume behavior. All transitions use unscaled time.

The old session-menu installer no longer registers on reload/import. Explicit installation preserves an existing pause prefab and cannot recreate it using the legacy style.

## Actual Unity visual passes

1. Pass01: authored and rendered the saved prefab using the real main-menu button/font assets. Found focus-pointer vertical misalignment, asymmetric label padding and grey-looking scrim. Fixed these for Pass02. An elapsed-time reopening assertion was unreliable under slow batch updates; replaced it with immediate start-position and separate completion checks.
2. Pass02: confirmed pointer/text alignment and darker scrim. Inspected entrance-start screenshot: proportional left anchoring left a button strip onscreen at t=0. Corrected the runtime entrance-distance calculation to include parent width times anchor offset.
3. Pass03: confirmed fully offscreen start, intermediate movement and final settled menu; checked Settings and Exit focus and reduced-motion renders. Reviewed 4:3 composition and final focus captures. Actual Barlow typography differs from the generated approximation intentionally. The third button expands the group downward while keeping all controls inside the safe area.

Each pass rendered 1920x1080, 1280x720, 1440x1080 and 2560x1080. Final screenshots and validation results are in `Pass03/`. The actual UI prefab was rendered over a previously captured gameplay photograph in a capture-only scene; this was not a fresh live network session. Background dimming is implemented; the generated reference's background blur is not added as a new gameplay post-process.

## Verification

- Unity 6000.3.11f1 graphics-capable headless authoring, Play-mode review and Edit-mode tests.
- All six SessionMenuTests passed (`Pass03/SessionMenuTests.xml`). Both transport references resolve, both saved session menus retain their controls, Settings navigation/callback state is correct, and local pause input suppression/time-scale behavior is retained.
- Runtime entrance completes with timeScale zero; initial Resume selection, directional navigation to Settings/Exit, inert Settings click, rapid reopening, offscreen initial position and reduced motion passed (`Pass03/Validation.txt`).
- No missing saved components; all action bounds passed safe-area checks across four sizes. Final source/staged asset hashes recorded in `SourceIntegrity.json`.
- Physical controller interaction, live two-account multiplayer, a standalone player build and GPU profiling were not run. Batch captures exercised saved focus navigation through EventSystem events. Logs contain unrelated project/TMP shutdown messages; test and review processes completed successfully.

## Reproduction

`Tools/Unity/ImplementPauseMenu.cs` and `Tools/run-pause-menu.ps1` are explicit non-interactive author/review helpers for the existing `.utmp/depot-menu-unity` staging project. Review loads the saved asset; Author intentionally reconstructs only that staged asset and is not required to edit or use the installed prefab. Copy current source inputs into the stage before rerunning. No stage-wide copy-back should be performed.
