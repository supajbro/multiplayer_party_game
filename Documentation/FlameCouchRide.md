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
| Garage yaw offset | 90° |
| Seat hop | 0.75 m over 0.7 seconds |

The garage yaw offset lets this wide four-seat vehicle glide sideways through the existing opening. It rotates inside the garage while the door opens, then turns forward after fully clearing the building. The saved depot's actual wall/door colliders were swept against the vehicle colliders through this departure, including the initial rotation.

Every active connected session member must press the existing Interact binding near a free entry point. Seat claims, distance, occupancy and readiness are checked on the server. Connected members still loading their character also block departure. A new member arriving during the garage-opening phase returns the couch to boarding. Disconnected members are removed from the required roster. Server-owned NPCs do not need seats.

The ride phases are Boarding → OpeningGarage → LeavingDepot → MainRoadPause → Climbing → Arrived. Interact allows dismounting while boarding and after arrival; it cannot dismount a passenger during the trip. Jump performs a replicated hop that lands in the same seat and does not change occupancy. Camera orbit and the existing emote wheel remain available, including emotes during hops. Normal movement and weapon use are suppressed. Existing health protection covers damage, knockdown, explosions and forced launches while mounted; leaving removes the protection.

The purchase passes its current generator/depot context to the ride. Scene-placed instances can also discover a ready generated world. Departure uses the saved garage safety volume and generated starting area's road connection. The main route follows the generated central spine's actual coordinates and heights, including the unique summit extension, and brakes to rest at the summit portal. It adapts to all four map orientations and world offsets. A missing/unready route keeps the couch in boarding rather than moving through an unknown building. The optional `DepartureLocalWaypoints` array overrides the garage approach in depot-local coordinates; speed, pause, turn radius, hover height, hop and camera settings are all Inspector-configurable.

The existing uphill restriction exempts this registered Flame Couch prefab by its FishNet asset-path identity; ordinary vehicles and walking players retain the existing hill restriction. This task stops the couch at the summit and does not load another region.

Validation artifacts are under `Artifacts/FlameCouch/`: focused EditMode results (`RideEditMode.xml`), actual host-plus-three-client PlayMode results (`RidePlayProbe.txt`) and compiler/test logs. The PlayMode probe covers range checks, occupied seats, waiting for all four members, protection, camera target, hop/emote coexistence, slow departure, the three-second pause, acceleration, synchronized summit stop, exit/despawn cleanup and disconnect readiness. Validation runs only in the isolated `.utmp/vehicle-combat-validation` project, without opening or controlling the interactive Unity Editor.

Authoring is explicit through `Tools/configure_flame_couch_ride.py`; the tool refuses to overwrite an already-configured prefab. Nothing rebuilds prefab hierarchies at runtime or on import. Edit the saved prefab and settings asset directly after delivery.
