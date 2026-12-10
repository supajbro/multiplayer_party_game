# Crew lobby implementation — 2026-12-10

Implemented the approved attached concept in the existing saved Unity UGUI assets. Governing reference: `.codex-attachments/1a362e82-90c4-42cd-b1a0-295b5e223f96/6d37c507-42eb-4ed7-b24c-a384cc3fbc0b/1000015873.png`. Shared styling references remain the existing main menu and Host Game prefabs and captures.

## Delivered assets

- `Assets/_Project/Prefabs/UI/DepotMenu/CrewLobbyScreen.prefab`: compact logo/header, four independent player bays, player name/role above the stage, robot identity/readiness below, empty-slot invitation, bottom action row, separator and message region. Existing control and roster bindings retained. Saved title, colors, references, preview regions and geometry remain editable in the Inspector.
- `Assets/_Project/Prefabs/UI/DepotMenu/PartyLobbyStage.prefab`: saved conservative preview envelopes for the existing three robot variants. Stage code positions/scales the saved instances inside each authored preview region. It refits on region/camera changes and keeps scale stable during idle motion.
- `PartyLobbyView.cs`: readiness graphics, empty-slot visibility, host/guest primary presentation, disabled/loading/error styling and focus recovery.
- `DepotMenuController.cs`: crew-specific shared chrome placement, footer service errors and existing lobby-state integration. Leaving the crew page restores the normal menu chrome.
- `PartyLobbyStage.cs`: preview fitting and cached layout. No runtime hierarchy creation or prefab rebuilding.

The root `DepotMenuUI.prefab` was loaded and saved by the explicit batch authoring tool; its final serialized content is unchanged. Home/Host screens, original robot art, background art, prefab GUIDs, scene references and unrelated working changes were preserved.

## Actual Unity visual passes

All screenshots below were captured in Unity 6000.3.11f1 batch Play mode with graphics enabled, using the saved scene/prefabs and actual robot models. No interactive Editor or live Editor integration was used. Rosters are offline presentation fixtures.

| Pass | Evidence | Finding and correction |
| --- | --- | --- |
| 1 | `Pass01/Crew-full-ready.png` | Initial UI rendered, but prefab-preview mesh baking returned invalid robot envelopes and placed previews off-screen. Replaced that calculation with a saved conservative envelope and aligned the title/readiness marks. This was a failed diagnostic pass, not approval evidence. |
| 2 | `Pass02/Crew-full-ready.png` | All three robot types and the fourth occupied bay rendered clear of UI. Robots were undersized. Mesh-baking clearance diagnostics were also unreliable for these rigs; switched verification to live renderer bounds, independent of the saved fitting envelope. |
| 3 | `Pass03/Crew-full-ready.png`, `Crew-1440x1080.png` and other captures | Enlarged robots; functional and renderer-region checks passed. Visual inspection caught a remaining 4:3 defect: labels used fixed top offsets while preview regions used proportional anchors, causing label/body overlap. The passing functional report alone was insufficient. |
| 4 | `Pass04/Crew-full-ready.png`, `Crew-1440x1080.png`, `Crew-long-names-4x3.png` and state captures | Converted nameplate and below-stage label positions to proportional anchors. Added explicit UI-label-versus-preview-region overlap assertions. Final bounds, UI overlap and state checks pass; screenshots inspected against the approved concept. |

## Final verification

`Pass04/Validation.txt` records the full check output. Unity batch compilation and the validation process completed successfully. Captures cover 1920×1080, 1280×720, 2560×1080 and 1440×1080; full crew, empty slot, host alone, 2/3-player capacity, host waiting/ready, guest ready/unready, loading and service-error presentation, long Steam display names, and gamepad prompts. All three robot variants were shown in every slot and sampled through three pose steps, including the 4:3 target. Both conservative live-renderer bounds and UI text rectangles are checked against the reserved stage regions.

The final render is `CrewLobby-Implemented.png` (also `Pass04/Crew-full-ready.png`). `Pass04/Crew-waiting-empty.png` documents inviting/waiting; `Pass04/Crew-guest-not-ready.png` documents guest controls. Home, Host and Customise regression captures are retained. Checks include initial focus, horizontal action navigation, disabling invites at capacity, loading locks, saved hierarchy preservation, input-device prompt switching, paused Customise navigation and shared chrome restoration. Git diff whitespace checks pass after removing Unity's empty-field trailing spaces from the affected prefab.

## Intentional adaptations and limits

The implementation uses the real existing robot meshes, lighting and ring geometry rather than generated robot artwork. Preview size is reduced where necessary to retain clearance at narrow aspects. Invite Friends is disabled at full capacity; the approved concept depicts its general appearance but cannot show its actual runtime interactivity.

Live two-account Steam invitations, network readiness propagation and launching a multiplayer session were not run. Existing callbacks remain in place. Performance was reviewed structurally (cached preview fitting, no new runtime objects); no profiler capture was performed. Pose samples and screen-size sweeps cover the current robot choices, not arbitrary future replacements: update the serialized envelope and repeat clearance validation when changing the models or their animations.

The first sandboxed batch startup could not access the Unity license; subsequent approved batch runs outside the sandbox used the existing license successfully. The isolated capture project also emits existing unrelated search-index/house-wrapper/traffic diagnostic messages; no source scene or unrelated assets were copied back from it.

## Reproduction

`Tools/run-crew-lobby-concept.ps1 Validate -ReviewPass <new-directory>` synchronizes current source menu assets to the existing ignored `.utmp/depot-menu-unity` batch project and runs `Tools/Unity/ReviewCrewLobbyConcept.cs`. It requires the installed Unity license and graphics support. `Author` is an explicit one-off authoring operation and should not be run to capture or validate Inspector customizations. There are no automatic authoring callbacks.
