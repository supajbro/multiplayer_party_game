# Project conventions

- Work directly in the project files. Do not open or control the interactive Unity Editor, including through UI automation or a live Editor integration. Use Unity in headless batch mode and other non-interactive tools as needed for validation. Report any Unity checks that could not be run.
- Store all project-owned prefab assets under `Assets/_Project/Prefabs/`, grouped by purpose (for example, `UI`, `Houses`, and `Vehicles`). Do not create prefabs in `Resources` or beside scripts.
- Deliver saved prefab assets that can be configured later in the Unity Editor without modifying code. Expose configurable references and settings through serialized fields and the Inspector.
- Create and edit prefab assets through serialized asset files or non-interactive authoring tools. Preserve valid GUIDs, file IDs, and serialized references when editing assets.
- Do not build or rebuild prefab hierarchies at runtime. Runtime code should instantiate saved prefab assets and apply gameplay state, rather than reconstruct their UI, visuals, or components. Editor-only authoring tools are allowed when useful, but the resulting assets must remain editable without rerunning a builder or changing code. Migrate existing builders only within the requested task scope.
- Prefer serialized prefab references. If runtime lookup requires `Resources`, load a small configuration asset with a serialized reference to the prefab; keep the prefab itself in the prefab folder.
- Preserve Inspector customizations. Do not automatically generate, rebuild, or overwrite prefab assets on import, script reload, or entering Play mode.
- Keep reviews and optimizations focused on significant issues. Avoid broad refactors or unrelated asset migrations unless requested.

# UI skill routing

- For Couch Guys UI design, implementation, animation, or visual review, read `.agents/skills/couch-guys-ui/SKILL.md` first. It is the primary authority for project visual identity and art direction.
- Load `.agents/skills/game-ui-ux/SKILL.md` when gameplay usability, screen flow, navigation, accessibility, or responsive layout is involved. Load `.agents/skills/ui-ux-pro-max/SKILL.md` only for relevant supplementary visual design or polish. Resolve design conflicts in that order; apply Unity implementations rather than web stacks. These skills do not override the project conventions above or the user's task scope.
- Every significant UI implementation requires actual rendered Unity screenshots and 3–5 visual iteration passes, correcting specific flaws from the preceding pass and comparing against supplied references. Follow the custom skill's visual-validation reference; functional success alone is insufficient. Use non-interactive batch rendering only and report any blocked rendering or unfinished passes.
- Keep context focused: use the custom skill's asset map, inspect only affected UI, and load supplementary instructions and references on demand. Do not load all three skills for unrelated tasks.

# Skybox skill routing

- For any Couch Guys skybox work (generation, iteration, 360 panoramas, environment maps, seam checks, upscaling, or Unity skybox import/export), read `.agents/skills/scenario-skyboxes/SKILL.md` and its core dependency `.agents/skills/scenario/SKILL.md` before proceeding. Apply this routing even when no UI changes are involved.
- Preserve the project conventions above. Use serialized Unity assets and non-interactive tools; do not open or control the interactive Unity Editor. If Scenario MCP is unavailable, report that generation is blocked and complete any independent local asset work.
