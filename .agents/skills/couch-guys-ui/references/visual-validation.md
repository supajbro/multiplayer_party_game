# Rendered visual validation

Applies to every significant future UI implementation: new screens/components, material layout or styling changes, animation/feedback changes, and changes affecting gameplay readability. Documentation-only edits do not require UI rendering. A functional implementation is not complete until this visual gate is satisfied.

## Capture setup

- Follow AGENTS.md: never open/control the interactive Unity Editor or live Editor integration. Use non-interactive Unity `-batchmode` with a graphics-capable render path, or an existing non-interactive capture harness. `-nographics` cannot provide rendered visual evidence. If graphics/license/compilation or process locks prevent capture, record the exact failure and unfinished visual gate; do not substitute mockups or silently waive it.
- Inspect the relevant existing harness before reusing it. `Tools/run-party-lobby.ps1 Capture` and `Tools/Unity/AuthorPartyLobby.cs` cover menu captures; `Tools/run-player-hud.ps1 Capture` and `Tools/Unity/CapturePlayerWeaponHud.cs` cover HUD framing. Validation modes exist alongside capture modes. Existing wrappers depend on staged copies (`.utmp/depot-menu-unity`, `Temp/RailgunGameplay`); they are not turnkey clean-checkout commands. Ensure the staged inputs match the current saved assets, inspect side effects, and never run an Author mode merely to capture. Do not overwrite customized prefabs or copy stale staged assets back.
- Render the actual saved prefabs with their runtime controllers, real fonts/sprites/materials and representative game state. Preserve the original project settings and scene overrides. For animation, capture start/mid/end or a short sequence; a final-state still cannot validate timing or interruption.
- Use 1920×1080, 1280×720, an ultrawide resolution such as 2560×1080, and the existing 4:3 regression target (e.g. 1440×1080). Inspect safe area and large text/long names. Add other platforms/aspects only when targeted; a web or phone example in a supplementary skill does not expand this game's platform scope.
- Capture relevant variants: hover/focus/pressed/disabled; empty/full/low/critical; long list/name; keyboard/gamepad prompt; host/guest/local ownership; loading/error. For HUD work include busy bright and dark gameplay backgrounds, low health, active deliveries and vehicle mode when affected. Keep screenshots separate from generated reference art.

## Required 3–5 passes

Save evidence under `Artifacts/UIReview/<task>/Pass01/` through `Pass03/`–`Pass05/`, or the task's existing artifact location. Keep a concise review log there with resolution, state, reference, actual screenshot paths, findings, corrections, and verification result.

1. **Pass 1 — render and diagnose.** Compare the real implementation against supplied concepts and the existing baseline. Identify concrete defects, such as a cropped robot, lost focus border, small prompt, weak contrast over scenery, stretched housing, mismatched icon weight or overlarge HUD. Record specific corrections for the next pass.
2. **Pass 2 — correct and recapture.** Fix defects from pass 1; render the changed assets again. Verify each correction, then identify remaining specific flaws in hierarchy, spacing, input states, responsive behavior or motion. A screenshot with no intervening correction is not a new iteration.
3. **Pass 3 — refine and verify.** Correct the remaining defects from pass 2 and recapture. Compare to the reference again and run the relevant resolution/state sweep. Inspect at native display scale for text clarity, clipping, alignment, visual weight, and action-space occlusion. Verify the changed animations and focus flows.
4. **Passes 4–5 when needed.** Correct remaining significant issues and recapture. If significant flaws remain after five passes, report the unresolved defects and incomplete visual approval rather than declaring success or continuing indefinitely. If no flaw is found in an earlier pass, perform a targeted edge-state/resolution audit and document that result honestly; do not fabricate defects or call unchanged captures corrective iterations.

For each comparison, distinguish intentional adaptations to Unity/runtime state from accidental departures from the concept. Compare proportions, composition, robot personality, color hierarchy, typography, component depth and visual feedback—not only pixel placement. Generated concept art is a target to interpret, not proof of a working UI.

## Functional and performance checks

Alongside visual passes, verify initial selection, controller-only reachability, back/focus restoration, modal containment, hit regions, screen resizing, and state synchronization. Check readable response at paused time scale, reduced motion and canceled/repeated transitions. For substantial HUD/shader/animation work, inspect UI rebuilds, allocations, overdraw and material/batch behavior using non-interactive profiling where available. Report any profiling that could not be run.

Deliver the saved editable assets, references used, 3–5 pass findings/corrections, links to final rendered screenshots, resolutions/states checked, and remaining limitations. Existing historical captures and log-only validations do not count as the new implementation's passes.
