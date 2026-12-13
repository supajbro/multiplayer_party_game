# Weapon projectile and impact presentation

The existing textured pistol, assault-rifle and shotgun-pellet meshes are preserved. Their saved projectile prefabs now use a transparent tracer material and shorter trails. Player and Wheelie weapon definitions use narrower, less opaque trails.

The four saved impact prefabs under `Assets/_Project/Prefabs/Weapons/Effects/` now contain fading textured bursts, surface-specific fragments and a brief contact flash. Each root has an editable `WeaponEffectLifetime` component. Terrain, wall, metal and enemy pool lifetimes are 1.05, 0.95, 0.6 and 0.45 seconds respectively. Materials and procedural source textures live under `Assets/_Project/Materials/Weapons/Impacts/` and `Assets/_Project/Textures/Weapons/Impacts/`.

Following gameplay feedback, collision prefab root scales are now 3x larger. Runtime effect spawning multiplies the weapon's impact scale by the saved prefab scale, preserving future Inspector scale adjustments. All six pistol/rifle/shotgun firing prefabs have also been revised: flashes and smoke use textured transparency and fade curves, while ejection uses small rounded cylinder mesh particles instead of billboard squares. Firing pool lifetimes are 0.65 seconds for muzzle effects and 0.95 seconds for ejection. The explicit batch revision entry point is `WeaponImpactAuthoring.ReviseCollisionAndFiring`; it preserves already revised firing prefabs.

`PlayerWeaponEffects` exposes shotgun spacing (0.4 metres) and scale (0.65). Nearby environment impacts with matching surfaces and similar normals share one visual; enemy impacts remain separate. All pellet trajectories and damage remain unchanged. Active projectiles and effects are detached from the moving shooter, returned on presenter disable, and destroyed with their owner.

`WeaponSurface` supplies an Inspector override for colliders on an object and its children. Road prefabs use Wall for asphalt/concrete dust; the streetlight uses Metal. Existing character/vehicle classification remains authoritative, and unmarked environment objects retain fallback classification. Roads are no longer classified as grass by name.

The legacy weapon-effects builder now validates saved assets. The explicit `WeaponImpactAuthoring.Upgrade` command skips already upgraded impact prefabs and replaces only known placeholder tracer materials. Neither tool runs automatically.

## Validation

- Complete runtime source compiled against the project's Unity/package references using Roslyn.
- Isolated Unity 6000.3.11f1 batch project compiled the affected presentation scripts and authoring tool.
- Batch assertions passed for transparent textured materials, fade modules, particle/lifetime bounds, shotgun grouping, separate enemy impacts, world-space placement and pool reuse.
- Unity rendered early, middle and expired impact frames, individual close-ups and the three projectile meshes. Images are in `Validation/`; `Pass1/` retains the first rendering pass before opacity and fragment refinements.
- Updated renders include the larger impacts and firing frames at 35, 120 and 300 milliseconds. Firing previews use simple dark barrel stand-ins to show scale. All six firing prefabs passed texture, transparency, fade and lifetime assertions; saved ejection renderers were verified to use mesh particles. All ten revised effect prefabs retained their prior component IDs and resolved their serialized references.
- Sixteen affected prefab files passed unique-file-ID and added-GUID-reference checks. Existing impact component IDs and prefab GUIDs were preserved. `git diff --check` passed.

The main project was open in Unity, so all Unity authoring and rendering used copied assets in the ignored `BatchProject/` directory. No interactive Editor control was used. A full gameplay/multiplayer session was not run. The isolated project's initial import also reported long-path errors in unrelated package test/experimental files; compilation, assertions and rendering subsequently completed with exit code 0.
