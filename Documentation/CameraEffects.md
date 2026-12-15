# Gameplay camera feedback

`PlayerGameFeel` owns cosmetic camera motion on the saved camera-motion pivot. Weapon effects no longer write the camera transform separately. The controller does not construct any hierarchy at runtime; it uses the existing player prefab references and saved feedback overlay.

## Reactions

- Landing: existing speed-scaled dip and recovery, hover compression and landing sound.
- Couch impacts: the existing server collision reaction RPC produces a distance-weighted camera dip within 12 metres, with a 0.25-second local cooldown to suppress repeated bounces.
- Explosions: rocket and vehicle explosion presentation RPCs produce a directional impulse, fading quadratically with distance. The maximum range is three times the explosion radius. This does not depend on a VFX prefab being assigned.
- Weapons: pistol taps, smaller automatic-rifle impulses, heavier shotgun and rocket-launcher kicks. Per-weapon `CameraShake` still scales the response. The railgun uses a restrained continuous vibration while firing; its existing saved weapon visual already provides charge glow.
- Speed: driving widens FOV by up to four degrees. Fast grapples and active speed boosts also widen it by up to four degrees, based on actual movement. Responses blend smoothly; teleports are rejected. These offsets do not stack.
- Delivery: an accepted delivery within 18 metres produces a 0.8-second eased pullback. Distant deliveries and failed deliveries do not trigger it.
- Damage: existing owner-targeted directional edge flash and kick, now subject to the shared camera-motion limits.

The combined positional offset is limited to 0.08 metres and rotation to three degrees, with no cosmetic roll. Weapon, railgun, grapple, and target-detector rays use the authored camera pose without cosmetic motion. Dispatcher focus suppresses reactions and owns its FOV. Traversal resets and disabling the controller clear pending impulses and restore the authored pivot. Motion blur remains disabled.

## Configuration

Tune `Assets/_Project/Resources/Feedback/GameFeel.asset` in the Inspector. The new **Action camera reactions** section exposes positional/angle limits, weapon/railgun response, couch range/cooldown, explosion strength/range, traversal speed/FOV thresholds, and delivery range/duration/pullback. Existing landing, damage, driving and overlay settings remain available.

The saved shared settings prefab adds **Camera shake** (0–100%) and **Dynamic FOV** (on/off) to Gameplay. They participate in the existing preview, apply, discard and reset behavior. Their preference keys are appended, preserving existing settings IDs. Reduced motion overrides camera reactions, dynamic FOV and speed streaks. Damage direction indicators and gameplay sounds remain available.

## Non-interactive validation

`Tools/run-camera-effects.ps1 Final` synchronizes current sources into the existing isolated `.utmp/depot-menu-unity` project, runs a rendered review, a real FishNet host/remote-owner probe, and the shared-settings EditMode suite. It does not open or control the interactive Editor. `Author` explicitly adds the two controls to the isolated saved settings prefab; no authoring runs automatically. The main project's settings prefab already contains the controls and needs no builder.

Evidence is under `Artifacts/CameraEffects/`. Camera captures exercise the actual spring/application methods against saved depot/player assets; they are controlled presentation fixtures rather than a full multiplayer gameplay recording. The network probe separately exercises ownership, damage RPC feedback, world impulses, comfort preferences and despawn. Human playtesting is still useful for final subjective strength/timing tuning.

Final results: headless Unity compilation passed; 17 camera/asset checks passed; 15 real host/remote-owner checks passed; all 11 shared-settings EditMode tests passed. Three rendered review passes were completed. See `Artifacts/CameraEffects/VisualReview.md` for the changes between passes and the unrelated Editor indexing message in the network log.
