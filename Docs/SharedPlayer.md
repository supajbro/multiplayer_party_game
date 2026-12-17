# Shared player characters

`Assets/_Project/Prefabs/Players/Player.prefab` owns movement, collision, health, input, camera, inventory, interactions, and FishNet ownership. The spawner always uses this shared gameplay prefab. Character selection sends a catalog ID to the server; `PlayerCharacterAppearance` replicates the validated ID, including to late joiners.

The three editable model prefabs are saved under `Assets/_Project/Prefabs/Players/Visuals/`. Each contains the model hierarchy, animation/rig references, face settings, hover presentation, and complete weapon/healing/jetpack visuals. `PlayerCharacterVisual` stores typed bindings to the common player components. Loading instantiates the saved prefab and applies these bindings. It does not construct a character hierarchy or add gameplay components.

`Assets/_Project/Resources/PlayerCharacters.asset` maps IDs to visual prefabs and existing menu previews. Couch Guy remains the first/default entry. Empty, unknown, and unavailable model selections fall back to it. The player also retains a serialized default visual for a missing catalog reference. Existing saved character preferences and menu previews are preserved.

## Adding or editing a character

1. Edit or duplicate a saved visual prefab. Keep gameplay components, collision, and `NetworkObject` on the shared player.
2. Assign its model-specific references in `PlayerCharacterVisual`: animator/rig, weapon models and muzzles, healing items, jetpack, face, hover effects/audio, identity renderer, camera body bounds, and optional wheel presentation. Enable only the presentation components supported by the model. Keep these references within the visual prefab.
3. Add an entry to `PlayerCharacters.asset` with a unique stable ID, display text, visual prefab, and menu preview. No additional network player prefab registration is needed.
4. Use **Couch Guys > Players > Validate Shared Player** to validate the saved assets. This command does not rebuild them.

The old `WheeliePlayer.prefab` and `HoverDeliveryPlayer.prefab` paths are retained as small compatibility variants inheriting the common player. Their initial appearance is their original character. Normal character selection uses the common player directly, so gameplay changes have one source.

## Validation and migration

`SharedPlayerAuthoring.Migrate` is an explicit, one-time editor/batch migration. It extracts the existing configured characters before changing the shared player and preserves their rigs, materials, sockets, and presentation flags. It does not run on import, reload, or Play mode. Running it again validates the saved configuration without rebuilding the visuals.

`Tools/run-shared-player.ps1` stages an isolated offline project and runs headless Unity regression checks. `-ScriptsOnly` retains already staged migrated assets while refreshing code and supporting audio assets. The checks cover all characters, complete saved visual hierarchies, weapon/muzzle bindings, jetpacks, default fallback, client selection messages, dedicated server and host operation, remote ownership, late observers, and pooled reuse. The implementation also compares sampled animation poses against the original prefabs and runs existing upward-camera and couch-clearance checks. Once the migration is committed, the original-pose comparison is skipped when HEAD no longer contains the old prefabs. Reports are written under `.utmp/shared-player-validation/Logs/`.

`Tools/install_shared_player.py` copies only validated migration outputs into the source project and updates compatibility variant references in both FishNet registries. Reports from the implementation are saved under `Logs/SharedPlayer/`.

## Existing test limitation

The strict baseball-bat support-grip assertion fails on the original default prefab at time zero (0.9185 m measured against a 0.025 m limit). The migrated prefab produces the same result. This migration preserves the sampled animation poses for all three original rigs; it does not change the existing bat animation. The baseline failure is recorded in `Logs/SharedPlayer/SharedPlayerBaseline.txt`.
