# Hold Space to give up

Implemented in the saved PlayerWeaponHud prefab. The existing dark panel, robot icon, cream type and amber state treatment follow the approved two-state concept. The panel remains above the center aiming area; it grows vertically to make room for the new footer rather than shrinking existing status text.

- Hold Space while downed: server-owned respawn countdown consumes 4 seconds per second. Release: normal speed, retaining elapsed time.
- A short owner-only heartbeat lease bounds acceleration if a release is lost or the owner disconnects. Menus, lost focus, disabled input and paused time do not submit a held request.
- Teammate revival takes priority and pauses the countdown. The give-up key hides while being revived.
- Holding uses 3.4 bounces per second versus the normal 0.85 pulse, with a 4-unit vertical bounce and 2% scale pulse. Releasing clears vertical bounce immediately and restores normal frequency (or the existing final-five-second urgency).
- Reduced Motion removes motion while preserving pressed-key/status feedback and 4x gameplay timing.
- References, text, colors and animation values are serialized; the footer hierarchy is saved, with no runtime reconstruction.

## Visual passes

1. Pass01: actual Unity 1920x1080 renders of normal, held, released and reviving states. Footer regular weight was visibly lighter than the reference; the idle key lacked a clear outline.
2. Pass02: added key outline, bold Space/action labels, and increased the supporting hint to 20 units. Re-rendered all four states. The reviving state exposed an off-center footer after the key disappeared and repeated the paused-countdown explanation.
3. Pass03: centered the keyless revive message and replaced the repeated hint with teammate assistance copy. Verified normal/held/released/reviving/returning/reduced-motion states. Inspected 1920x1080, 1280x720, 2560x1080 and 1440x1080 screenshots. No text overflow or panel clipping. Captured eight bounce phases. Rendered the actual current panel over previously captured bright/dark Unity house scenery for contrast checks (Backdrop-Active and Backdrop-Dark); these are backdrop composition tests, not a newly played session. Reference proportions were adapted to the original 560-unit panel rather than expanding both concept panels to fill the screen.

Final screenshots are in Pass03/. checks.txt contains motion assertions. gameplay-checks.txt contains headless server timing checks. asset-checks.txt confirms GUID/fileID/reference preservation and unchanged unrelated HUD objects. runtime-compile.txt confirms a successful compile of all current runtime sources against installed Unity/FishNet assemblies; pre-existing field warnings were suppressed in that final compile.

## Validation limits

The isolated graphics-capable Unity batch project rendered the saved panel and runtime presenter. The isolated full-runtime Unity project compiled through FishNet weaving and tested normal/4x/released/repeated holds, lease expiry, revive pause/resume, living/AI guards and elapsed deadlines. No interactive Editor was opened. A live host/remote-client keyboard playtest, full busy gameplay HUD session and runtime profiler capture were not run. The requested binding is keyboard Space; no gamepad give-up binding was added.

The explicit batch helpers are Tools/stage_give_up_hud.py and Tools/run-give-up-hud.ps1. They use the existing cached isolated capture/validation projects; they never rebuild project assets automatically. Author only modifies the isolated panel; --install copies only that subtree into the saved project HUD.
