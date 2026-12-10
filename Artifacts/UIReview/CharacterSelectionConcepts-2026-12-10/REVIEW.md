# Character selection — five concept passes

Created with built-in image_gen. Each output was inspected before prompting the next. These are generated design references, not Unity renders. No prefab or runtime code was changed for this request. Exact prompts are preserved in prompts.json.

## References

- `Artifacts/UIReview/JoinGameImplementation/Pass05/Customise-regression.png`: existing character selection screen and current content.
- `Artifacts/UIReview/JoinGameImplementation/JoinGame-Implemented.png`: redesigned menu styling.
- `Artifacts/UIReview/CrewLobbyImplementation/CrewLobby-Implemented.png`: three existing robot identities.
- `Artifacts/UIReview/JoinGameImplementation/Pass05/JoinGame-robot-couch-guy.png`: actual Couch Guy model reference used in pass 4.
- Existing PlayerCharacters catalog names and descriptions, including its automatic selection-saving behavior.

## Iterations

| Pass | File | Findings and changes |
| --- | --- | --- |
| 1 | 01-large-preview-and-roster.png | Enlarged Wheelie, added visible three-robot portrait choices and clearer action hierarchy. A large left backing panel remained despite the intended open composition. |
| 2 | 02-open-layout-and-thinner-ring.png | Removed enclosing panel and thinned the ring. Header became too small, and the left action did not align with the portrait row. |
| 3 | 03-hover-delivery-and-long-copy.png | Explored Hover Delivery and its longer description in a two-line region. The generator did not fully resolve header/alignment instructions; outstretched hands sat too near side arrows. Generated Hover Delivery details drifted from the actual model and are not a model redesign proposal. |
| 4 | 04-couch-guy-and-clear-navigation.png | Moved Previous/Next beneath the character stage, enlarged header, aligned the left content/Done width, and checked the wider Couch Guy silhouette using an actual model reference. |
| 5 | 05-refined-wheelie-recommended.png | Returned to Wheelie with the refined composition, restored stronger illustrated logo edging, and retained a fixed description band plus the lower navigation controls. Recommended main concept. |

## Recommended layout

Compact CUSTOMISE header and subtitle, an open left information column, three equal portrait choices, selected-choice border/checkmark, character index and autosave text, and a large isolated preview at right. Done is amber with the focus chevron. Previous/Next sit under the preview, leaving hands and antennae unobstructed. The selected portrait's checkmark denotes the saved character, independently of current focus.

The fixed two-line description region is intended to keep portrait tiles and controls stable when names/descriptions change. Portrait tiles propose direct selection of an existing robot; they are a proposed UI control, not an implemented feature. Keep existing automatic saving and return-to-main-menu/crew-lobby behavior during any implementation. No character stats, gameplay abilities, unlocks, skins or shop features are proposed.

## Limits and implementation handoff

Full silhouettes and separation from controls were inspected visually. Numeric clearance targets in the prompts are design intentions; generated pixels are not measured runtime geometry and the final ring-to-button gap is tighter than requested. Exact safe areas, animation bounds, focus/navigation and responsive layout still require Unity validation. These concept passes do not count as implementation render passes.

Use the existing authored Couch Guys logo and actual saved robot models in an implementation; generated portraits/model details are reference art only. Consider capturing portrait assets from those models. Preserve editable saved UGUI prefab geometry and Inspector settings. Validate all three robot choices and actual idle poses at 1920×1080, 1280×720, 2560×1080 and 1440×1080, plus long descriptions, selected-versus-focused distinction, mouse/gamepad navigation and automatic-save feedback. Complete the project's required actual Unity visual iteration gate if implementation is requested.
