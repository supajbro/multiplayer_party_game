# Couch Guys design system and asset map

Paths below are relative to the Unity project root. This baseline was inspected on 2026-12-09 from saved prefabs, authoring/controller code, texture assets, fonts, concepts and existing rendered captures. Inspect only the paths relevant to the current task; newer explicit user references take priority. These are design instructions, not a runtime theme asset or authorization to restyle existing UI.

## Visual language

Friendly manufactured toys with practical delivery-depot character: softly rounded white/ivory armor, dark inset visors, graphite joints, cyan powered edges, expressive faces and playful proportions. Translate those into rounded silhouettes, readable inset surfaces, occasional shell trim, strong icon silhouettes and restrained energy accents. Avoid sharp military HUD clutter, photoreal grunge, neon on every edge, and thin technical lettering.

Two existing component families share this identity:

- Depot menus: clean dark navy rounded panels, cream Barlow text, cyan focus border/pointer, amber primary action, 3D crew previews and the Couch Guys logo. Keep character silhouettes and cards visibly associated.
- Gameplay instruments: ivory/silver capsule housings, dark visor interiors, cyan energy trims, green health, and rounded robot-like details. Keep housing decoration subordinate to fill levels, numbers and hotkey labels.

Do not treat the older warmer dispatcher concept and newer cyan HUD shells as competing global redesign mandates. Choose the relevant surface's existing family, then reconcile hierarchy, line weight and semantic colors within the task.

## Palette and semantics

Exact menu colors are present in `Assets/_Project/Scripts/Editor/DepotMenuAuthoring.cs`; readiness colors are in `Assets/_Project/Scripts/UI/PartyLobbyView.cs`. Prefer existing serialized values when editing a customized component.

| Role | Baseline | Use |
| --- | --- | --- |
| Navy | `#142936` | Dark panel/visor backing and dark text on amber |
| Raised surface | `#254151` | Secondary button/panel surface |
| Cream | `#FFF3D8` | Primary text and warm brand connection |
| Cyan | `#59DCFF` | Focus, selected/local identity and energy accents |
| Amber | `#FFBF47` | Primary action, waiting and attention; pair with meaning |
| Ready | `#89E6A5` | Ready/success with explicit status text/icon |
| Error | `#FF8275` | Error text baseline in DepotMenuController; use a readable backing |
| Muted text | `#B4CAD3` | Secondary role labels, never essential low-contrast status |

Shell whites, graphite and more saturated cyan in HUD textures are authored artwork, not flat tints to apply indiscriminately. Green health and cyan stamina are distinct instrument signals. Keep player/team identity separate from warning/success semantics. Confirm contrast on rendered backing; bright glow is not a substitute for text contrast. Target at least 4.5:1 for normal gameplay text and 3:1 for large text/key graphics.

## Typography, spacing and components

- Existing font root: `Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/`. Reuse `BarlowSemiCondensed-Regular SDF.asset` for body and `BarlowSemiCondensed-BoldItalic SDF.asset` for headings/actions. The logo is authored image art, not a font to reconstruct.
- Menu baseline at 1080p: screen title 60, action labels 32–38, supporting text/prompts 26–30 canvas units. Use this hierarchy as a starting point, check actual apparent size at 720p/TV viewing distance, and avoid shrinking critical text to fit. Keep long names, localized text expansion and large text settings readable; grow/reflow containers where supported.
- For new work, use an 8-unit spacing rhythm with 4-unit fine adjustments; typical interior padding 16–24 and section gaps 24–32 at the reference resolution. These are new-work defaults, not claims that every existing offset is quantized. Match adjacent authored components before introducing different dimensions.
- Menu authoring uses 14–16-unit corner radii on several controls. Reuse `DepotActionButton.prefab` and `DepotPanel.prefab` dimensions, borders and depth rather than inventing a separate rounding system. Keep consistent border thickness at final display size.
- Use a clear primary/secondary/disabled/focused distinction. Cyan outlines/pointers signal focus/local ownership; amber identifies the main actionable step. A disabled primary can dim but its reason remains readable. Do not make decoration look interactive.
- Use existing sprites for couch, cash, house, robot, lightning, weapon and input symbols. Preserve aspect ratios and sprite borders; use slicing only when authored borders support it. Prefer matching solid, playful silhouettes and consistent visual weight. No emoji or unrelated web icon library as finished UI art. Provide a label or meaningful context for unfamiliar icons.
- Existing motion starting points: `DepotMenuController` page 0.28 s, camera 0.55 s, character entrance 0.85 s; `DepotMenuButton` focus scale 1.025, press 0.975, response 20, unscaled time. Inspect serialized overrides before changing these. Small HUD pulses should not move the reading position or delay the displayed state.

