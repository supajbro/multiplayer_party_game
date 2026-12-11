# Truck HUD concept review

Concept-only deliverable, 12 December 2026. Five sequential imagegen passes, generated with the built-in image tool and inspected visually. These are generated mockups, not rendered Unity validation. No gameplay code or prefab was changed, and no Unity checks were run for this concept work. Images are 1672 x 941 landscape mockups; implementation still requires real Unity resolution/state validation.

## Reference and intent

The supplied suburban truck screenshot governs gameplay context. `Artifacts/PlayerWeaponHud/PlayerWeaponHud-ActiveDeliveries.png` governs the existing HUD composition and ivory shell/navy visor/cyan lighting. `Artifacts/TruckUICurrent/TruckUI.png` documents the current vehicle visibility problem. Project Couch Guys design-system and game-ui-ux skills inform readability and hierarchy.

Keep player health, currency, minimap, objective, active deliveries, weapon readout and interaction prompts visible in vehicle mode. Keep other state-dependent HUD behavior intact, including failure, reward and downed presentation when applicable. Hide only item hotbar/slots and player stamina. Truck telemetry becomes health only: icon, label, fill and percentage, with a health warning at critical values. No speed, fuel, seat display or vehicle-name panel.

## Iteration record and prompt directions

Each pass preserves the previous composition except the targeted changes listed. The first prompt references the supplied screenshot and existing HUD captures; later prompts edit the immediately preceding generated concept. All prompts request a full landscape game concept, readable text, no annotations, no stamina/hotbar, no speed/fuel and preservation of all other pictured player HUD elements.

| Pass | Image | Prompt direction / correction | Visual review |
| --- | --- | --- | --- |
| 1 | [Concept](Pass01/Concept.png) | Restore the complete player HUD in sunny suburban truck gameplay. Add ivory/navy/cyan TRUCK HEALTH, green fill, truck icon and 82% in the space freed by the hotbar. | Composition retains health, deliveries, currency, minimap and weapon readout. Centre housing is overlarge and resembles inventory; exit text needs backing. |
| 2 | [Concept](Pass02/Concept.png) | Reduce centre housing, remove antennas and side ears, retain shell rim and cyan accent. Put E Hold to Exit on a compact navy backing above it. | Less ornamental and improved prompt contrast. Two green bars still need clearer ownership; icon resembles an ordinary wheeled truck. Generated width remains larger than the requested 360 canvas units. |
| 3 | [Normal-health concept](Pass03/Concept.png) | Add PLAYER label inside existing player health shell. Reduce truck capsule further and replace icon with a hover-flatbed silhouette. Keep 82% and visible dark remainder. | Ownership is clearer and icon relates to gameplay vehicle. Use this for normal-state color reference. Numeric fill proportions remain illustrative, not measurement evidence. |
| 4 | [Critical-state concept](Pass04/Concept.png) | Audit critical state at 18%: coral short fill, bright percentage, warning triangle and CRITICAL text inside existing capsule. | Critical state communicates through fill length, number, symbol and text. CRITICAL sits inside the track and competes with fill reading. |
| 5 | [Final critical concept](Pass05/Concept.png) | Move CRITICAL and triangle into header beside TRUCK HEALTH. Leave track free of text, keep short coral fill and 18% beside it. Allow slight width increase for spacing. | Warning and fill are now separate and readable. Existing player HUD stays visible; minimap has no telemetry overlap. Capsule expands slightly for warning text; implementation should reserve this width in both normal and critical states to avoid layout movement. |

The generated scene and asset details drift slightly between passes; use existing project sprites, fonts and gameplay assets in implementation. No claim of exact prefab fidelity, responsive behavior, gamepad behavior or rendered contrast measurement is made.

## Proposed saved-prefab integration

Extend `Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab` and `PlayerWeaponHudView`; add an Inspector-editable TruckHealthPanel child in that saved prefab. Anchor bottom centre in the space freed by Hotbar, on the existing bottom HUD baseline, with the existing interaction prompt above. Use saved authored hierarchy and serialized references for shell, icon, fill, percentage, warning and settings. Keep the normal and critical outer bounds fixed.

The current prefab m_hideInVehicle list includes HealthPanel, StaminaPanel, CurrencyPanel, Hotbar, WeaponPanel, DeliveryPanel, DeliveryDetail and DeliveryFailed. Limit that list to StaminaPanel and Hotbar. Preserve other state-dependent visibility and existing Inspector customization.

Bind the truck-health view to the local player's CurrentTruck and initialize health on entry, update on health changes, and clear on exit or loss of the truck. Show the panel for both driver and passenger. Hoverboard mounting must not show truck health; preserve its intended item/stamina visibility rule separately where necessary. Reuse the actual truck's configured critical-health threshold rather than hardcoding the concept's 18% sample as a threshold.

Retire VehicleHud's separate OnGUI telemetry drawing once the saved HUD binding works. Preserve its interaction-prompt priority and hold behavior. Do not hide weapon information merely because vehicle mode begins. Return the hotbar and stamina to their previous visibility on exit. No runtime hierarchy builder, automatic prefab rewrite or Editor interaction is needed.

Future implementation requires batch-rendered Unity passes and resolution/state checks per `.agents/skills/couch-guys-ui/references/visual-validation.md`; the five concepts here do not satisfy that implementation gate.
