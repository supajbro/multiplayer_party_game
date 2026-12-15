# Shared settings

The main-menu Settings button and in-game pause Settings button instantiate the same saved asset: `Assets/_Project/Prefabs/UI/Settings/SharedSettingsMenu.prefab`. All pages, rows, sliders, buttons, checkbox marks, focus decoration and confirmation dialogs are saved prefab objects. Runtime code applies state and instantiates the asset; it never builds its UI hierarchy.

## Included options

| Tab | Working options |
| --- | --- |
| Gameplay | Reticle visibility, hit markers, interaction prompts |
| Video | Windowed/borderless/fullscreen mode, supported resolutions, graphics quality, VSync, frame limit |
| Audio | Master, music and UI volume; mute when unfocused; Test Audio button |
| Controls | Mouse sensitivity, invert Y, reverse hotbar scroll |
| Accessibility | Reduced motion, reticle size, settings-row text size |

There are 18 configurable options plus Test Audio. Graphics choices Performance and High map to the project's existing Mobile and PC quality presets. VSync disables the frame-cap selector while retaining the chosen cap. Master volume controls all audio; music and UI controls scale their existing sources without changing authored base levels. Interaction/delivery UI sounds are included in UI volume. Reticle visibility and hit-marker visibility are independent.

The gameplay input action map currently has mouse look bindings only, so controller sensitivity is intentionally absent from the screen. The settings menu itself supports keyboard/gamepad navigation using the saved UI input module. A reserved controller-sensitivity preference key remains available for future gameplay binding support. Rebinding, camera shake and high-contrast modes were not exposed as nonfunctional placeholders.

## Apply, reset and return

Audio, input, reticle and accessibility changes preview immediately. Video settings are applied on Apply Changes. Display-mode/resolution changes require Keep within 15 unscaled seconds or automatically revert. Quality/VSync/frame cap apply directly. Closing with unsaved changes offers Apply, Discard and Cancel. Reset Tab confirms and restores only the current tab's defaults in the draft. The defaults are captured before saved preferences apply, so changing quality does not redefine reset behavior.

Committed values use `CouchGuys.Settings.*` PlayerPrefs keys and migrate existing Master Volume / Reduced Motion values from `MainMenu.*`. Those legacy keys are kept synchronized for compatibility. Drafts are copies; abandoning a screen or interrupting display confirmation restores committed values. The next opening clears old modal/close state.

Back returns to the invoking main-menu or pause Settings button with focus restored. It does not resume gameplay. A same-frame close guard prevents Escape/B from closing settings and resuming the game in one press. The modal suspends the invoking EventSystem, contains navigation during confirmations, uses unscaled time, and respects Reduced Motion.

## Inspector editing

Open the prefab to edit its panel, anchors, typography, colors, tab order, row layout, slider ranges/visuals, navigation, and saved modal hierarchy. `SharedSettingsMenuView` exposes tab/page/row references, footer buttons, modal references, fade time, display-confirm timeout, selected-tab colors and parent-sorting policy. Each `SettingsRow` exposes its setting key, labels, control references, focus border, checked mark and description. The entry references are on `DepotMenuController.SharedSettingsPrefab` and `PauseMenuPresentation.SettingsPrefab`.

The settings canvas stretches to its parent and applies its configured sorting after parenting. This keeps the full-screen dimming layer and modal order correct in both contexts. Saved layout uses a 1920x1080 Expand scaler with a centered panel inside the 5% safe area.

The old two-control settings page is retained for serialized compatibility, but the main Settings action opens the shared asset. No import, reload or Play-mode prefab generator is registered for the new screen.

## Validation

Actual Unity batch screenshots, four visual-pass findings and final tests are under `Artifacts/UIReview/SharedSettings/`. Gameplay-context UI captures use a previously rendered gameplay photograph; the main-menu captures use the actual saved scene and runtime controller with Steam bootstrap disabled only in the isolated fixture. Physical display switching, hardware controller interaction, standalone builds, live multiplayer and GPU profiling were not run.

`Tools/Unity/AuthorSharedSettings.cs`, `ReviewSharedSettings.cs` and `Tools/run-shared-settings.ps1` are explicit non-interactive author/review tools for the existing `.utmp/depot-menu-unity` project. This staging project is not a turnkey clean checkout. The installed prefab is editable without rerunning these tools. Never copy the staging project wholesale over the source project.
