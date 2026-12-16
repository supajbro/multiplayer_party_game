---
name: couch-guys-ui
description: Design, implement, animate, or visually review Couch Guys Unity menus, HUDs, prompts, and UI assets with the project's playful futuristic robot identity. Use for UI changes and art direction in this project, not unrelated gameplay or backend work.
---

# Couch Guys UI

Create polished, futuristic, playful game interfaces that belong beside the Couch Guys robots. Preserve the personality of friendly rounded machines, dark visor surfaces, white shells, cyan energy, and warm cream/amber delivery branding. Gameplay clarity and character appeal must survive the polish.

## Authority and selective loading

1. This skill owns visual identity and art direction. Read [references/design-system.md](references/design-system.md) for the relevant tokens and asset paths before making visual decisions.
2. Load `../game-ui-ux/SKILL.md` for gameplay usability, navigation, layout, scaling, accessibility, or screen flow. Read its supporting layout reference only as needed. Translate engine-neutral advice into the existing Unity architecture; examples for other engines are not implementation instructions here.
3. Load `../ui-ux-pro-max/SKILL.md` only when additional typography, contrast, icon, interaction, or visual-polish guidance is useful. Query a relevant domain instead of loading its data corpus. Its web defaults, font recommendations, palette generators, and stack prescriptions must not replace this project's design system. It has no Unity stack; do not introduce HTML/CSS, browser frameworks, or web animation libraries into the game.

4. When UI work involves skyboxes, 360 panoramas, or environment backdrops, load `../scenario-skyboxes/SKILL.md` and `../scenario/SKILL.md` for the Scenario workflow. Keep the Couch Guys design system as the art-direction authority and follow AGENTS.md for all Unity authoring and validation.

User instructions and AGENTS.md remain authoritative. Keep supplementary skills upstream-compatible; place project decisions here rather than rewriting their content. Do not install their related skills or routers unless the task actually requires them.

## Work within the saved UI architecture

- Inspect the affected saved prefab and its serialized overrides first. Use the asset map to find its view/controller and matching art; avoid rediscovering the whole project. Existing renders document a baseline, not proof that an old implementation meets a new brief.
- Continue with UGUI (`RectTransform`, `CanvasScaler`, `Image`, `Button`, `CanvasGroup`) and existing TextMeshPro/legacy Text bindings. Use TMP for new labels with the existing SDF assets. Do not migrate working legacy Text or replace the UI framework as incidental cleanup.
- Reuse saved depot buttons/panels and HUD housings. Instantiate saved assets and apply state through the existing views/controllers. Expose sprite/font/material references, colors, sizes, animation durations, and layout settings in serialized Inspector fields. Keep prefab/GUID/fileID and scene references valid and preserve custom overrides. Follow AGENTS.md for authoring and prefab storage.
- Preserve `DepotMenuController`/`DepotMenuPage` screen behavior, `DepotMenuButton` interaction feedback, `PartyLobbyView` crew bindings, and `PlayerWeaponHudView` gameplay presentation where relevant. Extend the affected component rather than introducing a second screen/input framework. Keep multiplayer local-player/host/guest state correct.

## Design and interaction requirements

- Use the shared palette, type hierarchy, spacing rhythm, icon treatment, and component families in the design-system reference. Menus may have clean navy panels; gameplay HUDs may have robot-shell housings. Share their identity without forcing identical ornament onto every surface.
- Make primary actions and critical status readable at a glance. Keep reticle and action space clear. Pair state colors with a label, symbol, fill, or shape; never rely on glow or color alone. Use calm, opaque text backing over bright scenery when needed.
- Author responsive anchors/pivots, bounded layout groups and safe-area containers. Preserve the existing 1920×1080 Scale With Screen Size policy unless the requested change warrants another setting. The depot uses Expand mode; its stored match value of 0.5 is inactive in that mode. Its authored Safe Area is a fixed 5% inset, not a dynamic Screen.safeArea implementation. Reflow dense lists/cards at narrow aspects; do not solve clipping by shrinking every label.
- Support mouse, keyboard and gamepad with visible focus, selection on screen open, modal input containment, back/cancel and restored focus. Verify device prompt changes and disabled/loading/empty/error states. Follow existing input modules and actions.
- Make feedback immediate and purposeful: focus light/scale, short press compression, clear confirm sound, readable gain/loss feedback, and eased page transitions. Reuse existing timings and reduced-motion settings; animate paused menus using unscaled time. Avoid looping motion that competes with gameplay or obscures changing values.
- Keep HUD updates state/event driven where supported, initialize values on bind, and unsubscribe cleanly. Avoid per-frame text/layout churn, allocations, material instances, excessive transparent layers or full-screen glow. Keep decorative images non-raycastable and reuse atlases/materials/components. Profile significant animation or shader changes in representative gameplay; preserve required local animation updates.
- Avoid generic website interfaces: no marketing hero sections, navigation bars, dashboard card grids, stock SaaS gradients, tiny web body text or decorative analytics. Build readable game controls, contextual overlays and robot-inspired instruments.

## Completion gate

For every significant UI implementation, read and follow [references/visual-validation.md](references/visual-validation.md): capture actual Unity renders, complete **3–5 visual iteration passes**, identify and correct specific flaws from the previous pass, and compare with supplied reference concepts. Inspect the images rather than treating logs or functional tests as visual validation. Report blocked checks and unfinished passes honestly. Documentation-only work does not require changing or rendering game UI.
