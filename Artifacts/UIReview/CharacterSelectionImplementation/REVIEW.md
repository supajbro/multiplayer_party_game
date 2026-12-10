# Character selection implementation

Implemented the approved `Artifacts/UIReview/CharacterSelectionConcepts-2026-12-10/05-refined-wheelie-recommended.png` in saved, editable Unity UGUI assets. No interactive Unity Editor or live integration was used. All validation screenshots are actual Unity 6000.3.11f1 batch Play-mode renders.

## Delivered changes

- `Assets/_Project/Prefabs/UI/DepotMenu/CustomiseScreen.prefab`: open information column, compact header, three selectable portrait buttons, selected-choice border/check, fixed description area, autosave/index labels, large robot preview, lower Previous/Next controls, amber Done and top Back.
- `Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab`: serialized reference to the saved selection view; original controls, scene bindings and other menu changes retained.
- `Assets/_Project/Scripts/UI/CharacterSelectionView.cs`: serialized portrait choices, presentation settings and selection state. Does not construct a hierarchy or load art dynamically.
- `DepotMenuController.cs`: direct portrait selection uses the existing character catalog and automatic persistence, preserves crew publication and Back/Done flows, and applies/restores selection-specific preview/chrome settings. The old Customise camera travel is retained only for screens without the new saved view.
- `Assets/_Project/Art/UI/CharacterSelection/`: three transparent portraits rendered from actual robot models, with happy CRT expressions initialized explicitly for the still captures. Sprite references are serialized in the saved screen.

The hierarchy is authored explicitly in batch mode and saved. Runtime code switches saved robot variants and applies selection state. No import/reload/Play-mode builders were added. Existing GUIDs and controller references were preserved; the new view has its own stable script GUID.

## Actual visual passes

| Pass | Evidence | Findings and corrections |
| --- | --- | --- |
| 1 | `Pass01/Customise-final.png` and aspect/character captures | Saved layout and functional checks passed. Visual inspection caught uninitialized/half-blinked portrait faces and a small Wheelie portrait. |
| 2 | `Pass02/Customise-final.png` | Initialized the existing CRT face display for authoring captures and framed by the visor. Faces became readable. Hover Delivery used a differently named face renderer and remained too small; Wheelie's antenna was close to the upper-right checkmark. |
| 3 | `Pass03/Customise-final.png`, `Customise-hover-delivery-4x3.png`, `Customise-portrait-focus.png` | Recognized DeliveryFace for matching portrait scale, and moved the small selection check to the upper-left clear area. All final checks passed; final screenshots were visually inspected against the concept. |

## Validation

`Pass03/Validation.txt`: **172 passed checks, zero failures**. Unity compilation and the final author/render process succeeded. Captures cover 1920×1080, 1280×720, 2560×1080 and 1440×1080. All three full-size characters were checked at 1080p and 4:3, with conservative renderer-bound containment and explicit robot-versus-control overlap assertions.

Checks include actual portrait callbacks, automatic persistence in the isolated validation preferences, previous/next wrapping, keyboard direction and submit, distinct saved-selection versus focus presentation, gamepad keycaps, fixed character text regions, top Back/Done, navigation while paused/reduced motion, selection persistence on reopening, and Home/Join/Host regression captures. New portraits use transparent PNG assets, existing models and the saved CRT settings; they are not generated concept art.

`CharacterSelection-Implemented.png` is the final 1920×1080 screenshot, also saved as `Pass03/Customise-final.png`.

## Adaptations and limits

Actual model shapes/lighting and the project's existing logo/font assets replace generated approximations. The selection check is upper-left so it does not overlap Wheelie's antenna. A cream outer border denotes focus on a portrait, while its cyan border/check denotes the selected saved robot. Preview scales, orientation, ring material, anchors, portrait sprites and bindings remain Inspector configurable.

Offline validation did not test live Steam publication or a two-account crew-lobby return; the existing publication callback and lobby-aware Back branch are preserved. No profiler capture or exhaustive animation-extreme sweep was run. Preview geometry uses the existing robot idle presentation and conservative live renderer bounds in the recorded states. No source scenes, unrelated menu prefabs or gameplay assets were copied back from the isolated project. Existing unrelated search-index/house-wrapper/traffic diagnostics in the staged project are outside this task.

Unity's empty-field trailing spaces were removed from the two affected prefabs after capture; no serialized values changed in that cleanup.

## Reproduction

`Tools/run-character-selection.ps1 Capture -ReviewPass <new-directory>` synchronizes current menu inputs to the existing ignored `.utmp/depot-menu-unity` project and captures/checks the saved implementation. Unity graphics and the existing license are required. `Iterate` explicitly authors, renders and validates, then copies back only CustomiseScreen, DepotMenuUI and the portrait assets on success. Do not use authoring modes to capture Inspector customizations. `-RefreshPortraits` explicitly refreshes the portrait images; existing images are otherwise preserved. There are no automatic authoring callbacks.
