# Crew lobby concept review — 2026-12-10

Five sequential concepts generated using built-in image_gen; each output inspected before prompting the next. These are generated reference images, not Unity renders. No prefab, controller, scene or gameplay changes. All five images are 1672 x 941 (approximately 16:9).

References: Artifacts/UIReview/MainMenuPass5/Pass04/MainMenu-final.png; Artifacts/UIReview/HostGamePass5/Pass03/HostGame-final-ready-preview.png; Artifacts/MenuBackdrop/PartyLobby_Host_Runtime.png. Prompts saved in prompts.json.

| Pass | Image | Finding and correction |
| --- | --- | --- |
| 1 | 01-clear-character-bays.png | Removed heavy left sidebar; gave four bays the full width. Whole characters visible. Detached actions and dark disabled primary needed refinement. |
| 2 | 02-footer-and-readable-states.png | Added separate footer, readable disabled Start Game, readiness symbols. Antenna/nameplate gap remained tight and empty slot action felt disconnected. |
| 3 | 03-antenna-clearance-and-open-slot.png | Raised nameplates and reduced preview scale; moved empty-slot invite into body area. Clear silhouettes. Footer controls still misaligned; open-slot label faint. |
| 4 | 04-aligned-actions-and-focus.png | Aligned action buttons, brightened open-slot label, added focus chevron to distinguish focus from host identity. Waiting/empty state reference. |
| 5 | 05-full-crew-recommended.png | Checked concept composition with four occupied bays. Preserved complete bodies, hands, antennas and bases without UI intersections. Active amber Start Game restores primary hierarchy. Recommended final composition, paired with pass 4 for waiting/empty state. |

## Implementation guidance

Use three non-overlapping layout regions: header/nameplates, character preview stage, and footer/actions. Model names and readiness occupy a band below the platform rings and above the footer. Fit each preview from its actual rendered bounds including hands and antennae, with additional padding for animation; do not simply place UI over camera projections. Keep four equal-width bays even with fewer occupants. Preserve the project's existing robot models and shared button/font assets; generated robot depictions are references only.

The concepts request a minimum 40px preview-to-UI gap at reference size; exact geometry and animated bounds are not measured or validated by generated images. Final image has clearly visible gaps by inspection. Do not treat that as runtime collision testing.

At full capacity, disable inviting or show a readable full-crew reason using existing lobby behavior. Preserve host/guest behavior: guest gets Ready/Not ready action in place of host Start Game. Do not infer new game rules from concept copy.

## Limits and required implementation checks

Concept scope only. No new Unity captures, resolution sweeps or gameplay checks were run. A Unity implementation must use saved editable prefabs and non-interactive batch rendering. Verify 1920x1080, 1280x720, 2560x1080 and 1440x1080, long player names, all character choices and animation extremes, full/empty states, host/guest/loading states, and navigation. Complete the project's required 3–5 actual Unity visual passes during implementation. The five concepts do not count as those implementation passes.
