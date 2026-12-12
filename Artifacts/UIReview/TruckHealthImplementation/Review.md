# Truck health implementation

The later [alignment and shader correction](../TruckHealthAlignment/Review.md) supersedes the original panel layout below: the fill is centred, CRITICAL appears above the housing, and the truck reuses the player-health shader/controller.

Implemented in the saved `Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab`. Visual target: `../TruckHudConcept/Revision01/TruckHealth-States.png`, incorporating the user's correction to iteration 5. The new panel has a health track and conditional CRITICAL warning with a triangle. It has no truck icon, title, percentage, speed or fuel. Ivory shell, navy visor and cyan trim use existing sliced sprite assets; the new warning uses the existing Barlow BoldItalic SDF font.

The panel is an editable saved hierarchy, anchored bottom centre at (0, 40), 440 x 100 canvas units. No builder or import hook is required. Its serialized references and fill colours are exposed on PlayerWeaponHudView; child RectTransforms, artwork and warning text can be edited independently. The truck's existing CriticalHealthThreshold controls the warning.

All previously existing prefab object/component blocks are byte-equivalent after newline normalization, except the root's added child reference and additive view bindings. Existing transforms, anchors, sizes, active states, minimap and ammo settings are unchanged. No PLAYER label was added. The new panel draws below the expanded map. Runtime weapon/ammo presentation and interaction prompt behavior are unchanged.

Trucks use a new two-entry m_hideInTruck list: StaminaPanel and Hotbar. The old vehicle list is retained for hoverboards to preserve their existing behavior. Mount exit and mount-type transitions restore the exact previous CanvasGroup alpha/interactivity/raycast state. The health panel binds to the local player's CurrentTruck, initializes on bind/entry, subscribes to synchronized health changes, and unsubscribes on truck changes and HUD release. Both drivers and passengers use CurrentTruck. The separate VehicleHud OnGUI telemetry has been removed; its interaction prompt logic is retained.

## Rendered iteration evidence

All captures are actual Unity 6000.3.11f1 batch renders, not generated concept art. The open interactive Editor was not controlled. An isolated cached project under Temp/RailgunGameplay was refreshed from current source assets and runtime scripts; no staged asset was copied back to the source project.

| Pass | Evidence | Findings and correction |
| --- | --- | --- |
| 1 | [Normal, 1920 x 1080](Pass01/TruckHud-Pass01-Normal.png) | Initial saved panel fits in the freed hotbar area; shell corners are coarse. Critical capture fails its no-text-geometry assertion. Replace the low-resolution rounded shape with the existing higher-resolution sliced circle, explicitly bind Barlow for the warning, and investigate clipping. |
| 2 | [Normal, 1920 x 1080](Pass02/TruckHud-Pass02-Normal.png) | Shell edges are smoother. Filled circle stretches into an ellipse; the warning still fails to generate visible text. Replace the fill with a sliced capsule in a fixed fill area, resizing its anchor width on health changes. |
| 3 | [Saved truck and HUD in batch Play mode](Pass03/Truck-Rendered.png) | Rounded low-health fill now reads correctly. Actual runtime confirms the missing warning is a product text-container issue, not just the preview harness. Increase warning text height, use overflow rather than ellipsis, and correct triangle/mark registration. |
| 4 | [Critical](Pass04/TruckHud-Pass04-Critical.png), [720p](Pass04/TruckHud-Pass04-Critical-720p.png), [4:3 empty](Pass04/TruckHud-Pass04-Critical-4x3.png) | CRITICAL and its mark render correctly; full/empty/threshold and viewport checks pass. Triangle sits too high beside the text; move only the triangle down. Keep all existing HUD positions unchanged. |
| 5 | [Final critical with saved truck](Pass05/Truck-Rendered.png), [720p](Pass05/TruckHud-Pass05-Critical-720p.png), [ultrawide normal](Pass05/TruckHud-Pass05-Normal-Ultrawide.png) | Triangle and text now align. Warning stays above the fill; no title, icon or percentage. Final regression suite passes and actual batch Play mode confirms the corrected saved warning. |

The implementation interprets the generated bevelled shell with existing sliced Unity sprites rather than introducing another raster housing. Both states keep identical bounds and the normal state reserves empty header space, as in the revised concept.

## Verification and limits

Final compile and batch runs succeeded. `Pass05/TruckHud-Pass05-Checks.txt` contains 301 passing assertions across seven captures (many checks repeat per state). Checks cover saved panel initially hidden; exactly two truck-hidden groups; preservation of every other CanvasGroup; repeated entry; restoration of customized previous state; hoverboard-to-truck transition; configured threshold boundary; fill clamping; hiding on exit; absence of truck numeric labels; non-raycastable decoration; and panel framing at 1920 x 1080, 1280 x 720, 2560 x 1080 and 1440 x 1080. Full, partial, critical, threshold and zero-health fixtures are included on flat bright/dark backdrops. Source-only `Tools/validate_truck_health_asset.py` also verifies old prefab blocks, local references and file-ID uniqueness.

The final Play mode image uses the real saved truck and HUD with synthetic road/ground, bright lighting and no active deliveries. Its ammo-off state is a capture fixture, not a product visibility change. The minimap remains in its authored inactive state in this isolated fixture; its existing serialized location and runtime enable rules are unchanged. Preview-scene prompts do not advance their normal animation, so some flat captures retain the prefab's Pick Up Couch sample; the batch Play mode capture correctly shows Hold to Exit.

Not verified: a live networked driver/passenger session, populated busy neighbourhood backgrounds, active delivery rows in the new truck state, controller input in gameplay, large-text settings, or performance profiling. The full representative gameplay visual gate remains incomplete for those cases; the isolated renders and structural assertions do not replace them. No new animation or focusable control was introduced.

The initial sandboxed launch could not access the Unity license; the approved batch launch outside the sandbox succeeded. A later stale build-worker conflict was resolved by restarting only this task's stalled batch process. Neither remains a blocker.

To reproduce the isolated review: refresh with `Tools/stage_truck_ui_capture.py` using a working Python interpreter, copy ReviewTruckHealthHud.cs and CapturePlayerWeaponHud.cs into the stage's Assets/Editor and CaptureTruckHealthGameplay.cs into its Assets, set TRUCK_HUD_PASS=Pass05, then run Unity with `-batchmode -projectPath <stage> -executeMethod ReviewTruckHealthHud.Run -screen-width 1920 -screen-height 1080 -logFile <log>`. The Run method exits itself after the normal batch Play mode capture; do not add -quit or -nographics. The existing cached stage and a valid graphics-capable Unity license are required.
