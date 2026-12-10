# Join Game — five concept passes

Generated using built-in image_gen, inspecting each output before the next prompt. These are concept images, not Unity screenshots or functional browser results. No menu prefab or runtime code was changed for this concept task.

## References

- `Artifacts/UIReview/JoinGameCurrent/JoinGame-current-offline.png`: freshly captured current Unity layout, existing functions and Wheelie identity.
- `Artifacts/UIReview/HostGamePass5/Pass03/HostGame-final-ready-preview.png`: redesigned menu style authority.
- Project Couch Guys UI design system and the established compact crew-header treatment.

## Iterations

| Pass | File | Review |
| --- | --- | --- |
| 1 | 01-browser-and-character-balance.png | Introduced compact header, populated browser and a full-size separate Wheelie preview. Two simultaneous focus highlights and heavy browser frame remained. |
| 2 | 02-single-focus-and-lighter-list.png | Removed the enclosing slab and duplicate focus. Primary focus moved to first Join action. Large vertical gap above the rows and near-black footer buttons remained. |
| 3 | 03-four-rows-and-long-name-review.png | Tightened list spacing, fitted four rows and lightened secondary actions. Long example name was still too close to crew count; Full styling remained brighter than desired. |
| 4 | 04-empty-search-and-host-action.png | Refined the empty-online state: clear result message, retained robot separation, and a single amber Host Game action. This is a state exploration rather than a correction to the populated long-name row. |
| 5 | 05-refined-browser-recommended.png | Returned to populated list, shortened the displayed long name with ellipsis at consistent size, leaving a clear count-column gutter. One focused Join action, secondary Refresh/Host Game, full robot silhouette clear of all UI. Recommended populated composition. |

The generator retained a muted button-shaped Full status despite the final prompt asking for plain text. Full remains explicitly labeled; implementation must disable it and give it a clearly muted treatment. Do not interpret a generated button appearance as evidence of interactivity.

## Intended behavior and limits

Existing browser data only: host name, current/max crew and Join/Full. Example names/counts are illustrative. No proposed ping, region, map, search or filter systems. Game count is derived from the displayed results. Long names should use a bounded text rect and ellipsis, not smaller fonts. Only one action carries focus; actual pointer/gamepad behavior must follow existing menu controls. The robot is the local player's preview, labeled YOUR ROBOT, not a preview of a selected lobby host.

The empty state is online with no public results. Steam-unavailable and searching/joining/error states need distinct truthful copy during implementation; they are not represented by fake populated rows. The primary emphasis on Host Game in the empty concept is a proposal for that state only.

All images are approximately 16:9 concepts. Character, antenna, hand and ring clearance was inspected visually. No exact pixel geometry, animations, gamepad focus or screen-size behavior was validated in Unity. Any implementation must retain editable saved UGUI prefabs and complete the required actual Unity render iterations at 1920×1080, 1280×720, 2560×1080 and 1440×1080. The five concept passes do not replace implementation validation.

Exact prompts are saved in prompts.json. All five outputs are preserved in this directory.
