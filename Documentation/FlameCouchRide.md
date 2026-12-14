# Flame Couch scripted ride

The shop still purchases `Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab`. Its saved hierarchy now includes `FlameCouchController`, a server-authoritative FishNet `NetworkTransform`, four serialized seat/entry pairs and a camera target. It has no manual-driving controller. All LODs, materials, markers and animation pivots from the model remain editable.

Tune `Assets/_Project/Settings/Vehicles/FlameCouchRideSettings.asset` in the Inspector. Defaults:

| Setting | Value |
|---|---:|
| Depot speed | 2.5 m/s |
| Depot acceleration | 1.5 m/s² |
| Main-road pause | 3 seconds |
| Maximum speed | 65 m/s |
| Road acceleration | 9 m/s² |
| Braking | 14 m/s² |
| Seat hop | 0.75 m over 0.7 seconds |

The saved vehicle prefab has a uniform scale of 0.94 so it fits through the existing garage facing forward. Its four seating points scale with the upholstery; player robots retain their normal size. Garage departure stays upright, including when spawn markers and the garage floor differ in height. Road pitch follows the hill after joining the main road. The body is approximately 6.91 m wide inside the 7 m garage opening. Seat spacing is 1.227 m; the current player prefab measures 1.193 m across, leaving approximately 3.4 cm between adjacent neutral robot bounds. There is no sideways-departure setting.

The authoritative Rigidbody interpolates its physics pose between fixed steps (`Interpolate On Server` on the saved controller). Remote bodies keep Rigidbody interpolation disabled and use FishNet NetworkTransform smoothing. Seats and the passenger camera follow that presented pose; the Flame Couch camera carries forward the target's translation before smoothing orbit changes. Seated players suspend independent NetworkTransform position/rotation synchronization on every peer, restoring it on dismount/despawn. Seat and hop state remain replicated. Other vehicle cameras retain their existing behavior.

Jitter regression results are saved as `Artifacts/FlameCouch/JitterEditMode.xml` and `JitterPlayProbe.txt`. The camera regression exercises held render frames alternating with 1.3 m translation steps; the multiplayer probe checks authoritative interpolation, remote-only network smoothing, mounted synchronization suppression and restoration on exit, alongside the complete ride flow. These are headless functional/numerical checks, not a rendered visual review.

The wider camera suite passes 38/41 tests. Its three `UpwardAim_SavedRobotDoesNotBlockCrosshairOrPushCameraIntoGround` failures reproduce identically using the original camera implementation (`JitterCameraBaseline.xml`); they are outside this fix. The 28 focused couch checks pass (`JitterEditMode.xml`).

Each saved `Exhaust_01` through `Exhaust_04` marker now contains an instance of `Prefabs/Vehicles/VFX/FlameCouchExhaustSmoke.prefab`, adapted from the existing JetpackSmoke emitter and sharing its URP material and WarFX smoke texture. Particles simulate in world space. `IdleSmokeRate` (4) and `MaximumSmokeRate` (80) are particles per second per pipe, controlled by server speed replicated at 0.1-second intervals; stopped and arrived couches return to idle emission. Each emitter is capped at 128 particles. The hierarchy is saved and editable, with no runtime VFX hierarchy builder.

While departing or climbing, couch contacts and authoritative hull sweeps destroy traffic cars, trucks (including hover/getaway variants), and magnetic hoverboards (including armed variants) through their normal server destruction flow. This preserves occupant/cargo release, existing explosion effects/audio and wreck launch/despawn. Sweeps also catch parked kinematic vehicles and obstacles crossed between fast physics steps. Stationary/boarding/arrived couches do no impact damage; scenery and players are not treated as vehicles. Couch riders retain their existing protection. Effects checks are recorded in `EffectsEditMode.xml` and `EffectsPlayProbe.txt` under `Artifacts/FlameCouch/`.

Effects validation passed 29 focused checks and the real four-client ride probe. Batch Unity previews `SmokeIdle.png` and `SmokeFullSpeed.png` inspect the pipe origins and emission density on a stationary review couch (the latter uses the full-speed emission rate). The measured emission direction is up/back `(0, 0.92, -0.40)` on all four pipes. Explicit authoring and review commands are in `FlameCouchEffectsAuthoring`; authoring refuses to overwrite configured emitter references.

`SpaceEngineLoop` and `ThrustersLoop` are saved audio children using `spaceEngine_003` and `freesound_community-thrusters_loopwav-14699`. Both use the same `VehicleAudioEmitter` speed curves, acceleration boost and smoothing as the truck/hoverboard. Their serialized AudioSources loop in 3D with Doppler disabled; each emitter exposes its own pitch and volume curves. Replicated authoritative speed drives both voices on every client. They play during movement and fade out during the main-road pause, at the summit, or on client shutdown. Explicit `FlameCouchEffectsAuthoring.AuthorAudio` authoring preserves existing configured references. Audio regression results are `AudioEditMode.xml` and `AudioPlayProbe.txt` under `Artifacts/FlameCouch/`.

Audio validation passed 30 focused checks and the four-client ride probe: silent boarding, both voices playing during departure, higher pitch/volume at speed, and silence after fading at the road pause and summit. The isolated fixture includes the current saved persistent audio-listener configuration and prefab. These are playback/state checks rather than an audible mix review.

Every active connected session member must press the existing Interact binding near a free entry point. Seat claims, distance, occupancy and readiness are checked on the server. Connected members still loading their character also block departure. A new member arriving during the garage-opening phase returns the couch to boarding. Disconnected members are removed from the required roster. Server-owned NPCs do not need seats.

The ride phases are Boarding → OpeningGarage → LeavingDepot → MainRoadPause → Climbing → Arrived. Interact allows dismounting while boarding and after arrival; it cannot dismount a passenger during the trip. Jump performs a replicated hop that lands in the same seat and does not change occupancy. Camera orbit and the existing emote wheel remain available, including emotes during hops. Normal movement and weapon use are suppressed. Existing health protection covers damage, knockdown, explosions and forced launches while mounted; leaving removes the protection.

The purchase passes its current generator/depot context to the ride. Scene-placed instances can also discover a ready generated world. Departure uses the saved garage safety volume and generated starting area's road connection. The main route follows the generated central spine's actual coordinates and heights, including the unique summit extension, and brakes to rest at the summit portal. It adapts to all four map orientations and world offsets. A missing/unready route keeps the couch in boarding rather than moving through an unknown building. The optional `DepartureLocalWaypoints` array overrides the garage approach in depot-local coordinates; speed, pause, turn radius, hover height, hop and camera settings are all Inspector-configurable.

The existing uphill restriction exempts this registered Flame Couch prefab by its FishNet asset-path identity; ordinary vehicles and walking players retain the existing hill restriction. This task stops the couch at the summit and does not load another region.

Validation artifacts are under `Artifacts/FlameCouch/`: focused EditMode results (`ForwardDepartureEditMode.xml`, 27 passing tests), actual host-plus-three-client PlayMode results (`ForwardDeparturePlay.txt`) and compiler/test logs. The PlayMode probe covers range checks, occupied seats, waiting for all four members, protection, camera target, hop/emote coexistence, slow departure, the three-second pause, acceleration, synchronized summit stop, exit/despawn cleanup and disconnect readiness. Validation runs only in the isolated `.utmp/vehicle-combat-validation` project, without opening or controlling the interactive Unity Editor.

Authoring is explicit through `Tools/configure_flame_couch_ride.py`; the tool refuses to overwrite an already-configured prefab. Nothing rebuilds prefab hierarchies at runtime or on import. Edit the saved prefab and settings asset directly after delivery.
