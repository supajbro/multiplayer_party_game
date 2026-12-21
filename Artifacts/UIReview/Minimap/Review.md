# PlayerWeaponHud minimap review

Reference artwork is in Artifacts/MinimapConcept. The housing uses the original frame texture, offsets, mask and scale. Cardinal letters and numbered navigation remain visible for gameplay.

Captured with Unity 6000.3.11f1 in an isolated graphics-enabled batch project. Each Map file is a full HUD render. The corresponding detail file is a native pixel crop. The fixture uses the saved HUD, player map settings, marker prefabs and NeighbourhoodMap.BuildMinimap with representative road, property, starting area and marker data. The road layout and pickup locations are examples. This does not simulate a networked match or actual terrain. Bright and dark solid backgrounds isolate contrast. Unrelated 3D dependencies were omitted from the staged player and house prefabs.

- [Pass 1](Pass01/Map1-1920-detail.png) at 1920 × 1080. The 46 m radius left the depot lettering small, the pickups were light in visual weight and the player obscured crossings. The initial isolated map build took 495 ms.
- [Pass 2](Pass02/Map2-1920-detail.png) at 1920 × 1080. Tightened the radius to 39 m, widened pickups, moved crossings out and reduced the texture from 2048 to 1536. The build took 323 ms. The sign became clearer. Rotating the bottom houses left their illustrated fronts upside down and the cyan arrow still touched the crossing.
- [Pass 3](Pass03/Map3-1920-detail.png) at all four sizes. Upright houses, adjusted hedges, short shadows and more separation between crossings and player improved the silhouette. The garage still lacked an approach. The empty-pickup and teammate views confirmed the rotation of the heading independently of the head.
- [Pass 4](Pass04/Map4-1920-detail.png) uses the starting area's road connection to place garage approaches beneath the street and tunes the spacing of decorative foliage.

## Final resolution checks

- [1920 × 1080](Pass04/Map4-1920.png) with two pickups and north heading
- [1280 × 720](Pass04/Map4-1280.png) with a secondary destination and east heading
- [2560 × 1080](Pass04/Map4-2560.png) with a blue teammate and south heading
- [1440 × 1080](Pass04/Map4-1440.png) with no pickups and west heading

All four final renders kept the frame inside the viewport. The depot approaches meet the pavement. The small lettering at 720p makes the amber garage silhouette especially important. The final fixture built the map in 219 to 272 ms including initialisation. This measures one-time setup in batch Editor, without gameplay profiling. Live multiplayer and expanded-map rendering were not exercised. All 16 focused EditMode tests passed in the final run. See [test results](MinimapNavigationTests.xml).
