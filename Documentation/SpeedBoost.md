# Pillow speed boost

Jumping pillows now use the saved `Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab` reward. The existing server check interval, rarity, surface placement, obstruction checks, one-reward limit, cleanup and 90-second pickup lifetime are retained. WheelieRewardCube remains available for other uses but is no longer assigned to the pillow.

Only a living, connected human player in the same scene can collect the orb. The server grants the boost and despawns the pickup. Recollection refreshes the duration rather than multiplying the effect. Death clears the boost.

`PlayerSpeedBoost` on the saved player prefabs references the shared `Assets/_Project/Settings/PlayerSpeedBoostSettings.asset` ScriptableObject. It exposes duration (180 seconds / three minutes), movement multiplier (2) and jump-height multiplier (2). Edit that asset in the Inspector to tune all player prefabs together. The boost multiplies final player walking/sprinting/carrying speed without changing the base Inspector settings. Jump launch velocity uses the square root of the height multiplier, preserving gravity and producing twice the jump height.

The couch controller applies the average attached carrier bonus to its configured cargo speed and speed cap. This covers all carrier-count settings, sprint, exhaustion and sled cargo. A solo boosted carrier or an entirely boosted crew gets 2x speed. A boosted/unboosted pair gets 1.5x shared cargo speed, following the existing sprint cooperation rule.

The orb uses a red material with the same `VFX/Magnetic Hoverboard Plasma` shader as the hoverboard AOE bullet, under the project's Univeral FX Shader package. The saved sphere, trigger, material and bobbing settings remain editable.

`PlayerWeaponHud.prefab` contains a saved `Hotbar/SpeedBoost` indicator to the right of the item slots. Its red clockwise radial fill shows remaining duration, with a `2x` label. It hides on expiry; the timer continues during vehicle use. All UI references are serialized. No runtime hierarchy builder or automatic prefab regeneration is used.

Visual evidence and validation results are recorded in `Artifacts/UIReview/SpeedBoost/Review.md`.
