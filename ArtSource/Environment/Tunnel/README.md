# Couch Guys tunnel

Saved editable prefab: `Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_Tunnel.prefab`.
Unity +Z runs out of the suburbs; the road-centre pivot remains at the traffic handoff.
Existing generated roads provide the floor. Region width/height/depth settings scale
this saved assembly. No geometry or hierarchy is built at runtime.

The entrance has five saved 3 m lining bays and two concrete collars. The added
entrance bay gives vehicles room to disappear fully before the route ends.
`Mountain continuation` contains saved rock and grass meshes that extend behind
the roof and taper below surrounding terrain. The original `Terrain transition`
is retained inactive for reference. The Blender source and FBXs remain the source
for the concrete modules; the new mountain meshes are standalone Unity mesh assets.

`Traffic interior boundary` contains:
- A solid player/cargo barrier at local Z -7.9, adjustable directly in the prefab.
- Five translucent darkness layers from Z -8.35 to -7.43.
- A fully opaque, depth-writing darkness backstop at Z -7.15. Its unlit shader
  prevents daylight from revealing the mountain interior or traffic handoff.

`TunnelPlayerBarrier` exempts autonomous traffic cars and getaway trucks using
per-collider collision rules. Player vehicles and cargo remain blocked. Vehicle
activation reapplies the rules for pooled cars; barrier activation handles vehicles
that already exist. Getaway spawn and route-clearance queries also exempt the barrier.
The summit now uses its own long prefab, described below, without a traffic boundary.

All mesh, material, collider and transform settings are editable in the prefab.
Shader colour, opacity and depth writing are exposed in its saved materials.
There are no import, reload or Play-mode authoring hooks.

Explicit batch authoring/validation: `Tools/Unity/AuthorTunnelFix.cs`.
`Tools/stage_tunnel_fix.py` prepares an isolated offline batch project under
`Artifacts/TunnelFix/BatchProject`; invoke `AuthorTunnelFix.Run` with headless Unity.
The authoring tool is an explicit task tool, never an automatic prefab updater.
Screenshots and validation output are under `Artifacts/TunnelFix`.

## Summit only: 120 metre tunnel

`Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_SummitTunnel.prefab` is assigned
only to the Summit Gateway slot in the gameplay and decorative suburbs regions.
The lower traffic tunnel prefab and its Standard Tunnel reference are unchanged.

The summit prefab contains forty saved 3m lining bays, entrance/exit collars,
warm lights, a saved asphalt road, white markings and concrete shoulders across the entire 120m,
and a saved mountain surround covering its length. Local Z runs from -6 to 114;
the road and shoulder MeshColliders cover that complete interval from wall to wall. There is no player barrier
or opaque darkness cap. The countryside transition is saved at Z 108, near the exit.

`SummitTunnelGeometry` scales only the cross-section to region settings, keeping
the authored length and bay spacing. Its dimensions describe the saved assembly;
edit the saved road/lining assets and update those dimensions together if changing
the length. Serialized trigger references and scenery clearance remain editable.
Recovery and side containment include the far end, and tree placement excludes
the extended mountain footprint. Runtime code never constructs this hierarchy.

Explicit authoring/validation: `Tools/Unity/AuthorSummitTunnel.cs`, launched by
`Tools/run-summit-tunnel.ps1` in the existing isolated batch project.
Actual Unity renders and checks are saved in `Artifacts/SummitTunnel/Screenshots`.