## Focused asset map

| Task | Inspect first |
| --- | --- |
| Depot/menu shell | `Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab`, `DepotActionButton.prefab`, `DepotPanel.prefab`; `Assets/_Project/Scripts/UI/DepotMenuController.cs`, `DepotMenuPage.cs`, `DepotMenuButton.cs`; the prefab's fixed-inset Safe Area RectTransform |
| Crew lobby | `Assets/_Project/Prefabs/UI/DepotMenu/CrewLobbyScreen.prefab`, `PartyLobbyStage.prefab`; `Assets/_Project/Scripts/UI/PartyLobbyView.cs`, `PartyLobbyStage.cs` |
| Gameplay HUD | `Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab`, `PlayerStatusBar.prefab`, `StaminaHUD.prefab`; `Assets/_Project/Scripts/Gameplay/Weapons/PlayerWeaponHudView.cs`, `PlayerStatusBar.cs`, `StaminaHudVisual.cs` |
| Contextual menus | `Assets/_Project/Prefabs/UI/CouchDispatchUI.prefab`, `DispatcherMenuUI.prefab`, `WeaponShopTerminalUI.prefab` and their bound views |
| Textures/materials | `Assets/_Project/Art/UI/Health/`, `Stamina/`, `HudLayout/`, `Weapons/`, `MenuBackdrop/`, `Minimap/`; existing `Assets/_Project/UI/` frames, holders, item highlights and expression sheets |
| Robots/identity | `ArtSource/Wheelie/Wheelie_three_quarter.png`, `Assets/_Project/Concepts/player_concept.png`, `Assets/_Project/Concepts/logo.png`; crew models referenced by saved `PartyLobbyStage.prefab` and the character catalog |

## References versus current implementation

- `Artifacts/PartyLobbyConcept/CouchGuys_PartyLobby_Concept.png`: navy/cream/amber/cyan hierarchy, friendly crew staging, expressive robot scale, inviting action emphasis. This is concept art, not a Unity render.
- `Artifacts/PartyLobby/PartyLobby_Host_Runtime.png` and guest/720p/4x3/ultrawide captures: existing Unity-rendered layout and actual robot designs. The host capture has a plain backing and differs from the richer depot concept; do not silently claim concept parity.
- `Assets/_Project/Concepts/UI_Concept.png` and `UI_Concept_Interact.png`: playful dispatcher/in-world interaction reference, bold actionable information and unobstructed play area. Do not reproduce text/layout errors from generated concepts.
- `Artifacts/PlayerWeaponHud/PlayerWeaponHud-Implemented.png`: inspect robot-shell housings, slot grouping, cyan trims and corner placement. Its plain background is useful for framing, but cannot prove in-gameplay contrast or occlusion.
- `Artifacts/StaminaHud/ApprovedConcept.png`, `Stamina_States.png`; `Artifacts/HealthHud/Health_Checked.png`: instrument-specific art and state references. Reuse existing housing/heart/lightning assets rather than generating near-duplicates.

Before implementation, state which reference governs the requested surface. For validation, compare the same composition and states; use real gameplay backgrounds in addition to isolated HUD framing when gameplay is affected.
