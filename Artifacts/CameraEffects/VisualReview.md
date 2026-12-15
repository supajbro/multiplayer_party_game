# Camera effects visual review

The existing shared settings menu governs the new controls: navy backing, cream Barlow text, cyan focus and amber Apply action. Existing robot/depot assets govern the camera fixture. No replacement artwork was introduced.

## Pass 01

Rendered the saved settings prefab at 1920×1080, 1280×720, 1440×1080 and 2560×1080, plus 120% settings text at 720p. Both controls fit without clipping or shrinking labels. Inspection identified fixture errors: inactive tabs incorrectly retained selected markers, and the world camera faced the depot's rear wall. Camera spring/limits/aim restoration checks passed.

## Pass 02

Corrected the fixture to use `ShowTab` with an initialized draft/open snapshot, and placed the camera in the saved depot interior. Reviewed the large-text controls and explosion pose. Only Gameplay now appears selected; settings remain readable and camera offsets preserve the framing. The plain settings backdrop was insufficient for gameplay-background contrast review.

## Pass 03

Added the preceding actual Unity-rendered depot image behind the settings scrim. Inspected large text at 720p, the landing midpoint, and the recovered camera pose. The opaque panel maintains text contrast over the detailed scene; the new controls fit, and the landing response remains small. Captured rest, landing midpoint, explosion midpoint, recovery and delivery midpoint using the runtime spring/application methods and saved player/depot assets.

These are controlled rendered fixtures, not an end-to-end gameplay recording. Spring settling is also checked numerically at 30, 60 and 144 Hz and a long frame interval. Separate real FishNet host/guest checks verify owner-only runtime movement, damage RPC feedback, distance falloff, cooldown, FOV/comfort controls, reset and pooled despawn. Final subjective strength/timing still benefits from human playtesting.

The final network log contains an unrelated Unity Editor SearchDatabase startup indexing exception; all camera probe assertions passed. No interactive Unity Editor was opened or controlled.
