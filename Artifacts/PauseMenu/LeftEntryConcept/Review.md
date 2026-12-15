# Left-entry pause concept

Concept exploration using the Couch Guys UI, game UI/UX and image-generation skills. Governing visual reference: `Artifacts/UIReview/MainMenuPass5/Pass04/MainMenu-final.png`.

User constraints: remove enclosing border/panel, logo and bottom button hints; explore a left entrance. Preserve Resume and Exit Game.

## Passes

1. Open left-aligned composition over a seamless navy gradient. Main-menu amber/slate buttons, cream italic typography and focused-action pointer. Review: heading overpowers buttons and supporting sentence adds unnecessary height.
2. Remove supporting sentence, reduce heading by 20%, narrow buttons by 10%, tighten spacing and vertically center the group. Preserve clear focused Resume action.
   Review: title still feels detached; button shading is softer/glossier than the main-menu reference; gameplay is overly obscured on the right.
3. Move title down toward the actions, flatten amber shading, match secondary button depth, and brighten right-side gameplay while preserving the left contrast scrim. Keep cyan edging only as the existing focused-button treatment, never as an enclosing menu border.
   Final image review: tighter heading/action grouping and clearer depot background achieved; logo, enclosing panel and footer hints remain absent. Generated lettering and button depth are approximations: implementation should reuse the actual font and button assets rather than tracing generated art.

## Proposed motion

- On open, fade the navy scrim in over 120 ms. Move the authored title/button group from fully offscreen left to its saved resting position over 280 ms, easing out without bounce. Keep gameplay camera still.
- Treat the group as one unit, preserving spacing throughout; avoid stagger that delays individual actions.
- Resume is selected immediately. Escape/back can cancel the entrance and close without waiting.
- On close, slide the group left and fade the scrim over 180 ms.
- Use unscaled time so the animation runs while paused. Respect the existing reduced-motion preference with a 100–120 ms opacity transition and no translation.
- Multiplayer presentation must not imply all players' simulation has stopped.

These timings are design proposals, not measured or implemented animation. Images are generated concept art, not Unity captures. No runtime scripts or saved UI prefabs were changed by this concept exploration.

## Generation prompts

Pass 1: reference the prior pause concept and final main menu; replace enclosing panel with open left-third layout, remove logo and bottom tips, use dim depot gameplay and seamless navy scrim, preserve cream Barlow-style title and amber/slate two-action stack.

Pass 2: reference pass 1; remove supporting line, reduce heading 20%, narrow buttons 10%, align title/buttons, tighten spacing, vertically center group; preserve scene and palette.

Pass 3: reference pass 2 and actual main menu; move heading down 30 pixels to reduce the gap, use nearly flat amber and main-menu slate button depth, brighten gameplay on the right by approximately 20% and reduce blur. Keep all removed elements absent and preserve only PAUSED, Resume and Exit Game.
