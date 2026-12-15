# Pillow speed boost

Jumping pillows now use the saved `Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab` reward. The existing server check interval, rarity, surface placement, obstruction checks, one-reward limit, cleanup and 90-second pickup lifetime are retained. WheelieRewardCube remains available for other uses but is no longer assigned to the pillow.

Only a living, connected human player in the same scene can collect the orb. The server grants the boost and despawns the pickup. Recollection refreshes the duration rather than multiplying the effect. Death clears the boost.

`PlayerSpeedBoost` on the saved player prefabs references the shared `Assets/_Project/Settings/PlayerSpeedBoostSettings.asset` ScriptableObject. It exposes duration (180 seconds / three minutes), movement multiplier (2) and jump-height multiplier (2). Edit that asset in the Inspector to tune all player prefabs together. The boost multiplies final player walking/sprinting/carrying speed without changing the base Inspector settings. Jump launch velocity uses the square root of the height multiplier, preserving gravity and producing twice the jump height.

The couch controller applies the average attached carrier bonus to its configured cargo speed and speed cap. This covers all carrier-count settings, sprint, exhaustion and sled cargo. A solo boosted carrier or an entirely boosted crew gets 2x speed. A boosted/unboosted pair gets 1.5x shared cargo speed, following the existing sprint cooperation rule.

The orb uses a red material with the same `VFX/Magnetic Hoverboard Plasma` shader as the hoverboard AOE bullet, under the project's Univeral FX Shader package. The saved sphere, trigger, material and bobbing settings remain editable.

`PlayerWeaponHud.prefab` contains a saved `Hotbar/SpeedBoost` indicator to the right of the item slots. Its red clockwise radial fill shows remaining duration, with a `2x` label. It hides on expiry; the timer continues during vehicle use. All UI references are serialized. No runtime hierarchy builder or automatic prefab regeneration is used.

Visual evidence and validation results are recorded in `Artifacts/UIReview/SpeedBoost/Review.md`.

## Replicated lightning presentation

`Assets/_Project/Prefabs/VFX/PlayerSpeedBoostVFX.prefab` is nested in the three saved player prefabs. Its `PlayerSpeedBoostVfx` component reads the existing replicated remaining boost time and health on every client, including observers and late joiners. It does not require ownership or a pickup RPC. Dedicated servers leave the renderer disabled. Death, expiry, disable and despawn clear the presentation; recollection keeps the current animation running.

The URP unlit shader animates a saved 378-vertex mesh in one transparent draw per visible boosted player. Twelve short jagged dashes travel along three staggered paths at different heights, inclinations, speeds and directions. Seeds regenerate lengths and shapes at 13 Hz. Three weaker velocity-driven streaks fade out at rest while the orbits continue. No particle positions are replicated, no runtime hierarchy is constructed, and no material is instantiated per player. Renderer properties are applied using a cached MaterialPropertyBlock.

Colour, white-red core, intensity, orbit speed, radius, height, centre, density (1–18 dashes), width, length, regeneration rate and trail strength/length are editable on the saved VFX prefab. The gameplay duration and multipliers remain in `Assets/_Project/Settings/PlayerSpeedBoostSettings.asset`.

The supplied red lightning concept governs the effect, adapted around the actual white/cyan Couch Guys robot. Three rendered iteration passes and final screenshots are under `Artifacts/SpeedBoostVFX/`.
