# Speed boost visual and functional review

Reference: the existing saved PlayerWeaponHud weapon housing and the Couch Guys design-system gameplay instruments. No new concept image was supplied. Existing housings, slot positions and Inspector overrides were preserved; only the boost subtree and its two view bindings were added.

All screenshots are actual Unity 6000.3.11f1 batch renders. No interactive Editor or live Editor integration was used.

| Pass | Findings and correction | Evidence |
| --- | --- | --- |
| 1 | Existing circle artwork contained cyan coloring and padding. Red tint suppressed the fill and left an undersized cyan outline. Replace it with an antialiased neutral disk. | `Pass01/SpeedBoost-Full.png` and half/low/empty variants |
| 2 | Neutral disk fixes red radial visibility. The 720p label was small and the circle sat too close to the housing. Increase shell from 48 to 56 canvas units, label from 20 to 24, add 12 units of spacing and give the label a persistent outlined font material. | `Pass02/SpeedBoost-Half.png` and full/low/empty variants |
| 3 | Corrected spacing and label size remain readable at 720p. Full red fill, half radial and final sliver are distinct; expiry removes the complete indicator. Existing shell grouping remains unchanged. The saved red orb renders with the hoverboard plasma shader. | [Full](Pass03/SpeedBoost-Full.png), [half](Pass03/SpeedBoost-Half.png), [low](Pass03/SpeedBoost-Low.png), [expired](Pass03/SpeedBoost-Empty.png), [orb](Pass03/SpeedBoost-Orb.png) |

Resolution/state sweep: 1920x1080 full; 1280x720 half against light backing; 2560x1080 low against dark backing; 1440x1080 expired. These are isolated saved-prefab renders, not full gameplay scene screenshots. No clipping or overlap was found in the changed indicator. The neutral white/graphite shell follows the adjacent instrument family; red and the `2x` label intentionally identify the new powerup.

Functional checks: **6/6 focused Unity EditMode tests passed** (`EditMode.xml`). They cover all three player prefab defaults, countdown depletion/expiry, mixed and fully boosted carrier cooperation, and saved radial bindings/visibility.

The real FishNet host/remote-client probe passed collection by the remote-owned human, server grant, remote replication, refresh without stacking, expiry restoration on both peers and pickup despawn. See `NetworkProbe.txt` and `UnityNetwork.log`. The probe shortened the configured duration to two seconds; the original saved assets used 60 seconds. The current shared settings asset now uses 180 seconds (three minutes).

The final HUD promotion preserved every existing serialized block and appended only the new subtree, parent child reference and view references. The shipped HUD was then loaded by the passing tests.

Limitations: busy gameplay-scene backgrounds, mounted vehicle gameplay captures and allocation/overdraw profiling were not performed. The complete gameplay visual/performance gate remains open for those checks. An unrelated Unity Search indexing exception occurred in the copied validation cache; the network assertions completed successfully. Initial capture attempts encountered licensing and a shared staging-project lock; the final passes and tests ran in `.utmp/speed-boost-validation`.

Settings follow-up: duration is now 180 seconds. All three player prefabs share Assets/_Project/Settings/PlayerSpeedBoostSettings.asset. All 6 focused tests passed again (SettingsEditMode.xml), including shared asset identity, duration, depletion and expiry. No UI layout or artwork changed in this follow-up.
