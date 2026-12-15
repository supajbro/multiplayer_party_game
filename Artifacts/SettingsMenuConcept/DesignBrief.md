# Shared settings concept

Governing references: the final Unity-rendered main menu (`Artifacts/UIReview/MainMenuPass5/Pass04/MainMenu-final.png`) and approved left-entry pause concept. Skills: Couch Guys UI, game UI/UX, built-in image generation.

This is concept work only. The existing settings expose Master Volume and Reduced Motion; the tab system and additional options below are proposals requiring implementation.

Use one shared screen and saved preferences from both entry points. Back returns to the invoking menu and restores its focus: main menu or in-game pause. The underlying scene remains behind the same opaque navy panel and dimming layer. Do not start or stop a network session when opening settings.

## Proposed tabs

| Tab | Example content and control type |
| --- | --- |
| Gameplay | Interaction labels and gameplay hints: labeled on/off toggles |
| Video | Display mode, resolution, quality: selectors; VSync: toggle; frame limit: selector |
| Audio | Master, Music, Effects, UI: sliders with percentages; mute when unfocused: toggle; Test Audio: button |
| Controls | Mouse/controller sensitivity: separate sliders; invert Y and vibration: toggles; keyboard/controller bindings: buttons opening binding views |
| Accessibility | Reduced motion, camera shake, high contrast prompts: labeled toggles; UI scale: slider; text size: selector |

These groupings are a design proposal, not a claim that every example is already supported by the game. Unsupported controls should not ship as working settings.

## Layout and behavior

- Rounded navy outer surface, generous padding, cream Barlow heading/body typography. Left tab column and right setting rows. No logo or keyboard-hint footer.
- Selected tab uses cyan focus treatment and a pointer. Amber is reserved for Apply Changes. Row labels align left; controls and percentage values occupy consistent right columns.
- Sliders have a thick readable track, cyan fill, cream handle and numeric value. Toggles pair a check/thumb shape with explicit ON/OFF text. Selectors use chevrons and a readable value. No color-only state.
- Footer actions: Back, Reset Tab, Apply Changes. Reset affects the current tab and requests confirmation; it must not erase unrelated settings.
- Main-menu and pause entry share preferences. Preview volume and accessibility changes; Apply commits the draft. Back with unapplied changes offers Apply / Discard / Cancel. Video mode changes require a revert countdown. These are proposed behaviors for a later implementation; current main-menu settings save immediately.
- Keyboard/gamepad focus moves through tabs, setting rows and footer with modal containment. Restore the invoking control on exit. No decorative element receives focus. Keep 5% safe area, 1920x1080 Expand scaling and scrolling for longer tabs rather than tiny labels.
- Use unscaled time and respect Reduced Motion. A short fade/slide can share pause timing, without delaying access to controls.

## Image-generation prompt summary

Create a 16:9 shared settings mockup using the actual main-menu style: cream Barlow-like text, navy/slate rounded controls, cyan selected-tab treatment, amber Apply action. Large opaque navy panel over a dim teal background; left column shows Gameplay, Video, Audio, Controls and Accessibility. Right side shows consistent setting rows. Accessibility demonstrates labeled ON/OFF toggles, UI scale slider and text-size selector. Footer shows Back, Reset Tab and Apply Changes. No logo, robot showcase, key hints, sci-fi frame or dashboard cards. Built-in image-generation tool; images are concept art, not Unity validation.

Second view: preserve the entire shared shell, select Audio, and use the depot gameplay photograph behind the panel. Show Master 80%, Music 60%, Effects 90% and UI sounds 70% with equal-width sliders and aligned numeric fields; Mute when unfocused ON; Test Audio button on the section heading line. Preserve the same footer and tabs.
