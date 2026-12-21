# Grapple HUD visual review

Reference — ArtSource/UI/GrappleConcept.svg and the saved JetpackGauge and RailgunGauge.

Unity 6000.3.11f1 batch renders of the saved PlayerWeaponHud prefab using PlayerWeaponHudView.PresentWeapon and simulated controller state. Each Pass01 through Pass03 folder contains full frames and matching Detail.png crops. Street and Town use existing game captures as backgrounds. The harness uses a sample reticle. No live network session was run.

| Image | Resolution | State |
| --- | --- | --- |
| Linked.png | 1920×1080 | Linked at 67% above passive jetpack |
| Ready.png | 1920×1080 | Ready at 100% |
| Street.png | 1920×1080 | Low at 17% |
| Town.png | 1920×1080 | Attached at 20% with jetpack |
| Bright.png | 1280×720 | Linked at 100% against pale sky |
| Empty.png | 1440×1080 | Depleted with stale attachment flag |
| Wide.png | 2560×1080 | Last unit of charge displayed as 1% |

1. Pass01/LinkedDetail.png matched the concept spacing. BrightDetail.png lost text contrast and WideDetail.png had no visible fill.
2. Pass02/BrightDetail.png confirmed soft navy backing improved contrast. WideDetail.png still lost minimum fill after the slider updated its layout. The backing extended farther to the left than right.
3. Pass03/WideDetail.png confirmed a visible amber sliver after applying the 5% minimum to the displayed slider. Gameplay charge and numeric readout remain independent of the visual minimum. Shifted the backing right four units. Checked all seven crops for spacing, legibility and clipping. Empty has no fill, and low charge retains the cable while linked. Linked and Town remain separate from jetpack. The hook and six segments retain the concept proportions.

Batch assertions passed for status, charge, cable visibility, cancellation, weapon switching and minimum fill after layout.
