# Join Game implementation — iteration 5 concept

Implemented the approved `Artifacts/UIReview/JoinGameConcepts-2026-12-10/05-refined-browser-recommended.png` in the existing saved Unity UGUI assets. All captures are actual Unity 6000.3.11f1 batch Play-mode renders; no interactive Editor or live Editor integration was used.

## Saved assets and behavior

- `Assets/_Project/Prefabs/UI/DepotMenu/JoinScreen.prefab`: compact header, game count, aligned host/crew/action headings, scrolling row viewport, Refresh/Host Game controls, distinct empty/search/offline/error presentation, and local robot identity. Serialized layout, text/font references and colors remain editable.
- `Assets/_Project/Prefabs/UI/DepotMenu/DepotLobbyRow.prefab`: bounded host-name ellipsis, separate crew/action columns, readable Join/Full controls, subtle rim/depth, and optional focused-action styling.
- `Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab`: serialized Join presentation bindings, logo/preview settings, existing cyan ring material reference, and per-character scale multipliers. Existing prefab GUIDs, scene references and control callbacks are retained.
- `DepotMenuController.cs`: saved preview anchor/scale support, count and service-state presentation, restoration of shared chrome/material when leaving Join, first joinable-row selection on opening, and complete-row visibility after selection/viewport changes. The original Steam discovery/join pathways are retained.
- `DepotMenuButton.cs`: optional amber focus styling used by lobby-row actions, including exclusive selected-row highlight. Buttons without that optional reference retain their existing behavior.
- `DepotLobbyRow.cs`: explicit bound full-state tracking and availability updates, retaining its existing join callback.

No runtime hierarchy reconstruction was added. The existing browser instantiates the saved row prefab for results. New UI elements were authored explicitly in batch mode and saved in project-owned prefab files. No automatic import/reload/Play-mode builders were introduced.

## Actual rendered iteration passes

| Pass | Evidence | Findings and corrections |
| --- | --- | --- |
| 1 | `Pass01/JoinGame-populated.png`, `JoinGame-offline.png` | Composition and preview clearance were close to the concept. Join text exceeded its inherited label rectangle, the borders were too dark, and the empty panel lacked its renderer. This diagnostic run failed text-fit validation and was not installed. |
| 2 | `Pass02/JoinGame-populated.png`, `JoinGame-1440x1080.png`, `JoinGame-offline.png` | Expanded Join label bounds; separated rim/shadow components; saved the missing CanvasRenderer. Text-fit and initial 1080p/4:3 clearance checks passed. Cyan ring and count spacing still differed from the reference. |
| 3 | `Pass03/JoinGame-populated.png` and state captures | Used the existing bright cyan ring material for Join and tightened heading/count spacing. The extended browser audit caught a selected last row remaining partly outside a resized viewport. |
| 4 | `Pass04/JoinGame-scrolled-list.png`, `JoinGame-robot-couch-guy.png` | Fixed complete-row scrolling after viewport changes, stopped inertia for focus jumps, and ensured exclusive row focus. Long-list checks passed. Testing all robot choices exposed Couch Guy exceeding the right screen edge at Wheelie's scale. |
| 5 | `Pass05/JoinGame-final.png`, `JoinGame-robot-couch-guy-4x3.png`, `JoinGame-robot-hover-delivery-4x3.png` | Added saved per-character preview multipliers for the wider robots, preserving Wheelie's concept size. All final automated checks pass and captures were visually inspected. |

## Final validation

`Pass05/Validation.txt`: **256 passed checks, zero failures**. Unity compilation and the final batch process completed successfully.

Rendered 1920×1080, 1280×720, 2560×1080 and 1440×1080. Checks cover complete preview bounds versus the list, header, identity text and screen edges; host/crew/action separation; label fit; all four visible rows; long-name ellipsis; disabled Full state; a bound row's submit callback; navigation past Full rows; a twelve-row scrolling list; gamepad prompts; focused/pressed appearance; offline, empty, searching, joining and error states; all three robot choices at 1080p and 4:3; paused back navigation; and Home/Host/Customise regressions.

`JoinGame-Implemented.png` is the final 1920×1080 screenshot, also retained as `Pass05/JoinGame-final.png`. The screenshot displays sample roster data bound to the actual saved row prefab. `Pass05/JoinGame-offline.png` captures the actual service-unavailable batch state.

## Adaptations and limits

The implementation uses the actual saved robot models, materials, shared fonts and background, so generated model details and lighting are not reproduced literally. Wider robots use smaller configurable preview multipliers to preserve clearance. Body/support text uses the project's regular Barlow font. Long host names are naturally truncated to the available text rectangle rather than hard-coded to the example's exact ellipsis position.

Populated lists and error/progress variants in this isolated run are presentation fixtures; no live Steam discovery, remote lobby join or two-account session test was performed. Their existing transport callbacks remain in place. No profiler trace was recorded; structural review confirms saved row instantiation, cached preview/viewport work and no new per-frame material creation or hierarchy building. The existing shared menu feedback loop updates colors only when changed.

The isolated capture project emits existing unrelated search-index/house-wrapper/traffic diagnostic messages. Those assets were not copied back. Authored/captured inputs were synchronized from the current source project. Unity empty-field trailing whitespace was removed from the three affected prefabs after capture; no serialized values changed in that cleanup.

## Reproduction

`Tools/run-join-game-concept.ps1 Validate -ReviewPass <new-directory>` stages current menu inputs into the existing ignored `.utmp/depot-menu-unity` project and runs the full review. Unity licensing and graphics support are required. `Iterate` explicitly authors, renders and validates, then copies only the three affected prefabs back on success; it must not be used merely to capture Inspector customizations. `Capture` performs the shorter presentation review without authoring. Authoring tools are stored under Tools and run only when explicitly invoked.
